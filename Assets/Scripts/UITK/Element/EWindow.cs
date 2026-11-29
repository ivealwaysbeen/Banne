using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Manager;

namespace UITK.Element
{
    public enum WindowCloseMode
    {
        /// <summary>숨겨 두고 재사용(상태 유지). 기본.</summary>
        Hide,
        /// <summary>닫으면 계층에서 제거.</summary>
        Destroy,
    }

    /// <summary>
    /// 팝업 창. 제목줄 드래그, 다른 창/화면 가장자리/HUD(e-snap-target)에 스냅(위치만 정렬),
    /// 누르면 맨 앞, 화면 밖 이탈 방지, 위치 기억(창 ID + 가로/세로별), Esc로 닫기.
    /// 기능 코드는 상속한 창 클래스에 작성한다.
    /// <code>
    /// [UxmlElement] public partial class InventoryWindow : EWindow {
    ///     protected override void OnBind() { this.Q&lt;EButton&gt;("close").handler = new CommonHandler(onClick: Close); }
    /// }
    /// </code>
    /// UXML의 자식은 생성자 이후에 붙으므로 Q&lt;&gt;()는 OnBind()에서 한다.
    /// </summary>
    [UxmlElement]
    public partial class EWindow : VisualElement
    {
        public const string ussClassName = "e-window";
        public const string headerUssClassName = "e-window__header";
        public const string titleUssClassName = "e-window__title";
        public const string headerExtraUssClassName = "e-window__header-extra";
        public const string closeUssClassName = "e-window__close";
        public const string contentUssClassName = "e-window__content";
        public const string draggingUssClassName = "e-window--dragging";
        public const string snapTargetUssClassName = "e-snap-target";

        readonly VisualElement m_Header;
        readonly Label m_Title;
        readonly VisualElement m_HeaderExtra;
        readonly EButton m_Close;
        readonly VisualElement m_Content;

        bool m_Bound;
        bool m_Shown;
        bool m_Dragging;
        int m_DragPointer = -1;
        Vector2 m_DragOffset;
        bool m_Placed;
        bool m_PlacementLoaded;
        WindowPlacement m_Placement;
        WindowPlacement m_DefaultPlacement = WindowPlacement.Center;
        string m_WindowId;
        static readonly List<Rect> s_Targets = new List<Rect>();

        public event Action shown;
        public event Action hidden;

        public EWindow()
        {
            AddToClassList(ussClassName);
            style.position = Position.Absolute;

            m_Header = new VisualElement { name = "header" };
            m_Header.AddToClassList(headerUssClassName);
            m_Title = new Label { name = "title", pickingMode = PickingMode.Ignore };
            m_Title.AddToClassList(titleUssClassName);
            m_HeaderExtra = new VisualElement { name = "header-extra" };
            m_HeaderExtra.AddToClassList(headerExtraUssClassName);
            m_Close = new EButton("×") { name = "close" };
            m_Close.AddToClassList(closeUssClassName);
            m_Close.handler = new CommonHandler(onClick: Close);
            m_Header.Add(m_Title);
            m_Header.Add(m_HeaderExtra);
            m_Header.Add(m_Close);

            m_Content = new VisualElement { name = "content" };
            m_Content.AddToClassList(contentUssClassName);

            hierarchy.Add(m_Header);
            hierarchy.Add(m_Content);

            m_Header.RegisterCallback<PointerDownEvent>(OnHeaderDown);
            m_Header.RegisterCallback<PointerMoveEvent>(OnHeaderMove);
            m_Header.RegisterCallback<PointerUpEvent>(OnHeaderUp);
            m_Header.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag(false));
            RegisterCallback<PointerDownEvent>(_ => BringToFront(), TrickleDown.TrickleDown);
            RegisterCallback<AttachToPanelEvent>(OnAttach);
            RegisterCallback<DetachFromPanelEvent>(OnDetach);
            RegisterCallback<GeometryChangedEvent>(OnGeometryChanged);
        }

        public override VisualElement contentContainer => m_Content;
        public VisualElement header => m_Header;
        /// <summary>제목줄의 추가 버튼 영역(최소화, 도움말 등).</summary>
        public VisualElement headerExtra => m_HeaderExtra;
        public EButton closeButton => m_Close;
        public bool isShown => m_Shown && panel != null;

        [UxmlAttribute]
        public string title { get => m_Title.text; set => m_Title.text = value; }

