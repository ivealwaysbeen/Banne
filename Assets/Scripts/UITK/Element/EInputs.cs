using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Manager;

namespace UITK.Element
{
    /// <summary>
    /// 슬라이더. 넓은 터치 영역(USS), PC 마우스 휠 조절, step 단위 스냅.
    /// </summary>
    [UxmlElement]
    public partial class ESlider : Slider
    {
        public new const string ussClassName = "e-slider";

        public ESlider() : this(null) { }

        public ESlider(string label, float start = 0, float end = 100) : base(label, start, end)
        {
            AddToClassList(ussClassName);
            RegisterCallback<WheelEvent>(OnWheel);
        }

        /// <summary>값 단위. 0이면 연속.</summary>
        [UxmlAttribute] public float step { get; set; } = 1f;

        /// <summary>휠 한 칸에 움직일 step 수.</summary>
        [UxmlAttribute] public int wheelSteps { get; set; } = 1;

        public override void SetValueWithoutNotify(float newValue)
        {
            base.SetValueWithoutNotify(Snap(newValue));
        }

        float Snap(float v)
        {
            if (step <= 0f) return v;
            float lo = Mathf.Min(lowValue, highValue);
            return lo + Mathf.Round((v - lo) / step) * step;
        }

        void OnWheel(WheelEvent evt)
        {
            if (!enabledInHierarchy) return;
            float unit = step > 0f ? step : Mathf.Abs(highValue - lowValue) / 20f;
            float dir = evt.delta.y < 0 ? 1f : -1f;
            if (highValue < lowValue) dir = -dir;
            value = Mathf.Clamp(value + dir * unit * Mathf.Max(1, wheelSteps), Mathf.Min(lowValue, highValue), Mathf.Max(lowValue, highValue));
            evt.StopPropagation(); // 부모 스크롤이 같이 움직이지 않게
        }
    }

    /// <summary>
    /// 입력칸. Enter를 누르면 onSubmit(값)을 호출하고 내용을 비운 뒤 포커스를 유지한다(채팅).
    /// </summary>
    [UxmlElement]
    public partial class ETextField : TextField
    {
        public new const string ussClassName = "e-textfield";

        int m_LastSubmitFrame = -1;

        /// <summary>Enter로 보낸 문자열.</summary>
        public Action<string> onSubmit;

        public ETextField() : this(null) { }

        public ETextField(string label) : base(label)
        {
            AddToClassList(ussClassName);
            RegisterCallback<KeyDownEvent>(OnKeyDown, TrickleDown.TrickleDown);
            RegisterCallback<NavigationSubmitEvent>(OnNavigationSubmit, TrickleDown.TrickleDown);
        }

        /// <summary>보낸 뒤 내용을 비울지.</summary>
        [UxmlAttribute] public bool clearOnSubmit { get; set; } = true;
        /// <summary>빈 문자열은 보내지 않음.</summary>
        [UxmlAttribute] public bool ignoreEmpty { get; set; } = true;

        void OnKeyDown(KeyDownEvent evt)
        {
            if (multiline) return;
            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
            Submit();
            evt.StopPropagation();
        }

        void OnNavigationSubmit(NavigationSubmitEvent evt)
        {
            if (multiline) return;
            Submit();
            evt.StopPropagation();
        }

        /// <summary>코드로 보내기.</summary>
        public void Submit()
        {
            if (m_LastSubmitFrame == Time.frameCount) return; // KeyDown과 NavigationSubmit 중복 방지
            m_LastSubmitFrame = Time.frameCount;
            string v = value;
            if (ignoreEmpty && string.IsNullOrWhiteSpace(v)) return;
            onSubmit?.Invoke(v);
            if (clearOnSubmit) value = string.Empty;
            schedule.Execute(() => Focus());
        }
    }

