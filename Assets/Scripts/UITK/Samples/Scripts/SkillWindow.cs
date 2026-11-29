using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Samples
{
    /// <summary>
    /// 스킬 창 샘플: ETabView(배지) + EScrollView(섹션별 2열 카드) + ESlot(쿨다운, 퀵슬롯으로 드래그) + ETooltip(커스텀 UI).
    /// </summary>
    [UxmlElement]
    public partial class SkillWindow : EWindow
    {
        static readonly string[] s_TabNames = { "기본", "1차", "2차", "3차", "4차", "각성", "특수" };

        ETabView m_Tabs;
        Label m_PageTitle;
        EScrollView m_Scroll;
        readonly List<(ESlot slot, SampleSkill skill)> m_Cards = new List<(ESlot, SampleSkill)>();
        readonly Dictionary<int, (List<SampleSkill>, List<SampleSkill>)> m_Cache = new Dictionary<int, (List<SampleSkill>, List<SampleSkill>)>();
        int m_Page = -1;

        protected override void OnBind()
        {
            m_Tabs = this.Q<ETabView>("skill-tabs");
            m_PageTitle = this.Q<Label>("page-title");
            m_Scroll = this.Q<EScrollView>("skill-scroll");
            var icon = this.Q<EImage>("page-icon");
            if (icon != null) icon.image = SampleArt.Glyph("book");

            if (m_Tabs != null)
            {
                for (int i = 0; i < s_TabNames.Length; i++)
                {
                    var tab = new ETab(s_TabNames[i]);
                    if (i == 5) tab.showDot = true; // 새 스킬 알림 예시
                    m_Tabs.Add(tab);
                }
                m_Tabs.activeTabChanged += (_, now) =>
                {
                    if (now is ETab t) t.showDot = false;
                    BuildPage(m_Tabs.selectedTabIndex);
                };
            }

            Wire("sp-button", () => EToast.Show("남은 스킬 포인트가 없습니다."));
            Wire("ride-button", () => EToast.Show("탈것 목록을 엽니다."));
            Wire("guild-button", () => EToast.Show("길드에 가입되어 있지 않습니다."));
            Wire("link-button", () => EToast.Show("공유 스킬이 없습니다."));
            Wire("fav-button", () => EToast.Show("즐겨찾기에 추가했습니다."));
            Wire("seq-button", () => EToast.Show("스킬 순서 편집"));
            Wire("macro-button", () => EToast.Show("매크로 설정"));
            Wire("help-button", () => EDialog.Alert(
                "스킬 아이콘을 더블클릭/우클릭하면 사용합니다.\n아이콘을 끌어서 화면 아래 퀵슬롯에 놓을 수 있습니다.\n(폰: 잠깐 눌러 집은 뒤 끌기)", title: "도움말"));

            BuildPage(0);
            schedule.Execute(UpdateCooldowns).Every(50);
        }

        void Wire(string name, System.Action onClick)
        {
            var b = this.Q<EButton>(name);
            if (b != null) b.handler = new CommonHandler(onClick: onClick);
        }

        void BuildPage(int page)
        {
            if (page == m_Page || m_Scroll == null) return;
            m_Page = page;
            if (m_PageTitle != null) m_PageTitle.text = s_TabNames[Mathf.Clamp(page, 0, s_TabNames.Length - 1)] + " 스킬";
            if (!m_Cache.TryGetValue(page, out var data)) m_Cache[page] = data = SampleData.MakeSkills(page);

            m_Scroll.Clear();
            m_Cards.Clear();
            AddSection("공격 / 버프 액티브", "ACTIVE POINT", "active", data.Item1);
            AddSection("강화 패시브", "PASSIVE POINT", "passive", data.Item2);
            m_Scroll.scrollOffset = Vector2.zero;
        }

        void AddSection(string title, string pointLabel, string modifier, List<SampleSkill> skills)
        {
            var header = SampleUI.Box("skill-section skill-section--" + modifier);
            header.Add(SampleUI.Text(title, "skill-section__title"));
            header.Add(SampleUI.Spacer());
            var pill = SampleUI.Box("skill-pill");
            pill.Add(SampleUI.Text(pointLabel, "skill-pill__label"));
            pill.Add(SampleUI.Text("0", "skill-pill__value"));
            header.Add(pill);
            m_Scroll.Add(header);

            var grid = SampleUI.Box("skill-grid");
            foreach (var s in skills) grid.Add(MakeCard(s));
            if (skills.Count % 2 == 1) grid.Add(MakeEmptyCard());
            m_Scroll.Add(grid);
        }

        VisualElement MakeCard(SampleSkill skill)
        {
            var card = SampleUI.Box("skill-card");
            if (skill.level == 0) card.AddToClassList("skill-card--unlearned");

            var slot = new ESlot { icon = skill.Icon, dragData = skill, acceptDrop = false };
            slot.AddToClassList("skill-card__slot");
            slot.draggable = !skill.passive && skill.level > 0;
            slot.handler = new CommonHandler(
                onDoubleClick: () => SampleGame.UseSkill(skill),
                onRightClick: () => SampleGame.UseSkill(skill));
            ETooltip.Register(slot, () => SampleUI.SkillTooltip(skill));
            card.Add(slot);

            var info = SampleUI.Box("skill-card__info");
            info.Add(SampleUI.Text(skill.name, "skill-card__name"));
            var row = SampleUI.Box("skill-card__row");
            row.Add(SampleUI.Text(skill.level + " / " + skill.maxLevel, "skill-card__level"));
            if (skill.maxLevel > 1) row.Add(SampleUI.Chip("+" + (skill.maxLevel - skill.level), "level"));
            info.Add(row);
            card.Add(info);

            // 레벨업 버튼(+)
            if (skill.level < skill.maxLevel)
            {
                var up = new EButton("+");
                up.AddToClassList("skill-card__up");
                up.handler = new CommonHandler(onClick: () =>
                {
                    skill.level++;
                    m_Page = -1;
                    BuildPage(m_Tabs != null ? m_Tabs.selectedTabIndex : 0);
                    EToast.Show(skill.name + " 레벨 " + skill.level);
                });
                card.Add(up);
            }

            m_Cards.Add((slot, skill));
            return card;
        }

        static VisualElement MakeEmptyCard()
        {
            var card = SampleUI.Box("skill-card skill-card--empty");
            var star = new EImage { image = SampleArt.Glyph("star") };
            star.AddToClassList("skill-card__star");
            card.Add(star);
            return card;
        }

        void UpdateCooldowns()
        {
            if (!isShown) return;
            float now = Time.time;
            foreach (var (slot, skill) in m_Cards) slot.cooldown = skill.CooldownRatio(now);
        }
    }
}
