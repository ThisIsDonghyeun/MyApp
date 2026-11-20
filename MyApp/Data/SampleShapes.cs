using HelixToolkit.Wpf;
using System.Windows;
using System.Windows.Media.Media3D;

namespace MyApp.Data
{
    // 3D 뷰어용 샘플. HelixToolkit 의 MeshBuilder 로 삼각형 메쉬를 만든다.
    // 단위는 mm 라고 보고, 모두 바닥(Z = 0) 위에 올려 둔다. (Helix 기본 방향: Z 가 위)
    //
    //   Basic(): 기본 도형 10개  → Assets/3D/Basic/*.stl
    //   Parts(): 설비 부품 19개  → Assets/3D/Parts/*.stl
    // Assets/3D 의 파일들은 이 코드로 만든 것이다. ([샘플 도형] 버튼은 이 코드로 바로 만들어 넣고, 파일은 업로드 연습용)
    public static class SampleShapes
    {
        public static List<(string Name, MeshGeometry3D Mesh)> Basic()
        {
            return new List<(string, MeshGeometry3D)>
            {
                ("cube", Make(b => b.AddBox(new Point3D(0, 0, 20), 40, 40, 40))),
                ("sphere", Make(b => b.AddSphere(new Point3D(0, 0, 20), 20, 48, 24))),
                ("cylinder", Make(b => b.AddCylinder(new Point3D(0, 0, 0), new Point3D(0, 0, 50), 15, 48, true, true))),
                ("cone", Make(b => b.AddCone(new Point3D(0, 0, 0), new Vector3D(0, 0, 1), 20, 0, 45, true, false, 48))),
                ("pyramid", Make(b => b.AddPyramid(new Point3D(0, 0, 0), 40, 35, true))),
                ("torus", Make(b => b.AddTorus(50, 14, 48, 24), new Vector3D(0, 0, 7))),
                ("pipe", Make(b => b.AddPipe(new Point3D(0, 0, 0), new Point3D(0, 0, 40), 24, 36, 48))),
                ("arrow", Make(b => b.AddArrow(new Point3D(-30, 0, 6), new Point3D(30, 0, 6), 8, 18, 36))),
                ("capsule", Capsule()),
                ("stairs", Stairs()),
            };
        }

        public static List<(string Name, MeshGeometry3D Mesh)> Parts()
        {
            return new List<(string, MeshGeometry3D)>
            {
                ("spur_gear", SpurGear(teeth: 20, outerRadius: 30, rootRadius: 25, bore: 6, thickness: 10)),
                ("hex_nut", HexNut()),
                ("washer", Make(b => AddRing(b, Circle(18, 64), Circle(8.5, 64), 0, 2.5))),
                ("flange", Flange()),
                ("ball_bearing", BallBearing()),
                ("coil_spring", CoilSpring()),
                ("threaded_bolt", ThreadedBolt()),
                ("pipe_elbow", PipeElbow()),
                ("l_bracket", LBracket()),
                ("i_beam", IBeam()),
                ("heat_sink", HeatSink()),
                ("pcb_board", PcbBoard()),
                ("servo_motor", Motor()),
                ("wheel", Wheel()),
                ("chain_link", ChainLink()),
                ("knob", Knob()),
                ("funnel", Funnel()),
                ("stepped_shaft", SteppedShaft()),
                ("suction_pad", SuctionPad()),
            };
        }

        // ── 도우미 ─────────────────────────────────────────────

        private static MeshGeometry3D Make(Action<MeshBuilder> add, Vector3D? offset = null)
        {
            var builder = new MeshBuilder(false, false);
            add(builder);
            MeshGeometry3D mesh = builder.ToMesh();
            if (offset != null)
            {
                for (int i = 0; i < mesh.Positions.Count; i++)
                    mesh.Positions[i] += offset.Value;
            }
            return mesh;
        }

        // 원을 n 개 점으로 (반시계 방향)
        private static List<Point> Circle(double radius, int n)
        {
            return Enumerable.Range(0, n)
                .Select(i => new Point(radius * Math.Cos(2 * Math.PI * i / n), radius * Math.Sin(2 * Math.PI * i / n)))
                .ToList();
        }