    /// <summary>
    /// 드롭다운. 목록을 Overlay 레이어에 띄워 USS로 자유롭게 꾸밀 수 있고, 긴 목록은 스크롤, 터치 친화 크기.
    /// <code>dropdown.choices = new List&lt;string&gt;{"한국어","English"}; dropdown.onChanged = i => SetLanguage(i);</code>
    /// </summary>
    [UxmlElement]
    public partial class EDropdown : VisualElement
    {
        public const string ussClassName = "e-dropdown";
        public const string labelUssClassName = "e-dropdown__label";
        public const string fieldUssClassName = "e-dropdown__field";
        public const string valueUssClassName = "e-dropdown__value";
        public const string arrowUssClassName = "e-dropdown__arrow";
        public const string blockerUssClassName = "e-dropdown-blocker";
        public const string menuUssClassName = "e-dropdown-menu";
        public const string optionUssClassName = "e-dropdown-menu__option";
        public const string selectedOptionUssClassName = "e-dropdown-menu__option--selected";
        public const string openUssClassName = "e-dropdown--open";

        static EDropdown s_Open;

        readonly Label m_Label;
        readonly EButton m_Field;
        readonly Label m_Value;
        List<string> m_Choices = new List<string>();
        int m_Index = -1;
        VisualElement m_Blocker;

        public Action<int> onChanged;

        public EDropdown()
        {
            AddToClassList(ussClassName);
            m_Label = new Label();
            m_Label.AddToClassList(labelUssClassName);
            m_Label.style.display = DisplayStyle.None;
            m_Field = new EButton();
            m_Field.AddToClassList(fieldUssClassName);
            m_Value = new Label { pickingMode = PickingMode.Ignore };
            m_Value.AddToClassList(valueUssClassName);
            var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
            arrow.AddToClassList(arrowUssClassName);
            m_Field.Add(m_Value);
            m_Field.Add(arrow);
            m_Field.handler = new CommonHandler(onClick: ToggleMenu);
            Add(m_Label);
            Add(m_Field);
            RegisterCallback<DetachFromPanelEvent>(_ => CloseMenu());
        }

        [UxmlAttribute]
        public string label
        {
            get => m_Label.text;
            set { m_Label.text = value; m_Label.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex; }
        }

        [UxmlAttribute]
        public List<string> choices
        {
            get => m_Choices;
            set { m_Choices = value ?? new List<string>(); index = Mathf.Clamp(m_Index, -1, m_Choices.Count - 1); UpdateText(); }
        }

        [UxmlAttribute]
        public int index
        {
            get => m_Index;
            set
            {
                int v = m_Choices.Count == 0 ? -1 : Mathf.Clamp(value, 0, m_Choices.Count - 1);
                if (v == m_Index) { UpdateText(); return; }
                m_Index = v;
                UpdateText();
            }
        }

        public string value => m_Index >= 0 && m_Index < m_Choices.Count ? m_Choices[m_Index] : string.Empty;

        /// <summary>최대 목록 높이(넘으면 스크롤).</summary>
        [UxmlAttribute] public float maxMenuHeight { get; set; } = 160f;

        public bool isOpen => m_Blocker != null && m_Blocker.parent != null;

        void UpdateText() => m_Value.text = value;

        void ToggleMenu()
        {
            if (isOpen) CloseMenu(); else OpenMenu();
        }

        /// <summary>열려 있는 드롭다운을 닫는다(Esc). 닫았으면 true.</summary>
        public static bool CloseOpen()
        {
            if (s_Open == null || !s_Open.isOpen) return false;
            s_Open.CloseMenu();
            return true;
        }

