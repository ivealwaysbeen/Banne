using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Manager
{
    /// <summary>
    /// 최소 키 바인딩: 키코드 ↔ 버튼 참조 직접 연결. 같은 키를 다시 Bind하면 기존 연결을 교체한다.
    /// 입력칸(TextField)에 포커스가 있으면 동작하지 않는다.
    /// <code>KeyBoard.Bind(Key.I, inventoryButton);</code>
    /// </summary>
    public static class KeyBoard
    {
        static readonly Dictionary<Key, EButton> s_Bindings = new Dictionary<Key, EButton>();
        static readonly List<Key> s_Keys = new List<Key>();

        public static void Bind(Key key, EButton button)
        {
            if (button == null) { Unbind(key); return; }
            if (!s_Bindings.ContainsKey(key)) s_Keys.Add(key);
            s_Bindings[key] = button;
        }

        public static void Unbind(Key key)
        {
            if (s_Bindings.Remove(key)) s_Keys.Remove(key);
        }

        public static void UnbindAll()
        {
            s_Bindings.Clear();
            s_Keys.Clear();
        }

        public static bool TryGetButton(Key key, out EButton button) => s_Bindings.TryGetValue(key, out button);

        /// <summary>입력칸에 포커스가 있는지.</summary>
        public static bool IsTextInputFocused(IPanel panel)
        {
            var focused = panel?.focusController?.focusedElement as VisualElement;
            if (focused == null) return false;
            return focused is TextField || focused.GetFirstAncestorOfType<TextField>() != null;
        }

        /// <summary>UIManager.Update에서 호출.</summary>
        internal static void Tick(IPanel panel)
        {
            var kb = Keyboard.current;
            if (kb == null || s_Keys.Count == 0) return;
            if (IsTextInputFocused(panel)) return;
            for (int i = 0; i < s_Keys.Count; i++)
            {
                var key = s_Keys[i];
                if (!kb[key].wasPressedThisFrame) continue;
                var button = s_Bindings[key];
                if (button != null && button.panel != null && button.enabledInHierarchy)
                    button.Click();
            }
        }
    }
}
