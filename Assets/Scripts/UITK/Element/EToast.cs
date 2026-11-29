using UnityEngine.UIElements;
using UITK.Manager;

namespace UITK.Element
{
    /// <summary>
    /// 잠깐 떴다 사라지는 알림. 상단 중앙에 아래로 쌓이며 최대 개수를 넘으면 오래된 것부터 사라진다.
    /// <code>EToast.Show("아이템을 획득했습니다.");</code>
    /// </summary>
    [UxmlElement]
    public partial class EToast : VisualElement
    {
        public const string ussClassName = "e-toast";
        public const string labelUssClassName = "e-toast__label";
        public const string ContainerUssClassName = "e-toast-container";

        readonly Label m_Label;

        public EToast() : this(string.Empty) { }

        public EToast(string text)
        {
            AddToClassList(ussClassName);
            pickingMode = PickingMode.Ignore;
            m_Label = new Label(text) { pickingMode = PickingMode.Ignore, enableRichText = true };
            m_Label.AddToClassList(labelUssClassName);
            Add(m_Label);
        }

        [UxmlAttribute]
        public string text { get => m_Label.text; set => m_Label.text = value; }

        public static void Show(string text)
        {
            var mgr = UIManager.Instance;
            if (mgr == null) return;
            if (!mgr.isReady) { mgr.WhenReady(() => Show(text)); return; }
            mgr.toast.Show(text);
        }
    }
}