        void OpenMenu()
        {
            var mgr = UIManager.Instance;
            if (mgr == null || !mgr.isReady || m_Choices.Count == 0) return;
            if (s_Open != null && s_Open != this) s_Open.CloseMenu();
            s_Open = this;

            var overlay = mgr.GetLayer(UILayer.Overlay);
            m_Blocker = new VisualElement();
            m_Blocker.AddToClassList(blockerUssClassName);
            UIManager.StretchFull(m_Blocker);
            m_Blocker.RegisterCallback<PointerDownEvent>(evt => { if (evt.target == m_Blocker) CloseMenu(); });

            var menu = new EScrollView();
            menu.AddToClassList(menuUssClassName);
            menu.style.position = Position.Absolute;
            var anchor = overlay.WorldToLocal(m_Field.worldBound);
            menu.style.left = Mathf.Round(anchor.x);
            menu.style.width = Mathf.Round(anchor.width);
            menu.style.maxHeight = maxMenuHeight;
            float spaceBelow = overlay.contentRect.height - anchor.yMax;
            if (spaceBelow >= Mathf.Min(maxMenuHeight, m_Choices.Count * 24f) || spaceBelow > anchor.yMin)
                menu.style.top = Mathf.Round(anchor.yMax);
            else
                menu.style.bottom = Mathf.Round(overlay.contentRect.height - anchor.yMin);

            for (int i = 0; i < m_Choices.Count; i++)
            {
                int idx = i;
                var option = new EButton(m_Choices[i]);
                option.AddToClassList(optionUssClassName);
                option.EnableInClassList(selectedOptionUssClassName, i == m_Index);
                option.handler = new CommonHandler(onClick: () => Select(idx));
                menu.Add(option);
            }
            m_Blocker.Add(menu);
            overlay.Add(m_Blocker);
            AddToClassList(openUssClassName);
        }

        void Select(int i)
        {
            bool changed = i != m_Index;
            index = i;
            CloseMenu();
            if (changed) onChanged?.Invoke(m_Index);
        }

        public void CloseMenu()
        {
            m_Blocker?.RemoveFromHierarchy();
            m_Blocker = null;
            RemoveFromClassList(openUssClassName);
            if (s_Open == this) s_Open = null;
        }
    }

    /// <summary>탭 뷰. ETab의 알림 배지를 지원한다(엔진 TabView 기반).</summary>
    [UxmlElement]
    public partial class ETabView : TabView
    {
        public new const string ussClassName = "e-tabview";

        public ETabView() { AddToClassList(ussClassName); }

        public ETab GetETab(int index) => GetTab(index) as ETab;
    }

    /// <summary>알림 배지(점 또는 숫자)가 붙는 탭.</summary>
    [UxmlElement]
    public partial class ETab : Tab
    {
        public new const string ussClassName = "e-tab";
        public const string badgeUssClassName = "e-tab__badge";
        public const string badgeDotUssClassName = "e-tab__badge--dot";

        readonly Label m_Badge;
        bool m_ShowDot;
        int m_Count;

        public ETab() : this(null) { }

        public ETab(string label) : base(label)
        {
            AddToClassList(ussClassName);
            m_Badge = new Label { pickingMode = PickingMode.Ignore };
            m_Badge.AddToClassList(badgeUssClassName);
            tabHeader.Add(m_Badge);
            UpdateBadge();
        }

        /// <summary>빨간 점 표시.</summary>
        [UxmlAttribute] public bool showDot { get => m_ShowDot; set { m_ShowDot = value; UpdateBadge(); } }

        /// <summary>숫자 배지(0이면 숨김, 점보다 우선).</summary>
        [UxmlAttribute] public int badgeCount { get => m_Count; set { m_Count = value; UpdateBadge(); } }

        void UpdateBadge()
        {
            bool count = m_Count > 0;
            m_Badge.text = count ? (m_Count > 99 ? "99+" : m_Count.ToString()) : string.Empty;
            m_Badge.EnableInClassList(badgeDotUssClassName, !count && m_ShowDot);
            m_Badge.style.display = count || m_ShowDot ? DisplayStyle.Flex : DisplayStyle.None;
        }
    }

