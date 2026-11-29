using System;
using UnityEngine;
using UnityEngine.UIElements;
using PointerType = UnityEngine.UIElements.PointerType;
using UITK.Manager;

namespace UITK.Element
{
    /// <summary>
    /// 모든 상호작용 E요소가 공유하는 입력 핸들러. 원하는 이벤트만 이름 붙인 인자로 등록한다.
    /// <code>button.handler = new CommonHandler(onClick: () => Buy(id, count), onRightClick: ShowMenu);</code>
    /// 주의: for 루프 변수 캡처는 지역 변수로 복사해서 사용하고, 재사용되는 슬롯은
    /// <c>() => Use(slot.CurrentItem)</c>처럼 현재 데이터를 읽게 한다. 핸들러는 생성 시 한 번만 설정한다(GC).
    /// </summary>
    public struct CommonHandler
    {
        /// <summary>주 버튼(좌클릭/터치)을 눌렀을 때.</summary>
        public Action onDown;
        /// <summary>주 버튼을 뗐을 때. 요소 밖에서 떼도 호출된다.</summary>
        public Action onUp;
        /// <summary>요소 위에서 누르고 뗐을 때(엔터/게임패드 submit 포함).</summary>
        public Action onClick;
        /// <summary>짧은 시간 안에 두 번 클릭. onClick은 지연 없이 매번 호출되고 두 번째 클릭에서 추가로 호출된다.</summary>
        public Action onDoubleClick;
        /// <summary>마우스 우클릭(PC).</summary>
        public Action onRightClick;
        /// <summary>길게 누르기(터치, 마우스도 가능).</summary>
        public Action onLongPress;
        /// <summary>마우스가 요소 위로 들어옴(PC 전용, 터치에는 없음).</summary>
        public Action onHoverEnter;
        /// <summary>마우스가 요소에서 나감(PC 전용).</summary>
        public Action onHoverExit;

        public CommonHandler(
            Action onUp = null,
            Action onDown = null,
            Action onHover = null,
            Action onClick = null,
            Action onDoubleClick = null,
            Action onRightClick = null,
            Action onLongPress = null,
            Action onHoverExit = null)
        {
            this.onUp = onUp;
            this.onDown = onDown;
            this.onHoverEnter = onHover;
            this.onClick = onClick;
            this.onDoubleClick = onDoubleClick;
            this.onRightClick = onRightClick;
            this.onLongPress = onLongPress;
            this.onHoverExit = onHoverExit;
        }
    }

    /// <summary>CommonHandler를 받는 요소.</summary>
    public interface IHandlerTarget
    {
        CommonHandler handler { get; set; }
    }

    [Flags]
    public enum GestureEvent
    {
        None = 0,
        Down = 1 << 0,
        Up = 1 << 1,
        Click = 1 << 2,
        DoubleClick = 1 << 3,
        RightClick = 1 << 4,
        LongPress = 1 << 5,
        /// <summary>터치에서 잠깐 눌러 "집힌" 상태(드래그 가능).</summary>
        Lift = 1 << 6,
        DragStart = 1 << 7,
        DragMove = 1 << 8,
        DragEnd = 1 << 9,
        Cancel = 1 << 10,
    }

    /// <summary>
    /// 포인터 제스처 판정(시간·거리). Unity 이벤트와 분리된 순수 로직이라 테스트 가능하다.
    /// 마우스: 누르고 dragThreshold 이상 움직이면 드래그.
    /// 터치: 바로 움직이면 스크롤에 양보, liftTime 동안 누르면 Lift → 이후 움직이면 드래그.
    /// </summary>
    public sealed class PointerGestureTracker
    {
        public float longPressTime = 0.5f;
        public float doubleClickTime = 0.3f;
        public float liftTime = 0.3f;
        public float dragThreshold = 8f;
        /// <summary>드래그 소스로 동작할지(ESlot).</summary>
        public bool dragEnabled;

        bool m_Pressed;
        bool m_RightPressed;
        bool m_Touch;
        bool m_Moved;
        bool m_Lifted;
        bool m_Dragging;
        bool m_LongPressFired;
        float m_PressTime;
        Vector2 m_PressPos;
        float m_LastClickTime = float.NegativeInfinity;

        public bool isPressed => m_Pressed;
        public bool isDragging => m_Dragging;
        public bool isLifted => m_Lifted;
        public bool longPressFired => m_LongPressFired;
        public bool isTouch => m_Touch;

