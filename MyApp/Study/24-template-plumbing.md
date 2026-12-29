# 템플릿 속으로 값 전달하기 — AssetAssist 의 흐름

> 처음 나온 버전 **v0.2.0** (UI Assets 사용성) · 먼저 읽기 **꼭** [10 첨부 속성](note:10-dependency-attached-property) · [12 ControlTemplate](note:12-control-template)

## 한 줄 요약

`<Button ui:AssetAssist.Icon="ContentSave" />` 에 적은 값이 **버튼 → 버튼 템플릿 → 그 안의 작은 템플릿 → 아이콘** 까지 흘러가는 길을 따라가 봅니다. 길은 두 가지: **TemplateBinding** (한 단계 아래로) 과 **RelativeSource AncestorType** (몇 단계든 위로 찾아 올라가기).

> 솔직한 메모: 이 노트의 내용은 MyApp 에서 가장 어려운 부분입니다. 사용자가 "heavy 하다" 고 느낀 바로 그 코드라서, 한 줄씩 따라가도록 썼습니다.

## 왜 필요했나

UI Assets 의 버튼 15종에 모두 "앞 아이콘 / 둥글기 / 처리 중 스피너" 를 넣고 싶었습니다. Button 에는 `Icon` 같은 속성이 없으니

- **방법 A** (표준): 쓸 때마다 Content 에 `<StackPanel><PackIcon/><TextBlock/></StackPanel>` 직접 → 쉽지만 반복이 많음
- **방법 B** (MyApp 이 고른 것): `Icon` 칸을 첨부 속성으로 만들고, 템플릿이 그 값을 읽어 아이콘을 그림 → 쓰는 쪽은 한 줄, 대신 **안쪽 흐름이 복잡**

MaterialDesign 의 `md:ButtonAssist.CornerRadius`, `md:HintAssist.Hint` 도 방법 B 입니다.

## 핵심 개념 — 값이 흐르는 4단계

```
① <Button Style="{StaticResource GradientButton}" ui:AssetAssist.Icon="ContentSave" Content="저장"/>
          │  (버튼에 붙은 값)
② GradientButton 의 ControlTemplate
          │  <ContentControl Style="{StaticResource AssetButtonBody}" Content="{TemplateBinding Content}" />
          │      TemplateBinding: "이 템플릿을 쓰는 버튼의 Content" → 한 단계 아래로 전달
③ AssetButtonBody 의 ControlTemplate (버튼 안의 또 다른 템플릿)
          │  <md:PackIcon Kind="{Binding (ui:AssetAssist.Icon), RelativeSource={RelativeSource AncestorType=ButtonBase}}" />
          │      RelativeSource AncestorType: 화면 트리를 위로 올라가며 첫 번째 Button 을 찾아 그 값을 읽음
④ PackIcon 이 ContentSave 아이콘을 그림
```

**왜 ③ 에서 TemplateBinding 을 못 쓰나?** TemplateBinding 은 "**나를 템플릿으로 쓰는 컨트롤**" 만 봅니다. ③ 의 템플릿 주인은 `ContentControl`(AssetButtonBody)이지 버튼이 아닙니다. 버튼까지 올라가려면 RelativeSource 로 찾아야 합니다.

**첨부 속성을 바인딩할 때 괄호** — `{Binding (ui:AssetAssist.Icon)}`. 괄호가 없으면 "Icon 이라는 일반 속성" 을 찾아서 실패합니다.

### 값이 없을 때 대비

| 상황 | 대비 | 왜 |
|---|---|---|
| Icon 을 안 줌 (null) | `TargetNullValue={x:Static md:PackIconKind.Circle}` | PackIcon.Kind 는 null 을 못 받음 → 임시 값 |
| 그때 아이콘 숨기기 | `Visibility="{Binding ..., Converter=ShowIfHasValue}"` | null → Collapsed |
| 바인딩 자체가 실패 | `FallbackValue=Collapsed` | **실제 버그 (v0.2.3)**: 바인딩이 잠깐 실패하면 기본값 Visible 이 되어 이상한 아이콘이 보였음 |

### 오버레이로 "어떤 색에도" 맞는 hover

