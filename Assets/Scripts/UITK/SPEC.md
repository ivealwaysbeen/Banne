# UITK 스펙 — MMORPG용 UI Toolkit 확장 에셋

> 기준: Unity 6000.6.11f1 · URP 2D · Input System 1.20.1(Input System 전용) · Test Framework 1.8
> 위치: `Assets/Scripts/UITK/` · 최종 정리: 2026-11-28

---

## 1. 목적

기본 UI Toolkit만으로는 만들 수 없는 MMORPG UI 기능을 제공한다. 엔진 요소를 상속하거나 새로 만들고, 레이어·적응형·스케일·창 배치를 관리하는 UIManager를 포함한다.

- 크로스플랫폼 입력: 키보드, 마우스(좌/우/휠), 터치
- 가로/세로 적응형 UI(가로가 길면 가로 모드, 세로가 길면 세로 모드)
- 레이어: HUD / World UI(체력바·이름표) / 팝업(인벤토리·스킬 창) / 시스템 팝업(확인·경고)
- 팝업 창은 끌어서 옮길 수 있고, 가까워지면 다른 창·화면 가장자리·HUD에 "탁" 붙는다
- 도트(픽셀아트) 그래픽 전제: 정수배율, 크기 애니메이션 없음
- UIDocument 대신 **PanelRenderer** 사용

**범위 밖:** 창을 "여는" API(`UIManager.Open<T>()` 같은 것)는 만들지 않는다. 게임 코드가 담당하며, 샘플은 테스트 코드로만 연다.

---

## 2. 규칙

| 항목 | 규칙 |
|---|---|
| 요소 | `Assets/Scripts/UITK/Element/`, `namespace UITK.Element`, 클래스명 `E` 접두사 |
| 시스템 | `Assets/Scripts/UITK/Manager/`, `namespace UITK.Manager` |
| 어셈블리 | `UITK.Runtime`(루트, Input System 참조) / `UITK.Editor` / `UITK.Samples` / `UITK.Tests` |
| 요소 구현 | C# + `[UxmlElement] partial class`. 내부 구조는 생성자에서 만든다. UXML과 UI Builder에서 사용할 수 있다 |
| UXML | 화면 단위 레이아웃과 샘플에만 쓴다(요소마다 만들지 않음) |
| 스타일 | 요소별 USS(`Element/Styles/*.uss`) → `Themes/UITKDefault.tss`가 `unity-theme://default`와 함께 모두 `@import` → PanelSettings의 Theme로 적용. 스킨을 바꿀 때는 TSS를 복제해 교체 |
| USS 클래스 | `e-` 접두사(BEM: `e-slot__icon`, `e-slot--lifted`) |
| 도트 규칙 | 위치와 게이지 폭은 정수 픽셀로 반올림. 크기(scale) 애니메이션 금지. 눌림 표현은 색만 어둡게 |

### 폴더 구조
```
Assets/Scripts/UITK/
  UITK.Runtime.asmdef
  SPEC.md
  Element/      CommonHandler, EButton, EImage, EScrollView, EVirtualView(EListView/EGridView),
                EInputs(ESlider/ETextField/EDropdown/ETabView/ETab/ENameplate/EAdaptive),
                EProgressBar, ESlot, EWindow, EDialog, ETooltip, EToast
    Styles/     Common, EButton, EWindow, ESlot, EProgressBar, EDialog(툴팁·토스트 포함), EInputs, ENameplate .uss
  Manager/      UIManager, UITKConfig, Adaptive(AdaptiveMath·enum), SnapSolver, WindowLayout,
                WindowPositionStore, Services(DragDrop/Tooltip/Toast), WorldUIManager, KeyBoard
  Themes/       UITKDefault.tss
  Settings/     UITKConfig.asset (자동 생성)
  Editor/       UITKSetup (설정 에셋·샘플 씬 생성)
  Samples/      UITKSample.unity, Scripts/, UXML/(+Sample.uss)
  Tests/Editor/ UITKMathTests, WindowLayoutTests
```

---

## 3. 아키텍처

### 3.1 패널과 레이어 (UIManager, 씬당 1개)

| 패널 | sortingOrder | 내용 |
|---|---|---|
| World | 0 | 이름표·체력바(ENameplate). 입력 판정 없음 |
| Screen | 10 | 레이어 루트 4개(아래 → 위): **HUD / Popup / System / Overlay** |

