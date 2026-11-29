# Banne — UITK (MMORPG용 UI Toolkit 확장)

Unity UI Toolkit만으로는 만들기 어려운 MMORPG UI 기능을 모은 확장 에셋입니다.
엔진 요소를 상속하거나 새로 만든 **요소(Element)** 와, 레이어·적응형·스케일·창 배치를 관리하는 **UIManager** 로 구성됩니다.

> 상세 설계·엔진 동작 노트·결정 이력은 [`Assets/Scripts/UITK/SPEC.md`](Assets/Scripts/UITK/SPEC.md)를 참고하세요.

## 환경

| 항목 | 버전 |
|---|---|
| Unity | 6000.6.11f1 |
| 렌더 파이프라인 | URP 2D |
| 입력 | Input System 1.20.1 (Input System 전용) |
| 테스트 | Test Framework 1.8 |

## 주요 기능

- **크로스플랫폼 입력** — 키보드, 마우스(좌/우/휠), 터치. 클릭·더블클릭·우클릭·롱프레스·호버를 하나의 `CommonHandler`로 처리
- **가로/세로 적응형 UI** — 화면 비율에 따라 `.landscape` / `.portrait` 클래스 전환, 필요하면 UXML 자체를 교체(`EAdaptive`)
- **레이어** — World(이름표·체력바) / HUD / Popup(인벤토리·스킬 창) / System(확인·경고) / Overlay(툴팁·드래그 고스트·토스트)
- **창 드래그 + 스냅** — 다른 창·화면 가장자리·HUD에 "탁" 붙고, 붙인 관계와 위치를 가로/세로별로 저장
- **도트(픽셀아트) 전제** — 정수배율(기준 1280×720), 정수 픽셀 위치, 크기 애니메이션 없음
- **PanelRenderer 기반** — UIDocument 대신 PanelRenderer 사용, PanelSettings는 런타임 생성

> 창을 "여는" API(`UIManager.Open<T>()` 등)는 범위 밖입니다. 게임 코드가 담당합니다.

## 폴더 구조

```
Assets/Scripts/UITK/
  Element/      EButton, EImage, EScrollView, EListView/EGridView, ESlider, ETextField,
                EDropdown, ETabView/ETab, EProgressBar, ESlot, EWindow, EDialog,
                ETooltip, EToast, ENameplate, EAdaptive, CommonHandler
    Styles/     요소별 USS
  Manager/      UIManager, UITKConfig, Adaptive, SnapSolver, WindowLayout,
                WindowPositionStore, Services(DragDrop/Tooltip/Toast), WorldUIManager, KeyBoard
  Themes/       UITKDefault.tss (요소 USS를 모두 @import)
  Settings/     UITKConfig.asset (자동 생성)
  Editor/       UITKSetup (설정 에셋·샘플 씬 생성)
  Samples/      UITKSample.unity, Scripts/, UXML/
  Tests/Editor/ EditMode 테스트
```

| 어셈블리 | 역할 |
|---|---|
| `UITK.Runtime` | 런타임(Element + Manager), Input System 참조 |
| `UITK.Editor` | 설정·샘플 씬 생성 도구 |
| `UITK.Samples` | 샘플 화면 |
| `UITK.Tests` | EditMode 테스트 |

## 요소 한눈에 보기

| 요소 | 기반 | 요약 |
|---|---|---|
| EButton | Button | `handler`, `Click()`, `icon`. 눌림은 색만 어둡게 |
| EImage | VisualElement | fill(가로/세로/원형 360), 쿨다운 덮개, 비율 유지 |
| EScrollView | ScrollView | 터치 관성/탄성, 중첩 스크롤 전달, Item/Page 스냅 |
| EListView / EGridView | EScrollView | 가상화 목록 / 격자(열 수 자동) |
| ESlider | Slider | 넓은 터치 영역, 휠 조절, step 스냅 |
| ETextField | TextField | Enter → `onSubmit`, 비우고 포커스 유지 |
| EDropdown | VisualElement | Overlay에 목록 표시, 공간 부족 시 위로 |
| EProgressBar | VisualElement | 부드러운 추종, 정수 픽셀 폭, 라벨 포맷 |
| ETabView / ETab | TabView / Tab | 빨간 점·숫자 배지 |
| EWindow | VisualElement | 드래그·스냅·위치 저장·Esc 닫기 |
| EDialog | VisualElement | `Show` / `Alert`, 딤 + 입력 차단, 쌓임 |
| ETooltip | 서비스 | PC 호버, 터치 Release/Tap 모드 |
| EToast | VisualElement | 상단 중앙, 2초, 최대 3개 |
| ESlot | VisualElement | 아이콘·개수·쿨다운·잠금·등급·단축키, 드래그 앤 드롭 |
| ENameplate | VisualElement | 이름 + 체력바(2D 직교 카메라) |
| EAdaptive | VisualElement | 가로/세로 UXML 자동 교체 |