hover 때 배경색을 다른 색으로 바꾸면, 사용자가 `Background` 를 바꿨을 때 hover 색이 안 어울립니다. 그래서 **흰 막(Overlay)을 위에 얹고 Opacity 만 0 → 0.14** 로 바꿉니다. 어떤 배경이든 "조금 밝아짐" 이 됩니다.

## 이 앱에서 따라가기

1. **① 칸 만들기** — [AssetAssist 의 Icon 등록](src:Behaviors/AssetAssist.cs#RegisterAttached%28%22Icon%22) , [GetIcon](src:Behaviors/AssetAssist.cs#GetIcon)
2. **② 버튼 템플릿** — [GradientButton](src:Themes/UiAssets/Buttons.xaml#x:Key=%22GradientButton%22) 안의 ContentControl 에 [TemplateBinding](src:Themes/UiAssets/Buttons.xaml#TemplateBinding+ContentStringFormat) 으로 Content · 형식 전달. 둥글기는 [TemplateBinding ui:AssetAssist.CornerRadius](src:Themes/UiAssets/Buttons.xaml#TemplateBinding+ui:AssetAssist.CornerRadius)
3. **③ 공통 몸체** — [AssetButtonBody](src:Themes/UiAssets/Buttons.xaml#x:Key=%22AssetButtonBody%22) 의 [AncestorType=ButtonBase](src:Themes/UiAssets/Buttons.xaml#AncestorType=ButtonBase) , [TargetNullValue](src:Themes/UiAssets/Buttons.xaml#TargetNullValue) , [FallbackValue](src:Themes/UiAssets/Buttons.xaml#FallbackValue=Collapsed)
4. **처리 중** — [IsBusy 트리거](src:Themes/UiAssets/Buttons.xaml#Trigger+Property=%22ui:AssetAssist.IsBusy%22) (클릭 막기) / 쓰는 곳 [형상 관리 Push 버튼](src:Views/GitView.xaml#ui:AssetAssist.IsBusy=)
5. **오버레이** — [흰 막](src:Themes/UiAssets/Buttons.xaml#x:Name=%22Overlay%22+Background=%22White%22)
6. **Background 만 바꾼 변형** — [GradientDangerButton](src:Themes/UiAssets/Buttons.xaml#GradientDangerButton)

## 흔한 실수 (모두 MyApp 에서 실제로 겪음)

- **ContentStringFormat 을 안 넘김** → `ContentStringFormat="Pull {0}"` 이 무시되고 숫자만 보임 (v0.2.0 빠른 창 버그).
- **바인딩 실패 대비(FallbackValue) 없음** → 엉뚱한 아이콘이 보임 (v0.2.3 공부 노트 화면 버튼).
- **첨부 속성 바인딩에 괄호 없음** → 아무것도 안 나옴.
- **RelativeSource 대상 타입을 너무 넓게** (`AncestorType=Control`) → 의도한 버튼보다 가까운 다른 컨트롤을 찾을 수 있음.

## 직접 해 보기

1. `AssetAssist` 에 `IconSize`(double) 를 추가하고, AssetButtonBody 의 PackIcon `Width/Height` 를 그 값에 바인딩해 보세요. (기본값 18)
2. 같은 버튼을 **방법 A**(Content 에 PackIcon 직접)로도 만들어 보고, 두 방법의 XAML 길이와 읽기 쉬움을 비교해 보세요.

## 자가 점검

1. TemplateBinding 과 RelativeSource AncestorType 의 차이는?
2. `{Binding (ui:AssetAssist.Icon)}` 에서 괄호가 필요한 이유는?
3. hover 를 오버레이로 만든 이유는?

### 정답

1. TemplateBinding 은 "이 템플릿을 쓰는 컨트롤" 한 단계만, RelativeSource AncestorType 은 화면 트리를 위로 올라가며 지정한 타입의 첫 조상을 찾음.
2. 첨부 속성임을 알려 주기 위해 (괄호가 없으면 같은 이름의 일반 속성을 찾음).
3. 사용자가 Background 를 어떤 색으로 바꿔도 "조금 밝아짐" 효과가 똑같이 어울리게 하려고.