- HUD·팝업·시스템을 한 패널에 둔 이유: 팝업↔HUD 드래그(인벤토리 → 퀵슬롯), 모달 입력 차단, 가로/세로 클래스 토글을 한 트리에서 처리하기 위해서다.
- World를 분리한 이유: 매 프레임 갱신되는 이름표를 격리하고, 스케일 정책을 따로 두기 위해서다.
- Overlay에는 툴팁, 드래그 고스트, 토스트, 드롭다운 목록이 들어간다.
- 루트: `PanelRenderer.RegisterUIReloadCallback(VersionedUIReloadCallback)`으로 받는다. 콜백이 오지 않을 때를 대비해, 3프레임 뒤 내부 필드 `m_RootVisualElement`를 리플렉션으로 읽는 안전장치가 있다.
- PanelSettings는 런타임에 생성한다(테마는 `UITKConfig.theme`).
- 모든 레이어와 루트는 `pickingMode = Ignore`이다. 빈 곳을 클릭하면 게임으로 통과한다.

**주요 API**
```csharp
UIManager.Instance / isReady / WhenReady(Action)
UIManager.Instance.GetLayer(UILayer.HUD | Popup | System | Overlay)
UIManager.OrientationChanged                 // static event
UIManager.Sound = mySoundPlayer;             // IUISoundPlayer (기본 null = 무음)
UIManager.Instance.windowPositionStore       // IWindowPositionStore (기본 PlayerPrefs)
UIManager.Instance.dragDrop / tooltip / toast / world / windowLayout
```

### 3.2 적응형 / 스케일

- **방향**: `Screen.width/height` 비교. 가로 > 세로면 `.landscape`, 세로 > 가로면 `.portrait`를 Screen 루트에 붙인다. 같으면 이전 값을 유지한다.
- **정수배율**: `scale = max(1, floor(화면 짧은 변 / 기준 짧은 변))`. 기준은 1280×720(설정값)이다. 두 패널 모두 `ConstantPixelSize` + `scale`을 직접 설정한다.
  - 짧은 변 기준이라 세로로 돌려도 배율이 같다.
  - 1080p에서는 1.5가 아니라 **1배**다(알고 정한 사항).
- **Safe Area**: `Screen.safeArea`를 패널 단위 여백으로 바꿔 레이어 컨테이너에 적용한다.
- **EAdaptive**: 평소에는 USS 클래스로 처리한다. 구조 자체가 다른 화면만 가로/세로 UXML을 자동으로 교체하고, 교체 후 `onRebuilt`에서 버튼 연결을 다시 한다.
- **OS 폰트**: `UITKConfig.osFontNames`(맑은 고딕 등) 중 설치된 첫 폰트로 FontAsset을 만들어 루트에 적용한다(한글 대응).

### 3.3 입력: CommonHandler

모든 상호작용 요소(EButton, ESlot 등)가 공유하는 **struct** 핸들러다. 콜백은 모두 인자 없는 `Action`이고, 생성자 인자는 전부 `= null`이다.

```csharp
public struct CommonHandler {
    Action onDown;        // 주 버튼 누름
    Action onUp;          // 뗌(요소 밖에서 떼도)
    Action onClick;       // 요소 위에서 누르고 뗌 (+ Enter/게임패드 submit)
    Action onDoubleClick; // onClick은 지연 없이 매번, 두 번째 클릭에서 추가 호출
    Action onRightClick;  // PC
    Action onLongPress;   // 터치(마우스도 가능)
    Action onHoverEnter;  // PC 전용(터치는 호버 없음)
    Action onHoverExit;
    CommonHandler(onUp, onDown, onHover, onClick, onDoubleClick, onRightClick, onLongPress, onHoverExit) // 전부 = null
}
button.handler = new CommonHandler(onClick: () => Buy(id, count), onRightClick: ShowInfo);
```

- 우클릭과 롱프레스는 **분리**한다(통합 onContext 없음).
- 매개변수가 있는 함수는 람다로 감싼다. 주의할 점:
  - `for` 루프 변수는 지역 변수로 복사해서 캡처한다.
  - 재사용 슬롯은 `() => Use(slot.CurrentItem)`처럼 현재 데이터를 읽는다.
  - 핸들러는 생성할 때 한 번만 설정한다(GC).
- 판정은 순수 클래스 **`PointerGestureTracker`**가 한다(테스트 대상). 상태: 눌림 / 이동함 / 집힘(lift) / 드래그 / 롱프레스 발생 + 누른 시각·위치.

**판정 규칙**

