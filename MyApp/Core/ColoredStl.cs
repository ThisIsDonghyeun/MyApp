using System.Buffers.Binary;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace MyApp.Core
{
    // 색 있는 STL (eDrawings easm → "원래 색" 3D 뷰어).
    //
    // STL 에는 원래 색이 없다. 그런데 이진 STL 의 삼각형마다 붙은 2바이트 "속성" 칸에 색을 넣는 관습이 있다
    // (VisCAM · SolidView 방식): 맨 위 비트 15 = 1 이면 색 있음, 나머지 15비트 = 빨강 5 · 초록 5 · 파랑 5 비트.
    //
    // eDrawings 는 STL 로 저장할 때 색을 안 넣어 준다 → EDrawingsConverter 가 두 번 읽어서 만든다 (노트 37)
    //   1번: 부품을 하나씩만 보이게 해서 PNG 로 찍고 → 그림의 픽셀로 부품 색을 짐작 (EstimateColor)
    //   2번: 부품마다 격자 한 칸씩 멀리 옮겨 놓고 STL 저장 → 삼각형 위치로 어느 부품인지 알고, 다시 제자리로 (Build)
    public static class ColoredStl
    {
        private const ushort ValidBit = 0x8000;

        public static ushort Encode(Color c) =>
            (ushort)(ValidBit | (c.R >> 3) << 10 | (c.G >> 3) << 5 | (c.B >> 3));

        public static Color? Decode(ushort attr)
        {
            if ((attr & ValidBit) == 0)
                return null;
            // 5비트(0~31) → 8비트(0~255): 위 3비트를 아래에 한 번 더 붙이면 31 → 255 가 딱 맞는다
            static byte Expand(int v) => (byte)(v << 3 | v >> 2);
            return Color.FromRgb(Expand(attr >> 10 & 31), Expand(attr >> 5 & 31), Expand(attr & 31));
        }

        // 이진 STL 이고 앞쪽 삼각형 중에 색 있는 것이 있으면 true (앞 2,000개만 본다)
        public static bool HasColors(string path)
        {
            if (StlSimplifier.BinaryTriangleCount(path) <= 0)
                return false;
            bool found = false;
            int seen = 0;
            StlSimplifier.ForEachTriangle(path, (_, attr) =>
            {
                found = (attr & ValidBit) != 0;
                return !found && ++seen < 2000;
            });
            return found;
        }

        // 색마다 메쉬 하나씩 (Freeze 됨). 색 없는 삼각형은 Color = null 묶음으로
        public static List<(MeshGeometry3D Mesh, Color? Color)> ReadMeshes(string path)
        {
            var groups = new Dictionary<ushort, (Point3DCollection Points, Int32Collection Indices)>();
            StlSimplifier.ForEachTriangle(path, (v, attr) =>
            {
                ushort key = (attr & ValidBit) != 0 ? attr : (ushort)0;
                if (!groups.TryGetValue(key, out var g))
                {
                    g = (new Point3DCollection(), new Int32Collection());
                    groups.Add(key, g);
                }
                for (int k = 0; k < 9; k += 3)
                {
                    g.Indices.Add(g.Points.Count);
                    g.Points.Add(new Point3D(v[k], v[k + 1], v[k + 2]));
                }
                return true;
            });

            var result = new List<(MeshGeometry3D, Color?)>();
            foreach (var (attr, g) in groups)
            {
                var mesh = new MeshGeometry3D { Positions = g.Points, TriangleIndices = g.Indices };
                mesh.Freeze();
                result.Add((mesh, Decode(attr)));
            }
            return result;
        }

        // ── PNG 에서 부품 색 짐작 ──
        // 같은 장면을 배경 두 가지(자홍 #FF00FF, 초록 #00FF00)로 찍는다. 픽셀 = α × 부품색 + (1 − α) × 배경 이므로
        //   두 장의 차이 = (1 − α) × (배경1 − 배경2) → α(불투명도), 그다음 부품색 = (픽셀1 − (1 − α) × 배경1) ÷ α
        //   · 불투명한 부품: 두 장이 같다 → α = 1
        //   · 유리처럼 투명한 부품 · 가장자리: 배경이 비친 만큼 빼고 진짜 색을 구한다 (한 장만 쓰면 보라색으로 나왔다)
        //   · 바닥 그림자: 배경이 어두워진 것뿐이라 계산하면 거의 검정 → 버림
        // 불투명 픽셀(α ≥ 0.9)을 밝기 순으로 세워 가운데 값. 없으면(전부 투명) 투명 픽셀로.
        // 조명 때문에 실제보다 조금 어둡게 찍혀서 1.1배 밝게 (샘플: 판 #7CAAE7 → #7BADCE, 핀 #E7DA7B 와 비슷)
        public static readonly Color BackgroundA = Color.FromRgb(255, 0, 255);
        public static readonly Color BackgroundB = Color.FromRgb(0, 255, 0);

        public static Color? EstimateColor(string pngOnA, string pngOnB)
        {
            (byte[] a, int width, int height) = ReadPixels(pngOnA);
            (byte[] b, int widthB, int heightB) = ReadPixels(pngOnB);
            if (width != widthB || height != heightB)
                return null;

            var opaque = new List<(double R, double G, double B)>();
            var clear = new List<(double R, double G, double B)>();
            double[] bgA = { BackgroundA.R, BackgroundA.G, BackgroundA.B }, bgB = { BackgroundB.R, BackgroundB.G, BackgroundB.B };
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (x < width * 0.28 && y > height * 0.55)
                        continue;   // 왼쪽 아래 좌표축 그림 (빨강 · 초록 · 파랑 화살표). 처음엔 1/5 로 잡았다가 X 화살표 끝이 걸려서 빨간 부품이 됐다
                    int i = (y * width + x) * 4;
                    double[] pa = { a[i + 2], a[i + 1], a[i] }, pb = { b[i + 2], b[i + 1], b[i] };   // BGRA → RGB

                    // 1 − α : 세 채널에서 구한 값의 평균
                    double behind = 0;
                    for (int k = 0; k < 3; k++)
                        behind += (pa[k] - pb[k]) / (bgA[k] - bgB[k]);
                    double alpha = 1 - Math.Clamp(behind / 3, 0, 1);
                    if (alpha < 0.15)
                        continue;   // 배경

                    double[] c = new double[3];
                    for (int k = 0; k < 3; k++)
                        c[k] = Math.Clamp((pa[k] - (1 - alpha) * bgA[k]) / alpha, 0, 255);
                    if (alpha < 0.9 && c.Max() < 40)
                        continue;   // 그림자 (어두워진 배경)
                    (alpha >= 0.9 ? opaque : clear).Add((c[0], c[1], c[2]));
                }
            }

            var picked = opaque.Count >= 20 ? opaque : clear;
            if (picked.Count < 20)
                return null;   // 너무 작거나 안 보이는 부품
            var middle = picked.OrderBy(p => Math.Max(p.R, Math.Max(p.G, p.B))).ElementAt(picked.Count / 2);
            static byte Up(double v) => (byte)Math.Min(255, v * 1.1);
            return Color.FromRgb(Up(middle.R), Up(middle.G), Up(middle.B));
        }

        private static (byte[] Pixels, int Width, int Height) ReadPixels(string png)
        {
            BitmapSource bitmap;
            using (var stream = new FileStream(png, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                bitmap = new FormatConvertedBitmap(BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad), PixelFormats.Bgra32, null, 0);
            byte[] pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
            return (pixels, bitmap.PixelWidth, bitmap.PixelHeight);
        }

        // ── 부품을 옮겨 놓을 격자 ──
        // 부품 i 는 칸 j = i + 1 (0 번 칸은 "안 옮겨진 것"). 칸 j → (j % n, j / n % n, j / n²) × 칸 크기
        // 한 줄로 늘어놓지 않고 정육면체로 쌓는 이유: 좌표가 너무 커지면 float 정밀도가 떨어져서 (부품 1,000개 → 한 축 10칸)
        public static int GridSide(int partCount) => (int)Math.Ceiling(Math.Cbrt(partCount + 1)) + 1;

        public static Vector3D CellOffset(int cell, int side, double cellSize) =>
            new Vector3D(cell % side, cell / side % side, cell / side / side) * cellSize;

        public sealed record BuildResult(int Triangles, int Colored, int Unmoved, int UnmovedMatched, double InsideRatio);

        // moved(부품을 칸마다 옮겨 저장한 STL) → target(제자리 + 색). bounds = 옮기기 전 모델 범위
        // 세 번 흘려 읽는다
        //   1. 옮겨진 삼각형의 "모양 열쇠"(세 변 길이) → 부품 번호 사전
        //   2. 안 옮겨진 삼각형(같은 이름 부품의 두 번째 · 세 번째 … — 이름으로는 하나만 옮겨짐)을 이어진 덩어리(run)로 묶고,
        //      덩어리 안에서 모양 열쇠가 가장 많이 맞은 부품의 색으로
        //   3. 제자리로 되돌려 색과 함께 쓰기
        public static BuildResult Build(string moved, Rect3D bounds, double cellSize, int side, IReadOnlyList<Color?> partColors,
                                        Color fallback, string target)
        {
            long total = StlSimplifier.BinaryTriangleCount(moved);
            if (total < 0)
                throw new InvalidDataException("옮겨 저장한 STL 이 이진 STL 이 아니에요");

            double margin = Math.Max(bounds.SizeX, Math.Max(bounds.SizeY, bounds.SizeZ));
            ushort fallbackAttr = Encode(fallback);
            ushort[] attrs = partColors.Select(c => c.HasValue ? Encode(c.Value) : fallbackAttr).ToArray();

            // 삼각형 → 칸 번호 (0 = 안 옮겨짐, 1… = 부품 번호 + 1, −1 = 어디에도 안 맞음)
            int CellOf(float[] v)
            {
                // 무게중심이 어느 칸인지: 원래 모델은 bounds 안 → 한 변(margin)만큼 여유를 두고 칸 크기로 나눔
                double cx = (v[0] + v[3] + v[6]) / 3, cy = (v[1] + v[4] + v[7]) / 3, cz = (v[2] + v[5] + v[8]) / 3;
                int ix = (int)Math.Floor((cx - bounds.X + margin) / cellSize);
                int iy = (int)Math.Floor((cy - bounds.Y + margin) / cellSize);
                int iz = (int)Math.Floor((cz - bounds.Z + margin) / cellSize);
                int cell = ix >= 0 && iy >= 0 && iz >= 0 && ix < side && iy < side && iz < side ? ix + iy * side + iz * side * side : -1;
                return cell > attrs.Length ? -1 : cell;
            }

            // 모양 열쇠: 세 변 길이를 작은 순으로, 모델 크기의 1/100,000 단위로 반올림해서 하나의 long 으로
            double step = margin * 1e-5;
            long ShapeKey(float[] v)
            {
                static double Edge(float[] v, int p, int q) =>
                    Math.Sqrt((v[p] - v[q]) * (v[p] - v[q]) + (v[p + 1] - v[q + 1]) * (v[p + 1] - v[q + 1]) + (v[p + 2] - v[q + 2]) * (v[p + 2] - v[q + 2]));
                double e0 = Edge(v, 0, 3), e1 = Edge(v, 3, 6), e2 = Edge(v, 6, 0);
                double lo = Math.Min(e0, Math.Min(e1, e2)), hi = Math.Max(e0, Math.Max(e1, e2)), mid = e0 + e1 + e2 - lo - hi;
                return (long)Math.Round(lo / step) * 1_000_003L * 1_000_033L + (long)Math.Round(mid / step) * 1_000_003L + (long)Math.Round(hi / step);
            }

            // 1. 모양 사전 (메모리 보호: 400만 개까지)
            var shapes = new Dictionary<long, int>();
            int unmoved = 0;
            StlSimplifier.ForEachTriangle(moved, (v, _) =>
            {
                int cell = CellOf(v);
                if (cell == 0)
                    unmoved++;
                else if (cell > 0 && shapes.Count < 4_000_000)
                    shapes.TryAdd(ShapeKey(v), cell);
                return true;
            });

            // 2. 안 옮겨진 덩어리마다 다수결
            var runCell = new List<int>();
            if (unmoved > 0)
            {
                var votes = new Dictionary<int, int>();
                bool inRun = false;
                void EndRun()
                {
                    runCell.Add(votes.Count == 0 ? 0 : votes.MaxBy(pair => pair.Value).Key);
                    votes.Clear();
                }
                StlSimplifier.ForEachTriangle(moved, (v, _) =>
                {
                    bool isUnmoved = CellOf(v) == 0;
                    if (isUnmoved)
                    {
                        inRun = true;
                        if (shapes.TryGetValue(ShapeKey(v), out int match))
                            votes[match] = votes.GetValueOrDefault(match) + 1;
                    }
                    else if (inRun)
                    {
                        EndRun();
                        inRun = false;
                    }
                    return true;
                });
                if (inRun)
                    EndRun();
            }

            // 3. 쓰기
            int colored = 0, matched = 0, inside = 0, written = 0, run = -1;
            bool previousUnmoved = false;
            string temp = target + ".tmp";
            using (var writer = new BinaryWriter(new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)))
            {
                byte[] head = new byte[80];
                Encoding.ASCII.GetBytes("MyApp colored STL (VisCAM color, from eDrawings)", head);
                writer.Write(head);
                writer.Write((uint)total);

                StlSimplifier.ForEachTriangle(moved, (v, _) =>
                {
                    int cell = CellOf(v);
                    ushort attr = fallbackAttr;
                    Vector3D offset = default;
                    if (cell == 0)
                    {
                        if (!previousUnmoved)
                            run++;
                        int guess = run < runCell.Count ? runCell[run] : 0;
                        if (guess > 0)
                        {
                            attr = attrs[guess - 1];
                            matched++;
                        }
                    }
                    else if (cell > 0)
                    {
                        attr = attrs[cell - 1];
                        offset = CellOffset(cell, side, cellSize);
                        if (partColors[cell - 1].HasValue)
                            colored++;
                    }
                    previousUnmoved = cell == 0;

                    // 제자리로 되돌리고, 원래 범위 안에 들어오는지 (잘 맞았는지 확인용)
                    double rx = (v[0] + v[3] + v[6]) / 3 - offset.X, ry = (v[1] + v[4] + v[7]) / 3 - offset.Y, rz = (v[2] + v[5] + v[8]) / 3 - offset.Z;
                    if (rx >= bounds.X - margin * 0.1 && rx <= bounds.X + bounds.SizeX + margin * 0.1
                        && ry >= bounds.Y - margin * 0.1 && ry <= bounds.Y + bounds.SizeY + margin * 0.1
                        && rz >= bounds.Z - margin * 0.1 && rz <= bounds.Z + bounds.SizeZ + margin * 0.1)
                        inside++;

                    for (int k = 0; k < 3; k++)
                        writer.Write(0f);   // 법선은 비워 둠 (읽는 쪽이 꼭짓점 순서로 계산)
                    for (int k = 0; k < 9; k += 3)
                    {
                        writer.Write((float)(v[k] - offset.X));
                        writer.Write((float)(v[k + 1] - offset.Y));
                        writer.Write((float)(v[k + 2] - offset.Z));
                    }
                    writer.Write(attr);
                    written++;
                    return true;
                });
            }
            File.Move(temp, target, overwrite: true);
            return new BuildResult(written, colored, unmoved, matched, written == 0 ? 0 : (double)inside / written);
        }
    }
}
