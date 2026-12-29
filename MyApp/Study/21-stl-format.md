# STL 파일 형식 — 삼각형을 바이트로 쓰기

> 처음 나온 버전 **v0.1.9** (샘플 도형 → STL) · ASCII 형식은 v0.2.0 · 먼저 읽기 [19 HelixToolkit 3D](note:19-helix-3d)

## 한 줄 요약

STL 은 **삼각형 목록만** 담는 아주 단순한 3D 형식입니다. 바이너리 STL 은 "80바이트 머리글 + 삼각형 수 + 삼각형마다 50바이트" 가 전부라서, 직접 써 볼 수 있습니다.

## 왜 필요했나

샘플 도형(MeshBuilder 로 만든 메쉬)을 **업로드한 파일과 똑같이** 목록에 넣고 싶었습니다. 메쉬를 STL 파일로 저장하면, 읽는 쪽 코드(StLReader)는 그대로 쓸 수 있습니다. 라이브러리의 내보내기 기능 대신 **직접 구현**해서 파일 구조를 공부했습니다.

## 핵심 개념

### 바이너리 STL

```
[ 80 바이트 ] 머리글 (아무 글자. MyApp 은 "MyApp sample: 이름")
[  4 바이트 ] 삼각형 수 (uint32)
삼각형마다 50 바이트:
  [12] 법선 (float × 3)   ← 면이 바라보는 방향
  [12] 꼭짓점 1 (float × 3)
  [12] 꼭짓점 2
  [12] 꼭짓점 3
  [ 2] 속성 (보통 0)
```

삼각형 10,000개면 80 + 4 + 50 × 10,000 = **500,084 바이트**. 파일 크기만 봐도 삼각형 수를 알 수 있습니다.

### 법선 = 두 변의 외적

```csharp
Vector3D normal = Vector3D.CrossProduct(b - a, c - a);   // 두 변에 수직인 방향
normal.Normalize();                                       // 길이 1 로
```

꼭짓점 순서(a → b → c)가 반시계면 법선이 바깥을 향합니다 (노트 19 의 앞면 규칙과 같은 이야기).

### ASCII STL

같은 내용을 글자로. 사람이 읽을 수 있지만 4~5배 큽니다.

```
solid cube
  facet normal 0 0 1
    outer loop
      vertex 20 20 40
      vertex -20 20 40
      vertex -20 -20 40
    endloop
  endfacet
endsolid cube
```

## 이 앱에서 따라가기

1. **바이너리 쓰기** — [WriteBinaryStl](src:Data/ModelStore.cs#public+static+void+WriteBinaryStl) : 머리글 80바이트 → [삼각형 수](src:Data/ModelStore.cs#%28uint%29triangleCount) → 삼각형마다 법선 + 점 3개.
2. **법선 계산** — [CrossProduct](src:Data/ModelStore.cs#Vector3D.CrossProduct)
3. **ASCII 쓰기** — [WriteAsciiStl](src:Data/ModelStore.cs#public+static+void+WriteAsciiStl) : 숫자는 InvariantCulture 로 (노트 13 과 같은 이유).
4. **ASCII 파일 직접 보기** — [cube_ascii.stl](src:Assets/3D/Basic/cube_ascii.stl#facet+normal) (코드 패널에서 열림!)
5. **샘플 넣기 흐름** — [AddSamples](src:Data/ModelStore.cs#public+int+AddSamples) : 코드로 만든 도형을 STL 로 저장 → 업로드한 파일과 같은 목록에.

## 흔한 실수

- **float 대신 double 로 씀** → 삼각형마다 24바이트씩 더 써서 파일이 깨짐. STL 은 **float(4바이트)**.
- **머리글이 "solid" 로 시작하는 바이너리** → 어떤 프로그램은 ASCII 로 착각합니다. MyApp 은 "MyApp sample" 로 시작.
- **꼭짓점 순서가 뒤죽박죽** → 법선이 안쪽을 향해 어둡게 보이거나 면이 뚫려 보임.

## 직접 해 보기

1. `Assets/3D/Basic/cube.stl` 의 크기는 684 바이트입니다. 삼각형이 몇 개인지 계산해 보세요.
2. `WriteBinaryStl` 를 참고해서 STL 을 **읽는** 메서드 `ReadTriangleCount(path)` 를 써 보세요 (80바이트 건너뛰고 uint 하나).

## 자가 점검

1. 바이너리 STL 에서 삼각형 하나는 몇 바이트이고 무엇으로 이루어지나요?
2. 법선은 어떻게 구하나요?

### 정답

1. 50바이트: 법선 12 + 꼭짓점 3개 × 12 + 속성 2. (cube.stl: (684 - 84) / 50 = 12개)
2. 두 변 (b - a), (c - a) 의 외적을 구해 길이를 1로 정규화.
