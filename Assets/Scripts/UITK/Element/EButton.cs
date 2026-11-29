using UnityEngine.UIElements;

namespace UITK.Element
{
    /// <summary>
    /// 버튼. onClick은 좌클릭/탭/Enter·게임패드 submit 모두에서 호출되고,
    /// 우클릭·롱프레스·더블클릭·호버는 CommonHandler로 받는다. 눌림 표현은 USS(:active tint).
    /// <code>button.handler = new CommonHandler(onClick: Buy, onRightClick: ShowInfo);</code>
    /// </summary>
    [UxmlElement]
    public partial class EButton : Button, IHandlerTarget
    {
        public new const string ussClassName = "e-button";
        public new const string iconUssClassName = "e-button__icon";

        readonly CommonHandlerManipulator m_Manipulator;
        Image m_Icon;

        public EButton() : this(null) { }

        public EButton(string text) : base()
        {
            AddToClassList(ussClassName);
            this.text = text ?? string.Empty;
            m_Manipulator = new CommonHandlerManipulator(emitClick: false);
            this.AddManipulator(m_Manipulator);
            clicked += m_Manipulator.NotifyExternalClick;
        }

        public CommonHandler handler
        {
            get => m_Manipulator.handler;
            set => m_Manipulator.handler = value;
        }

        /// <summary>버튼 앞에 붙는 아이콘(선택).</summary>
        public Background icon
        {
            get => m_Icon != null ? m_Icon.style.backgroundImage.value : default;
            set
            {
                if (m_Icon == null)
                {
                    m_Icon = new Image { pickingMode = PickingMode.Ignore };
                    m_Icon.AddToClassList(iconUssClassName);
                    Insert(0, m_Icon);
                }
                m_Icon.style.backgroundImage = value;
            }
        }

        /// <summary>코드/키 바인딩으로 클릭을 발생시킨다(onClick + 사운드).</summary>
        public void Click()
        {
            if (!enabledInHierarchy) return;
            m_Manipulator.NotifyExternalClick();
        }
    }
}