    /// <summary>
    /// 머리 위 이름표(World UI). 이름 + 체력바. WorldUIManager.Register로 만들고 풀에서 재사용한다.
    /// </summary>
    [UxmlElement]
    public partial class ENameplate : VisualElement
    {
        public const string ussClassName = "e-nameplate";
        public const string nameUssClassName = "e-nameplate__name";
        public const string barUssClassName = "e-nameplate__bar";

        readonly Label m_Name;
        readonly EProgressBar m_Bar;

        public ENameplate()
        {
            AddToClassList(ussClassName);
            pickingMode = PickingMode.Ignore;
            usageHints = UsageHints.DynamicTransform;
            style.position = Position.Absolute;
            style.left = 0;
            style.top = 0;
            m_Name = new Label { pickingMode = PickingMode.Ignore };
            m_Name.AddToClassList(nameUssClassName);
            m_Bar = new EProgressBar { pickingMode = PickingMode.Ignore, showLabel = false, highValue = 1f };
            m_Bar.AddToClassList(barUssClassName);
            Add(m_Name);
            Add(m_Bar);
        }

        [UxmlAttribute] public string displayName { get => m_Name.text; set => m_Name.text = value; }

        public EProgressBar bar => m_Bar;

        /// <summary>체력 비율(0~1).</summary>
        public float health { get => m_Bar.value; set => m_Bar.value = value; }

        public bool showBar
        {
            get => m_Bar.style.display != DisplayStyle.None;
            set => m_Bar.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        }

        internal void SetVisible(bool visible)
        {
            var v = visible ? Visibility.Visible : Visibility.Hidden;
            if (style.visibility != v) style.visibility = v;
        }

        internal void ResetState()
        {
            m_Bar.SetValueImmediate(1f);
            showBar = true;
            ClearClassList();
            AddToClassList(ussClassName);
            style.visibility = Visibility.Hidden; // 첫 위치 계산 전까지 숨김
        }
    }

    /// <summary>
    /// 가로/세로 모드별 UXML 교체 컨테이너. 평소에는 USS(.landscape/.portrait)로 충분하고,
    /// 구조가 크게 다른 화면만 이걸로 바꿔 끼운다. 교체 후 onRebuilt에서 버튼 연결을 다시 한다.
    /// </summary>
    [UxmlElement]
    public partial class EAdaptive : VisualElement
    {
        public const string ussClassName = "e-adaptive";

        VisualTreeAsset m_Landscape;
        VisualTreeAsset m_Portrait;
        VisualTreeAsset m_Current;

        /// <summary>교체 직후 호출(새 트리의 루트 = this).</summary>
        public Action<EAdaptive, ScreenOrientationMode> onRebuilt;

        public EAdaptive()
        {
            AddToClassList(ussClassName);
            pickingMode = PickingMode.Ignore;
            RegisterCallback<AttachToPanelEvent>(_ => { UIManager.OrientationChanged += OnOrientation; Apply(); });
            RegisterCallback<DetachFromPanelEvent>(_ => UIManager.OrientationChanged -= OnOrientation);
        }

        [UxmlAttribute] public VisualTreeAsset landscapeTree { get => m_Landscape; set { m_Landscape = value; Apply(); } }
        [UxmlAttribute] public VisualTreeAsset portraitTree { get => m_Portrait; set { m_Portrait = value; Apply(); } }

        void OnOrientation(ScreenOrientationMode _) => Apply();

        /// <summary>현재 방향에 맞는 트리로 교체(같으면 그대로).</summary>
        public void Apply()
        {
            var mode = UIManager.Instance != null ? UIManager.Instance.orientation : ScreenOrientationMode.Landscape;
            var tree = mode == ScreenOrientationMode.Portrait && m_Portrait != null ? m_Portrait : m_Landscape;
            if (tree == m_Current) return;
            m_Current = tree;
            Clear();
            tree?.CloneTree(this);
            onRebuilt?.Invoke(this, mode);
        }
    }
}
