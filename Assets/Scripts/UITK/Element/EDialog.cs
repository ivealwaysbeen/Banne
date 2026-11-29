using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Manager;

namespace UITK.Element
{
    /// <summary>
    /// 시스템 팝업(확인/경고). System 레이어에 뒤를 어둡게 덮고 입력을 막는다. 여러 개면 쌓인다.
    /// <code>
    /// EDialog.Show("정말 버리시겠습니까?", ok: () => Discard(item), cancel: null);
    /// EDialog.Alert("서버 연결이 끊어졌습니다.");
    /// </code>
    /// 내부 버튼은 EButton + CommonHandler(onClick)로 연결된다. Esc = 취소(없으면 확인).
    /// </summary>
    [UxmlElement]
    public partial class EDialog : VisualElement
    {
        public const string ussClassName = "e-dialog";
        public const string dimUssClassName = "e-dialog-dim";
        public const string boxUssClassName = "e-dialog__box";
        public const string titleUssClassName = "e-dialog__title";
        public const string messageUssClassName = "e-dialog__message";
        public const string buttonsUssClassName = "e-dialog__buttons";
        public const string okUssClassName = "e-dialog__ok";
        public const string cancelUssClassName = "e-dialog__cancel";

        static readonly List<EDialog> s_Stack = new List<EDialog>();

        readonly VisualElement m_Box;
        readonly Label m_Title;
        readonly Label m_Message;
        readonly EButton m_Ok;
        readonly EButton m_Cancel;
        Action m_OnOk;
        Action m_OnCancel;

        public EDialog()
        {
            AddToClassList(dimUssClassName);
            pickingMode = PickingMode.Position; // 뒤쪽 입력 차단
            UIManager.StretchFull(this);

            m_Box = new VisualElement();
            m_Box.AddToClassList(ussClassName);
            m_Box.AddToClassList(boxUssClassName);
            m_Title = new Label();
            m_Title.AddToClassList(titleUssClassName);
            m_Message = new Label();
            m_Message.AddToClassList(messageUssClassName);
            var buttons = new VisualElement();
            buttons.AddToClassList(buttonsUssClassName);
            m_Ok = new EButton("확인");
            m_Ok.AddToClassList(okUssClassName);
            m_Cancel = new EButton("취소");
            m_Cancel.AddToClassList(cancelUssClassName);
            m_Ok.handler = new CommonHandler(onClick: Confirm);
            m_Cancel.handler = new CommonHandler(onClick: Cancel);
            buttons.Add(m_Ok);
            buttons.Add(m_Cancel);

            m_Box.Add(m_Title);
            m_Box.Add(m_Message);
            m_Box.Add(buttons);
            Add(m_Box);
        }

        public static int openCount => s_Stack.Count;

        /// <summary>확인/취소 2버튼.</summary>
        public static EDialog Show(string message, Action ok, Action cancel = null, string title = null,
            string okText = "확인", string cancelText = "취소")
        {
            var d = new EDialog();
            d.Setup(title, message, okText, cancelText, ok, cancel, showCancel: true);
            d.Open();
            return d;
        }

        /// <summary>확인 1버튼(경고/알림).</summary>
        public static EDialog Alert(string message, Action ok = null, string title = null, string okText = "확인")
        {
            var d = new EDialog();
            d.Setup(title, message, okText, null, ok, null, showCancel: false);
            d.Open();
            return d;
        }

        /// <summary>맨 위 다이얼로그를 취소(Esc). 닫았으면 true.</summary>
        public static bool CancelTop()
        {
            if (s_Stack.Count == 0) return false;
            var top = s_Stack[s_Stack.Count - 1];
            if (top.m_Cancel.style.display != DisplayStyle.None) top.Cancel();
            else top.Confirm();
            return true;
        }

        void Setup(string title, string message, string okText, string cancelText, Action ok, Action cancel, bool showCancel)
        {
            m_Title.text = title ?? string.Empty;
            m_Title.style.display = string.IsNullOrEmpty(title) ? DisplayStyle.None : DisplayStyle.Flex;
            m_Message.text = message;
            m_Ok.text = okText;
            m_Cancel.text = cancelText ?? string.Empty;
            m_Cancel.style.display = showCancel ? DisplayStyle.Flex : DisplayStyle.None;
            m_OnOk = ok;
            m_OnCancel = cancel;
        }

        void Open()
        {
            var mgr = UIManager.Instance;
            if (mgr == null) { Debug.LogError("[UITK] UIManager가 없습니다."); return; }
            if (!mgr.isReady) { mgr.WhenReady(Open); return; }
            ETooltip.Hide();
            mgr.GetLayer(UILayer.System).Add(this);
            s_Stack.Add(this);
            UIManager.PlaySound(UISound.Open);
            schedule.Execute(() => m_Ok.Focus());
        }

        public void Close()
        {
            s_Stack.Remove(this);
            RemoveFromHierarchy();
        }

        void Confirm()
        {
            Close();
            m_OnOk?.Invoke();
        }

        void Cancel()
        {
            Close();
            m_OnCancel?.Invoke();
        }
    }
}