| 입력 | 규칙 |
|---|---|
| 마우스 | 누르면 바로 캡처. `dragThreshold`(8px) 이상 움직이면 드래그(드래그 소스일 때) |
| 터치 | 캡처하지 않는다(스크롤에 양보). 곧바로 움직이면 스크롤. `liftTime`(0.3초) 누르면 **집힘** → 포인터 캡처 → 움직이면 드래그 |
| 롱프레스 | 누른 뒤 `longPressTime`(0.5초). 롱프레스 뒤에는 클릭 없음 |
| 터치 집은 뒤 그대로 뗌 | 클릭 아님(툴팁 Release 모드와 겹치지 않게) |
| 더블클릭 | `doubleClickTime`(0.3초) 안에 두 번째 클릭 |
| **중복 PointerDown** | 이미 눌린 포인터(같은 id)의 Down은 무시한다. 집힘·드래그 상태를 유지한다(§9.3) |
| 포인터 독점 | 드래그 소스가 집혔거나 드래그 중이면(`ownsPointer`) PointerMove를 `StopImmediatePropagation()`한다(§9.1) |

- Down/Move/Up은 **TrickleDown**으로 등록한다. 엔진 Button의 Clickable이 전파를 멈춰도 먼저 받기 위해서다.
- EButton은 클릭을 엔진 `Button.clicked`(좌클릭·탭·Enter·게임패드)에서 받고, 나머지 제스처만 트래커가 판정한다.

### 3.4 키 바인딩 (사이드 기능, 최소 구현)

```csharp
KeyBoard.Bind(Key.I, inventoryButton);   // 키를 누르면 해당 EButton.Click()
KeyBoard.Unbind(Key.I); KeyBoard.UnbindAll();
```
- 같은 키를 다시 Bind하면 기존 연결을 교체한다(충돌 처리).
- 입력칸(TextField)에 포커스가 있으면 무시한다.
- 기능 이름 바인딩, 재설정 UI, 저장, 게임패드, 조합키는 **없다**(결정).

---

## 4. 요소 목록

| 요소 | 기반 | 스펙 |
|---|---|---|
| **EButton** | Button | `handler`, `Click()`(코드/키 바인딩으로 클릭), `icon`. 눌림은 USS `:active` 색만 어둡게. 변형 클래스 `--light / --accent / --round / --square` |
| **EImage** | VisualElement | 채우기 `fillMethod`(None/Horizontal/Vertical/Radial360, 12시부터 시계 방향), `fillAmount`, `invertFill`(쿨다운 덮개), `preserveAspect`, `image`/`sprite`/`tintColor`. 직접 메시를 생성한다. 9-slice는 엔진 USS(`-unity-slice-*`, `-unity-slice-type`) |
| **EScrollView** | ScrollView | 터치 관성/탄성, 중첩 스크롤 전달(`ForwardScrolling`), 스냅 `snapMode`(None/Item/Page)·`snapSpeed`. 마우스 드래그 스크롤과 부드러운 ScrollTo는 없음 |
| **EListView** | EScrollView | 가상화 세로 1줄. 고정 `itemHeight`, `spacing`. `itemsSource / makeItem / bindItem / unbindItem`, `Rebuild()`, `RefreshItems()`, `RefreshItem(i)`, `ScrollToIndex(i)` |
| **EGridView** | EScrollView | 가상화 격자. 고정 `cellWidth/cellHeight`, `spacing`. 열 수는 뷰포트 폭으로 자동 계산(`columnCount`). API는 EListView와 같음 |
| **ESlider** | Slider | 넓은 터치 영역(USS), PC 휠 조절(`wheelSteps`, 부모 스크롤로 전파 안 함), `step` 단위 스냅 |
| **ETextField** | TextField | Enter → `onSubmit(string)` → 비우고 포커스 유지(`clearOnSubmit`, `ignoreEmpty`). KeyDown과 NavigationSubmit 중복은 프레임 단위로 막음 |
| **EDropdown** | VisualElement | 목록을 Overlay에 띄움(아래 공간이 부족하면 위로). `choices`, `index`, `value`, `onChanged(int)`, `maxMenuHeight`, 바깥 클릭이나 Esc로 닫힘 |
| **EProgressBar** | VisualElement | `value` 변경 시 `smoothTime` 동안 부드럽게 따라감(`SetValueImmediate` 가능). 채움 폭은 정수 픽셀. `labelFormat`({0}값 {1}최대 {2}%), `showLabel`. 변형 `--mp / --exp / --quest` |
| **ETabView / ETab** | TabView / Tab | 탭 배지 `showDot`(빨간 점), `badgeCount`(숫자, 99+). 탭 넘침 처리 없음 |
| **EWindow** | VisualElement | §5 |
| **EDialog** | VisualElement | `EDialog.Show(msg, ok, cancel, title, okText, cancelText)` / `EDialog.Alert(msg, ok, title)`. System 레이어, 딤 + 입력 차단, 쌓임. 내부 버튼은 EButton + CommonHandler. Esc = 취소(없으면 확인) |
| **ETooltip** | 서비스 | §6 |
| **EToast** | VisualElement | `EToast.Show(text)`. 상단 중앙, 2초, 아래로 쌓임, 최대 3개(넘으면 오래된 것부터 제거). 리치 텍스트 |
| **ESlot** | VisualElement | 아이콘·개수(1 이하는 숨김)·쿨다운(원형)·잠금·등급 테두리(`grade`: rare/epic/unique/legend)·단축키 표시(`keyLabel`)·`handler`. 드래그 앤 드롭은 §7 |
| **ENameplate** | VisualElement | 이름 + EProgressBar(`health` 0~1, `showBar`). §8 |
| **EAdaptive** | VisualElement | `landscapeTree / portraitTree`(VisualTreeAsset), `onRebuilt(EAdaptive, mode)` |

