using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace MyApp.Core
{
    // 너무 큰 STL 을 화면에 띄울 수 있는 크기로 줄이기 (3D 뷰어).
    //
    // 왜: eDrawings 로 바꾼 전체 어셈블리가 삼각형 4,190만 개(2GB)였는데, WPF 3D 가 그 메쉬를 그리다가
    //     COMException(UCEERR_MISSINGENDCOMMAND)으로 앱이 죽었다. 화면용으로는 100만 개 정도면 충분하다.
    //
    // 방법: 꼭짓점 격자 군집 (vertex clustering) — 가장 간단한 메쉬 줄이기
    //   1. 모델을 감싸는 상자를 N×N×N 칸으로 나눈다
    //   2. 같은 칸에 들어간 꼭짓점들은 하나로 합친다 (위치 = 그 칸 꼭짓점들의 평균)
    //   3. 세 꼭짓점이 두 칸 이하로 합쳐진 삼각형은 납작해져서 버리고, 같은 세 칸 삼각형은 하나만 남긴다
    //   칸을 굵게 할수록 삼각형이 줄어든다 → 목표 개수 이하가 될 때까지 칸 크기를 키워 가며 다시 한다
    //   (작은 나사 구멍 같은 세부는 뭉개지지만 전체 모양은 남는다)
    //   삼각형마다 붙은 2바이트 속성(색, ColoredStl)은 그대로 옮긴다
    //
    // 2GB 를 메모리에 다 올리지 않으려고 파일을 처음부터 끝까지 흘려 읽는다 (삼각형 하나 = 50 바이트)
    public static class StlSimplifier
    {
        // 화면에 띄울 최대 삼각형 수
        public const int MaxTriangles = 1_000_000;

        private const int HeaderSize = 84;      // 머리글 80 + 삼각형 수 4
        private const int RecordSize = 50;      // 법선 12 + 꼭짓점 36 + 속성 2

        // 이진 STL 이면 삼각형 수, 아니면(ASCII 등) -1. 크기가 "84 + 50 × 개수" 와 딱 맞아야 이진으로 본다
        public static long BinaryTriangleCount(string path)
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < HeaderSize)
                return -1;
            using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            Span<byte> head = stackalloc byte[HeaderSize];
            stream.ReadExactly(head);
            uint count = BinaryPrimitives.ReadUInt32LittleEndian(head[80..]);
            return info.Length == HeaderSize + (long)count * RecordSize ? count : -1;
        }

        public static bool IsTooLarge(string path) => BinaryTriangleCount(path) > MaxTriangles;

        // source → target (줄인 이진 STL). 줄인 뒤 삼각형 수를 돌려준다. progress: 사용자에게 보여 줄 진행 문장
        public static int Simplify(string source, string target, int maxTriangles = MaxTriangles, Action<string>? progress = null)
        {
            long total = BinaryTriangleCount(source);
            if (total < 0)
                throw new InvalidDataException("이진 STL 이 아니라서 줄일 수 없어요");

            progress?.Invoke($"크기 재는 중… (삼각형 {total:N0}개)");
            (Vec min, Vec max) = Bounds(source);
            double size = Math.Max(max.X - min.X, Math.Max(max.Y - min.Y, max.Z - min.Z));
            if (size <= 0)
                throw new InvalidDataException("모델 크기가 0 이에요");

            // 첫 칸 수: 남는 삼각형 ≈ 칸 수² × 몇 배 (겉면만 남으니까) → √목표 에서 시작
            int cells = Math.Clamp((int)Math.Sqrt(maxTriangles), 64, 1_000_000);
            for (int attempt = 1; attempt <= 6; attempt++)
            {
                progress?.Invoke($"줄이는 중… {attempt}번째 (격자 {cells:N0}칸)");
                Clustered? result = Cluster(source, min, size / cells, maxTriangles * 2);
                if (result != null && result.Triangles.Count <= maxTriangles)
                {
                    Write(target, result);
                    return result.Triangles.Count;
                }
                // 너무 많이 남았으면 칸을 굵게: 삼각형 수는 대략 칸 수² 에 비례
                double ratio = result == null ? 0.5 : Math.Sqrt((double)maxTriangles / result.Triangles.Count) * 0.9;
                cells = Math.Max(16, (int)(cells * Math.Min(ratio, 0.9)));
            }
            throw new InvalidOperationException("모델을 충분히 줄이지 못했어요");
        }

        internal readonly record struct Vec(double X, double Y, double Z);

        private sealed class Clustered
        {
            public readonly List<double> SumX = new(), SumY = new(), SumZ = new();
            public readonly List<int> Count = new();
            public readonly List<(int A, int B, int C, ushort Attr)> Triangles = new();   // Attr = 삼각형 색 (ColoredStl)
        }

        // 파일을 한 번 흘려 읽으며 삼각형마다 callback(꼭짓점 9개 float, 속성 2바이트). callback 이 false 를 돌려주면 거기서 그만 읽음
        internal static void ForEachTriangle(string path, Func<float[], ushort, bool> onTriangle)
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
            stream.Seek(HeaderSize, SeekOrigin.Begin);
            byte[] buffer = new byte[RecordSize * 20_000];
            float[] v = new float[9];
            int filled = 0;
            int read;
            while ((read = stream.Read(buffer, filled, buffer.Length - filled)) > 0)
            {
                filled += read;
                int whole = filled / RecordSize * RecordSize;
                for (int offset = 0; offset < whole; offset += RecordSize)
                {
                    for (int k = 0; k < 9; k++)
                        v[k] = BinaryPrimitives.ReadSingleLittleEndian(buffer.AsSpan(offset + 12 + k * 4, 4));   // 법선 12 바이트는 건너뜀
                    if (!onTriangle(v, BinaryPrimitives.ReadUInt16LittleEndian(buffer.AsSpan(offset + 48, 2))))
                        return;
                }
                // 끝에 걸친 반쪽 레코드는 앞으로 옮겨 두고 이어 읽기
                Array.Copy(buffer, whole, buffer, 0, filled - whole);
                filled -= whole;
            }
        }

        internal static (Vec Min, Vec Max) Bounds(string path)
        {
            double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
            double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
            ForEachTriangle(path, (v, _) =>
            {
                for (int k = 0; k < 9; k += 3)
                {
                    if (!float.IsFinite(v[k]) || !float.IsFinite(v[k + 1]) || !float.IsFinite(v[k + 2]))
                        continue;
                    minX = Math.Min(minX, v[k]); maxX = Math.Max(maxX, v[k]);
                    minY = Math.Min(minY, v[k + 1]); maxY = Math.Max(maxY, v[k + 1]);
                    minZ = Math.Min(minZ, v[k + 2]); maxZ = Math.Max(maxZ, v[k + 2]);
                }
                return true;
            });
            return (new Vec(minX, minY, minZ), new Vec(maxX, maxY, maxZ));
        }

        // 칸 크기 cell 로 군집. 남는 삼각형이 limit 를 넘으면 중간에 그만두고 null (메모리 보호)
        private static Clustered? Cluster(string path, Vec min, double cell, int limit)
        {
            var result = new Clustered();
            var cellIndex = new Dictionary<long, int>();
            var seen = new HashSet<(int, int, int)>();
            bool overflow = false;

            int IndexOf(double x, double y, double z)
            {
                // 칸 번호 (각 축 21비트 → long 하나로 묶은 열쇠)
                long ix = (long)((x - min.X) / cell), iy = (long)((y - min.Y) / cell), iz = (long)((z - min.Z) / cell);
                long key = (ix & 0x1FFFFF) | (iy & 0x1FFFFF) << 21 | (iz & 0x1FFFFF) << 42;
                if (!cellIndex.TryGetValue(key, out int index))
                {
                    index = result.Count.Count;
                    cellIndex.Add(key, index);
                    result.SumX.Add(0); result.SumY.Add(0); result.SumZ.Add(0); result.Count.Add(0);
                }
                result.SumX[index] += x; result.SumY[index] += y; result.SumZ[index] += z; result.Count[index]++;
                return index;
            }

            ForEachTriangle(path, (v, attr) =>
            {
                if (!float.IsFinite(v[0] + v[1] + v[2] + v[3] + v[4] + v[5] + v[6] + v[7] + v[8]))
                    return true;
                int a = IndexOf(v[0], v[1], v[2]), b = IndexOf(v[3], v[4], v[5]), c = IndexOf(v[6], v[7], v[8]);
                if (a == b || b == c || a == c)
                    return true;   // 납작해진 삼각형
                // 같은 세 칸 삼각형은 하나만 (순서와 상관없이 비교하려고 정렬한 열쇠)
                int lo = Math.Min(a, Math.Min(b, c)), hi = Math.Max(a, Math.Max(b, c)), mid = a + b + c - lo - hi;
                if (seen.Add((lo, mid, hi)))
                {
                    result.Triangles.Add((a, b, c, attr));   // 방향(앞뒷면)은 원래 순서대로, 색은 그대로
                    if (result.Triangles.Count > limit)
                        overflow = true;   // 칸이 너무 잘다 → 더 읽어 봐야 소용없으니 그만 (시간 · 메모리 아끼기)
                }
                return !overflow;
            });
            return overflow ? null : result;
        }

        private static void Write(string path, Clustered mesh)
        {
            string temp = path + ".tmp";
            using (var writer = new BinaryWriter(new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)))
            {
                byte[] head = new byte[80];
                Encoding.ASCII.GetBytes("MyApp simplified STL (vertex clustering)", head);
                writer.Write(head);
                writer.Write((uint)mesh.Triangles.Count);

                Vec P(int i) => new Vec(mesh.SumX[i] / mesh.Count[i], mesh.SumY[i] / mesh.Count[i], mesh.SumZ[i] / mesh.Count[i]);
                foreach ((int ia, int ib, int ic, ushort attr) in mesh.Triangles)
                {
                    Vec a = P(ia), b = P(ib), c = P(ic);
                    // 법선 = 두 변의 외적
                    double nx = (b.Y - a.Y) * (c.Z - a.Z) - (b.Z - a.Z) * (c.Y - a.Y);
                    double ny = (b.Z - a.Z) * (c.X - a.X) - (b.X - a.X) * (c.Z - a.Z);
                    double nz = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    double length = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                    if (length > 0) { nx /= length; ny /= length; nz /= length; }
                    foreach (double value in new[] { nx, ny, nz, a.X, a.Y, a.Z, b.X, b.Y, b.Z, c.X, c.Y, c.Z })
                        writer.Write((float)value);
                    writer.Write(attr);
                }
            }
            File.Move(temp, path, overwrite: true);   // 다 쓴 뒤에 바꿔치기 (중간에 실패해도 원래 파일은 그대로)
        }
    }
}