        // 가운데 구멍이 있는 판 (와셔, 너트, 기어).
        // 바깥 모양과 안쪽 구멍의 점 개수가 같고 같은 각도 순서이면, 두 테두리 사이를 사각형으로 이어서 윗면/아랫면을 만들 수 있다.
        private static void AddRing(MeshBuilder b, IList<Point> outer, IList<Point> inner, double z0, double z1)
        {
            int n = outer.Count;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                Point3D o0 = new(outer[i].X, outer[i].Y, z0), o1 = new(outer[j].X, outer[j].Y, z0);
                Point3D i0 = new(inner[i].X, inner[i].Y, z0), i1 = new(inner[j].X, inner[j].Y, z0);
                Point3D O0 = new(outer[i].X, outer[i].Y, z1), O1 = new(outer[j].X, outer[j].Y, z1);
                Point3D I0 = new(inner[i].X, inner[i].Y, z1), I1 = new(inner[j].X, inner[j].Y, z1);

                b.AddQuad(O0, O1, I1, I0);   // 윗면 (+Z 를 향함)
                b.AddQuad(i0, i1, o1, o0);   // 아랫면
                b.AddQuad(o0, o1, O1, O0);   // 바깥 벽
                b.AddQuad(i1, i0, I0, I1);   // 구멍 벽
            }
        }

        // ── 기본 도형 ──────────────────────────────────────────

        private static MeshGeometry3D Capsule()
        {
            var b = new MeshBuilder(false, false);
            b.AddCylinder(new Point3D(0, 0, 12), new Point3D(0, 0, 38), 12, 48, false, false);
            b.AddSphere(new Point3D(0, 0, 12), 12, 48, 24);
            b.AddSphere(new Point3D(0, 0, 38), 12, 48, 24);
            return b.ToMesh();
        }

        private static MeshGeometry3D Stairs()
        {
            var b = new MeshBuilder(false, false);
            for (int i = 0; i < 5; i++)
            {
                double height = 8 * (i + 1);
                b.AddBox(new Point3D(i * 10 - 20, 0, height / 2), 10, 30, height);
            }
            return b.ToMesh();
        }

        // ── 부품 ───────────────────────────────────────────────

        // 평기어: 이(tooth) 하나 = 이뿌리 → 올라감 → 이끝 → 내려감 4구간
        private static MeshGeometry3D SpurGear(int teeth, double outerRadius, double rootRadius, double bore, double thickness)
        {
            const int perTooth = 8;
            int n = teeth * perTooth;
            var outline = new List<Point>();
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n;
                double phase = (i % perTooth) / (double)perTooth;     // 0 ~ 1 (이 하나 안에서 위치)
                double r = phase switch
                {
                    < 0.25 => rootRadius,
                    < 0.375 => rootRadius + (outerRadius - rootRadius) * (phase - 0.25) / 0.125,
                    < 0.625 => outerRadius,
                    < 0.75 => outerRadius - (outerRadius - rootRadius) * (phase - 0.625) / 0.125,
                    _ => rootRadius,
                };
                outline.Add(new Point(r * Math.Cos(a), r * Math.Sin(a)));
            }