**엔진 기본 + USS를 그대로 쓰는 요소:** Label, Toggle, RadioButton/RadioButtonGroup/ToggleButtonGroup, Foldout, MultiColumnListView, MinMaxSlider, TreeView, RepeatButton, 숫자 필드, TwoPaneSplitView.

---

## 5. 창(EWindow)과 배치 시스템

### 5.1 창 정의 패턴 — "창 클래스에 전부"
```csharp
[UxmlElement] public partial class InventoryWindow : EWindow {
    protected override void OnBind() {           // UXML 자식이 붙은 뒤 1회 (생성자에서 Q<>는 null)
        this.Q<EButton>("close").handler = new CommonHandler(onClick: Close);
    }
    protected override void OnShow() { }  protected override void OnHide() { }
}
```
UXML 루트는 `<s:InventoryWindow title="...">`이다. 자식은 창의 content 영역에 들어간다. 제목줄의 추가 버튼은 `headerExtra`에 둔다.

**동작**
- `Show()`는 Popup 레이어에 붙인 뒤 보여 준다. `Hide()`, `Close()`, `Toggle()`이 있다.
- 클릭하면 맨 앞으로 온다. Esc는 맨 앞 창부터 닫는다(다이얼로그 → 드롭다운 → 창 순서).
- 닫는 방식은 `closeMode`로 정한다. 기본 `Hide`는 재사용·상태 유지이고, `Destroy`는 계층에서 제거한다.
- 제목줄만 드래그할 수 있다. 크기 조절은 없다.
- 끄는 중 스냅(위치만 정렬, 도킹 아님): 대상은 다른 창 모서리, 화면 가장자리, HUD의 `e-snap-target` 요소다. 거리는 `snapDistance`(12)로 정한다.
- 속성: `title`, `windowId`(기본 = 클래스 이름), `closable`, `snappable`, `rememberPosition`, `defaultPlacement`, `defaultPosition`.
- 세로 모드에서도 기능은 같다. 크기와 배치는 `.portrait` USS로 조절한다.

### 5.2 원하는 위치 vs 보이는 위치
```
원하는 위치(WindowPlacement, 저장) ── 사용자가 끌어서 놓을 때만 바뀜
        │  (화면 크기/방향 변화, 창 열림, 크기 변화 때마다 다시 계산)
        ▼
보이는 위치 = 원하는 위치 적용 → 화면 안으로 clamp → (세로) 겹침 정리 → 정수 픽셀
```
- 화면을 줄였다 늘리거나 가로→세로→가로로 돌아오면, **끌지 않은 창은 원래 자리로 돌아온다.**
- 처음 배치되기 전에는 창을 숨겨서 (0,0)에 번쩍이지 않게 한다.

### 5.3 WindowPlacement 규칙

