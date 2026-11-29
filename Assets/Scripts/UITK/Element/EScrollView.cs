using UnityEngine;
using UnityEngine.UIElements;

namespace UITK.Element
{
    public enum EScrollSnapMode
    {
        None,
        /// <summary>가장 가까운 자식(가상화 목록은 아이템) 경계에 멈춤.</summary>
        Item,
        /// <summary>뷰포트 크기 단위로 멈춤.</summary>
        Page,
    }

    /// <summary>
    /// 스크롤. 엔진 ScrollView에 더해:
    /// - 터치 드래그 충돌: 자식(ESlot)이 잠깐 눌러 "집으면" 포인터를 캡처해 스크롤을 멈춘다.
    ///   중첩 스크롤은 엔진 nestedInteractionKind(ForwardScrolling)로 부모에 넘긴다.
    /// - 스냅/페이지: 스크롤이 멈추면 항목/페이지 경계로 맞춘다.
    /// 마우스 드래그 스크롤은 하지 않는다(PC는 휠/스크롤바, 폰은 엔진 터치 스크롤).
    /// </summary>
    [UxmlElement]
    public partial class EScrollView : ScrollView
    {
        public new const string ussClassName = "e-scroll";

        IVisualElementScheduledItem m_SettleWatch;
        IVisualElementScheduledItem m_SnapAnim;
        Vector2 m_LastOffset;
        int m_StillTicks;
        bool m_PointerDown;
        Vector2 m_SnapTarget;

        public EScrollView() : this(ScrollViewMode.Vertical) { }

        public EScrollView(ScrollViewMode mode) : base(mode)
        {
            AddToClassList(ussClassName);
            touchScrollBehavior = TouchScrollBehavior.Elastic;
            nestedInteractionKind = NestedInteractionKind.ForwardScrolling;

            RegisterCallback<PointerDownEvent>(_ => { m_PointerDown = true; StopSnap(); }, TrickleDown.TrickleDown);
            RegisterCallback<PointerUpEvent>(_ => { m_PointerDown = false; WatchSettle(); }, TrickleDown.TrickleDown);
            RegisterCallback<PointerCancelEvent>(_ => { m_PointerDown = false; WatchSettle(); }, TrickleDown.TrickleDown);
            RegisterCallback<WheelEvent>(_ => { StopSnap(); WatchSettle(); }, TrickleDown.TrickleDown);
        }

        [UxmlAttribute] public EScrollSnapMode snapMode { get; set; } = EScrollSnapMode.None;

        /// <summary>스냅 이동 속도(0~1, 프레임당 보간 비율).</summary>
        [UxmlAttribute] public float snapSpeed { get; set; } = 0.25f;

        bool IsVertical => mode != ScrollViewMode.Horizontal;

        void WatchSettle()
        {
            if (snapMode == EScrollSnapMode.None) return;
            m_LastOffset = scrollOffset;
            m_StillTicks = 0;
            if (m_SettleWatch == null) m_SettleWatch = schedule.Execute(CheckSettle).Every(50);
            else m_SettleWatch.Resume();
        }

        void CheckSettle()
        {
            if (m_PointerDown) return;
            if ((scrollOffset - m_LastOffset).sqrMagnitude < 0.25f) m_StillTicks++;
            else m_StillTicks = 0;
            m_LastOffset = scrollOffset;
            if (m_StillTicks < 2) return;
            m_SettleWatch.Pause();
            StartSnap();
        }

        void StartSnap()
        {
            float current = IsVertical ? scrollOffset.y : scrollOffset.x;
            float target = ComputeSnapTarget(current);
            float max = IsVertical
                ? Mathf.Max(0, contentContainer.layout.height - contentViewport.layout.height)
                : Mathf.Max(0, contentContainer.layout.width - contentViewport.layout.width);
            target = Mathf.Clamp(target, 0, max);
            if (Mathf.Abs(target - current) < 0.5f) return;
            m_SnapTarget = IsVertical ? new Vector2(scrollOffset.x, target) : new Vector2(target, scrollOffset.y);
            if (m_SnapAnim == null) m_SnapAnim = schedule.Execute(StepSnap).Every(16);
            else m_SnapAnim.Resume();
        }

        void StepSnap()
        {
            var next = Vector2.Lerp(scrollOffset, m_SnapTarget, Mathf.Clamp01(snapSpeed));
            if ((next - m_SnapTarget).sqrMagnitude < 0.25f) { next = m_SnapTarget; m_SnapAnim.Pause(); }
            scrollOffset = next;
        }

        void StopSnap() => m_SnapAnim?.Pause();

        /// <summary>스냅 지점 계산. 가상화 목록은 아이템 크기로 재정의한다.</summary>
        protected virtual float ComputeSnapTarget(float current)
        {
            if (snapMode == EScrollSnapMode.Page)
            {
                float page = IsVertical ? contentViewport.layout.height : contentViewport.layout.width;
                if (page <= 0) return current;
                return Mathf.Round(current / page) * page;
            }
            // Item: 가장 가까운 자식의 시작 위치
            float best = current, bestDist = float.MaxValue;
            foreach (var child in contentContainer.Children())
            {
                float start = IsVertical ? child.layout.y : child.layout.x;
                float d = Mathf.Abs(start - current);
                if (d < bestDist) { bestDist = d; best = start; }
            }
            return best;
        }
    }
}
