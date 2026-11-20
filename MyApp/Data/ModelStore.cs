using MyApp.Models;
using System.IO;
using System.Text;
using System.Windows.Media.Media3D;

namespace MyApp.Data
{
    // 업로드한 STL 파일을 앱 폴더(Models3D)로 복사해서 보관한다. (ImageStore 와 같은 방식)
    // 목록은 DB 없이 폴더 안의 *.stl 파일 그대로 보여준다. 파일 이름 = 모델 이름.
    // ※ WorkThread 에서 호출한다.
    public class ModelStore
    {
        public string Folder { get; }

        // 프로그램과 함께 배포하는 샘플 부품 (MyApp.csproj 에서 Assets/3D/*.stl 을 출력 폴더로 복사)
        public static string BundledFolder => Path.Combine(AppContext.BaseDirectory, "Assets", "3D");

        public ModelStore(string folder)
        {
            Folder = folder;
            Directory.CreateDirectory(Folder);
        }

        // 최근에 넣은 것이 위로
        public List<Model3DFileModel> GetAll()
        {
            return new DirectoryInfo(Folder).GetFiles("*.stl")
                .OrderByDescending(f => f.CreationTime)
                .Select(f => new Model3DFileModel
                {
                    Name = Path.GetFileNameWithoutExtension(f.Name),
                    FilePath = f.FullName,
                    SizeBytes = f.Length,
                    AddedAt = f.CreationTime,
                })
                .ToList();
        }

        // 복사한 파일의 전체 경로를 돌려준다. 같은 이름이 있으면 "이름 (2).stl"
        public string Import(string sourceFile)
        {
            string target = UniquePath(Path.GetFileNameWithoutExtension(sourceFile));
            File.Copy(sourceFile, target);
            File.SetCreationTime(target, DateTime.Now);
            return target;
        }

        // 앱 폴더 안의 파일만 지운다
        public void Delete(string path)
        {
            string full = Path.GetFullPath(path);
            if (full.StartsWith(Path.GetFullPath(Folder), StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                File.Delete(full);
        }

        // 샘플 넣기: 코드로 만든 기본 도형 + 설비 부품 + 함께 배포한 STL. 이미 있는 이름은 건너뛴다. (새로 넣은 개수)
        public int AddSamples()
        {
            int added = 0;

            // 1) MeshBuilder 로 도형을 만들어 STL 파일로 저장 → 업로드한 파일과 똑같이 목록에 나온다
            foreach ((string name, MeshGeometry3D mesh) in SampleShapes.Basic().Concat(SampleShapes.Parts()))
            {
                string target = Path.Combine(Folder, name + ".stl");
                if (File.Exists(target))
                    continue;
                WriteBinaryStl(target, mesh, $"MyApp sample: {name}");
                added++;
            }

            // 2) 함께 배포한 샘플 STL (하위 폴더 포함) 중 코드에 없는 것은 업로드(복사)
            if (Directory.Exists(BundledFolder))
            {
                foreach (string file in Directory.GetFiles(BundledFolder, "*.stl", SearchOption.AllDirectories))
                {
                    if (File.Exists(Path.Combine(Folder, Path.GetFileName(file))))
                        continue;
                    Import(file);
                    added++;
                }
            }

            return added;
        }

        private string UniquePath(string name)
        {
            string path = Path.Combine(Folder, name + ".stl");
            for (int i = 2; File.Exists(path); i++)
                path = Path.Combine(Folder, $"{name} ({i}).stl");
            return path;
        }

        // Binary STL 쓰기 (공부용으로 직접 구현)
        //   [80바이트 머리글] [삼각형 수 uint32] + 삼각형마다 { 법선 3 float, 꼭짓점 3개 × 3 float, 속성 uint16 } = 50바이트
        public static void WriteBinaryStl(string path, MeshGeometry3D mesh, string header)
        {
            using var writer = new BinaryWriter(File.Create(path));

            byte[] head = new byte[80];
            Encoding.ASCII.GetBytes(header, 0, Math.Min(header.Length, 80), head, 0);
            writer.Write(head);

            int triangleCount = mesh.TriangleIndices.Count / 3;
            writer.Write((uint)triangleCount);

            for (int i = 0; i < triangleCount; i++)
            {
                Point3D a = mesh.Positions[mesh.TriangleIndices[i * 3]];
                Point3D b = mesh.Positions[mesh.TriangleIndices[i * 3 + 1]];
                Point3D c = mesh.Positions[mesh.TriangleIndices[i * 3 + 2]];

                // 법선 = 두 변의 외적 (반시계 방향이 바깥쪽)
                Vector3D normal = Vector3D.CrossProduct(b - a, c - a);
                if (normal.Length > 0)
                    normal.Normalize();

                WriteVector(writer, normal.X, normal.Y, normal.Z);
                WriteVector(writer, a.X, a.Y, a.Z);
                WriteVector(writer, b.X, b.Y, b.Z);
                WriteVector(writer, c.X, c.Y, c.Z);
                writer.Write((ushort)0);
            }
        }

        // ASCII STL 쓰기 (사람이 읽을 수 있는 글자 형식. 같은 모델이면 Binary 보다 4~5배 크다)
        //   solid 이름
        //     facet normal nx ny nz
        //       outer loop
        //         vertex x y z  (3번)
        //       endloop
        //     endfacet
        //   endsolid 이름
        public static void WriteAsciiStl(string path, MeshGeometry3D mesh, string name)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            using var writer = new StreamWriter(File.Create(path), Encoding.ASCII);
            writer.WriteLine($"solid {name}");
            for (int i = 0; i < mesh.TriangleIndices.Count / 3; i++)
            {
                Point3D a = mesh.Positions[mesh.TriangleIndices[i * 3]];
                Point3D b = mesh.Positions[mesh.TriangleIndices[i * 3 + 1]];
                Point3D c = mesh.Positions[mesh.TriangleIndices[i * 3 + 2]];
                Vector3D n = Vector3D.CrossProduct(b - a, c - a);
                if (n.Length > 0)
                    n.Normalize();

                writer.WriteLine(string.Format(inv, "  facet normal {0:0.######} {1:0.######} {2:0.######}", n.X, n.Y, n.Z));
                writer.WriteLine("    outer loop");
                foreach (Point3D p in new[] { a, b, c })
                    writer.WriteLine(string.Format(inv, "      vertex {0:0.####} {1:0.####} {2:0.####}", p.X, p.Y, p.Z));
                writer.WriteLine("    endloop");
                writer.WriteLine("  endfacet");
            }
            writer.WriteLine($"endsolid {name}");
        }

        private static void WriteVector(BinaryWriter writer, double x, double y, double z)
        {
            writer.Write((float)x);
            writer.Write((float)y);
            writer.Write((float)z);
        }
    }
}