| 상황 | 저장 내용 | 화면이 바뀔 때 |
|---|---|---|
| 화면 **오른쪽/아래 벽**에 붙여 놓음 | 그 벽 기준 거리 | 벽에 계속 붙어 있음 |
| 왼쪽/위 벽, 또는 벽에 안 붙음 | 왼쪽/위 기준 좌표 | 좌표 유지(**"붙었을 때만" 방식**, 결정) |
| 양쪽 벽에 모두 닿음 | 왼쪽/위 기준 | — |
| **다른 창에 붙여 놓음** | 상대 창 ID + 방향(Left/Right/Top/Bottom) + 맞닿은 변을 따라 어긋난 거리 + **그 순간의 화면 기준 위치(fallback)** | 상대 창을 따라감 |
| 상대 창이 닫혀 있음 | — | fallback(붙였을 때의 화면 위치)으로 간다. 관계는 유지되고, 상대가 다시 열리면 다시 붙는다 |
| 손으로 끌어서 놓음 | 새로 계산 | 이 창에 붙어 있던 창들은 관계가 풀려 그 자리에 고정된다 |
| 기본값 | `defaultPlacement`(없으면 화면 가운데) | 관계 기본값인데 상대 창이 없으면 지금 자리 또는 가운데 |

API: `WindowPlacement.At(Vector2)`, `WindowPlacement.Center`, `WindowPlacement.AttachedTo(id, AttachSide, along)`.

### 5.4 가로/세로별 저장
- 저장 키는 `{windowId}.landscape` / `{windowId}.portrait`이다. PlayerPrefs 키는 `UITK.WindowPlacement.{키}`이고 값은 JSON이다.
- 현재 방향의 저장 위치가 없으면 → **반대 방향의 저장 위치를 출발점**으로 쓴다(저장하지 않음) → 그것도 없으면 기본 위치를 쓴다.
- 그 방향에서 사용자가 직접 옮겼을 때만 저장한다.
- 저장소는 `IWindowPositionStore`(`TryLoad / Save / Delete`)로 교체할 수 있다.

### 5.5 세로 모드 규칙
- 동시에 보이는 팝업은 최대 `portraitMaxWindows`(**2**)개다. 넘으면 **가장 오래 안 만진 창(맨 뒤)을 닫는다**(`Close`). 가로로 돌아와도 다시 열지 않는다.
- 가로에서 여러 개를 연 채 세로로 바꾸면 그 자리에서 정리한다.
- 남은 창이 겹치면 앞 창은 그대로 두고, 뒤 창을 원래 위치에서 가장 가까운 빈 자리로 옮긴다. HUD(`e-snap-target`)는 가능하면 피한다. 빈 자리가 없으면 `windowCascadeStep`(24) 간격의 계단식으로 놓는다.
- 겹침 정리는 보이는 위치만 바꾼다. 가로 모드에서는 하지 않는다(사용자가 일부러 겹쳐 둘 수 있으므로).

---

## 6. 툴팁(ETooltip)

```csharp
ETooltip.Register(target, "텍스트");                                         // 기본: Release 모드
ETooltip.Register(slot, () => BuildItemTooltip(slot.dragData), TooltipTouchMode.Tap);  // 아무 UI나
ETooltip.Unregister(target); ETooltip.Show(owner, content); ETooltip.Hide(owner);
```

| | PC(마우스) | 터치: Release 모드(기본) | 터치: Tap 모드 |
|---|---|---|---|
| 열기 | 호버 0.3초 | 길게 눌렀다가 **움직이지 않고 뗌** | 탭 1번 → 더블탭 판정 시간(0.3초) 뒤 표시 |
| 용도 | 전부 | 퀵슬롯·스킬(탭 = 즉시 사용) | 인벤토리(탭 = 정보, 더블탭 = 장착/사용) |

- "길게"의 기준은 드래그 가능한 ESlot이면 `liftTime`(0.3초), 그 외는 `longPressTime`(0.5초)이다.
- **닫기**
  - 화면 **어디든 누르면** 닫힌다. 게임 화면도 포함하며, UI 이벤트가 아니라 Input System에서 직접 감지한다.
  - 같은 칸을 다시 탭하면 닫히기만 하고 다시 열리지 않는다.
  - 탭 툴팁을 기다리는 중에 다른 곳을 누르면 뜨지 않는다.
  - 드래그를 시작하거나, 주인 요소가 숨겨지거나(창 닫힘) 계층에서 빠지면 닫힌다.
- 위치는 오른쪽 → 왼쪽 → 아래 → 위 순서로 공간이 있는 곳을 고르고, 화면 끝에서 자동 보정한다.
- CommonHandler와는 별개의 Manipulator라 서로 덮어쓰지 않는다.

---

## 7. 드래그 앤 드롭(ESlot + DragDropService)

