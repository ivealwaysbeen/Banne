using System;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Manager;

namespace UITK.Element
{
    /// <summary>
    /// 아이템/스킬 칸. 아이콘 + 개수 + 쿨다운 + 잠금 + 등급 테두리 + 드래그 앤 드롭.
    /// UI는 "A칸에서 B칸으로 놓았다"만 알려주고 실제 데이터 이동은 onDrop에서 게임 코드가 한다.
    /// <code>
    /// slot.dragData = item;
    /// slot.canDrop = from => from.dragData is Potion;
    /// slot.onDrop = from => Server.MoveItem(from.dragData, index);
    /// slot.onDropOutside = () => EDialog.Show("버리시겠습니까?", ...);
    /// </code>
    /// 터치: 즉시 움직이면 스크롤, 잠깐(liftTime) 누르면 집힘 → 움직이면 드래그.
    /// </summary>
    [UxmlElement]
    public partial class ESlot : VisualElement, IHandlerTarget
    {
        public const string ussClassName = "e-slot";
        public const string iconUssClassName = "e-slot__icon";
        public const string countUssClassName = "e-slot__count";
        public const string cooldownUssClassName = "e-slot__cooldown";
        public const string lockUssClassName = "e-slot__lock";
        public const string keyUssClassName = "e-slot__key";
        public const string emptyUssClassName = "e-slot--empty";
        public const string liftedUssClassName = "e-slot--lifted";
        public const string gradeUssClassPrefix = "e-slot--grade-";

        readonly EImage m_Icon;
        readonly EImage m_Cooldown;
        readonly Label m_Count;
        readonly VisualElement m_Lock;
        readonly Label m_Key;
        readonly CommonHandlerManipulator m_Manipulator;
        string m_Grade;
        int m_CountValue;

        /// <summary>이 칸이 들고 있는 데이터(게임 쪽 객체).</summary>
        public object dragData;
        /// <summary>칸 번호 등 게임 쪽 식별자.</summary>
        public int index;
        /// <summary>다른 칸의 아이템을 받을지. false면 드롭 대상이 아니다.</summary>
        public bool acceptDrop = true;
        public Func<ESlot, bool> canDrop;
        public Action<ESlot> onDrop;
        public Action onDropOutside;

        public ESlot()
        {
            AddToClassList(ussClassName);
            AddToClassList(emptyUssClassName);
            focusable = true;

            m_Icon = new EImage { pickingMode = PickingMode.Ignore };
            m_Icon.AddToClassList(iconUssClassName);
            m_Cooldown = new EImage { pickingMode = PickingMode.Ignore, fillMethod = EFillMethod.Radial360, invertFill = true };
            m_Cooldown.AddToClassList(cooldownUssClassName);
            m_Cooldown.preserveAspect = false;
            m_Cooldown.fillAmount = 1f;
            m_Cooldown.style.display = DisplayStyle.None;
            m_Lock = new VisualElement { pickingMode = PickingMode.Ignore };
            m_Lock.AddToClassList(lockUssClassName);
            m_Lock.style.display = DisplayStyle.None;
            m_Count = new Label { pickingMode = PickingMode.Ignore };
            m_Count.AddToClassList(countUssClassName);
            m_Key = new Label { pickingMode = PickingMode.Ignore };
            m_Key.AddToClassList(keyUssClassName);
            m_Key.style.display = DisplayStyle.None;

            hierarchy.Add(m_Icon);
            hierarchy.Add(m_Cooldown);
            hierarchy.Add(m_Lock);
            hierarchy.Add(m_Count);
            hierarchy.Add(m_Key);

            m_Manipulator = new CommonHandlerManipulator(emitClick: true);
            m_Manipulator.tracker.dragEnabled = true;
            m_Manipulator.gesture += OnGesture;
            this.AddManipulator(m_Manipulator);
            UpdateCount();
        }

        public CommonHandler handler
        {
            get => m_Manipulator.handler;
            set => m_Manipulator.handler = value;
        }

