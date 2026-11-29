using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using UITK.Element;
using UITK.Manager;

namespace UITK.Samples
{
    /// <summary>샘플 게임 상태(HP/MP/EXP, 스킬 사용). UI 코드에서 호출하는 "게임 쪽" 역할.</summary>
    public static class SampleGame
    {
        public static float hp = 1f, mp = 1f, exp = 0.35f;
        public static int level = 37;

        public static void UseSkill(SampleSkill skill)
        {
            if (skill == null) return;
            if (skill.passive) { EToast.Show(skill.name + "은(는) 패시브 스킬입니다."); return; }
            if (skill.level <= 0) { EToast.Show("아직 배우지 않은 스킬입니다."); return; }
            float now = Time.time;
            if (skill.CooldownRatio(now) > 0f) { EToast.Show("<color=#ff9a8a>재사용 대기 중</color>"); return; }
            if (mp < 0.1f) { EToast.Show("<color=#8ab8ff>MP가 부족합니다.</color>"); return; }
            mp -= 0.1f;
            skill.cooldownEnd = now + skill.cooldownTime;
            EToast.Show("<b>" + skill.name + "</b>!");
        }

        public static void Heal(float amount) => hp = Mathf.Clamp01(hp + amount);

        public static void GainExp(float amount)
        {
            exp += amount;
            if (exp >= 1f)
            {
                exp -= 1f;
                level++;
                EToast.Show("<color=#ffd76a>레벨 업! Lv." + level + "</color>");
            }
        }
    }

    /// <summary>
    /// HUD 샘플: 캐릭터 상태(EProgressBar), 미니맵(e-snap-target), 퀵슬롯(ESlot 드롭 대상 + 1~0 키),
    /// 메뉴(EAdaptive 가로/세로 UXML 교체 + KeyBoard.Bind), 채팅(EListView + ETextField Enter).
    /// </summary>
    public sealed class SampleHud
    {
        readonly VisualElement m_Root;
        readonly SampleBootstrap m_Boot;
        EProgressBar m_Hp, m_Mp, m_Exp;
        Label m_Level;
        readonly ESlot[] m_Quick = new ESlot[10];
        readonly object[] m_QuickData = new object[10];
        EListView m_ChatLog;
        readonly List<string> m_Chat = new List<string>();
        VisualElement m_Minimap;
        readonly List<VisualElement> m_MiniDots = new List<VisualElement>();
        float m_NextHit;

        static readonly Key[] s_QuickKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5, Key.Digit6, Key.Digit7, Key.Digit8, Key.Digit9, Key.Digit0 };

        public SampleHud(VisualElement root, SampleBootstrap boot)
        {
            m_Root = root;
            m_Boot = boot;

            m_Hp = root.Q<EProgressBar>("hp-bar");
            m_Mp = root.Q<EProgressBar>("mp-bar");
            m_Exp = root.Q<EProgressBar>("exp-bar");
            m_Level = root.Q<Label>("char-level");
            var portrait = root.Q<EImage>("char-portrait");
            if (portrait != null) portrait.image = SampleArt.Character(3, 0.58f);
            if (m_Exp != null) m_Exp.labelFormat = "EXP {2:0.00}%";

            BuildQuickSlots(root.Q("quickslots"));
            m_Minimap = root.Q("minimap");

            var menu = root.Q<EAdaptive>("menu");
            if (menu != null)
            {
                menu.onRebuilt = (m, mode) => WireMenu(m, mode);
                menu.landscapeTree = boot.menuLandscape;
                menu.portraitTree = boot.menuPortrait;
                WireMenu(menu, UIManager.Instance.orientation);
            }

            m_ChatLog = root.Q<EListView>("chat-log");
            if (m_ChatLog != null)
            {
                m_ChatLog.makeItem = () =>
                {
                    var l = new Label { enableRichText = true };
                    l.AddToClassList("chat-line");
                    return l;
                };
                m_ChatLog.bindItem = (ve, i) => ((Label)ve).text = m_Chat[i];
                m_ChatLog.itemsSource = m_Chat;
            }
            AddChat("<color=#ffd76a>[안내]</color> I 인벤토리 · K 스킬 · Q 퀘스트 · O 설정 · 1~0 퀵슬롯 · Esc 닫기");
            AddChat("<color=#9fe0ff>[안내]</color> 창 제목줄을 끌면 다른 창/화면 끝/미니맵에 붙습니다.");

            var input = root.Q<ETextField>("chat-input");
            if (input != null)
            {
                input.textEdition.placeholder = "Enter로 채팅 보내기";
                input.onSubmit = text =>
                {
                    AddChat("<color=#ffffff>나:</color> " + Escape(text));
                    string reply = text.Contains("안녕") ? "반가워요!" : text.Length > 10 ? "말이 길군요." : "ㅎㅎ";
                    input.schedule.Execute(() => AddChat("<color=#a0f0a0>모험가:</color> " + reply)).StartingIn(700);
                };
            }
        }