        /// <summary>
        /// 이 요소가 포인터 이동을 독점해야 하는지: 드래그 소스가 터치로 "집혔거나" 드래그 중일 때.
        /// true면 부모 ScrollView에 이동 이벤트를 넘기지 않는다(넘기면 스크롤이 캡처를 빼앗아 드래그가 끊김).
        /// </summary>
        public bool ownsPointer => dragEnabled && m_Pressed && (m_Dragging || (m_Touch && m_Lifted));

        public GestureEvent PointerDown(float time, Vector2 pos, int button, bool touch)
        {
            if (button == 1)
            {
                m_RightPressed = true;
                return GestureEvent.None;
            }
            if (button != 0) return GestureEvent.None;
            // 이미 눌린 상태의 중복 Down(Device Simulator가 터치 이동 시작 때 다시 보냄)은 무시: 집기/드래그 상태 유지
            if (m_Pressed) return GestureEvent.None;

            m_Pressed = true;
            m_Touch = touch;
            m_Moved = false;
            m_Lifted = false;
            m_Dragging = false;
            m_LongPressFired = false;
            m_PressTime = time;
            m_PressPos = pos;
            return GestureEvent.Down;
        }

        public GestureEvent PointerMove(float time, Vector2 pos)
        {
            if (!m_Pressed) return GestureEvent.None;
            if (m_Dragging) return GestureEvent.DragMove;

            if (!m_Moved && (pos - m_PressPos).sqrMagnitude >= dragThreshold * dragThreshold)
            {
                m_Moved = true;
                if (dragEnabled && (!m_Touch || m_Lifted))
                {
                    m_Dragging = true;
                    return GestureEvent.DragStart;
                }
            }
            return GestureEvent.None;
        }

        /// <summary>타이머 판정. 누르고 있는 동안 주기적으로 호출.</summary>
        public GestureEvent Update(float time)
        {
            if (!m_Pressed || m_Dragging || m_Moved) return GestureEvent.None;
            var result = GestureEvent.None;
            float held = time - m_PressTime;
            if (dragEnabled && m_Touch && !m_Lifted && held >= liftTime)
            {
                m_Lifted = true;
                result |= GestureEvent.Lift;
            }
            if (!m_LongPressFired && held >= longPressTime)
            {
                m_LongPressFired = true;
                result |= GestureEvent.LongPress;
            }
            return result;
        }

        public GestureEvent PointerUp(float time, Vector2 pos, int button, bool inside)
        {
            if (button == 1)
            {
                bool was = m_RightPressed;
                m_RightPressed = false;
                return was && inside ? GestureEvent.RightClick : GestureEvent.None;
            }
            if (button != 0 || !m_Pressed) return GestureEvent.None;

            m_Pressed = false;
            if (m_Dragging)
            {
                m_Dragging = false;
                m_Lifted = false;
                return GestureEvent.Up | GestureEvent.DragEnd;
            }
            bool wasLifted = m_Lifted;
            m_Lifted = false;

            var result = GestureEvent.Up;
            // 터치로 "집었다가" 그대로 뗀 경우는 클릭이 아니다(툴팁 Release 모드와 겹치지 않게)
            if (inside && !m_LongPressFired && !(m_Touch && (m_Moved || wasLifted)))
                result |= RegisterClick(time);
            return result;
        }

        /// <summary>외부(Button.clicked 등)에서 발생한 클릭을 더블클릭/롱프레스 규칙에 맞춰 판정.</summary>
        public GestureEvent ExternalClick(float time)
        {
            if (m_LongPressFired) return GestureEvent.None;
            return RegisterClick(time);
        }

        GestureEvent RegisterClick(float time)
        {
            if (time - m_LastClickTime <= doubleClickTime)
            {
                m_LastClickTime = float.NegativeInfinity;
                return GestureEvent.Click | GestureEvent.DoubleClick;
            }
            m_LastClickTime = time;
            return GestureEvent.Click;
        }

        /// <summary>포인터 캡처를 잃었을 때(부모 스크롤이 가져감 등).</summary>
        public GestureEvent Cancel()
        {
            bool wasDragging = m_Dragging;
            bool wasPressed = m_Pressed;
            m_Pressed = m_RightPressed = m_Moved = m_Lifted = m_Dragging = false;
            if (wasDragging) return GestureEvent.Cancel | GestureEvent.DragEnd;
            return wasPressed ? GestureEvent.Cancel : GestureEvent.None;
        }
    }

    /// <summary>
    /// CommonHandler를 요소에 연결하는 Manipulator. 시간 판정은 PointerGestureTracker에 위임한다.
    /// </summary>
    public class CommonHandlerManipulator : PointerManipulator
    {
        readonly PointerGestureTracker m_Tracker = new PointerGestureTracker();
        readonly bool m_EmitClick;
        IVisualElementScheduledItem m_Timer;
        int m_PointerId = -1;
        bool m_Hovering;

