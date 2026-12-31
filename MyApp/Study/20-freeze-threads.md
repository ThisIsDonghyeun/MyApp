# Freeze — 다른 스레드에서 만든 그래픽 객체 넘기기

> 처음 나온 버전 **v0.1.9** (3D 모델을 백그라운드에서 읽기) · 먼저 읽기 [06 작업 스레드](note:06-work-thread) · [19 HelixToolkit 3D](note:19-helix-3d)

## 한 줄 요약

WPF 의 브러시 · 메쉬 · 재질 같은 객체는 **만든 스레드에서만** 쓸 수 있습니다. 하지만 `Freeze()` 로 "**이제 절대 안 바뀜**" 을 선언하면 **어느 스레드에서든** 읽을 수 있게 됩니다.

## 왜 필요했나

STL 파일은 수십만 개 삼각형일 수 있어서 읽는 데 시간이 걸립니다. UI 스레드에서 읽으면 화면이 굳습니다. 그래서 **작업 스레드에서 읽기** → 그런데 작업 스레드에서 만든 `MeshGeometry3D` 를 UI 스레드에서 쓰려고 하면 "다른 스레드가 이 개체를 소유하고 있어..." 예외가 납니다.

해결: 작업 스레드에서 **Freeze 한 다음** 넘기기.

## 핵심 개념

### Freezable

`Brush`, `Geometry`, `MeshGeometry3D`, `Material`, `Transform` 등은 **Freezable** 입니다.

| 상태 | 수정 | 다른 스레드에서 읽기 | 그리기 속도 |
|---|---|---|---|
| 보통 | 가능 | ❌ (만든 스레드만) | 보통 |
| `Freeze()` 후 | ❌ (예외) | ✅ | 더 빠름 (변경 감시 안 해도 됨) |

```csharp
// 작업 스레드
var reader = new StLReader { Freeze = true };   // 읽으면서 모두 Freeze
Model3DGroup group = reader.Read(stream);
return meshes;                                   // → UI 스레드로 넘겨도 안전
```

### 색을 바꿀 때는?

Freeze 한 메쉬는 못 바꾸지만, **새 재질로 새 모델을 만드는 건** 됩니다. 메쉬(모양)는 그대로 재사용하고 재질(색)만 바꿔서 `GeometryModel3D` 를 새로 만듭니다. 파일을 다시 읽을 필요가 없습니다.

### 스타일 안의 값도 Freeze 된다

XAML Style 의 Setter 값(예: `<ScaleTransform/>`)은 여러 컨트롤이 공유하므로 자동으로 Freeze 됩니다. 그런데 Storyboard 가 그걸 움직일 수 있는 건, **애니메이션이 복사본을 만들어 움직이기** 때문입니다 (노트 22).

## 이 앱에서 따라가기

1. **작업 스레드에서 읽기** — [LoadModel](src:ViewModels/Model3DViewModel.cs#private+async+void+LoadModel) → [ReadMeshes](src:ViewModels/Model3DViewModel.cs#private+static+List%3C(MeshGeometry3D+Mesh,+Color%3F+Color)%3E+ReadMeshes)
2. **읽으면서 Freeze** — [StLReader Freeze = true](src:ViewModels/Model3DViewModel.cs#Freeze+=+true)
3. **UI 스레드에서 색 입히기** — [BuildModel](src:ViewModels/Model3DViewModel.cs#private+void+BuildModel) 의 [group.Freeze()](src:ViewModels/Model3DViewModel.cs#group.Freeze)
4. **색만 바꿀 때 재사용** — [OnSelectedColorChanged](src:ViewModels/Model3DViewModel.cs#partial+void+OnSelectedColorChanged) → BuildModel (파일 다시 안 읽음)
5. **테마 브러시도 Freeze** — [ThemeService.Solid](src:Core/ThemeService.cs#brush.Freeze)

## 흔한 실수

- **Freeze 안 하고 넘김** → `InvalidOperationException: 다른 스레드가 이 개체를 소유...`
- **Freeze 한 객체를 고치려 함** → `InvalidOperationException: 고정된 개체를 수정할 수 없음`. 새로 만들거나 `Clone()`.
- **Freeze 할 수 없는 객체** — 이미 다른 것에 바인딩됐거나 애니메이션 중이면 `CanFreeze == false`. 확인하고 Freeze.

## 직접 해 보기

1. `ReadMeshes` 에서 `Freeze = true` 를 지우고 STL 을 열어 보세요. 어떤 예외가 나나요?
2. `ThemeService.Solid` 에서 `Freeze()` 를 지워도 화면은 정상인가요? (UI 스레드에서만 쓰면 동작은 함 — 그럼 왜 Freeze 할까요?)

## 자가 점검

1. Freeze 하면 생기는 장점 두 가지는?
2. 3D 모델의 색을 바꿀 때 파일을 다시 읽지 않는 방법은?

### 정답

1. 다른 스레드에서 읽을 수 있음, 변경 감시가 필요 없어 그리기가 빨라짐.
2. Freeze 된 메쉬는 그대로 두고, 새 재질로 새 GeometryModel3D 를 만들어 감싼다.
