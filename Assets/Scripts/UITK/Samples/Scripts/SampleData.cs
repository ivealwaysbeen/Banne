using System.Collections.Generic;
using UnityEngine;

namespace UITK.Samples
{
    public enum ItemCategory { Equip, Consume, Etc, Install, Cash, Cosmetic }

    public sealed class SampleItem
    {
        public string name;
        public ItemCategory category;
        public string grade;     // null, rare, epic, unique, legend
        public int count = 1;
        public bool locked;
        public int iconSeed;
        public float hue;
        public string description;
        public int attack, defense;

        public Texture2D Icon => SampleArt.Icon(iconSeed, hue);
    }

    public sealed class SampleSkill
    {
        public string name;
        public int level;
        public int maxLevel;
        public bool passive;
        public int iconSeed;
        public float hue;
        public float cooldownTime = 3f;
        public float cooldownEnd;
        public string description;

        public Texture2D Icon => SampleArt.Icon(iconSeed, hue);
        public float CooldownRatio(float now) => cooldownEnd <= now ? 0f : (cooldownEnd - now) / cooldownTime;
    }

    public sealed class SampleQuest
    {
        public string category; // 메인, 직업, 일반
        public string title;
        public string region;
        public bool inProgress;
        public int progress, goal;
        public string description;
    }

    /// <summary>샘플 데이터(원작과 무관한 임의 이름).</summary>
    public static class SampleData
    {
        static readonly string[] s_EquipNames = { "견습 기사의 검", "푸른 달빛 반지", "황혼의 귀걸이", "바람결 망토", "강철 투구", "은빛 펜던트", "여행자의 장화", "수호자의 방패", "별조각 목걸이", "잿빛 장갑", "새벽 허리띠", "용비늘 갑옷" };
        static readonly string[] s_ConsumeNames = { "작은 체력 물약", "큰 체력 물약", "마나 물약", "해독제", "귀환 주문서", "순간 이동 주문서", "힘의 영약", "민첩의 영약", "부활의 깃털", "경험치 2배 쿠폰" };
        static readonly string[] s_EtcNames = { "늑대 가죽", "슬라임 젤리", "낡은 톱니", "마력 결정", "버섯 포자", "깃털 조각", "철광석", "고대 문양 조각" };
        static readonly string[] s_Grades = { null, null, null, "rare", "rare", "epic", "unique", "legend" };

        public static List<SampleItem> MakeInventory(ItemCategory cat, int capacity, int filled, int seed)
        {
            var rnd = new System.Random(seed);
            var list = new List<SampleItem>(capacity);
            for (int i = 0; i < capacity; i++)
            {
                if (i >= filled) { list.Add(null); continue; }
                string[] names = cat == ItemCategory.Equip ? s_EquipNames : cat == ItemCategory.Consume ? s_ConsumeNames : s_EtcNames;
                var item = new SampleItem
                {
                    category = cat,
                    name = names[rnd.Next(names.Length)],
                    grade = cat == ItemCategory.Equip ? s_Grades[rnd.Next(s_Grades.Length)] : null,
                    count = cat == ItemCategory.Equip ? 1 : rnd.Next(1, 200),
                    locked = cat == ItemCategory.Equip && rnd.NextDouble() < 0.15,
                    iconSeed = rnd.Next(1, 100000),
                    hue = (float)rnd.NextDouble(),
                };
                item.attack = cat == ItemCategory.Equip ? rnd.Next(5, 120) : 0;
                item.defense = cat == ItemCategory.Equip ? rnd.Next(0, 80) : 0;
                item.description = cat == ItemCategory.Consume ? "사용하면 효과가 발동합니다." :
                                   cat == ItemCategory.Equip ? "장착할 수 있는 장비입니다." : "제작 재료로 쓰입니다.";
                list.Add(item);
            }
            return list;
        }

        static readonly string[] s_Active = { "섬광 베기", "회오리 질풍", "불꽃 화살", "얼음 결계", "그림자 분신", "대지 강타", "천둥 낙하" };
        static readonly string[] s_Passive = { "강철 피부", "마나 순환", "질풍 보법", "예리한 감각", "전투 집중", "치명 강화", "재생의 숨결", "약점 간파" };

        public static (List<SampleSkill> active, List<SampleSkill> passive) MakeSkills(int tab)
        {
            var rnd = new System.Random(1000 + tab * 17);
            var a = new List<SampleSkill>();
            var p = new List<SampleSkill>();
            int activeCount = 2 + rnd.Next(3);
            int passiveCount = 4 + rnd.Next(5);
            for (int i = 0; i < activeCount; i++)
                a.Add(NewSkill(rnd, s_Active[(i + tab) % s_Active.Length], false));
            for (int i = 0; i < passiveCount; i++)
                p.Add(NewSkill(rnd, s_Passive[(i + tab * 2) % s_Passive.Length], true));
            return (a, p);
        }

        static SampleSkill NewSkill(System.Random rnd, string name, bool passive)
        {
            int max = passive ? rnd.Next(1, 4) : 1;
            return new SampleSkill
            {
                name = name,
                passive = passive,
                maxLevel = max,
                level = rnd.Next(0, max + 1),
                iconSeed = rnd.Next(1, 100000),
                hue = passive ? 0.55f + (float)rnd.NextDouble() * 0.2f : (float)rnd.NextDouble() * 0.15f,
                cooldownTime = 2f + (float)rnd.NextDouble() * 4f,
                description = passive ? "항상 적용되는 효과입니다." : "적에게 강력한 피해를 줍니다. 더블클릭 또는 우클릭으로 사용.",
            };
        }

        static readonly string[] s_QuestRegions = { "숲의 마을", "바람 언덕", "잿빛 광산", "푸른 항구", "별빛 도서관", "북쪽 설원", "고대 유적" };
        static readonly string[] s_QuestVerbs = { "잃어버린 물건 찾기", "수상한 그림자 조사", "보급품 전달", "마물 퇴치", "약초 채집", "봉인의 비밀", "길 잃은 아이", "오래된 편지" };

        public static List<SampleQuest> MakeQuests(int inProgress, int available, int seed)
        {
            var rnd = new System.Random(seed);
            var list = new List<SampleQuest>();
            for (int i = 0; i < inProgress + available; i++)
            {
                int r = rnd.Next(10);
                string cat = r == 0 ? "메인" : r < 3 ? "직업" : "일반";
                var q = new SampleQuest
                {
                    category = cat,
                    region = s_QuestRegions[rnd.Next(s_QuestRegions.Length)],
                    inProgress = i < inProgress,
                    goal = rnd.Next(1, 20),
                };
                q.title = "[" + q.region + "] " + s_QuestVerbs[rnd.Next(s_QuestVerbs.Length)] + (rnd.Next(3) == 0 ? " " + (rnd.Next(4) + 1) : "");
                q.progress = q.inProgress ? rnd.Next(0, q.goal + 1) : 0;
                q.description = q.region + "의 주민이 도움을 요청했습니다. 목표를 달성하고 보고하세요.";
                list.Add(q);
            }
            return list;
        }

        /// <summary>억/만 단위 표기: 28012961896 → "280억 1296만 1896"</summary>
        public static string FormatMoney(long v)
        {
            if (v <= 0) return "0";
            long eok = v / 100000000, man = (v / 10000) % 10000, rest = v % 10000;
            var parts = new List<string>(3);
            if (eok > 0) parts.Add(eok + "억");
            if (man > 0) parts.Add(man + "만");
            if (rest > 0 || parts.Count == 0) parts.Add(rest.ToString());
            return string.Join(" ", parts);
        }
    }
}