        /// <summary>드래그로 꺼낼 수 있는지(빈 칸·잠긴 칸은 자동으로 불가).</summary>
        [UxmlAttribute] public bool draggable { get; set; } = true;

        public EImage iconElement => m_Icon;

        [UxmlAttribute]
        public Texture icon
        {
            get => m_Icon.image;
            set
            {
                m_Icon.image = value;
                EnableInClassList(emptyUssClassName, value == null);
            }
        }

        public void SetIcon(Sprite sprite)
        {
            m_Icon.sprite = sprite;
            EnableInClassList(emptyUssClassName, sprite == null);
        }

        /// <summary>개수. 1 이하면 표시하지 않는다.</summary>
        [UxmlAttribute]
        public int count
        {
            get => m_CountValue;
            set { m_CountValue = value; UpdateCount(); }
        }

        /// <summary>쿨다운 남은 비율(0~1). 0이면 덮개 없음.</summary>
        [UxmlAttribute]
        public float cooldown
        {
            get => 1f - m_Cooldown.fillAmount;
            set
            {
                float v = Mathf.Clamp01(value);
                m_Cooldown.style.display = v > 0f ? DisplayStyle.Flex : DisplayStyle.None;
                m_Cooldown.fillAmount = 1f - v;
            }
        }

        [UxmlAttribute]
        public bool locked
        {
            get => m_Lock.style.display == DisplayStyle.Flex;
            set => m_Lock.style.display = value ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>등급 이름(USS 클래스 e-slot--grade-{grade}). 예: rare, epic, unique, legend.</summary>
        [UxmlAttribute]
        public string grade
        {
            get => m_Grade;
            set
            {
                if (!string.IsNullOrEmpty(m_Grade)) RemoveFromClassList(gradeUssClassPrefix + m_Grade);
                m_Grade = value;
                if (!string.IsNullOrEmpty(m_Grade)) AddToClassList(gradeUssClassPrefix + m_Grade);
            }
        }

        /// <summary>단축키 표시(퀵슬롯). 빈 문자열이면 숨김.</summary>
        [UxmlAttribute]
        public string keyLabel
        {
            get => m_Key.text;
            set
            {
                m_Key.text = value;
                m_Key.style.display = string.IsNullOrEmpty(value) ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        public bool isEmpty => icon == null && m_Icon.sprite == null;

        /// <summary>칸 내용을 비운다(아이콘/개수/쿨다운/등급/데이터).</summary>
        public void ClearSlot(bool keepDropRules = true)
        {
            icon = null;
            count = 0;
            cooldown = 0;
            locked = false;
            grade = null;
            dragData = null;
            if (!keepDropRules) { canDrop = null; onDrop = null; onDropOutside = null; }
        }

        void UpdateCount()
        {
            m_Count.text = m_CountValue > 1 ? m_CountValue.ToString() : string.Empty;
            m_Count.style.display = m_CountValue > 1 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        bool CanDragOut => draggable && !isEmpty && !locked && UIManager.Instance != null;

        void OnGesture(GestureEvent e, Vector2 pos)
        {
            var dd = UIManager.Instance != null ? UIManager.Instance.dragDrop : null;
            if ((e & GestureEvent.Lift) != 0) EnableInClassList(liftedUssClassName, CanDragOut);
            if ((e & GestureEvent.DragStart) != 0)
            {
                RemoveFromClassList(liftedUssClassName);
                if (CanDragOut) dd.Begin(this, pos);
            }
            if ((e & GestureEvent.DragMove) != 0 && dd != null && dd.source == this) dd.Move(pos);
            if ((e & GestureEvent.DragEnd) != 0 && dd != null && dd.source == this)
            {
                if ((e & GestureEvent.Cancel) != 0) dd.Cancel();
                else dd.End(pos);
            }
            else if ((e & GestureEvent.Cancel) != 0 && dd != null && dd.source == this)
            {
                dd.Cancel(); // 안전장치: 어떤 이유로든 제스처가 끊기면 고스트를 남기지 않음
            }
            if ((e & (GestureEvent.Up | GestureEvent.Cancel)) != 0) RemoveFromClassList(liftedUssClassName);
        }
    }
}
