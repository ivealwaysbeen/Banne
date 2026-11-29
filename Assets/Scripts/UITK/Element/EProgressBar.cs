using UnityEngine;
using UnityEngine.UIElements;

namespace UITK.Element
{
    /// <summary>
    /// 게이지(HP/MP/경험치/캐스팅). 값이 바뀌면 부드럽게 따라가고 채움 폭은 정수 픽셀로 반올림한다.
    /// 엔진 ProgressBar는 폭을 퍼센트로 정해 픽셀 반올림이 안 되므로 직접 구현.
    /// </summary>
    [UxmlElement]
    public partial class EProgressBar : VisualElement
    {
        public const string ussClassName = "e-progress";
        public const string trackUssClassName = "e-progress__track";
        public const string fillUssClassName = "e-progress__fill";
        public const string labelUssClassName = "e-progress__label";

        readonly VisualElement m_Track;
        readonly VisualElement m_Fill;
        readonly Label m_Label;
        IVisualElementScheduledItem m_Anim;

        float m_Low;
        float m_High = 100f;
        float m_Value;
        float m_Display;
        float m_Velocity;
        string m_Format = "{0:0}/{1:0}";
        bool m_ShowLabel = true;

        public EProgressBar()
        {
            AddToClassList(ussClassName);
            m_Track = new VisualElement { pickingMode = PickingMode.Ignore };
            m_Track.AddToClassList(trackUssClassName);
            m_Fill = new VisualElement { pickingMode = PickingMode.Ignore };
            m_Fill.AddToClassList(fillUssClassName);
            m_Label = new Label { pickingMode = PickingMode.Ignore };
            m_Label.AddToClassList(labelUssClassName);
            m_Track.Add(m_Fill);
            hierarchy.Add(m_Track);
            hierarchy.Add(m_Label);
            RegisterCallback<GeometryChangedEvent>(_ => ApplyDisplay());
        }

        [UxmlAttribute] public float lowValue { get => m_Low; set { m_Low = value; Refresh(true); } }
        [UxmlAttribute] public float highValue { get => m_High; set { m_High = value; Refresh(true); } }

        /// <summary>값을 따라가는 시간(초). 0이면 즉시.</summary>
        [UxmlAttribute] public float smoothTime { get; set; } = 0.25f;

        /// <summary>라벨 형식. {0}=값, {1}=최대, {2}=퍼센트.</summary>
        [UxmlAttribute]
        public string labelFormat { get => m_Format; set { m_Format = value; UpdateLabel(); } }

        [UxmlAttribute]
        public bool showLabel { get => m_ShowLabel; set { m_ShowLabel = value; m_Label.style.display = value ? DisplayStyle.Flex : DisplayStyle.None; } }

        /// <summary>목표 값. 화면 표시는 smoothTime 동안 따라간다.</summary>
        [UxmlAttribute]
        public float value
        {
            get => m_Value;
            set
            {
                m_Value = Mathf.Clamp(value, Mathf.Min(m_Low, m_High), Mathf.Max(m_Low, m_High));
                Refresh(smoothTime <= 0f || panel == null);
            }
        }

        /// <summary>현재 화면에 표시 중인 값.</summary>
        public float displayValue => m_Display;

        public VisualElement fillElement => m_Fill;

        /// <summary>애니메이션 없이 즉시 설정.</summary>
        public void SetValueImmediate(float v)
        {
            m_Value = Mathf.Clamp(v, Mathf.Min(m_Low, m_High), Mathf.Max(m_Low, m_High));
            Refresh(true);
        }

        void Refresh(bool immediate)
        {
            if (immediate)
            {
                m_Display = m_Value;
                m_Velocity = 0f;
                m_Anim?.Pause();
                ApplyDisplay();
                return;
            }
            if (m_Anim == null) m_Anim = schedule.Execute(Step).Every(16);
            else m_Anim.Resume();
        }

        void Step(TimerState t)
        {
            float dt = Mathf.Max(0.001f, t.deltaTime / 1000f);
            m_Display = Mathf.SmoothDamp(m_Display, m_Value, ref m_Velocity, Mathf.Max(0.01f, smoothTime), float.PositiveInfinity, dt);
            if (Mathf.Abs(m_Display - m_Value) < (m_High - m_Low) * 0.001f)
            {
                m_Display = m_Value;
                m_Velocity = 0f;
                m_Anim.Pause();
            }
            ApplyDisplay();
        }

        void ApplyDisplay()
        {
            float range = m_High - m_Low;
            float ratio = Mathf.Abs(range) < 1e-6f ? 0f : Mathf.Clamp01((m_Display - m_Low) / range);
            float width = m_Track.contentRect.width;
            if (float.IsNaN(width) || width <= 0f) m_Fill.style.width = Length.Percent(ratio * 100f);
            else m_Fill.style.width = Mathf.Round(width * ratio); // 도트 규칙: 정수 픽셀
            UpdateLabel();
        }

        void UpdateLabel()
        {
            if (!m_ShowLabel || string.IsNullOrEmpty(m_Format)) { m_Label.text = string.Empty; return; }
            float range = m_High - m_Low;
            float pct = Mathf.Abs(range) < 1e-6f ? 0f : (m_Value - m_Low) / range * 100f;
            m_Label.text = string.Format(m_Format, m_Value, m_High, pct);
        }
    }
}