```csharp
slot.dragData = item;                                   // 이 칸의 데이터
slot.draggable = true; slot.acceptDrop = true;
slot.canDrop = from => from.dragData is Potion;          // 받을지 판단
slot.onDrop = from => Server.MoveItem(from.dragData, slot.index);   // 실제 이동은 게임 코드
slot.onDropOutside = () => EDialog.Show("버리시겠습니까?", ...);   // UI가 아닌 곳에 놓음
```
- **UI는 "A칸에서 B칸으로 놓았다"만 알린다.** 데이터 이동은 게임 쪽이 한다(서버 확인 전제).
- 시작 조건: 마우스는 8px 이동, 터치는 0.3초 집기 후 이동이다. 빈 칸과 잠긴 칸은 끌 수 없다.
- 끄는 동안 Overlay 레이어의 고스트 이미지가 따라온다(정수 픽셀). 출발 칸은 `e-slot--dragging`이다.
- 대상 칸 강조: 받을 수 있으면 `e-drop-ok`, 없으면 `e-drop-deny`다. 집힘 표시는 `e-slot--lifted`(노란 테두리와 배경)이며, 호버나 등급 테두리보다 우선한다.
- 창 배경 같은 UI 위에 놓으면 아무 일도 없다. 빈 화면에 놓으면 `onDropOutside`가 호출된다.
- 제스처가 어떤 이유로든 끊기면 고스트를 즉시 정리한다(잔상 방지).
- 창과 HUD 사이 드래그가 가능하다(같은 Screen 패널).

---

## 8. World UI(WorldUIManager + ENameplate)

```csharp
var plate = UIManager.Instance.world.Register(targetTransform, new Vector3(0, 2f, 0), "이름");
plate.health = 0.7f; plate.showBar = true; plate.AddToClassList("e-nameplate--enemy");
UIManager.Instance.world.Unregister(plate);   // 대상이 파괴되면 자동 반납
```
- **2D 직교 카메라 전용**이다. 대상마다 Update를 돌리지 않고 LateUpdate에서 한 번에 처리한다.
- 좌표 변환은 `RuntimePanelUtils.CameraTransformWorldToPanel`, 이동은 정수 픽셀 `translate` + `UsageHints.DynamicTransform`이다.
- 화면 밖에 있으면 숨기고 계산을 생략한다. 풀링으로 재사용한다.
- `worldSortByScreenY`: 화면 아래쪽(앞) 캐릭터의 이름표를 위에 그린다(10프레임마다).
- 이름표끼리 겹쳐도 처리하지 않는다(결정). 내용은 `plateFactory`로 교체할 수 있다.

---

## 9. 엔진 동작 노트 (IL·로그로 확인)

### 9.1 ScrollView 터치 스크롤과 자식 캡처
- ScrollView는 패널에 붙을 때 contentContainer에 감지 콜백(`OnPointerCapture`, BubbleUp)을 등록한다.
- 자식이 `CapturePointer`를 하면 `PointerCaptureEvent`가 contentContainer까지 올라온다. 그러면 ScrollView가 **그 자식에 자기 이동/떼기 콜백을 추가로 등록**한다(`m_CapturedTarget`).
- 이후 이동하면 스크롤하고, `contentContainer.CapturePointer`로 **캡처를 다시 가져간다.**
- 따라서 "캡처하면 스크롤이 멈춘다"는 성립하지 않는다.
- 엔진의 스크롤 거부 신호 `isHandledByDraggable`은 setter가 public이 아니다.
- 대응: ESlot이 집혔거나 드래그 중이면, TrickleDown 핸들러(엔진 콜백보다 먼저 실행)에서 `StopImmediatePropagation()`한다.
- 등록 단계: PointerDown/Up은 contentContainer TrickleDown, Cancel/Capture/CaptureOut은 BubbleUp, PointerMove는 상위 컨테이너 BubbleUp이다.

### 9.2 ChangeEvent는 대기열로 간다
- UI Toolkit은 이벤트를 처리하는 중에 발생한 이벤트(예: `toggle.value = x`의 ChangeEvent)를 **즉시 실행하지 않고 대기열에 넣는다.**
- 그래서 "동기화 중" 플래그로 연쇄 반응을 막는 방식은 실패한다. 플래그가 풀린 뒤에 도착하기 때문이다.
- **코드로 값을 맞출 때는 `SetValueWithoutNotify`를 쓴다.** 콜백을 등록하기 전의 초기값도 마찬가지다.