            var b = new MeshBuilder(false, false);
            AddRing(b, outline, Circle(bore, n), 0, thickness);
            // 허브 (가운데 두꺼운 부분)
            AddRing(b, Circle(bore + 5, 48), Circle(bore, 48), thickness, thickness + 4);
            return b.ToMesh();
        }

        // 육각 너트: 바깥 = 육각형(각도마다 반지름 계산), 안 = 원
        private static MeshGeometry3D HexNut()
        {
            const int n = 72;
            const double across = 13;   // 꼭짓점까지 반지름
            var hex = new List<Point>();
            for (int i = 0; i < n; i++)
            {
                double a = 2 * Math.PI * i / n;
                double local = (a % (Math.PI / 3)) - Math.PI / 6;     // 변의 가운데 기준 각도
                double r = across * Math.Cos(Math.PI / 6) / Math.Cos(local);
                hex.Add(new Point(r * Math.Cos(a), r * Math.Sin(a)));
            }
            return Make(b => AddRing(b, hex, Circle(6, n), 0, 10));
        }

        private static MeshGeometry3D Flange()
        {
            var b = new MeshBuilder(false, false);
            AddRing(b, Circle(32, 72), Circle(12, 72), 0, 6);          // 판
            AddRing(b, Circle(18, 72), Circle(12, 72), 6, 22);         // 목
            // 볼트 자리 (작은 원기둥 6개, 판 위로 살짝)
            for (int i = 0; i < 6; i++)
            {
                double a = 2 * Math.PI * i / 6;
                var c = new Point3D(25 * Math.Cos(a), 25 * Math.Sin(a), 6);
                b.AddCylinder(c, c + new Vector3D(0, 0, 2), 3.5, 24, true, true);
            }
            return b.ToMesh();
        }

        private static MeshGeometry3D BallBearing()
        {
            var b = new MeshBuilder(false, false);
            AddRing(b, Circle(30, 72), Circle(24, 72), 0, 12);        // 바깥 링
            AddRing(b, Circle(15, 72), Circle(9, 72), 0, 12);         // 안쪽 링
            for (int i = 0; i < 10; i++)                               // 볼 10개
            {
                double a = 2 * Math.PI * i / 10;
                b.AddSphere(new Point3D(19.5 * Math.Cos(a), 19.5 * Math.Sin(a), 6), 4.6, 20, 12);
            }
            return b.ToMesh();
        }

        // 코일 스프링: 나선(헬릭스) 경로를 따라 관(Tube)
        private static MeshGeometry3D CoilSpring()
        {
            var path = new List<Point3D>();
            const int turns = 7;
            const int perTurn = 36;
            for (int i = 0; i <= turns * perTurn; i++)
            {
                double t = 2 * Math.PI * i / perTurn;
                path.Add(new Point3D(14 * Math.Cos(t), 14 * Math.Sin(t), 3 + 7 * t / (2 * Math.PI)));
            }
            return Make(b => b.AddTube(path, 4.5, 16, false, true, true));
        }

        private static MeshGeometry3D ThreadedBolt()
        {
            var b = new MeshBuilder(false, false);
            b.AddCylinder(new Point3D(0, 0, 0), new Point3D(0, 0, 8), 13, 6, true, true);          // 육각 머리 (6각 원기둥)
            b.AddCylinder(new Point3D(0, 0, 8), new Point3D(0, 0, 52), 5.2, 32, false, true);      // 몸통
            var thread = new List<Point3D>();
            for (int i = 0; i <= 14 * 32; i++)                                                       // 나사산: 몸통을 감는 나선
            {
                double t = 2 * Math.PI * i / 32;
                thread.Add(new Point3D(5.4 * Math.Cos(t), 5.4 * Math.Sin(t), 12 + 2.8 * t / (2 * Math.PI)));
            }
            b.AddTube(thread, 1.6, 8, false, true, true);
            return b.ToMesh();
        }

        // 90° 꺾인 관 + 양쪽 플랜지
        private static MeshGeometry3D PipeElbow()
        {
            var path = new List<Point3D>();
            for (int i = 0; i <= 24; i++)
            {
                double a = Math.PI / 2 * i / 24;
                path.Add(new Point3D(30 - 30 * Math.Cos(a), 0, 12 + 30 * Math.Sin(a)));
            }
            var b = new MeshBuilder(false, false);
            b.AddCylinder(new Point3D(0, 0, 0), new Point3D(0, 0, 12), 10, 36, true, false);
            b.AddTube(path, 20, 36, false, false, false);
            b.AddCylinder(new Point3D(30, 0, 42), new Point3D(42, 0, 42), 10, 36, false, true);
            b.AddCylinder(new Point3D(0, 0, 0), new Point3D(0, 0, 3), 15, 36, true, true);
            b.AddCylinder(new Point3D(39, 0, 42), new Point3D(42, 0, 42), 15, 36, true, true);
            return b.ToMesh();
        }

        private static MeshGeometry3D LBracket()
        {
            var b = new MeshBuilder(false, false);
            b.AddBox(new Point3D(0, 0, 2.5), 60, 30, 5);                 // 바닥판
            b.AddBox(new Point3D(-27.5, 0, 25), 5, 30, 40);              // 세운 판
            b.AddBox(new Point3D(-20, 0, 12), 10, 4, 14);                // 보강 리브
            for (int i = 0; i < 2; i++)                                  // 볼트 머리 자리
                b.AddCylinder(new Point3D(10 + i * 15, 0, 5), new Point3D(10 + i * 15, 0, 7), 4, 24, true, true);
            return b.ToMesh();
        }

        private static MeshGeometry3D IBeam()
        {
            var b = new MeshBuilder(false, false);
            b.AddBox(new Point3D(0, 0, 2), 80, 30, 4);       // 아래 날개
            b.AddBox(new Point3D(0, 0, 20), 80, 4, 32);      // 웨브
            b.AddBox(new Point3D(0, 0, 38), 80, 30, 4);      // 위 날개
            return b.ToMesh();
        }

        private static MeshGeometry3D HeatSink()
        {
            var b = new MeshBuilder(false, false);
            b.AddBox(new Point3D(0, 0, 2.5), 50, 40, 5);
            for (int i = 0; i < 9; i++)
                b.AddBox(new Point3D(-22 + i * 5.5, 0, 17.5), 1.8, 40, 25);
            return b.ToMesh();
        }

        private static MeshGeometry3D PcbBoard()
        {
            var b = new MeshBuilder(false, false);
            b.AddBox(new Point3D(0, 0, 0.8), 70, 45, 1.6);                         // 기판
            b.AddBox(new Point3D(-10, 0, 2.6), 16, 16, 2);                          // 메인 칩
            b.AddBox(new Point3D(15, 10, 2.1), 10, 6, 1);                           // 작은 칩
            b.AddBox(new Point3D(15, -10, 2.1), 10, 6, 1);
            for (int i = 0; i < 3; i++)                                             // 콘덴서
                b.AddCylinder(new Point3D(25, -14 + i * 9, 1.6), new Point3D(25, -14 + i * 9, 10), 3, 24, true, true);
            for (int i = 0; i < 8; i++)                                             // 핀 헤더
                b.AddBox(new Point3D(-30 + i * 2.54, 19, 4.6), 0.64, 0.64, 6);
            b.AddBox(new Point3D(-21.1, 19, 2.6), 21, 2.5, 2);                      // 헤더 몸체
            for (int i = 0; i < 4; i++)                                             // 고정 구멍 자리
                b.AddCylinder(new Point3D(i < 2 ? -31 : 31, i % 2 == 0 ? -18.5 : 18.5, 1.6), new Point3D(i < 2 ? -31 : 31, i % 2 == 0 ? -18.5 : 18.5, 2.2), 2.5, 20, true, true);
            return b.ToMesh();
        }

        // 서보 모터: 몸통 + 앞뒤 캡 + 축 + 장착판
        private static MeshGeometry3D Motor()
        {
            var b = new MeshBuilder(false, false);
            b.AddBox(new Point3D(0, 0, 3), 44, 44, 6);                                               // 장착판
            b.AddCylinder(new Point3D(0, 0, 6), new Point3D(0, 0, 46), 18, 48, true, true);          // 몸통
            b.AddCylinder(new Point3D(0, 0, 46), new Point3D(0, 0, 50), 15, 48, true, true);         // 뒤 캡
            b.AddCylinder(new Point3D(0, 0, 50), new Point3D(0, 0, 66), 3, 24, true, true);          // 축
            b.AddBox(new Point3D(0, 21, 30), 10, 6, 12);                                             // 커넥터
            for (int i = 0; i < 4; i++)
                b.AddCylinder(new Point3D(i < 2 ? -17 : 17, i % 2 == 0 ? -17 : 17, 6), new Point3D(i < 2 ? -17 : 17, i % 2 == 0 ? -17 : 17, 8), 2.5, 16, true, true);
            return b.ToMesh();
        }

        // 바퀴: 타이어(토러스) + 허브 + 살 6개. Y 축으로 눕히지 않고 Z 축 기준으로 세움
        private static MeshGeometry3D Wheel()
        {
            var b = new MeshBuilder(false, false);
            b.AddTorus(56, 10, 64, 20);
            b.AddCylinder(new Point3D(0, 0, -6), new Point3D(0, 0, 6), 7, 32, true, true);
            for (int i = 0; i < 6; i++)
            {
                double a = 2 * Math.PI * i / 6;
                b.AddCylinder(new Point3D(6 * Math.Cos(a), 6 * Math.Sin(a), 0), new Point3D(25 * Math.Cos(a), 25 * Math.Sin(a), 0), 2.2, 12, true, true);
            }
            MeshGeometry3D mesh = b.ToMesh();
            // 세우기: (x, y, z) → (x, z, y) 후 바닥 위로
            for (int i = 0; i < mesh.Positions.Count; i++)
            {
                Point3D p = mesh.Positions[i];
                mesh.Positions[i] = new Point3D(p.X, p.Z, p.Y + 33);
            }
            // 좌표를 바꾸면서 앞뒤가 뒤집혔으므로 삼각형 순서를 바꿔 면 방향을 되돌린다
            for (int i = 0; i < mesh.TriangleIndices.Count; i += 3)
                (mesh.TriangleIndices[i + 1], mesh.TriangleIndices[i + 2]) = (mesh.TriangleIndices[i + 2], mesh.TriangleIndices[i + 1]);
            return mesh;
        }

        // 체인 고리: 경기장 모양(직선 + 반원) 닫힌 경로를 관으로
        private static MeshGeometry3D ChainLink()
        {
            var path = new List<Point3D>();
            const double r = 10, half = 12;
            for (int i = 0; i < 24; i++) { double a = -Math.PI / 2 + Math.PI * i / 24; path.Add(new Point3D(half + r * Math.Cos(a), r * Math.Sin(a), 4)); }
            for (int i = 0; i < 24; i++) { double a = Math.PI / 2 + Math.PI * i / 24; path.Add(new Point3D(-half + r * Math.Cos(a), r * Math.Sin(a), 4)); }
            return Make(b => b.AddTube(path, 7, 20, true, false, false));
        }

        // 손잡이: 원기둥 + 둘레 홈(작은 원기둥) + 위 둥근 캡
        private static MeshGeometry3D Knob()
        {
            var b = new MeshBuilder(false, false);
            b.AddCylinder(new Point3D(0, 0, 0), new Point3D(0, 0, 18), 16, 48, true, true);
            for (int i = 0; i < 18; i++)
            {
                double a = 2 * Math.PI * i / 18;
                var c = new Point3D(16 * Math.Cos(a), 16 * Math.Sin(a), 1);
                b.AddCylinder(c, c + new Vector3D(0, 0, 16), 1.6, 12, true, true);
            }
            b.AddCone(new Point3D(0, 0, 18), new Vector3D(0, 0, 1), 16, 11, 5, false, true, 48);
            b.AddBox(new Point3D(0, 7, 23.4), 3, 7, 0.8);       // 표시선
            return b.ToMesh();
        }

        private static MeshGeometry3D Funnel()
        {
            var b = new MeshBuilder(false, false);
            b.AddCone(new Point3D(0, 0, 0), new Vector3D(0, 0, 1), 5, 5, 18, true, false, 48);      // 아래 관
            b.AddCone(new Point3D(0, 0, 18), new Vector3D(0, 0, 1), 5, 28, 26, false, false, 48);  // 깔때기
            b.AddPipe(new Point3D(0, 0, 44), new Point3D(0, 0, 48), 52, 58, 64);                    // 테두리
            return b.ToMesh();
        }

        private static MeshGeometry3D SteppedShaft()
        {
            var b = new MeshBuilder(false, false);
            double z = 0;
            foreach ((double radius, double length) in new[] { (5.0, 12.0), (7.0, 10.0), (9.0, 24.0), (7.0, 10.0), (5.0, 16.0) })
            {
                b.AddCylinder(new Point3D(0, 0, z), new Point3D(0, 0, z + length), radius, 36, true, true);
                z += length;
            }
            b.AddBox(new Point3D(0, 8.8, 34), 3, 1, 14);       // 키 홈 자리 (키)
            return b.ToMesh();
        }

        // 진공 흡착 패드: 넓은 컵(원뿔) + 주름 + 연결 축
        private static MeshGeometry3D SuctionPad()
        {
            var b = new MeshBuilder(false, false);
            b.AddCone(new Point3D(0, 0, 0), new Vector3D(0, 0, 1), 20, 10, 8, true, false, 48);
            b.AddTorus(22, 4, 36, 12);
            b.AddCylinder(new Point3D(0, 0, 8), new Point3D(0, 0, 12), 11, 36, false, true);
            b.AddCylinder(new Point3D(0, 0, 12), new Point3D(0, 0, 30), 5, 32, false, true);
            b.AddCylinder(new Point3D(0, 0, 22), new Point3D(0, 0, 26), 8, 6, true, true);   // 육각 너트
            MeshGeometry3D mesh = b.ToMesh();
            for (int i = 0; i < mesh.Positions.Count; i++)
                mesh.Positions[i] += new Vector3D(0, 0, 2);
            return mesh;
        }
    }
}
