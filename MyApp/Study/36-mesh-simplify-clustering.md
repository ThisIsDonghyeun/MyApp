# 36. 큰 STL 줄이기 — 꼭짓점 격자 군집 (vertex clustering) + 흘려 읽기

> 한 줄 요약: 모델을 감싼 상자를 격자로 나누고 **같은 칸의 꼭짓점을 하나로 합친다**. 납작해진 삼각형은 버린다. 목표 개수가 될 때까지 칸을 키운다.

## 왜

- eDrawings 로 바꾼 전체 어셈블리가 **삼각형 4,190만 개 · 2GB**. 파일은 읽혔지만 WPF 3D 가 그리다가 `COMException (UCEERR_MISSINGENDCOMMAND)` 로 앱이 죽었다
- 화면으로 보기에는 100만 개면 충분 → 올릴 때(그리고 이미 올라간 큰 파일은 열 때) 줄인다

## 핵심

1. **이진 STL 구조** — 머리글 80 + 삼각형 수 4 + 삼각형마다 50 바이트 (법선 12 · 꼭짓점 3개 36 · 속성 2). 그래서 **파일 크기 = 84 + 50 × 개수** 로 이진인지, 다 썼는지 알 수 있다
2. **흘려 읽기(streaming)** — 2GB 를 메모리에 올리지 않고 1MB 버퍼로 처음부터 끝까지. 버퍼 끝에 걸친 반쪽 레코드는 앞으로 옮겨 이어 읽는다. 숫자는 `BinaryPrimitives.ReadSingleLittleEndian`
3. **격자 군집**
   - 칸 번호 = (좌표 − 최소) ÷ 칸 크기, 세 축 번호를 `long` 하나로 묶어 Dictionary 열쇠로
   - 칸마다 꼭짓점 좌표 합 · 개수 → 새 꼭짓점 = 평균
   - 세 꼭짓점 중 둘이 같은 칸 → 납작 → 버림. 같은 세 칸 삼각형은 정렬한 열쇠로 하나만
4. **목표 맞추기** — 남는 삼각형은 겉면만 남으니 대략 칸 수² 에 비례 → 너무 많으면 `칸 수 × √(목표 ÷ 결과) × 0.9` 로 다시. 목표의 2배를 넘으면 그 회차는 바로 그만 (시간 · 메모리)
5. **안전하게 바꿔치기** — `이름.tmp` 에 다 쓴 뒤 `File.Move(overwrite)` → 중간에 실패해도 원래 파일은 그대로
6. **UI 진행 표시** — `Progress<string>` 를 UI 스레드에서 만들면, 작업 스레드에서 Report 해도 UI 스레드로 돌아와 실행된다

## 따라가기

1. [StlSimplifier 맨 위 설명](src:Core/StlSimplifier.cs#너무+큰+STL) · [BinaryTriangleCount (크기로 이진 확인)](src:Core/StlSimplifier.cs#public+static+long+BinaryTriangleCount)
2. [ForEachTriangle (흘려 읽기)](src:Core/StlSimplifier.cs#internal+static+void+ForEachTriangle) · [Cluster (군집)](src:Core/StlSimplifier.cs#private+static+Clustered%3F+Cluster)
3. [Simplify (칸 크기 맞추기)](src:Core/StlSimplifier.cs#public+static+int+Simplify) · [Write (tmp 후 바꿔치기)](src:Core/StlSimplifier.cs#File.Move)
4. 3D 화면: [올릴 때 줄이기](src:ViewModels/Model3DViewModel.cs#StlSimplifier.IsTooLarge(stlFiles[i])) · [열 때 줄이기](src:ViewModels/Model3DViewModel.cs#이미+올라가+있는+너무+큰+모델) · [ShrinkAsync + Progress](src:ViewModels/Model3DViewModel.cs#private+async+Task%3Cbool%3E+ShrinkAsync)

## 실수 · 결과

- 처음엔 너무 잘게 나눈 회차도 파일 끝까지 읽어서 느렸음 → 목표의 2배를 넘으면 그만 읽기 (12M: 27초 → 22초, 메모리 1.1GB → 0.7GB)
- 시험 (만든 구 + 볼트 40개): 300만 → 84만 개 9초 · 1,200만 → 84만 22초 · **4,200만(2GB) → 83만(39MB) 58초**. 겉 크기(bounds)는 그대로
- 한계: 칸보다 작은 세부(나사산, 작은 구멍)는 뭉개진다. 화면용 미리보기로만

## 해 보기

1. `MaxTriangles` 를 20만으로 낮추고 큰 모델을 올려 보세요 — 어디가 먼저 뭉개지나?
2. 꼭짓점 평균 대신 "칸 가운데" 를 쓰면? (계단 모양이 생김)

## 자가 점검

1. 파일 크기만으로 이진 STL 인지 알 수 있는 이유는?
2. 칸 수를 절반으로 하면 남는 삼각형은 대략 몇 배?
3. 결과를 바로 원래 파일에 쓰지 않고 .tmp 에 먼저 쓰는 이유는?

### 정답

1. 이진 STL 은 크기가 84 + 50 × (머리에 적힌 개수) 로 정해져 있다. ASCII 는 이 식과 우연히 맞을 일이 거의 없다.
2. 약 1/4 (겉면 ≈ 칸 수²).
3. 줄이는 도중 실패하거나 앱이 꺼져도 원래 파일이 깨지지 않게. (열 때 줄이기는 원본 자리에 다시 쓴다)
