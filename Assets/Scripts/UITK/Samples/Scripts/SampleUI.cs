using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Samples
{
    /// <summary>샘플 공용 UI 조각.</summary>
    public static class SampleUI
    {
        public static Label Text(string text, string className = null)
        {
            var l = new Label(text);
            if (className != null) l.AddToClassList(className);
            return l;
        }

        public static VisualElement Box(string className, params VisualElement[] children)
        {
            var ve = new VisualElement();
            if (className != null)
                foreach (var c in className.Split(' ')) ve.AddToClassList(c);
            foreach (var c in children) if (c != null) ve.Add(c);
            return ve;
        }

        public static VisualElement Spacer()
        {
            var ve = new VisualElement { pickingMode = PickingMode.Ignore };
            ve.style.flexGrow = 1;
            return ve;
        }

        /// <summary>카테고리 칩(메인/직업/일반 등).</summary>
        public static Label Chip(string text, string modifier)
        {
            var l = Text(text, "chip");
            if (!string.IsNullOrEmpty(modifier)) l.AddToClassList("chip--" + modifier);
            return l;
        }

        public static string QuestChipModifier(string category) =>
            category == "메인" ? "main" : category == "직업" ? "job" : "normal";

        public static EButton IconButton(string name, string glyph, string tooltip, System.Action onClick)
        {
            var b = new EButton { name = name };
            b.AddToClassList("e-button--square");
            b.icon = new Background { texture = SampleArt.Glyph(glyph) };
            b.handler = new CommonHandler(onClick: onClick);
            if (!string.IsNullOrEmpty(tooltip)) ETooltip.Register(b, tooltip);
            return b;
        }

        /// <summary>아이템 툴팁(아무 UI나 넣는 예): 이름(등급색), 아이콘, 능력치, 설명.</summary>
        public static VisualElement ItemTooltip(SampleItem item)
        {
            if (item == null) return null;
            var root = Box("tip");
            var name = Text(item.name, "tip__name");
            if (!string.IsNullOrEmpty(item.grade)) name.AddToClassList("tip__name--" + item.grade);
            root.Add(name);
            if (!string.IsNullOrEmpty(item.grade)) root.Add(Text(GradeName(item.grade) + " 아이템", "tip__grade"));
            var row = Box("tip__row");
            var icon = new EImage { image = item.Icon };
            icon.AddToClassList("tip__icon");
            row.Add(icon);
            var stats = Box("tip__stats");
            if (item.category == ItemCategory.Equip)
            {
                stats.Add(Text("공격력 +" + item.attack, "tip__stat"));
                stats.Add(Text("방어력 +" + item.defense, "tip__stat"));
            }
            else
            {
                stats.Add(Text("보유 수량 " + item.count, "tip__stat"));
            }
            if (item.locked) stats.Add(Text("잠금 상태", "tip__locked"));
            row.Add(stats);
            root.Add(row);
            root.Add(Text(item.description, "tip__desc"));
            root.Add(Text("우클릭/더블클릭: 사용 · 끌어서 이동", "tip__hint"));
            return root;
        }

        public static VisualElement SkillTooltip(SampleSkill s)
        {
            if (s == null) return null;
            var root = Box("tip");
            root.Add(Text(s.name, "tip__name"));
            root.Add(Text((s.passive ? "패시브" : "액티브") + " · 레벨 " + s.level + " / " + s.maxLevel, "tip__grade"));
            root.Add(Text(s.description, "tip__desc"));
            if (!s.passive) root.Add(Text("재사용 대기 " + s.cooldownTime.ToString("0.0") + "초", "tip__stat"));
            root.Add(Text("퀵슬롯으로 끌어다 놓을 수 있습니다", "tip__hint"));
            return root;
        }

        public static string GradeName(string grade) => grade switch
        {
            "rare" => "레어",
            "epic" => "에픽",
            "unique" => "유니크",
            "legend" => "레전드",
            _ => "일반",
        };
    }
}
