using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Samples
{
    /// <summary>
    /// 인벤토리 샘플: ETabView(숫자 배지) + EGridView(300칸 가상화) + ESlot 드래그 앤 드롭/잠금/등급 +
    /// 아이템 툴팁(커스텀 UI) + 우클릭 사용 + 밖에 놓으면 버리기 확인(EDialog).
    /// </summary>
    [UxmlElement]
    public partial class InventoryWindow : EWindow
    {
        public const int Capacity = 300;
        static readonly (string name, ItemCategory cat, int filled)[] s_Tabs =
        {
            ("장비", ItemCategory.Equip, 212), ("소비", ItemCategory.Consume, 40), ("기타", ItemCategory.Etc, 64),
            ("설치", ItemCategory.Install, 0), ("캐시", ItemCategory.Cash, 0), ("치장", ItemCategory.Cosmetic, 0),
        };

        readonly Dictionary<int, List<SampleItem>> m_Bags = new Dictionary<int, List<SampleItem>>();
        ETabView m_Tabs;
        EGridView m_Grid;
        Label m_Capacity;
        Toggle m_LockMode;
        List<SampleItem> m_Current;
        bool m_Compact;

        public List<SampleItem> currentBag => m_Current;

        protected override void OnBind()
        {
            m_Tabs = this.Q<ETabView>("inv-tabs");
            m_Grid = this.Q<EGridView>("inv-grid");
            m_Capacity = this.Q<Label>("capacity");
            m_LockMode = this.Q<Toggle>("lock-toggle");

            for (int i = 0; i < s_Tabs.Length; i++)
            {
                var tab = new ETab(s_Tabs[i].name);
                if (i == 0) tab.badgeCount = 3;   // 새 아이템 3개
                if (i == 1) tab.showDot = true;
                m_Tabs?.Add(tab);
            }
            if (m_Tabs != null)
                m_Tabs.activeTabChanged += (_, now) =>
                {
                    if (now is ETab t) { t.badgeCount = 0; t.showDot = false; }
                    SelectBag(m_Tabs.selectedTabIndex);
                };

            // 제목줄 추가 버튼(−: 작게, +: 크게)
            var minus = new EButton("−");
            minus.AddToClassList("e-button--square");
            minus.handler = new CommonHandler(onClick: () => SetCompact(true));
            var plus = new EButton("+");
            plus.AddToClassList("e-button--square");
            plus.handler = new CommonHandler(onClick: () => SetCompact(false));
            headerExtra.Add(minus);
            headerExtra.Add(plus);

            Wire("sort-button", SortBag);
            Wire("pin-button", () => { snappable = !snappable; EToast.Show(snappable ? "창 스냅 켜짐" : "창 스냅 꺼짐"); });
            Wire("disassemble-button", () => EToast.Show("분해할 아이템을 선택하세요."));
            Wire("combine-button", () => EToast.Show("합성 창을 엽니다."));
            Wire("upgrade-button", () => EToast.Show("강화 창을 엽니다."));
            Wire("help-button", () => EDialog.Alert(
                "아이템을 끌어서 다른 칸이나 퀵슬롯에 놓을 수 있습니다.\n창 밖(빈 화면)에 놓으면 버리기 확인이 뜹니다.\n우클릭·더블클릭: 사용, 자물쇠 모드: 클릭으로 잠금.", title: "인벤토리 도움말"));

            var coin = this.Q<EImage>("coin-icon");
            if (coin != null) coin.image = SampleArt.Glyph("coin");
            var point = this.Q<EImage>("point-icon");
            if (point != null) point.image = SampleArt.Glyph("point");
            var money = this.Q<Label>("money-label");
            if (money != null) money.text = SampleData.FormatMoney(28012961896L);
            var pts = this.Q<Label>("point-label");
            if (pts != null) pts.text = "668";

            var footer = this.Q("footer-icons");
            if (footer != null)
            {
                string[] tips = { "장비창", "상점", "보관함", "펫", "제작", "우편" };
                for (int i = 0; i < tips.Length; i++)
                {
                    string tip = tips[i];
                    footer.Add(SampleUI.IconButton("footer-" + i, "box", tip, () => EToast.Show(tip + " 열기")));
                }
            }

            if (m_Grid != null)
            {
                m_Grid.makeItem = MakeSlot;
                m_Grid.bindItem = BindSlot;
            }
            SelectBag(0);
        }

        void Wire(string name, System.Action onClick)
        {
            var b = this.Q<EButton>(name);
            if (b != null) b.handler = new CommonHandler(onClick: onClick);
        }

        List<SampleItem> Bag(int i)
        {
            if (!m_Bags.TryGetValue(i, out var bag))
                m_Bags[i] = bag = SampleData.MakeInventory(s_Tabs[i].cat, Capacity, s_Tabs[i].filled, 42 + i * 101);
            return bag;
        }

        void SelectBag(int i)
        {
            m_Current = Bag(Mathf.Clamp(i, 0, s_Tabs.Length - 1));
            if (m_Grid != null)
            {
                m_Grid.itemsSource = m_Current;
                m_Grid.scrollOffset = Vector2.zero;
            }
            UpdateCapacity();
        }

        void UpdateCapacity()
        {
            if (m_Capacity == null || m_Current == null) return;
            int n = 0;
            foreach (var it in m_Current) if (it != null) n++;
            m_Capacity.text = n + " / " + m_Current.Count;
        }

        void SetCompact(bool compact)
        {
            m_Compact = compact;
            EnableInClassList("inventory-window--compact", compact);
        }

        /// <summary>칸 생성: 핸들러는 여기서 한 번만 걸고, 클릭 시 slot.index로 "현재" 데이터를 읽는다(재사용 슬롯 패턴).</summary>
        VisualElement MakeSlot()
        {
            var slot = new ESlot();
            slot.AddToClassList("inv-slot");
            slot.handler = new CommonHandler(
                onClick: () => OnSlotClick(slot),
                onDoubleClick: () => UseItem(slot.index),
                onRightClick: () => UseItem(slot.index));
            slot.canDrop = from => from.dragData is SampleItem;
            slot.onDrop = from => OnDrop(from, slot);
            slot.onDropOutside = () => AskDiscard(slot.index);
            // 인벤토리: 터치에서 탭 = 툴팁, 더블탭 = 장착/사용, 잠깐 눌러 끌기 = 이동
            ETooltip.Register(slot, () => SampleUI.ItemTooltip(slot.dragData as SampleItem), TooltipTouchMode.Tap);
            return slot;
        }

        void BindSlot(VisualElement ve, int index)
        {
            var slot = (ESlot)ve;
            var item = m_Current != null && index < m_Current.Count ? m_Current[index] : null;
            slot.index = index;
            slot.dragData = item;
            slot.icon = item?.Icon;
            slot.count = item?.count ?? 0;
            slot.grade = item?.grade;
            slot.locked = item != null && item.locked;
        }

        void OnSlotClick(ESlot slot)
        {
            if (m_LockMode == null || !m_LockMode.value) return;
            var item = m_Current[slot.index];
            if (item == null) return;
            item.locked = !item.locked;
            m_Grid.RefreshItem(slot.index);
            EToast.Show(item.name + (item.locked ? " 잠금" : " 잠금 해제"));
        }

        void OnDrop(ESlot from, ESlot to)
        {
            // 같은 인벤토리 칸끼리: 교환(실제 게임이라면 여기서 서버 요청)
            if (from.ClassListContains("inv-slot"))
            {
                (m_Current[from.index], m_Current[to.index]) = (m_Current[to.index], m_Current[from.index]);
                m_Grid.RefreshItem(from.index);
                m_Grid.RefreshItem(to.index);
            }
        }

        void UseItem(int index)
        {
            var item = m_Current[index];
            if (item == null) return;
            if (item.category == ItemCategory.Equip)
            {
                EToast.Show("<color=#8fd8ff>" + item.name + "</color> 장착");
                return;
            }
            item.count--;
            EToast.Show(item.name + " 사용 (남은 " + item.count + "개)");
            if (item.count <= 0) m_Current[index] = null;
            m_Grid.RefreshItem(index);
            UpdateCapacity();
            SampleGame.Heal(0.15f);
        }

        void AskDiscard(int index)
        {
            var item = m_Current[index];
            if (item == null) return;
            if (item.locked) { EDialog.Alert("잠긴 아이템은 버릴 수 없습니다.", title: "알림"); return; }
            var bag = m_Current;
            EDialog.Show("<b>" + item.name + "</b>을(를) 버리시겠습니까?", ok: () =>
            {
                if (bag[index] != item) return;
                bag[index] = null;
                if (bag == m_Current) m_Grid.RefreshItem(index);
                UpdateCapacity();
                EToast.Show(item.name + "을(를) 버렸습니다.");
            }, title: "아이템 버리기");
        }

        void SortBag()
        {
            if (m_Current == null) return;
            int Rank(SampleItem it) => it == null ? 99 : it.grade switch { "legend" => 0, "unique" => 1, "epic" => 2, "rare" => 3, _ => 4 };
            var sorted = new List<SampleItem>(m_Current);
            sorted.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            for (int i = 0; i < sorted.Count; i++) m_Current[i] = sorted[i];
            m_Grid.RefreshItems();
            EToast.Show("등급순으로 정렬했습니다.");
        }
    }
}