        /// <summary>위치 저장 키. 비우면 클래스 이름.</summary>
        [UxmlAttribute]
        public string windowId { get => string.IsNullOrEmpty(m_WindowId) ? GetType().Name : m_WindowId; set => m_WindowId = value; }

        [UxmlAttribute]
        public bool closable
        {
            get => m_Close.style.display != DisplayStyle.None;
            set => m_Close.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        }

        [UxmlAttribute] public bool snappable { get; set; } = true;
        [UxmlAttribute] public bool rememberPosition { get; set; } = true;
        [UxmlAttribute] public WindowCloseMode closeMode { get; set; } = WindowCloseMode.Hide;

        /// <summary>저장된 위치가 없을 때의 원하는 위치. 기본은 화면 가운데.
        /// 예) WindowPlacement.At(new Vector2(8, 64)), WindowPlacement.AttachedTo("SkillWindow", AttachSide.Right)</summary>
        public WindowPlacement defaultPlacement
        {
            get => m_DefaultPlacement;
            set { m_DefaultPlacement = value.valid ? value : WindowPlacement.Center; m_PlacementLoaded = false; }
        }

        /// <summary>저장된 위치가 없을 때의 왼쪽 위 좌표(간편 설정).</summary>
        public Vector2 defaultPosition { set => defaultPlacement = WindowPlacement.At(value); }

        /// <summary>현재 방향의 원하는 위치(사용자가 놓은 위치). 화면 변화로는 바뀌지 않는다.</summary>
        public WindowPlacement placement
        {
            get
            {
                if (!m_PlacementLoaded)
                {
                    m_PlacementLoaded = true;
                    var store = UIManager.Instance != null ? UIManager.Instance.windowPositionStore : null;
                    // 현재 방향 저장 위치 → 없으면 반대 방향 저장 위치(출발점, 저장하지 않음) → 없으면 기본 위치
                    string source = "default";
                    if (rememberPosition && store != null && store.TryLoad(PositionKey, out m_Placement)) source = "saved";
                    else if (rememberPosition && store != null && store.TryLoad(OtherPositionKey, out m_Placement)) source = "other-orientation";
                    else m_Placement = m_DefaultPlacement;
                    WindowLayoutService.Log("load " + windowId + " key=" + PositionKey + " " + source + " " + m_Placement);
                }
                return m_Placement;
            }
        }

        internal bool isDragging => m_Dragging;
        internal bool isPlaced => m_Placed;

        internal void ReloadPlacement() => m_PlacementLoaded = false;

        internal void SetPlacement(WindowPlacement p, bool save)
        {
            m_Placement = p;
            m_PlacementLoaded = true;
            if (save && rememberPosition) UIManager.Instance?.windowPositionStore?.Save(PositionKey, p);
        }

        /// <summary>레이아웃 서비스가 계산한 보이는 위치를 적용(첫 배치 전까지는 숨겨 둠).</summary>
        internal void ApplyLayoutPosition(Vector2 p)
        {
            position = p;
            if (!m_Placed)
            {
                m_Placed = true;
                style.visibility = Visibility.Visible;
            }
        }

        static WindowLayoutService Layout => UIManager.Instance != null ? UIManager.Instance.windowLayout : null;

        /// <summary>레이어 기준 위치(left, top).</summary>
        public Vector2 position
        {
            get => new Vector2(resolvedStyle.left, resolvedStyle.top);
            set
            {
                var p = SnapSolver.RoundToPixel(value);
                style.left = p.x;
                style.top = p.y;
            }
        }

        // ----- 수명 주기 -----

        /// <summary>UXML 자식이 모두 붙은 뒤 한 번 호출. 여기서 Q&lt;&gt;()와 handler 연결.</summary>
        protected virtual void OnBind() { }
        protected virtual void OnShow() { }
        protected virtual void OnHide() { }

        /// <summary>Popup 레이어에 붙이고 보여준다.</summary>
        public void Show()
        {
            var mgr = UIManager.Instance;
            if (parent == null)
            {
                if (mgr == null) { Debug.LogError("[UITK] UIManager가 없습니다."); return; }
                if (!mgr.isReady) { mgr.WhenReady(Show); return; }
                mgr.GetLayer(UILayer.Popup).Add(this);
            }
            EnsureBound();
            bool wasShown = m_Shown;
            m_Shown = true;
            style.display = DisplayStyle.Flex;
            BringToFront();
            if (!wasShown)
            {
                m_Placed = false;
                style.visibility = Visibility.Hidden; // 자리를 잡기 전 (0,0)에 번쩍이지 않게
                Layout?.OnWindowShown(this);
                UIManager.PlaySound(UISound.Open);
                OnShow();
                shown?.Invoke();
            }
        }