## 사용 예시

```csharp
// 입력 핸들러
button.handler = new CommonHandler(onClick: () => Buy(id, count), onRightClick: ShowInfo);

// 창 정의
[UxmlElement] public partial class InventoryWindow : EWindow {
    protected override void OnBind() {
        this.Q<EButton>("close").handler = new CommonHandler(onClick: Close);
    }
}

// 드래그 앤 드롭 (UI는 "A칸 → B칸"만 알리고, 실제 이동은 게임 코드)
slot.dragData = item;
slot.draggable = true; slot.acceptDrop = true;
slot.canDrop = from => from.dragData is Potion;
slot.onDrop  = from => Server.MoveItem(from.dragData, slot.index);

// 툴팁 / 다이얼로그 / 토스트
ETooltip.Register(slot, () => BuildItemTooltip(slot.dragData), TooltipTouchMode.Tap);
EDialog.Show("버리시겠습니까?", ok: Discard);
EToast.Show("저장되었습니다");

// 키 바인딩
KeyBoard.Bind(Key.I, inventoryButton);

// 월드 이름표
var plate = UIManager.Instance.world.Register(target, new Vector3(0, 2f, 0), "이름");
plate.health = 0.7f;
```

## 샘플 실행

1. 프로젝트를 Unity 6000.6.11f1로 엽니다.
2. 처음 컴파일될 때 `Settings/UITKConfig.asset`과 `Samples/UITKSample.unity`가 자동 생성됩니다.
   (수동: 메뉴 **Tools → UITK → Create Config And Sample Scene / Open Sample Scene**)
3. 샘플 씬을 열고 Play.

| 단축키 | 동작 |
|---|---|
| I / K / Q / O | 인벤토리 / 스킬 / 퀘스트 / 설정 |
| F1 | 도움말 |
| 1 ~ 0 | 퀵슬롯 |
| Esc | 맨 앞 창부터 닫기 |

샘플에는 스킬 창, 인벤토리(300칸 가상 격자), 퀘스트 목록 + 정보 창, 설정, HUD(HP/MP/EXP·미니맵·퀵슬롯·채팅), 돌아다니는 캐릭터 이름표가 들어 있습니다.

## 설정 (UITKConfig)

| 필드 | 기본값 | 설명 |
|---|---|---|
| referenceResolution | 1280×720 | 정수배율 기준 |
| longPressTime | 0.5 | 롱프레스(초) |
| doubleClickTime | 0.3 | 더블클릭 간격 |
| liftTime | 0.3 | 터치 집기 |
| dragThreshold | 8 | 드래그 판정 거리 |
| snapDistance | 12 | 창 스냅 거리 |
| portraitMaxWindows | 2 | 세로 모드 팝업 최대 개수 |
| tooltipHoverDelay | 0.3 | PC 호버 툴팁 지연 |
| toastDuration / toastMax | 2 / 3 | 토스트 |

## 테스트

Test Runner의 EditMode 테스트 52개 — AdaptiveMath, SnapSolver, VirtualRange, PointerGestureTracker, WindowLayoutMath.

## 알려진 제한

- 체크박스(Toggle) USS 스킨 미작성
- EListView는 세로 방향만 지원
- 한글 IME 조합 중 Enter 처리 미구현
- 탭 넘침, 이름표 겹침, 창 크기 조절은 지원하지 않음(결정)