### 9.3 Device Simulator의 중복 PointerDown
- 같은 터치(id)가 정지 상태에서 다시 움직이기 시작할 때 PointerUp 없이 PointerDown이 다시 온다.
- 원인이 Simulator, Input System, InputForUI 중 어디인지는 **미확인**이다. 실기기 재현 여부도 미확인이다.
- 대응: 이미 눌린 포인터의 Down은 무시한다(트래커·툴팁).

### 9.4 레이아웃: 긴 스크롤 내용이 형제 요소를 누르는 문제
- Yoga는 공간이 모자라면 원래 크기에 **비례해** 줄인다. 가상화 목록처럼 내부 높이가 큰(행 수 × 높이) 스크롤이 `flex-basis: auto`이면, 형제 요소(툴바·필터 등)가 몇 px로 납작해진다.
- 대응: `.e-scroll { flex-grow: 1; flex-shrink: 1; flex-basis: 0; min-height: 0; }`(드롭다운 목록은 예외). 고정 줄은 `flex-shrink: 0`.

---

## 10. 설정값(UITKConfig)

| 필드 | 기본값 | 설명 |
|---|---|---|
| theme | UITKDefault.tss | 두 패널의 테마 |
| referenceResolution | 1280×720 | 정수배율 기준 |
| osFontNames | Malgun Gothic, Apple SD Gothic Neo, Noto Sans CJK KR, Noto Sans KR | OS 폰트 후보 |
| longPressTime | 0.5 | 롱프레스(초) |
| doubleClickTime | 0.3 | 더블클릭 간격 |
| liftTime | 0.3 | 터치 집기 |
| dragThreshold | 8 | 드래그 판정 거리(패널 단위) |
| snapDistance | 12 | 창 스냅 거리 |
| portraitMaxWindows | 2 | 세로 모드 팝업 최대 개수(0 = 제한 없음) |
| windowCascadeStep | 24 | 겹침 정리의 계단 간격 |
| tooltipHoverDelay | 0.3 | PC 호버 툴팁 지연 |
| toastDuration / toastMax | 2 / 3 | 토스트 |
| worldSortByScreenY | true | 이름표 앞뒤 정렬 |

진단 로그(기본 꺼짐, `Logs/Editor.log`에 기록):
- `CommonHandlerManipulator.debugLog`: 입력 제스처, 드래그 앤 드롭
- `WindowLayoutService.debugLog`: 방향 전환, 위치 로드·저장, 배치

---

## 11. 샘플

- 생성: 처음 컴파일될 때 `Settings/UITKConfig.asset`과 `Samples/UITKSample.unity`를 자동으로 만든다. 메뉴 **Tools → UITK → Create Config And Sample Scene / Open Sample Scene**.
- 아이콘·캐릭터는 코드로 만든 16×16 도트 텍스처다(Point 필터). 이름과 데이터는 임의다.

| 화면 | 쓰인 요소 |
|---|---|
| 스킬 창 | ETabView(점 배지), EScrollView 섹션별 2열 카드, ESlot(더블클릭/우클릭 사용 → 쿨다운, 퀵슬롯으로 드래그), 레벨업 버튼, 커스텀 툴팁, EDialog 도움말 |
| 인벤토리 | ETabView(숫자 배지), EGridView 300칸, 칸 교환, 등급·잠금, 우클릭/더블클릭 사용, 밖에 놓으면 버리기 확인, 아이템 툴팁(Tap 모드), 정렬, 제목줄 −/+ |
| 퀘스트 + 정보 | 필터 Toggle(전체 ↔ 개별), EListView 215행(그룹 접기), ETextField 검색, 정보 창(EProgressBar, 보상 ESlot, EDropdown 난이도, 포기 EDialog) |
| 설정(O) | ESlider(5 단위, 휠), EDropdown, Toggle(이름표 표시), RadioButtonGroup, Foldout, IntegerField, 다이얼로그/토스트 테스트, **위치 초기화** |
| HUD | HP/MP/EXP EProgressBar, 미니맵(e-snap-target), 퀵슬롯 10칸(1~0 키, 스킬·소비만 받음, 밖에 놓으면 제거), EAdaptive 메뉴(가로: 오른쪽 세로줄 / 세로: 아래 한 줄), 채팅(EListView + ETextField) |
| 월드 | 돌아다니는 캐릭터 + ENameplate |