        static string Escape(string s) => s.Replace("<", "&lt;").Replace(">", "&gt;");

        void AddChat(string line)
        {
            m_Chat.Add(line);
            if (m_Chat.Count > 200) m_Chat.RemoveAt(0);
            if (m_ChatLog == null) return;
            m_ChatLog.Rebuild();
            m_ChatLog.schedule.Execute(() => m_ChatLog.ScrollToIndex(m_Chat.Count - 1));
        }

        void WireMenu(VisualElement menu, ScreenOrientationMode mode)
        {
            // EAdaptive가 새 UXML로 바꿔 끼우면 버튼이 새로 생기므로 handler와 키 바인딩을 다시 연결한다
            Bind(menu, "menu-skill", Key.K, () => m_Boot.skill?.Toggle());
            Bind(menu, "menu-inventory", Key.I, () => m_Boot.inventory?.Toggle());
            Bind(menu, "menu-quest", Key.Q, () => { m_Boot.quest?.Toggle(); if (m_Boot.quest != null && m_Boot.quest.isShown) m_Boot.questInfo?.Show(); });
            Bind(menu, "menu-settings", Key.O, () => m_Boot.settings?.Toggle());
            Bind(menu, "menu-help", Key.F1, () => EDialog.Alert(
                "PC: 마우스 좌/우클릭, 휠, 단축키\n폰: 탭, 길게 누르기(툴팁), 잠깐 눌러 집기(드래그)\n\n화면 비율을 세로로 바꾸면 메뉴가 아래 한 줄로 바뀝니다(EAdaptive).",
                title: "조작 안내"));
        }

        static void Bind(VisualElement menu, string name, Key key, System.Action action)
        {
            var b = menu.Q<EButton>(name);
            if (b == null) return;
            b.handler = new CommonHandler(onClick: action);
            KeyBoard.Bind(key, b);
        }

        void BuildQuickSlots(VisualElement bar)
        {
            if (bar == null) return;
            for (int i = 0; i < m_Quick.Length; i++)
            {
                int idx = i;
                var slot = new ESlot { keyLabel = i == 9 ? "0" : (i + 1).ToString(), index = i };
                slot.AddToClassList("quick-slot");
                // 스킬(액티브)과 소비 아이템만 받음
                slot.canDrop = from => from.dragData is SampleSkill s ? !s.passive : from.dragData is SampleItem it && it.category == ItemCategory.Consume;
                slot.onDrop = from =>
                {
                    if (from.ClassListContains("quick-slot"))
                    {
                        // 퀵슬롯끼리 교환
                        (m_QuickData[from.index], m_QuickData[idx]) = (m_QuickData[idx], m_QuickData[from.index]);
                        Refresh(from.index);
                    }
                    else m_QuickData[idx] = from.dragData;
                    Refresh(idx);
                };
                slot.onDropOutside = () => { m_QuickData[idx] = null; Refresh(idx); EToast.Show("퀵슬롯에서 제거했습니다."); };
                slot.handler = new CommonHandler(onClick: () => UseQuick(idx));
                ETooltip.Register(slot, () =>
                    m_QuickData[idx] is SampleSkill s ? SampleUI.SkillTooltip(s) :
                    m_QuickData[idx] is SampleItem it ? SampleUI.ItemTooltip(it) :
                    ETooltip.MakeText("빈 퀵슬롯\n스킬/소비 아이템을 끌어다 놓으세요"));
                m_Quick[i] = slot;
                bar.Add(slot);
            }
        }

