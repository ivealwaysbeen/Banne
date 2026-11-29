using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Samples
{
    /// <summary>
    /// 퀘스트 샘플: ETabView + 필터 Toggle(전체/개별) + EListView(그룹 헤더 접기/펴기, 215행 가상화) +
    /// ETextField(Enter 검색). 퀘스트를 누르면 옆에 스냅된 QuestInfoWindow에 표시.
    /// </summary>
    [UxmlElement]
    public partial class QuestWindow : EWindow
    {
        static readonly string[] s_TabNames = { "전체", "스토리", "반복", "가이드", "이벤트" };
        static readonly string[] s_Filters = { "메인", "직업", "일반", "지역", "보스", "이벤트" };

        struct Row
        {
            public bool header;
            public int group;     // 0 진행 중, 1 시작 가능
            public SampleQuest quest;
        }

        readonly List<SampleQuest> m_Quests = SampleData.MakeQuests(5, 210, 7);
        readonly List<Row> m_Rows = new List<Row>();
        readonly bool[] m_Collapsed = new bool[2];
        readonly List<Toggle> m_FilterToggles = new List<Toggle>();
        EListView m_List;
        Toggle m_All;
        ETextField m_Search;
        string m_SearchText = string.Empty;
        SampleQuest m_Selected;
        int m_Tab;

        public QuestInfoWindow infoWindow { get; set; }

        protected override void OnBind()
        {
            var tabs = this.Q<ETabView>("quest-tabs");
            if (tabs != null)
            {
                for (int i = 0; i < s_TabNames.Length; i++) tabs.Add(new ETab(s_TabNames[i]) { showDot = i == 4 });
                tabs.activeTabChanged += (_, now) =>
                {
                    if (now is ETab t) t.showDot = false;
                    m_Tab = tabs.selectedTabIndex;
                    RebuildRows();
                };
            }

            m_All = this.Q<Toggle>("filter-all");
            var filterRow = this.Q("filter-row");
            if (filterRow != null)
            {
                foreach (var f in s_Filters)
                {
                    var t = new Toggle(f) { value = true };
                    t.AddToClassList("quest-filter");
                    t.RegisterValueChangedCallback(_ => { SyncAllToggle(); RebuildRows(); });
                    filterRow.Add(t);
                    m_FilterToggles.Add(t);
                }
            }
            if (m_All != null)
            {
                m_All.SetValueWithoutNotify(true);
                // 코드로 맞추는 값은 SetValueWithoutNotify: UI Toolkit은 이벤트 처리 중에 발생한 ChangeEvent를
                // 대기열에 넣었다가 나중에 보내므로, 플래그로 막으면 플래그가 풀린 뒤 도착해 연쇄 반응이 생긴다.
                m_All.RegisterValueChangedCallback(evt =>
                {
                    foreach (var t in m_FilterToggles) t.SetValueWithoutNotify(evt.newValue);
                    RebuildRows();
                });
            }

            m_List = this.Q<EListView>("quest-list");
            if (m_List != null)
            {
                m_List.makeItem = MakeRow;
                m_List.bindItem = BindRow;
                m_List.itemsSource = m_Rows;
            }

            m_Search = this.Q<ETextField>("search-field");
            if (m_Search != null)
            {
                m_Search.textEdition.placeholder = "검색할 내용을 입력하세요";
                m_Search.clearOnSubmit = false;
                m_Search.ignoreEmpty = false;
                m_Search.onSubmit = text =>
                {
                    m_SearchText = text?.Trim() ?? string.Empty;
                    RebuildRows();
                    int n = 0;
                    foreach (var r in m_Rows) if (!r.header) n++;
                    EToast.Show(string.IsNullOrEmpty(m_SearchText) ? "검색 해제" : "'" + m_SearchText + "' 검색 결과 " + n + "건");
                };
            }

            var help = this.Q<EButton>("help-button");
            if (help != null)
                help.handler = new CommonHandler(onClick: () => EDialog.Alert(
                    "그룹 제목을 누르면 접고 펼칩니다.\n검색어 입력 후 Enter로 검색합니다(빈 칸 Enter = 해제).", title: "퀘스트 도움말"));

            RebuildRows();
        }

        void SyncAllToggle()
        {
            if (m_All == null) return;
            bool all = true;
            foreach (var t in m_FilterToggles) all &= t.value;
            m_All.SetValueWithoutNotify(all);
        }

        bool PassesFilter(SampleQuest q)
        {
            if (m_Tab == 1 && q.category != "메인") return false;
            if (m_Tab == 2 && q.category != "일반") return false;
            if (m_Tab == 3 && q.category != "직업") return false;
            if (m_Tab == 4) return false; // 이벤트 없음
            int idx = q.category == "메인" ? 0 : q.category == "직업" ? 1 : 2;
            if (idx < m_FilterToggles.Count && !m_FilterToggles[idx].value) return false;
            if (!string.IsNullOrEmpty(m_SearchText) && q.title.IndexOf(m_SearchText, System.StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }

        void RebuildRows()
        {
            m_Rows.Clear();
            for (int g = 0; g < 2; g++)
            {
                int count = 0;
                foreach (var q in m_Quests) if (q.inProgress == (g == 0) && PassesFilter(q)) count++;
                m_Rows.Add(new Row { header = true, group = g, quest = null });
                if (m_Collapsed[g]) continue;
                foreach (var q in m_Quests)
                    if (q.inProgress == (g == 0) && PassesFilter(q))
                        m_Rows.Add(new Row { group = g, quest = q });
            }
            m_List?.Rebuild();
        }

        int GroupCount(int g)
        {
            int n = 0;
            foreach (var q in m_Quests) if (q.inProgress == (g == 0) && PassesFilter(q)) n++;
            return n;
        }

        /// <summary>한 행 = 그룹 헤더 또는 퀘스트. 같은 요소를 재사용하며 bind에서 표시를 바꾼다.</summary>
        VisualElement MakeRow()
        {
            var row = new EButton();
            row.AddToClassList("quest-row");

            var head = SampleUI.Box("quest-row__head");
            head.pickingMode = PickingMode.Ignore;
            head.Add(SampleUI.Text("", "quest-row__group"));
            head.Add(SampleUI.Text("", "quest-row__count"));
            head.Add(SampleUI.Spacer());
            head.Add(SampleUI.Text("", "quest-row__arrow"));

            var body = SampleUI.Box("quest-row__body");
            body.pickingMode = PickingMode.Ignore;
            body.Add(SampleUI.Chip("", null));
            body.Add(SampleUI.Text("", "quest-row__title"));

            foreach (var ve in head.Children()) ve.pickingMode = PickingMode.Ignore;
            foreach (var ve in body.Children()) ve.pickingMode = PickingMode.Ignore;
            row.Add(head);
            row.Add(body);
            row.handler = new CommonHandler(onClick: () => OnRowClick(row));
            return row;
        }

        void BindRow(VisualElement ve, int index)
        {
            var r = m_Rows[index];
            ve.userData = index;
            var head = ve.Q(className: "quest-row__head");
            var body = ve.Q(className: "quest-row__body");
            ve.EnableInClassList("quest-row--header", r.header);
            head.style.display = r.header ? DisplayStyle.Flex : DisplayStyle.None;
            body.style.display = r.header ? DisplayStyle.None : DisplayStyle.Flex;
            if (r.header)
            {
                head.Q<Label>(className: "quest-row__group").text = r.group == 0 ? "진행 중" : "시작 가능";
                head.Q<Label>(className: "quest-row__count").text = GroupCount(r.group).ToString();
                head.Q<Label>(className: "quest-row__arrow").text = m_Collapsed[r.group] ? "▼" : "▲";
                ve.RemoveFromClassList("quest-row--selected");
                ve.RemoveFromClassList("quest-row--available");
            }
            else
            {
                var chip = body.Q<Label>(className: "chip");
                chip.text = r.quest.category;
                chip.RemoveFromClassList("chip--main"); chip.RemoveFromClassList("chip--job"); chip.RemoveFromClassList("chip--normal");
                chip.AddToClassList("chip--" + SampleUI.QuestChipModifier(r.quest.category));
                body.Q<Label>(className: "quest-row__title").text = r.quest.title;
                ve.EnableInClassList("quest-row--available", !r.quest.inProgress);
                ve.EnableInClassList("quest-row--selected", r.quest == m_Selected);
            }
        }

        void OnRowClick(VisualElement rowElement)
        {
            if (!(rowElement.userData is int index) || index >= m_Rows.Count) return;
            var r = m_Rows[index];
            if (r.header)
            {
                m_Collapsed[r.group] = !m_Collapsed[r.group];
                RebuildRows();
                return;
            }
            m_Selected = r.quest;
            m_List.RefreshItems();
            if (infoWindow != null)
            {
                infoWindow.Show();
                infoWindow.ShowQuest(r.quest);
            }
        }

        /// <summary>정보 창에서 상태가 바뀌면 목록 갱신.</summary>
        public void OnQuestChanged(SampleQuest q, bool removed)
        {
            if (removed) { m_Quests.Remove(q); if (m_Selected == q) m_Selected = null; }
            RebuildRows();
        }
    }

    /// <summary>
    /// 퀘스트 정보 샘플: 빈 상태 안내 / 상세(EProgressBar, 보상 ESlot, EDropdown 난이도, EDialog 포기 확인).
    /// 퀘스트 창 오른쪽에 스냅된 위치로 열린다.
    /// </summary>
    [UxmlElement]
    public partial class QuestInfoWindow : EWindow
    {
        VisualElement m_Empty;
        VisualElement m_Detail;
        Label m_Title, m_Region, m_Desc;
        Label m_Chip;
        EProgressBar m_Progress;
        VisualElement m_Rewards;
        EDropdown m_Difficulty;
        EButton m_Action, m_GiveUp;
        SampleQuest m_Quest;

        public QuestWindow questWindow { get; set; }

        protected override void OnBind()
        {
            m_Empty = this.Q("empty-state");
            m_Detail = this.Q("detail");
            m_Title = this.Q<Label>("quest-title");
            m_Region = this.Q<Label>("quest-region");
            m_Desc = this.Q<Label>("quest-desc");
            m_Chip = this.Q<Label>("quest-chip");
            m_Progress = this.Q<EProgressBar>("quest-progress");
            m_Rewards = this.Q("rewards");
            m_Difficulty = this.Q<EDropdown>("difficulty");
            m_Action = this.Q<EButton>("action-button");
            m_GiveUp = this.Q<EButton>("giveup-button");
            var arrow = this.Q<EImage>("empty-arrow");
            if (arrow != null) arrow.image = SampleArt.Glyph("arrow");

            if (m_Difficulty != null)
            {
                m_Difficulty.choices = new List<string> { "쉬움", "보통", "어려움", "악몽" };
                m_Difficulty.index = 1;
                m_Difficulty.onChanged = i => EToast.Show("난이도: " + m_Difficulty.value);
            }
            if (m_Action != null) m_Action.handler = new CommonHandler(onClick: DoAction);
            if (m_GiveUp != null) m_GiveUp.handler = new CommonHandler(onClick: AskGiveUp);
            ShowQuest(null);
        }

        public void ShowQuest(SampleQuest q)
        {
            m_Quest = q;
            if (m_Empty == null) return;
            m_Empty.style.display = q == null ? DisplayStyle.Flex : DisplayStyle.None;
            m_Detail.style.display = q == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (q == null) return;

            m_Title.text = q.title;
            m_Region.text = q.region;
            m_Desc.text = q.description;
            m_Chip.text = q.category;
            m_Chip.RemoveFromClassList("chip--main"); m_Chip.RemoveFromClassList("chip--job"); m_Chip.RemoveFromClassList("chip--normal");
            m_Chip.AddToClassList("chip--" + SampleUI.QuestChipModifier(q.category));
            m_Progress.highValue = q.goal;
            m_Progress.labelFormat = "{0:0} / {1:0}";
            m_Progress.SetValueImmediate(q.progress);
            m_Action.text = !q.inProgress ? "수락" : q.progress >= q.goal ? "완료" : "진행 +1";
            m_GiveUp.style.display = q.inProgress ? DisplayStyle.Flex : DisplayStyle.None;

            m_Rewards.Clear();
            var rnd = new System.Random(q.title.GetHashCode());
            for (int i = 0; i < 3; i++)
            {
                var slot = new ESlot { icon = SampleArt.Icon(rnd.Next(1, 99999), (float)rnd.NextDouble()), count = rnd.Next(1, 30), draggable = false, acceptDrop = false };
                slot.AddToClassList("reward-slot");
                string rewardName = "보상 상자 " + (i + 1);
                ETooltip.Register(slot, "<b>" + rewardName + "</b>\n퀘스트 완료 시 획득");
                m_Rewards.Add(slot);
            }
            var exp = SampleUI.Text("EXP +" + (q.goal * 1200).ToString("N0"), "reward-exp");
            m_Rewards.Add(exp);
        }

        void DoAction()
        {
            var q = m_Quest;
            if (q == null) return;
            if (!q.inProgress)
            {
                q.inProgress = true;
                EToast.Show("퀘스트 수락: " + q.title);
            }
            else if (q.progress < q.goal)
            {
                q.progress++;
                m_Progress.value = q.progress; // 부드럽게 차오름
                if (q.progress >= q.goal) m_Action.text = "완료";
                return;
            }
            else
            {
                EToast.Show("<color=#ffd76a>퀘스트 완료!</color> " + q.title);
                SampleGame.GainExp(0.08f);
                questWindow?.OnQuestChanged(q, removed: true);
                ShowQuest(null);
                return;
            }
            questWindow?.OnQuestChanged(q, removed: false);
            ShowQuest(q);
        }

        void AskGiveUp()
        {
            var q = m_Quest;
            if (q == null) return;
            EDialog.Show("<b>" + q.title + "</b>\n퀘스트를 포기하시겠습니까?\n진행 상황이 초기화됩니다.", ok: () =>
            {
                q.inProgress = false;
                q.progress = 0;
                EToast.Show("퀘스트를 포기했습니다.");
                questWindow?.OnQuestChanged(q, removed: false);
                ShowQuest(q);
            }, title: "퀘스트 포기", okText: "포기", cancelText: "취소");
        }
    }
}
