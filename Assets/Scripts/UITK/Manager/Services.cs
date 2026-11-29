using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Manager
{
    /// <summary>ESlot 드래그 앤 드롭. 고스트는 Overlay 레이어에 그리고, 실제 데이터 이동은 게임 코드(onDrop)가 한다.</summary>
    public sealed class DragDropService
    {
        public const string DropOkClass = "e-drop-ok";
        public const string DropDenyClass = "e-drop-deny";
        public const string DraggingClass = "e-slot--dragging";

        readonly UIManager m_Manager;
        readonly Image m_Ghost;
        ESlot m_Source;
        ESlot m_Hover;

        public bool isDragging => m_Source != null;
        public ESlot source => m_Source;
        public event Action<ESlot> dragStarted;
        public event Action<ESlot> dragEnded;

        internal DragDropService(UIManager manager)
        {
            m_Manager = manager;
            m_Ghost = new Image { name = "e-drag-ghost", pickingMode = PickingMode.Ignore };
            m_Ghost.AddToClassList("e-drag-ghost");
            m_Ghost.usageHints = UsageHints.DynamicTransform;
            m_Ghost.style.position = Position.Absolute;
        }

        internal void Begin(ESlot slot, Vector2 panelPos)
        {
            if (CommonHandlerManipulator.debugLog) Debug.Log("[UITK.Input] DragDrop.Begin slot#" + slot.index);
            if (m_Source != null) Cancel();
            m_Source = slot;
            slot.AddToClassList(DraggingClass);
            var overlay = m_Manager.GetLayer(UILayer.Overlay);
            m_Ghost.image = slot.icon;
            var size = slot.icon != null ? slot.iconElement.layout.size : new Vector2(32, 32);
            if (float.IsNaN(size.x) || size.x <= 0) size = new Vector2(32, 32);
            m_Ghost.style.width = size.x;
            m_Ghost.style.height = size.y;
            overlay.Add(m_Ghost);
            ETooltip.Hide();
            Move(panelPos);
            dragStarted?.Invoke(slot);
        }

        internal void Move(Vector2 panelPos)
        {
            if (m_Source == null) return;
            var overlay = m_Manager.GetLayer(UILayer.Overlay);
            var local = overlay.WorldToLocal(panelPos);
            var half = new Vector2(m_Ghost.resolvedStyle.width, m_Ghost.resolvedStyle.height) * 0.5f;
            if (float.IsNaN(half.x)) half = new Vector2(16, 16);
            var p = SnapSolver.RoundToPixel(local - half);
            m_Ghost.style.translate = new Translate(p.x, p.y);

            var target = FindSlot(panelPos);
            if (target == m_Hover) return;
            ClearHover();
            m_Hover = target;
            if (m_Hover != null && m_Hover != m_Source)
                m_Hover.AddToClassList(CanDrop(m_Hover, m_Source) ? DropOkClass : DropDenyClass);
        }

        internal void End(Vector2 panelPos)
        {
            if (CommonHandlerManipulator.debugLog) Debug.Log("[UITK.Input] DragDrop.End pos=" + panelPos + " target=" + FindSlot(panelPos)?.index);
            if (m_Source == null) return;
            var src = m_Source;
            var target = FindSlot(panelPos);
            Cleanup();
            if (target == src) { dragEnded?.Invoke(src); return; }
            if (target != null)
            {
                if (CanDrop(target, src)) target.onDrop?.Invoke(src);
            }
            else if (IsOverInteractiveUI(panelPos))
            {
                // UI(창 배경 등) 위에 놓았지만 칸이 아니면 아무 일도 없음
            }
            else
            {
                src.onDropOutside?.Invoke();
            }
            dragEnded?.Invoke(src);
        }

        public void Cancel()
        {
            if (m_Source == null) return;
            var src = m_Source;
            Cleanup();
            dragEnded?.Invoke(src);
        }

        // 출발 칸을 인자로 받는다: End에서는 Cleanup으로 m_Source가 비워진 뒤에 판정하므로
        static bool CanDrop(ESlot target, ESlot source) => source != null && target.acceptDrop && (target.canDrop == null || target.canDrop(source));

        void Cleanup()
        {
            ClearHover();
            m_Source?.RemoveFromClassList(DraggingClass);
            m_Source = null;
            m_Ghost.RemoveFromHierarchy();
        }

        void ClearHover()
        {
            if (m_Hover == null) return;
            m_Hover.RemoveFromClassList(DropOkClass);
            m_Hover.RemoveFromClassList(DropDenyClass);
            m_Hover = null;
        }

        ESlot FindSlot(Vector2 panelPos)
        {
            var panel = m_Manager.screenPanel;
            var picked = panel?.Pick(panelPos);
            for (var ve = picked; ve != null; ve = ve.parent)
                if (ve is ESlot s) return s;
            return null;
        }

        bool IsOverInteractiveUI(Vector2 panelPos)
        {
            var picked = m_Manager.screenPanel?.Pick(panelPos);
            return picked != null && picked != m_Manager.screenRoot;
        }
    }

    /// <summary>툴팁 표시(Overlay 레이어). 공개 API는 ETooltip 정적 메서드.</summary>
    public sealed class TooltipService
    {
        readonly UIManager m_Manager;
        readonly VisualElement m_Box;
        VisualElement m_Owner;

        /// <summary>마지막으로 화면을 누른 시각(마우스/터치/펜, UI 여부 무관).</summary>
        public float lastPressTime { get; private set; } = float.NegativeInfinity;
        /// <summary>누름으로 닫힌 툴팁의 주인과 시각(같은 칸 다시 탭 = 닫기만 하도록).</summary>
        internal VisualElement lastClosedByPressOwner { get; private set; }
        internal float lastClosedByPressTime { get; private set; } = float.NegativeInfinity;

        public VisualElement owner => m_Owner;
        public bool isShown => m_Box.parent != null;

        internal TooltipService(UIManager manager)
        {
            m_Manager = manager;
            m_Box = new VisualElement { name = "e-tooltip", pickingMode = PickingMode.Ignore };
            m_Box.AddToClassList(ETooltip.UssClassName);
            m_Box.style.position = Position.Absolute;
            m_Box.RegisterCallback<GeometryChangedEvent>(_ => Reposition());
        }

        internal void Show(VisualElement owner, VisualElement content)
        {
            if (owner == null || content == null || owner.panel == null) return;
            m_Owner = owner;
            m_Box.Clear();
            m_Box.Add(content);
            SetPickingIgnore(content);
            var overlay = m_Manager.GetLayer(UILayer.Overlay);
            if (m_Box.parent != overlay) overlay.Add(m_Box);
            m_Box.style.visibility = Visibility.Hidden; // 크기 계산 후 위치를 잡고 보이기
            Reposition();
            m_Box.schedule.Execute(Reposition); // 크기가 같아 GeometryChanged가 오지 않는 경우 대비
        }

        internal void Hide(VisualElement owner = null)
        {
            if (owner != null && owner != m_Owner) return;
            m_Owner = null;
            m_Box.RemoveFromHierarchy();
            m_Box.Clear();
        }

        /// <summary>UIManager.Update에서 호출: 주인 요소가 숨겨지거나(창 닫힘) 패널에서 빠지면 닫는다.</summary>
        internal void Update()
        {
            // 화면 어디든(게임 화면 포함) 누르면 닫는다. UI 이벤트가 아니라 입력 장치에서 직접 감지.
            if (AnyPressThisFrame())
            {
                lastPressTime = Time.realtimeSinceStartup;
                if (m_Owner != null)
                {
                    lastClosedByPressOwner = m_Owner;
                    lastClosedByPressTime = lastPressTime;
                    Hide();
                }
            }
            if (m_Owner != null && !IsVisibleInHierarchy(m_Owner)) Hide();
        }

        static bool AnyPressThisFrame()
        {
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse != null && (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame))
                return true;
            var touch = UnityEngine.InputSystem.Touchscreen.current;
            if (touch != null)
                foreach (var t in touch.touches)
                    if (t.press.wasPressedThisFrame) return true;
            var pen = UnityEngine.InputSystem.Pen.current;
            return pen != null && pen.tip.wasPressedThisFrame;
        }

        static bool IsVisibleInHierarchy(VisualElement ve)
        {
            if (ve.panel == null) return false;
            for (var e = ve; e != null; e = e.parent)
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return false;
            return true;
        }

        static void SetPickingIgnore(VisualElement ve)
        {
            ve.pickingMode = PickingMode.Ignore;
            foreach (var c in ve.Children()) SetPickingIgnore(c);
        }

        void Reposition()
        {
            if (m_Owner == null || m_Box.parent == null) return;
            var size = m_Box.layout.size;
            if (float.IsNaN(size.x) || size.x <= 0) return;
            var overlay = m_Box.parent;
            var bounds = overlay.contentRect;
            var anchor = overlay.WorldToLocal(m_Owner.worldBound);
            const float gap = 4f;

            // 오른쪽 → 왼쪽 → 아래 → 위 순서로 공간이 있는 곳
            Vector2 pos;
            if (anchor.xMax + gap + size.x <= bounds.xMax) pos = new Vector2(anchor.xMax + gap, anchor.yMin);
            else if (anchor.xMin - gap - size.x >= bounds.xMin) pos = new Vector2(anchor.xMin - gap - size.x, anchor.yMin);
            else if (anchor.yMax + gap + size.y <= bounds.yMax) pos = new Vector2(anchor.xMin, anchor.yMax + gap);
            else pos = new Vector2(anchor.xMin, anchor.yMin - gap - size.y);

            pos = SnapSolver.RoundToPixel(SnapSolver.Clamp(pos, size, bounds));
            m_Box.style.left = pos.x;
            m_Box.style.top = pos.y;
            m_Box.style.visibility = Visibility.Visible;
        }

    }

    /// <summary>토스트 알림 표시(Overlay 레이어 상단 중앙).</summary>
    public sealed class ToastService
    {
        struct Entry { public VisualElement element; public float expireTime; }

        readonly UIManager m_Manager;
        readonly VisualElement m_Container;
        readonly List<Entry> m_Entries = new List<Entry>();

        internal ToastService(UIManager manager)
        {
            m_Manager = manager;
            m_Container = new VisualElement { name = "e-toast-container", pickingMode = PickingMode.Ignore };
            m_Container.AddToClassList(EToast.ContainerUssClassName);
        }

        internal void Show(string text)
        {
            var overlay = m_Manager.GetLayer(UILayer.Overlay);
            if (m_Container.parent != overlay) overlay.Add(m_Container);
            var cfg = UITKConfig.Active;
            var toast = new EToast(text);
            m_Container.Add(toast);
            m_Entries.Add(new Entry { element = toast, expireTime = Time.unscaledTime + cfg.toastDuration });
            while (m_Entries.Count > Mathf.Max(1, cfg.toastMax)) RemoveAt(0);
        }

        internal void Update()
        {
            float now = Time.unscaledTime;
            for (int i = m_Entries.Count - 1; i >= 0; i--)
                if (m_Entries[i].expireTime <= now) RemoveAt(i);
        }

        void RemoveAt(int i)
        {
            m_Entries[i].element.RemoveFromHierarchy();
            m_Entries.RemoveAt(i);
        }
    }
}