        void Refresh(int i)
        {
            var slot = m_Quick[i];
            var data = m_QuickData[i];
            slot.dragData = data;
            if (data is SampleSkill s) { slot.icon = s.Icon; slot.count = 0; }
            else if (data is SampleItem it) { slot.icon = it.count > 0 ? it.Icon : null; slot.count = it.count; if (it.count <= 0) m_QuickData[i] = null; }
            else { slot.icon = null; slot.count = 0; slot.cooldown = 0; }
        }

        void UseQuick(int i)
        {
            var data = m_QuickData[i];
            if (data is SampleSkill s) SampleGame.UseSkill(s);
            else if (data is SampleItem it && it.count > 0)
            {
                it.count--;
                SampleGame.Heal(0.2f);
                EToast.Show(it.name + " 사용 (남은 " + it.count + "개)");
                m_Boot.inventory?.Q<EGridView>("inv-grid")?.RefreshItems();
            }
            Refresh(i);
        }

        public void Update(IReadOnlyList<Transform> actors, Transform player, Camera cam)
        {
            // 퀵슬롯 숫자 키(게임 코드에서 직접 처리하는 예). 입력칸에 포커스가 있으면 무시
            var kb = Keyboard.current;
            if (kb != null && !KeyBoard.IsTextInputFocused(UIManager.Instance.screenPanel))
                for (int i = 0; i < s_QuickKeys.Length; i++)
                    if (kb[s_QuickKeys[i]].wasPressedThisFrame) UseQuick(i);

            float now = Time.time;
            for (int i = 0; i < m_Quick.Length; i++)
                if (m_QuickData[i] is SampleSkill s) m_Quick[i].cooldown = s.CooldownRatio(now);

            // 가끔 맞고, 천천히 회복
            if (now >= m_NextHit)
            {
                m_NextHit = now + Random.Range(1.5f, 3.5f);
                SampleGame.hp = Mathf.Clamp01(SampleGame.hp - Random.Range(0.05f, 0.18f));
            }
            SampleGame.hp = Mathf.Clamp01(SampleGame.hp + Time.deltaTime * 0.02f);
            SampleGame.mp = Mathf.Clamp01(SampleGame.mp + Time.deltaTime * 0.03f);
            SampleGame.exp += Time.deltaTime * 0.002f;
            if (SampleGame.exp >= 1f) SampleGame.GainExp(0f);

            SetBar(m_Hp, SampleGame.hp * 5420f, 5420f);
            SetBar(m_Mp, SampleGame.mp * 3100f, 3100f);
            SetBar(m_Exp, SampleGame.exp * 100f, 100f);
            if (m_Level != null) m_Level.text = "Lv." + SampleGame.level;

            UpdateMinimap(actors, player);
        }

        static void SetBar(EProgressBar bar, float v, float max)
        {
            if (bar == null) return;
            if (!Mathf.Approximately(bar.highValue, max)) bar.highValue = max;
            if (Mathf.Abs(bar.value - v) > max * 0.002f) bar.value = v;
        }

        void UpdateMinimap(IReadOnlyList<Transform> actors, Transform player)
        {
            if (m_Minimap == null) return;
            var map = m_Minimap.Q("minimap-area") ?? m_Minimap;
            var size = map.contentRect.size;
            if (float.IsNaN(size.x) || size.x <= 0) return;
            while (m_MiniDots.Count < actors.Count)
            {
                var dot = new VisualElement { pickingMode = PickingMode.Ignore };
                dot.AddToClassList("minimap-dot");
                dot.usageHints = UsageHints.DynamicTransform;
                map.Add(dot);
                m_MiniDots.Add(dot);
            }
            const float worldW = 18f, worldH = 10f; // 샘플 월드 범위
            for (int i = 0; i < m_MiniDots.Count; i++)
            {
                var dot = m_MiniDots[i];
                if (i >= actors.Count || actors[i] == null) { dot.style.display = DisplayStyle.None; continue; }
                var p = actors[i].position;
                float x = Mathf.Round((p.x / worldW + 0.5f) * (size.x - 3));
                float y = Mathf.Round((0.5f - p.y / worldH) * (size.y - 3));
                dot.style.translate = new Translate(x, y);
                dot.EnableInClassList("minimap-dot--player", actors[i] == player);
            }
        }
    }
}