        public CommonHandler handler;
        public PointerGestureTracker tracker => m_Tracker;

        /// <summary>제스처 결과를 받아 드래그 등 추가 처리를 하고 싶을 때(ESlot).</summary>
        public event Action<GestureEvent, Vector2> gesture;

        /// <param name="emitClick">false면 클릭은 외부(Button.clicked)에서 <see cref="NotifyExternalClick"/>로 전달한다.</param>
        public CommonHandlerManipulator(bool emitClick = true)
        {
            m_EmitClick = emitClick;
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.LeftMouse });
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.RightMouse });
        }

        static float Now => Time.realtimeSinceStartup;

        /// <summary>진단용 입력 로그(임시). Logs/Editor.log에서 확인.</summary>
        public static bool debugLog = false;

        void Log(string msg)
        {
            if (!debugLog || !(target is ESlot)) return;
            Debug.Log("[UITK.Input] " + target.GetType().Name + "#" + ((ESlot)target).index + " " + msg + " t=" + Now.ToString("0.000"));
        }

        void ApplyConfig()
        {
            var cfg = UITKConfig.Active;
            m_Tracker.longPressTime = cfg.longPressTime;
            m_Tracker.doubleClickTime = cfg.doubleClickTime;
            m_Tracker.liftTime = cfg.liftTime;
            m_Tracker.dragThreshold = cfg.dragThreshold;
        }

        // Down/Move/Up은 TrickleDown으로 등록: 엔진 Button의 Clickable이 전파를 멈춰도 먼저 받는다
        protected override void RegisterCallbacksOnTarget()
        {
            target.RegisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            target.RegisterCallback<PointerEnterEvent>(OnPointerEnter);
            target.RegisterCallback<PointerLeaveEvent>(OnPointerLeave);
            target.RegisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
        }

        protected override void UnregisterCallbacksFromTarget()
        {
            target.UnregisterCallback<PointerDownEvent>(OnPointerDown, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerMoveEvent>(OnPointerMove, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerUpEvent>(OnPointerUp, TrickleDown.TrickleDown);
            target.UnregisterCallback<PointerEnterEvent>(OnPointerEnter);
            target.UnregisterCallback<PointerLeaveEvent>(OnPointerLeave);
            target.UnregisterCallback<PointerCaptureOutEvent>(OnCaptureOut);
            StopTimer();
        }

        static bool IsTouch(string pointerType) => pointerType != PointerType.mouse;

        void OnPointerDown(PointerDownEvent evt)
        {
            Log("down type=" + evt.pointerType + " btn=" + evt.button + " id=" + evt.pointerId + " canStart=" + CanStartManipulation(evt) + " target=" + (evt.target as VisualElement)?.name);
            if (!CanStartManipulation(evt)) return;
            if (evt.button == 0 && m_Tracker.isPressed && evt.pointerId == m_PointerId) return; // 중복 Down 무시
            ApplyConfig();
            var r = m_Tracker.PointerDown(Now, evt.position, evt.button, IsTouch(evt.pointerType));
            if (evt.button == 0)
            {
                m_PointerId = evt.pointerId;
                // 마우스는 바로 캡처(요소 밖에서 떼도 onUp). 터치는 스크롤에 양보하기 위해 캡처하지 않는다.
                if (!IsTouch(evt.pointerType) && !target.HasPointerCapture(evt.pointerId))
                    target.CapturePointer(evt.pointerId);
                StartTimer();
            }
            Dispatch(r, evt.position);
        }

        void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != m_PointerId || !m_Tracker.isPressed) return;
            if (debugLog && m_Tracker.isLifted && !m_Tracker.isDragging) Log("move while lifted delta=" + ((Vector2)evt.position));
            var r = m_Tracker.PointerMove(Now, evt.position);
            if (r != GestureEvent.None && r != GestureEvent.DragMove) Log("move " + r);
            if ((r & GestureEvent.DragStart) != 0 && !target.HasPointerCapture(evt.pointerId))
                target.CapturePointer(evt.pointerId); // 드래그 시작: 스크롤에서 포인터를 가져옴
            bool owns = m_Tracker.ownsPointer;
            Dispatch(r, evt.position);
            // 엔진 ScrollView는 자식이 포인터를 캡처하면 그 자식에 자기 이동 콜백을 붙여 계속 스크롤하고
            // 캡처를 다시 가져간다. 이 핸들러는 TrickleDown이라 먼저 실행되므로 여기서 전파를 끊는다.
            if (owns) evt.StopImmediatePropagation();
        }

        void OnPointerUp(PointerUpEvent evt)
        {
            Log("up type=" + evt.pointerType + " btn=" + evt.button + " pressed=" + m_Tracker.isPressed + " lifted=" + m_Tracker.isLifted + " dragging=" + m_Tracker.isDragging);
            bool inside = target.worldBound.Contains(evt.position);
            var r = m_Tracker.PointerUp(Now, evt.position, evt.button, inside);
            if (evt.button == 0)
            {
                StopTimer();
                if (target.HasPointerCapture(evt.pointerId)) target.ReleasePointer(evt.pointerId);
                m_PointerId = -1;
            }
            if (!m_EmitClick) r &= ~(GestureEvent.Click | GestureEvent.DoubleClick);
            Dispatch(r, evt.position);
        }

        void OnCaptureOut(PointerCaptureOutEvent evt)
        {
            Log("captureOut pressed=" + m_Tracker.isPressed + " dragging=" + m_Tracker.isDragging);
            if (m_Tracker.isDragging || !m_Tracker.isPressed) return;
            // 마우스 캡처를 다른 요소가 가져간 경우만 취소(터치는 원래 캡처하지 않음)
            if (m_Tracker.isTouch) return;
            StopTimer();
            Dispatch(m_Tracker.Cancel(), Vector2.zero);
        }

        void OnPointerEnter(PointerEnterEvent evt)
        {
            if (IsTouch(evt.pointerType) || m_Hovering) return;
            m_Hovering = true;
            handler.onHoverEnter?.Invoke();
        }

        void OnPointerLeave(PointerLeaveEvent evt)
        {
            if (IsTouch(evt.pointerType))
            {
                // 캡처하지 않은 터치가 요소를 벗어나면(스크롤 등) Up을 못 받으므로 취소
                Log("leave(touch) pressed=" + m_Tracker.isPressed + " hasCapture=" + target.HasPointerCapture(evt.pointerId));
                if (evt.pointerId == m_PointerId && m_Tracker.isPressed && !target.HasPointerCapture(evt.pointerId))
                {
                    m_PointerId = -1;
                    CancelGesture();
                }
                return;
            }
            if (!m_Hovering) return;
            m_Hovering = false;
            handler.onHoverExit?.Invoke();
        }

        /// <summary>외부 클릭(Button.clicked: 좌클릭/탭/Enter) 전달.</summary>
        public void NotifyExternalClick()
        {
            Dispatch(m_Tracker.ExternalClick(Now), Vector2.zero);
        }

        /// <summary>터치 이동 중 스크롤에 포인터를 뺏겼을 때 등 외부에서 취소.</summary>
        public void CancelGesture()
        {
            StopTimer();
            Dispatch(m_Tracker.Cancel(), Vector2.zero);
        }

        void StartTimer()
        {
            if (m_Timer == null) m_Timer = target.schedule.Execute(Tick).Every(16);
            else m_Timer.Resume();
        }

        void StopTimer() => m_Timer?.Pause();

        void Tick()
        {
            if (!m_Tracker.isPressed) { StopTimer(); return; }
            var r = m_Tracker.Update(Now);
            if (r != GestureEvent.None) Log("tick " + r + " pointerId=" + m_PointerId);
            // 터치 집기: 포인터를 캡처해서 부모 스크롤을 멈추고 이후 이동을 이 요소가 받는다
            if ((r & GestureEvent.Lift) != 0 && m_PointerId >= 0 && !target.HasPointerCapture(m_PointerId))
                target.CapturePointer(m_PointerId);
            Dispatch(r, Vector2.zero);
        }

        void Dispatch(GestureEvent r, Vector2 pos)
        {
            if (r == GestureEvent.None) return;
            if ((r & ~GestureEvent.DragMove) != 0) Log("gesture " + r + " pos=" + pos + " capture=" + (m_PointerId >= 0 && target.HasPointerCapture(m_PointerId)));
            if ((r & GestureEvent.Down) != 0) handler.onDown?.Invoke();
            if ((r & GestureEvent.LongPress) != 0) handler.onLongPress?.Invoke();
            if ((r & GestureEvent.Up) != 0) handler.onUp?.Invoke();
            if ((r & GestureEvent.Click) != 0)
            {
                UIManager.PlaySound(UISound.Click);
                handler.onClick?.Invoke();
            }
            if ((r & GestureEvent.DoubleClick) != 0) handler.onDoubleClick?.Invoke();
            if ((r & GestureEvent.RightClick) != 0) handler.onRightClick?.Invoke();
            gesture?.Invoke(r, pos);
        }
    }
}