        public void Hide()
        {
            if (!m_Shown) return;
            m_Shown = false;
            EndDrag(true);
            style.display = DisplayStyle.None;
            Layout?.RequestLayout();
            UIManager.PlaySound(UISound.Close);
            OnHide();
            hidden?.Invoke();
        }

        public void Close()
        {
            Hide();
            if (closeMode == WindowCloseMode.Destroy) RemoveFromHierarchy();
        }

        public void Toggle()
        {
            if (isShown) Close(); else Show();
        }

        void EnsureBound()
        {
            if (m_Bound) return;
            m_Bound = true;
            OnBind();
        }

        void OnAttach(AttachToPanelEvent evt)
        {
            EnsureBound();
            if (!m_Shown && style.display != DisplayStyle.None)
            {
                // UXML/코드로 레이어에 직접 붙인 경우도 보이는 상태로 취급
                m_Shown = true;
                m_Placed = false;
                style.visibility = Visibility.Hidden;
            }
            Layout?.RequestLayout();
        }

        void OnDetach(DetachFromPanelEvent evt)
        {
            EndDrag(false);
        }

        void OnGeometryChanged(GeometryChangedEvent evt)
        {
            // 크기가 바뀌면(내용 변화, 세로 모드 USS 등) 다시 배치. 위치만 바뀐 경우는 무시(무한 반복 방지)
            if (evt.oldRect.size != evt.newRect.size) Layout?.RequestLayout();
        }

        string PositionKey => windowId + "." + UIManager.OrientationKey;
        string OtherPositionKey => windowId + "." + (UIManager.OrientationKey == UIManager.PortraitClass ? UIManager.LandscapeClass : UIManager.PortraitClass);

        // ----- 드래그 -----

        void OnHeaderDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || parent == null) return;
            // 제목줄 안의 버튼 등을 누른 경우는 드래그하지 않음
            var t = evt.target as VisualElement;
            if (t != m_Header && t != m_Title && t != m_HeaderExtra) return;
            m_Dragging = true;
            m_DragPointer = evt.pointerId;
            m_DragOffset = parent.WorldToLocal(evt.position) - position;
            m_Header.CapturePointer(evt.pointerId);
            AddToClassList(draggingUssClassName);
            evt.StopPropagation();
        }

        void OnHeaderMove(PointerMoveEvent evt)
        {
            if (!m_Dragging || evt.pointerId != m_DragPointer || parent == null) return;
            var bounds = parent.contentRect;
            var size = layout.size;
            var pos = (Vector2)parent.WorldToLocal(evt.position) - m_DragOffset;
            if (snappable) pos = SnapSolver.Solve(new Rect(pos, size), CollectTargets(), bounds, UITKConfig.Active.snapDistance);
            position = SnapSolver.Clamp(pos, size, bounds);
        }

        void OnHeaderUp(PointerUpEvent evt)
        {
            if (evt.pointerId != m_DragPointer) return;
            EndDrag(true);
        }

        void EndDrag(bool save)
        {
            if (!m_Dragging) return;
            m_Dragging = false;
            if (m_DragPointer >= 0 && m_Header.HasPointerCapture(m_DragPointer)) m_Header.ReleasePointer(m_DragPointer);
            m_DragPointer = -1;
            RemoveFromClassList(draggingUssClassName);
            if (save) Layout?.CommitDrop(this);
        }

        List<Rect> CollectTargets()
        {
            s_Targets.Clear();
            var layer = parent;
            foreach (var child in layer.Children())
                if (child != this && child is EWindow w && w.isShown && w.resolvedStyle.display != DisplayStyle.None)
                    s_Targets.Add(w.layout);

            var mgr = UIManager.Instance;
            if (mgr != null)
            {
                mgr.GetLayer(UILayer.HUD).Query(className: snapTargetUssClassName).ForEach(ve =>
                {
                    if (ve.resolvedStyle.display != DisplayStyle.None && ve.panel != null)
                        s_Targets.Add(layer.WorldToLocal(ve.worldBound));
                });
            }
            return s_Targets;
        }
    }
}
