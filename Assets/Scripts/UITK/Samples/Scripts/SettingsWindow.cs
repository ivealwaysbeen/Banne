using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;
using UITK.Manager;

namespace UITK.Samples
{
    /// <summary>
    /// 설정 샘플: ESlider(step, 휠), EDropdown, 엔진 Toggle/RadioButtonGroup/Foldout/IntegerField, EDialog/EToast 테스트.
    /// </summary>
    [UxmlElement]
    public partial class SettingsWindow : EWindow
    {
        protected override void OnBind()
        {
            BindSlider("bgm-slider", "bgm-value");
            BindSlider("sfx-slider", "sfx-value");

            var lang = this.Q<EDropdown>("language");
            if (lang != null)
            {
                lang.choices = new List<string> { "한국어", "English", "日本語", "中文", "Español", "Deutsch", "Français", "Português", "Русский", "ไทย" };
                lang.index = 0;
                lang.onChanged = i => EToast.Show("언어: " + lang.value);
            }

            var plates = this.Q<Toggle>("show-nameplates");
            if (plates != null)
            {
                plates.SetValueWithoutNotify(true);
                plates.RegisterValueChangedCallback(e =>
                {
                    var world = UIManager.Instance != null ? UIManager.Instance.worldRoot : null;
                    if (world != null) world.style.display = e.newValue ? DisplayStyle.Flex : DisplayStyle.None;
                });
            }

            var quality = this.Q<RadioButtonGroup>("quality");
            if (quality != null)
            {
                quality.choices = new List<string> { "낮음", "보통", "높음" };
                quality.SetValueWithoutNotify(1);
                quality.RegisterValueChangedCallback(e => EToast.Show("그래픽 품질: " + new[] { "낮음", "보통", "높음" }[Mathf.Clamp(e.newValue, 0, 2)]));
            }

            Wire("test-dialog", () => EDialog.Show("확인 창 테스트입니다.\n여러 개를 겹쳐 열 수 있습니다.",
                ok: () => EDialog.Alert("두 번째 창(Esc로도 닫힘)", title: "알림"),
                cancel: () => EToast.Show("취소했습니다."), title: "시스템"));
            Wire("test-toast", () => EToast.Show("토스트 " + Random.Range(1, 1000)));
            Wire("reset-positions", () => EDialog.Show("저장된 창 위치를 모두 지울까요?\n(다음 실행 때 기본 위치로 열립니다)", ok: () =>
            {
                var store = UIManager.Instance.windowPositionStore;
                foreach (var id in new[] { "SkillWindow", "InventoryWindow", "QuestWindow", "QuestInfoWindow", "SettingsWindow" })
                    foreach (var o in new[] { "landscape", "portrait" })
                        store.Delete(id + "." + o);
                EToast.Show("창 위치를 초기화했습니다.");
            }, title: "창 위치 초기화"));

            var info = this.Q<Label>("scale-info");
            if (info != null)
                schedule.Execute(() =>
                {
                    var m = UIManager.Instance;
                    if (m != null)
                        info.text = Screen.width + "×" + Screen.height + " · 배율 " + m.pixelScale + "x · " + (m.orientation == ScreenOrientationMode.Landscape ? "가로" : "세로");
                }).Every(500);
        }

        void BindSlider(string sliderName, string labelName)
        {
            var s = this.Q<ESlider>(sliderName);
            var l = this.Q<Label>(labelName);
            if (s == null) return;
            if (l != null)
            {
                l.text = s.value.ToString("0");
                s.RegisterValueChangedCallback(e => l.text = e.newValue.ToString("0"));
            }
        }

        void Wire(string name, System.Action onClick)
        {
            var b = this.Q<EButton>(name);
            if (b != null) b.handler = new CommonHandler(onClick: onClick);
        }
    }
}
