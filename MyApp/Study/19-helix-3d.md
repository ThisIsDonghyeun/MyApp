# HelixToolkit 3D — 장면 · 모델 · 메쉬

> 처음 나온 버전 **v0.1.9** (3D Viewer) · 이어서 [20 Freeze 와 스레드](note:20-freeze-threads) · [21 STL 파일 형식](note:21-stl-format)

## 한 줄 요약

3D 화면은 **카메라 · 조명 · 모델**로 이루어진 "장면" 이고, 모델은 **삼각형 메쉬(점 + 삼각형 목록) + 재질(색)** 입니다. WPF 에 3D 기능이 들어 있고, HelixToolkit 이 카메라 조작 · 격자 · 도형 만들기를 쉽게 해 줍니다.

## 왜 필요했나

설비 부품(노즐, 그리퍼)을 돌려 보며 구조를 공부하고 싶었습니다. STL 은 3D 프린터 · CAD 에서 쓰는 가장 흔한 형식입니다.

## 핵심 개념

### 장면의 구성

```
HelixViewport3D            ← 화면 영역 + 카메라 + 마우스 조작 (회전 · 이동 · 확대)
 ├─ DefaultLights          ← 조명 (없으면 새까맣게 보임)
 ├─ ModelVisual3D          ← 모델을 담는 그릇 (Content = Model3D)
 │    └─ Model3DGroup
 │         └─ GeometryModel3D = MeshGeometry3D(모양) + Material(색)
 └─ GridLinesVisual3D      ← 바닥 격자
```

### 메쉬 = 점 + 삼각형

```
Positions      : 점 좌표 목록  [(0,0,0), (10,0,0), (0,10,0)]
TriangleIndices: 3개씩 묶어 삼각형 [0, 1, 2]   ← 0번, 1번, 2번 점으로 삼각형 하나
```

점을 **반시계 방향**으로 이으면 그쪽이 "앞면" 입니다. 뒷면은 기본적으로 안 그려서, 순서를 반대로 하면 면이 사라져 보입니다. (그래서 MyApp 은 `BackMaterial` 도 줍니다)

### MeshBuilder — 도형을 메쉬로

```csharp
var b = new MeshBuilder();
b.AddBox(new Point3D(0, 0, 20), 40, 40, 40);      // 상자
b.AddCylinder(p1, p2, radius, 32, true, true);    // 원기둥
b.AddTube(path, 4.5, 16, false, true, true);      // 경로를 따라 관 (스프링!)
MeshGeometry3D mesh = b.ToMesh();
```

### ⚠️ Visual3D 는 DataContext 를 물려받지 않는다

`HelixViewport3D` 안의 `ModelVisual3D` 같은 3D 객체는 **FrameworkElement 가 아니라서** `{Binding CurrentModel}` 이 동작하지 않습니다. 그래서 이 화면만은 code-behind 에서 ViewModel 의 값이 바뀔 때 직접 넣어 줍니다. MVVM 원칙을 어긴 게 아니라 **기술적 한계를 메운 것**입니다.

## 이 앱에서 따라가기

1. **장면** — [HelixViewport3D](src:Views/Model3DView.xaml#h:HelixViewport3D) , [조명](src:Views/Model3DView.xaml#h:DefaultLights) , [모델 그릇](src:Views/Model3DView.xaml#ModelHost)
2. **바인딩 대신 code-behind** — [ModelHost.Content 넣기](src:Views/Model3DView.xaml.cs#ModelHost.Content+=+_vm.CurrentModel) , 카메라 맞춤 [ZoomExtents](src:Views/Model3DView.xaml.cs#Viewport.ZoomExtents)
3. **색 입혀 모델 만들기** — [BuildModel](src:ViewModels/Model3DViewModel.cs#private+void+BuildModel) → [MaterialHelper.CreateMaterial](src:ViewModels/Model3DViewModel.cs#MaterialHelper.CreateMaterial) , 크기 정보는 [group.Bounds](src:ViewModels/Model3DViewModel.cs#group.Bounds)
4. **도형 만들기** — [Make 도우미](src:Data/SampleShapes.cs#new+MeshBuilder%28false,+false%29) , 스프링 [AddTube](src:Data/SampleShapes.cs#b.AddTube%28path)
5. **구멍 있는 판을 직접** — [AddRing](src:Data/SampleShapes.cs#private+static+void+AddRing) : 바깥 · 안쪽 테두리 점을 같은 개수로 만들어 사각형(AddQuad)으로 이음. 윗면 · 아랫면 · 바깥벽 · 구멍벽 4장.
6. **3D 화면 스타일** — [ModelViewport](src:Themes/Viewer3D.xaml#ModelViewport)

## 흔한 실수

- **조명이 없음** → 모델이 검은 실루엣.
- **삼각형 순서 반대** → 면이 뚫려 보임 (BackMaterial 이 없으면).
- **3D 객체에 바인딩** → 아무 일도 안 일어남 (오류도 없음). code-behind 로.
- **모델이 너무 크거나 원점에서 멀리** → 카메라 밖이라 빈 화면. `ZoomExtents` 로 맞추기.

## 직접 해 보기

1. `SampleShapes.Basic()` 에 `("donut_stack", ...)` 를 추가해서 토러스 3개를 위로 쌓아 보세요 (Make 에 offset 사용).
2. `BuildModel` 에서 `BackMaterial` 을 지우고 `pipe_elbow` 를 열어 보세요. 안쪽이 어떻게 보이나요?

## 자가 점검

1. 메쉬를 이루는 두 목록은?
2. 3D 뷰어만 code-behind 를 쓰는 이유는?

### 정답

1. 점 좌표(Positions)와 삼각형을 이루는 점 번호(TriangleIndices).
2. Viewport3D 안의 Visual3D 는 FrameworkElement 가 아니라 DataContext · 바인딩이 동작하지 않기 때문.
