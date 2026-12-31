# 37. eDrawings 어셈블리의 "원래 색" 가져오기 — 사진 두 장으로 색, 부품 떼어 놓기로 위치

> 한 줄 요약: 색을 알려 주는 API 가 없으니 **부품만 보이게 찍은 사진**에서 색을 읽고, **부품마다 멀리 떼어 놓고 STL 로 저장**해서 어느 삼각형이 어느 부품인지 안 뒤 제자리로 돌려놓는다. 색은 STL 삼각형의 2바이트 속성 칸에.

## 왜

- STL 에는 색이 없다. eDrawings 가 내보내는 3D 형식은 STL 뿐이고, 색 정보가 든 파일을 넣어 봐도 속성 칸이 전부 0
- eDrawings 컨트롤에는 부품 목록 · 숨기기 · 위치(ComponentTransform) · PNG 저장은 있지만 "부품 색" 은 없다

## 핵심

1. **색 있는 STL (VisCAM 방식)** — 이진 STL 삼각형 끝 2바이트: 비트 15 = 1 이면 색, 나머지 = R5 G5 B5. 5비트 → 8비트는 `v << 3 | v >> 2` (31 → 255 딱 맞음)
2. **사진 두 장으로 투명도까지** — 픽셀 = α × 부품색 + (1 − α) × 배경. 배경을 자홍 · 초록으로 두 번 찍으면
   - 차이 = (1 − α) × (배경1 − 배경2) → **α**
   - 부품색 = (픽셀1 − (1 − α) × 배경1) ÷ α → 유리(캐노피) · 가장자리도 진짜 색. 그림자는 계산하면 검정 → 버림
3. **부품 떼어 놓기** — 부품 i 를 격자 칸 i+1 로 (칸 크기 = 모델 가장 긴 변 × 3) 옮겨 STL 저장 → 삼각형 무게중심이 어느 칸인지 = 어느 부품인지 → 그 칸만큼 빼서 제자리. 한 줄로 늘어놓지 않고 정육면체로 쌓는 건 좌표가 커지면 float 정밀도가 떨어져서
4. **같은 이름 부품** — "Pin Pair/Pin" 처럼 이름이 같은 부품이 여럿이면 이름으로는 하나만 옮겨진다 → 안 옮겨진 삼각형은 **세 변 길이(모양 열쇠)** 가 같은 옮겨진 부품을 찾아, 이어진 덩어리마다 다수결
5. **확인** — 되돌린 삼각형의 95% 이상이 원래 범위 안에 들어와야 성공. 아니면 색 없이 그냥 STL (틀린 위치보다 낫다)
6. **STA 스레드에서 async/await** — WinForms 메시지 루프가 SynchronizationContext 를 깔아 두어서, eDrawings 스레드에서 `await` 해도 그 스레드로 돌아온다 → "열기 → 사진 → 저장" 을 이벤트 대신 순서대로 쓸 수 있다 (`Session`)

## 따라가기

1. [ConvertWithColorsAsync (1번 · 2번 읽기)](src:Services/EDrawingsConverter.cs#public+static+Task%3CColorResult%3E+ConvertWithColorsAsync) · [Session](src:Services/EDrawingsConverter.cs#private+sealed+class+Session)
2. [CaptureColorAsync (배경 두 가지)](src:Services/EDrawingsConverter.cs#public+async+Task%3CColor%3F%3E+CaptureColorAsync) → [EstimateColor (α 계산)](src:Core/ColoredStl.cs#public+static+Color%3F+EstimateColor)
3. [Move (4×4 행렬 이동 칸)](src:Services/EDrawingsConverter.cs#public+void+Move) · [CellOffset](src:Core/ColoredStl.cs#public+static+Vector3D+CellOffset)
4. [Build (세 번 흘려 읽기)](src:Core/ColoredStl.cs#public+static+BuildResult+Build) · [모양 열쇠](src:Core/ColoredStl.cs#long+ShapeKey)
5. [Encode / Decode (VisCAM)](src:Core/ColoredStl.cs#public+static+ushort+Encode) · [색마다 메쉬 (ReadMeshes)](src:Core/ColoredStl.cs#public+static+List%3C(MeshGeometry3D+Mesh,+Color%3F+Color)%3E+ReadMeshes)
6. 화면: ["원래 색" 칩](src:ViewModels/Model3DViewModel.cs#IsOriginal:+true) · [BuildModel 색 고르기](src:ViewModels/Model3DViewModel.cs#SelectedColor.IsOriginal)

## 실수 · 알게 된 것 (시험 샘플: 공개 eDrawings 파일)

- **숨긴 채로 STL 저장 → eDrawings 가 멈춤** (0 바이트, 응답 없음). STL 저장 전엔 모두 보이게
- **광선으로 부품 찾기(SelectByRay)** 는 숨긴 창에서는 아무것도 안 잡힘 → 포기, 떼어 놓기로
- **그냥 저장한 STL 에서 같은 이름 부품 하나가 빠짐** (판 + 핀 2개 샘플: 264개 vs 정답 516개). 떼어 놓고 저장한 쪽이 정답과 같았다
- **한 장만 찍었더니 유리 캐노피가 보라색** (자홍 배경이 비침) → 두 장으로 α
- **빨간 부품?** — 창을 줄였더니 왼쪽 아래 좌표축의 빨간 X 화살표가 제외 영역 밖으로 → 영역 넓힘
- 결과: 판 #7CAAE7 → #7BADCE, 핀 #E7DA7B → #FFEF84 (조명 때문에 정확히 같지는 않음)

## 해 보기

1. `EstimateColor` 의 1.1 배를 빼 보고 샘플 색과 비교
2. 배경을 자홍 · 초록 대신 검정 · 흰색으로 하면? (세 채널 차이가 모두 255 → 같은 식이 그대로 된다)

## 자가 점검

1. 배경 두 장으로 α 를 구하는 식은?
2. 부품을 떼어 놓는 칸 크기를 모델 크기의 3배로 한 이유는?
3. 되돌린 위치가 원래 범위 안에 안 들어오면 왜 색을 버리나?

### 정답

1. 픽셀1 − 픽셀2 = (1 − α)(배경1 − 배경2) → 1 − α = 차이 ÷ 배경 차이 (세 채널 평균).
2. 원래 모델이 범위 안 어디에 있든 한 변만큼 여유를 두고 칸을 나누면 옆 칸과 겹치지 않는다 (여유 1 + 모델 1 < 칸 3).
3. 부품 좌표계가 달라서(하위 어셈블리 회전 등) 잘못 나뉜 것 → 모양이 흩어진 모델보다 색 없는 제대로 된 모델이 낫다.