- 처음 배치: 스킬 창 (8, 64) → 그 오른쪽에 인벤토리 → 그 오른쪽에 퀘스트 → 그 오른쪽에 정보 창(**붙은 관계**).
- 단축키: I 인벤토리, K 스킬, Q 퀘스트, O 설정, F1 도움말, 1~0 퀵슬롯, Esc 닫기.

---

## 12. 테스트 / 검증

- **EditMode 테스트 52개**(Test Runner)
  - AdaptiveMath: 정수배율, 방향, Safe Area
  - SnapSolver: 창·벽 스냅, 먼 거리 무시, clamp
  - VirtualRange: 열 수, 행 수, 보이는 범위
  - PointerGestureTracker: 클릭, 더블클릭, 롱프레스, 우클릭, 마우스/터치 드래그, 집기, 중복 Down, 포인터 독점, 집은 뒤 뗌 = 클릭 아님
  - WindowLayoutMath: 벽 고정, 왕복, 창 관계, fallback, 겹침 정리, HUD 회피, 계단식
- **수동 확인**
  - Game 뷰 1280×720 / 1920×1080 / 2560×1440 정수배율
  - 9:16 세로 전환
  - Device Simulator 터치(스크롤 / 집기·드래그 / 툴팁)
  - 벽 고정 상태에서 화면 크기 변경
  - 가로↔세로 왕복

---

## 13. 알려진 제한 / 남은 작업

- 체크박스(엔진 Toggle)는 기본 테마 모양 그대로다. 계획했던 USS 스킨은 미작성이다.
- EListView는 세로 방향만 지원한다.
- EScrollView 스냅: 손가락을 스크롤뷰 밖에서 떼고 캡처도 밖이면 "누르는 중" 표시가 남을 수 있다(스냅 사용 시 보완 필요).
- Simulator 중복 PointerDown의 원인과 실기기 재현 여부는 미확인이다(§9.3).
- 한글 IME 조합 중 Enter 처리(ETextField)는 따로 처리하지 않았다.
- 탭 넘침(가로 스크롤), 이름표 겹침 처리, 창 크기 조절은 하지 않기로 결정했다.

---

## 14. 결정·변경 이력

| 항목 | 처음 계획 | 최종 | 이유 |
|---|---|---|---|
| 배포 경로 | Assets/UITK 또는 UPM | `Assets/Scripts/UITK` | 받는 사람도 같은 경로에서 로컬로 자유롭게 수정 |
| EButton 눌림 | 크기 축소 | 색만 어둡게 | 도트가 뭉개짐 |
| 기준 해상도 | — | 1280×720 정수배율 | 도트 정배율(1080p = 1배 인지) |
| EImage, EProgressBar | Image / ProgressBar 상속 | VisualElement에서 직접 그림 | 엔진 쪽은 fill과 정수 폭 불가 |
| 키 바인딩 | 기능 이름 + 재설정 | 키 ↔ 버튼 직접 연결 | 사이드 기능, 최소화 |
| 창 열기 API | UIManager.Open | 범위 밖 | 게임 쪽 책임 |
| 툴팁 터치 | 롱프레스 표시 | Release / Tap 모드 + 화면 누르면 닫힘 | 집기·드래그와 겹침 |
| 스크롤 중 드래그 | "캡처하면 스크롤 멈춤"(미검증 가정) | 집기/드래그 중 이동 전파 차단 | 엔진이 캡처한 자식에 콜백을 붙임(§9.1) |
| 중복 Down | 고려 안 함 | 무시 | 시뮬레이터 입력(§9.3) |
| 드롭 판정 | Cleanup 후 판정(NullReference) | 출발 칸을 따로 보관해 판정 | 버그 수정 |
| 스크롤 레이아웃 | flex-basis auto | flex-basis 0 | 형제 요소가 눌림(§9.4) |
| 필터 Toggle 동기화 | 플래그 | SetValueWithoutNotify | ChangeEvent 대기열(§9.2) |
| 창 위치 | left/top 좌표 하나, clamp가 위치를 덮어씀 | 원하는 위치 / 보이는 위치 분리 + 벽 고정 + 창 관계 + 방향별 저장 + 세로 2개 제한 | 반응형 UX |
| 관계 창의 상대가 없을 때 | 지금 자리 유지 | 붙였을 때의 화면 위치(fallback) | 다른 방향에서 정해진 자리가 남는 버그 |
| 처음 가는 방향 | 기본 위치 | 반대 방향 위치에서 시작 | 가로 배치와 무관하게 튀는 문제 |
