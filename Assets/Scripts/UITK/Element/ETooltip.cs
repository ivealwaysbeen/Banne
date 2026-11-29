using System;
using System.Runtime.CompilerServices;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;
using UITK.Manager;

namespace UITK.Element
{
    /// <summary>터치에서 툴팁을 여는 방식. PC(마우스)는 어느 쪽이든 호버로 뜬다.</summary>
    public enum TooltipTouchMode
    {
        /// <summary>길게 눌렀다가 움직이지 않고 떼면 툴팁(움직이면 드래그/스크롤). 탭 동작(퀵슬롯 즉시 사용 등)을 방해하지 않는다. 기본.</summary>
        Release,
        /// <summary>탭 1번이면 툴팁(더블탭 판정 시간 뒤). 더블탭은 툴팁 없이 onDoubleClick(장착/사용). 인벤토리 칸에 적합.</summary>
        Tap,
    }

    /// <summary>
    /// 툴팁. PC는 호버(지연), 터치는 TooltipTouchMode에 따라 뜬다. 화면 끝에서는 위치를 자동 보정한다.
    /// 닫기: 화면 어디든 누르면 닫힘(게임 화면 포함, 같은 칸을 다시 탭하면 닫기만) / 드래그 시작 / 칸이 숨겨짐(창 닫힘 등).
    /// <code>
    /// ETooltip.Register(quickSlot, "체력 회복 포션");                                  // 길게 눌렀다 떼면
    /// ETooltip.Register(invSlot, () => BuildItemTooltip(invSlot.dragData), TooltipTouchMode.Tap); // 탭하면
    /// </code>
    /// handler(CommonHandler)와는 별개의 Manipulator라 서로 덮어쓰지 않는다.
    /// </summary>
    public static class ETooltip
    {
        public const string UssClassName = "e-tooltip";
        public const string TextUssClassName = "e-tooltip__text";

        static readonly ConditionalWeakTable<VisualElement, TooltipManipulator> s_Registered = new ConditionalWeakTable<VisualElement, TooltipManipulator>();

        public static TooltipManipulator Register(VisualElement target, string text, TooltipTouchMode touchMode = TooltipTouchMode.Release)
            => Register(target, () => MakeText(text), touchMode);

        public static TooltipManipulator Register(VisualElement target, Func<VisualElement> content, TooltipTouchMode touchMode = TooltipTouchMode.Release)
        {
            Unregister(target);
            var m = new TooltipManipulator(content, touchMode);
            target.AddManipulator(m);
            s_Registered.Add(target, m);
            return m;
        }

        public static void Unregister(VisualElement target)
        {
            if (s_Registered.TryGetValue(target, out var m))
            {
                target.RemoveManipulator(m);
                s_Registered.Remove(target);
                Hide(target);
            }
        }

        /// <summary>코드로 직접 표시.</summary>
        public static void Show(VisualElement owner, VisualElement content) => UIManager.Instance?.tooltip.Show(owner, content);

        /// <summary>표시 중인 툴팁을 닫는다. owner를 주면 그 요소의 툴팁일 때만.</summary>
        public static void Hide(VisualElement owner = null) => UIManager.Instance?.tooltip.Hide(owner);

        /// <summary>owner의 툴팁이 떠 있는지.</summary>
        public static bool IsShownFor(VisualElement owner)
        {
            var t = UIManager.Instance?.tooltip;
            return t != null && t.isShown && t.owner == owner;
        }

        public static Label MakeText(string text)
        {
            var l = new Label(text) { enableRichText = true };
            l.AddToClassList(TextUssClassName);
            return l;
        }
    }

    public sealed class TooltipManipulator : Manipulator
    {
        readonly Func<VisualElement> m_Content;
        IVisualElementScheduledItem m_Pending;
        Vector2 m_DownPos;
        float m_DownTime;
        int m_TouchId = -1;
        bool m_TouchMoved;
        bool m_HidOnThisPress;
        bool m_PendingFromTap;
        float m_UpTime;

        public TooltipTouchMode touchMode { get; set; }

