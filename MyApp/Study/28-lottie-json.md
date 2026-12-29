# Lottie JSON 직접 만들기 — 레이어 · 모양 · 키프레임

> 처음 나온 버전 **v0.2.0** (Lottie FX 28종) · 먼저 읽기 [08 Lottie 기초](note:08-lottie-basic) · [10 첨부 속성](note:10-dependency-attached-property)

## 한 줄 요약

Lottie 파일은 **레이어 → 모양 그룹 → (도형 + 칠/선 + 자르기 + 변환)** 의 트리이고, 움직이는 값은 **키프레임 목록**입니다. 구조를 알면 Python 으로 직접 만들 수 있습니다.

## 왜 필요했나

UI Assets 를 "가져다 쓰는 에셋" 으로 만들면서 성공 · 실패 · 업로드 같은 **컬러 애니메이션 28종**이 필요했습니다. 사이트에서 받으면 라이선스 · 스타일이 제각각이라, 같은 팔레트 · 같은 리듬으로 **코드로 생성**했습니다.

## 핵심 개념

### 파일 구조

```
{ "v": "5.7.4", "fr": 60, "ip": 0, "op": 90, "w": 100, "h": 100,    ← 60fps, 90프레임(1.5초), 100x100
  "layers": [                                                          ← 위에 있는 게 앞에 그려짐
    { "ty": 4, "ks": { 위치 · 회전 · 크기 · 투명도 },                   ← 모양 레이어
      "shapes": [
        { "ty": "gr", "it": [                                          ← 그룹
            { "ty": "el", "s": [64,64] },                              ← 원 (rc 사각형, sh 경로)
            { "ty": "fl", "c": [0.07,0.72,0.42,1] },                   ← 칠 (RGBA 0~1)
            { "ty": "tm", "e": { 키프레임 } },                          ← 자르기: 선을 0→100% 그리기
            { "ty": "tr", "s": { 키프레임 } }                           ← 그룹 변환 (항상 마지막)
        ]}
      ]}
  ]}
```

### 값 = 고정 또는 키프레임

```json
고정:      { "a": 0, "k": 100 }
키프레임:  { "a": 1, "k": [ { "t": 0,  "s": [0, 0],     "i": {...}, "o": {...} },
                            { "t": 12, "s": [112, 112] },
                            { "t": 18, "s": [100, 100] } ] }
```

`t` = 프레임, `s` = 그때의 값, `i/o` = 가속 곡선(Easing). 위는 "0 → 112% → 100%" 로 **톡 튀어나오는** 크기 변화입니다.

### "그려지는" 체크 표시 = Trim Path

경로에 `tm`(자르기)을 붙이고 `e`(끝)를 0% → 100% 로 움직이면, 선이 펜으로 그리듯 나타납니다. 성공 체크 · 실패 X · 진행 원이 모두 이 방법입니다.

### 마지막 장면을 "완성된 모습" 으로

갤러리 타일은 한 번 재생하고 마지막 장면에 멈춥니다 (`RepeatCount=0` + `LottieAssist.ReplayWhen`). 그래서 모든 FX 는 **마지막 프레임이 완성된 모습**이 되게 만들었습니다. (진행 → 완료 애니메이션은 처음에 끝에서 사라지게 만들었다가, 이 규칙 때문에 고쳤습니다)

## 이 앱에서 따라가기

1. **생성기** — [키프레임 만들기 anim()](src:../tools/lottie/gen_fx.py#def+anim) , [자르기 trim()](src:../tools/lottie/gen_fx.py#def+trim) , [레이어 layer()](src:../tools/lottie/gen_fx.py#def+layer) , [튀어나오기 pop()](src:../tools/lottie/gen_fx.py#def+pop)
2. **애니메이션 하나 읽기** — [success_check](src:../tools/lottie/gen_fx.py#@fx%28%22success_check%22) : 원 pop → 체크를 trim 으로 그리기 → 바깥 링 퍼짐.
3. **결과 JSON** — [success_check.json 의 "tm"](src:Assets/Lottie/Fx/success_check.json#%22ty%22:%22tm%22)
4. **앱에 등록** — [LottieLibrary 의 Fx 목록](src:Core/LottieLibrary.cs#private+static+readonly+%28string+Key) , XAML 키 [Lottie.Fx.success_check](src:Themes/UiAssets/Lottie.xaml#Lottie.Fx.success_check)
5. **한 번 재생 후 멈춤 + 다시** — [ReplayWhen](src:Behaviors/LottieAssist.cs#ReplayWhenProperty)
6. 다시 만들기: 터미널에서 `python tools/lottie/gen_fx.py`

## 흔한 실수

- **그룹의 `tr` 을 마지막에 안 둠** → 변환이 적용 안 됨.
- **색을 0~255 로 씀** → Lottie 색은 0~1.
- **레이어 위치를 (0,0) 기준으로 씀** → 레이어 위치는 캔버스 기준이라 (50,50) 이 가운데. (보내기 애니메이션 첫 버전의 버그)
- **키프레임 마지막에 i/o** → 마지막 키프레임은 `t`, `s` 만.

## 직접 해 보기

1. `gen_fx.py` 에 `@fx("ping", "핑", "로딩", "연결 확인")` 을 추가해서, 점 하나가 커졌다 작아지는 애니메이션을 만들고 생성기를 돌린 뒤 LottieLibrary 에 한 줄 추가해 보세요.
2. `success_check` 의 pop 피크를 112 → 140 으로 바꾸면 느낌이 어떻게 달라지나요?

## 자가 점검

1. 체크 표시가 "그려지는" 효과는 어떻게 만드나요?
2. `{"a":1,"k":[...]}` 의 a 는 무슨 뜻인가요?

### 정답

1. 경로에 Trim Path(tm)를 붙이고 끝(e) 값을 0 → 100 으로 키프레임 애니메이션.
2. animated 여부. 1 이면 k 가 키프레임 목록, 0 이면 고정 값.