        public TooltipManipulator(Func<VisualElement> content, TooltipTouchMode touchMode = TooltipTouchMode.Release)
        {
            m_Content = content;
            this.touchMode = touchMode;
        }

        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerEnterEvent>(OnEnter);
            target.RegisterCallback<PointerLeaveEvent>(OnLeave);
            target.RegisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
            target.RegisterCallback<DetachFromPanelEvent>(OnDetach);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerEnterEvent>(OnEnter);
            target.UnregisterCallback<PointerLeaveEvent>(OnLeave);
            target.UnregisterCallback<PointerDownEvent>(OnDown, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerMoveEvent>(OnMove, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerUpEvent>(OnUp, TrickleDown.TrickleDown);
            target.UnregisterCallback<DetachFromPanelEvent>(OnDetach);
            CancelPending();
        }

        static bool IsDragging => UIManager.Instance != null && UIManager.Instance.dragDrop.isDragging;
        static float Now => Time.realtimeSinceStartup;

        /// <summary>"길게 누름" 기준: 드래그 가능한 칸은 집기 시간, 그 외(버튼 등)는 롱프레스 시간(짧게 누르면 클릭).</summary>
        float HoldThreshold
        {
            get
            {
                var cfg = UITKConfig.Active;
                return target is ESlot slot && slot.draggable ? cfg.liftTime : cfg.longPressTime;
            }
        }

        void Schedule(float delay)
        {
            CancelPending();
            m_Pending = target.schedule.Execute(ShowNow).StartingIn((long)(delay * 1000f));
        }

        void CancelPending()
        {
            m_Pending?.Pause();
            m_Pending = null;
        }

        void ShowNow()
        {
            m_Pending = null;
            if (IsDragging || target.panel == null) return;
            // 탭 툴팁 대기 중에 화면을 다시 눌렀으면 띄우지 않음
            if (m_PendingFromTap)
            {
                m_PendingFromTap = false;
                var svc = UIManager.Instance?.tooltip;
                if (svc != null && svc.lastPressTime > m_UpTime) return;
            }
            var content = m_Content?.Invoke();
            if (content != null) ETooltip.Show(target, content);
        }

        // ----- 마우스: 호버 -----

        void OnEnter(PointerEnterEvent evt)
        {
            if (evt.pointerType != PointerType.mouse || IsDragging) return;
            Schedule(UITKConfig.Active.tooltipHoverDelay);
        }

        void OnLeave(PointerLeaveEvent evt)
        {
            if (evt.pointerType != PointerType.mouse) return;
            CancelPending();
            ETooltip.Hide(target);
        }

        // ----- 터치 -----

        void OnDown(PointerDownEvent evt)
        {
            if (evt.pointerType == PointerType.mouse)
            {
                CancelPending();
                ETooltip.Hide(target);
                return;
            }
            if (evt.pointerId == m_TouchId) return; // 같은 터치의 중복 Down 무시(누른 시각/위치 유지)
            m_TouchId = evt.pointerId;
            m_DownPos = evt.position;
            m_DownTime = Now;
            m_TouchMoved = false;
            // 툴팁이 떠 있던 칸을 다시 누르면 닫기만 한다(이번 누름으로는 다시 열지 않음).
            // 화면 누름 감지(TooltipService.Update)가 먼저 닫았을 수도 있으므로 그 기록도 확인.
            var svc = UIManager.Instance?.tooltip;
            m_HidOnThisPress = ETooltip.IsShownFor(target) ||
                               (svc != null && svc.lastClosedByPressOwner == target && Now - svc.lastClosedByPressTime < 0.2f);
            if (m_HidOnThisPress) ETooltip.Hide(target);
            // Tap 모드에서 대기 중인 툴팁이 있으면 → 두 번째 탭(더블탭)이므로 취소
            CancelPending();
        }

        void OnMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != m_TouchId || m_TouchMoved) return;
            float t = UITKConfig.Active.dragThreshold;
            if (((Vector2)evt.position - m_DownPos).sqrMagnitude >= t * t) m_TouchMoved = true; // 드래그/스크롤
        }

        void OnUp(PointerUpEvent evt)
        {
            if (evt.pointerId != m_TouchId) return;
            m_TouchId = -1;
            if (m_HidOnThisPress || m_TouchMoved || IsDragging) return;
            if (!target.worldBound.Contains(evt.position)) return;

            float held = Now - m_DownTime;
            m_UpTime = Now;
            if (held >= HoldThreshold) ShowNow();                                   // 길게 눌렀다 뗌: 두 모드 공통
            else if (touchMode == TooltipTouchMode.Tap)
            {
                Schedule(UITKConfig.Active.doubleClickTime);                       // 짧은 탭: 더블탭이 아니면 표시
                m_PendingFromTap = true;
            }
        }

        void OnDetach(DetachFromPanelEvent evt)
        {
            CancelPending();
            ETooltip.Hide(target);
        }
    }
}
