using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using UITK.Element;
using UITK.Manager;

namespace UITK.Samples
{
    /// <summary>
    /// 샘플 씬 진입점(테스트용 창 열기 코드 포함). UIManager와 같은 씬에 둔다.
    /// UXML 참조는 에디터 메뉴 Tools/UITK/Create Sample Scene이 자동으로 채운다.
    /// </summary>
    public class SampleBootstrap : MonoBehaviour
    {
        [Header("Sample UXML")]
        public VisualTreeAsset hudUxml;
        public VisualTreeAsset skillUxml;
        public VisualTreeAsset inventoryUxml;
        public VisualTreeAsset questUxml;
        public VisualTreeAsset questInfoUxml;
        public VisualTreeAsset settingsUxml;
        public VisualTreeAsset menuLandscape;
        public VisualTreeAsset menuPortrait;
        public StyleSheet sampleStyle;

        [Header("World")]
        public int actorCount = 9;

        [System.NonSerialized] public SkillWindow skill;
        [System.NonSerialized] public InventoryWindow inventory;
        [System.NonSerialized] public QuestWindow quest;
        [System.NonSerialized] public QuestInfoWindow questInfo;
        [System.NonSerialized] public SettingsWindow settings;

        SampleHud m_Hud;
        readonly List<Transform> m_Actors = new List<Transform>();
        readonly List<Vector3> m_Targets = new List<Vector3>();
        readonly List<ENameplate> m_Plates = new List<ENameplate>();
        Transform m_Player;
        Camera m_Camera;
        bool m_Built;

        void Start()
        {
            var mgr = UIManager.Instance;
            if (mgr == null)
            {
                Debug.LogError("[UITK Sample] 씬에 UIManager가 없습니다.");
                return;
            }
            EnsureCamera();
            SpawnWorld();
            mgr.WhenReady(Build);
        }

        void Build()
        {
            var mgr = UIManager.Instance;
            if (sampleStyle != null) mgr.screenRoot.styleSheets.Add(sampleStyle);
            if (sampleStyle != null) mgr.worldRoot.styleSheets.Add(sampleStyle);

            // HUD
            var hudLayer = mgr.GetLayer(UILayer.HUD);
            if (hudUxml != null)
            {
                hudUxml.CloneTree(hudLayer);
                m_Hud = new SampleHud(hudLayer, this);
            }

            // 팝업 창(테스트용 열기 코드)
            skill = Spawn<SkillWindow>(skillUxml);
            inventory = Spawn<InventoryWindow>(inventoryUxml);
            quest = Spawn<QuestWindow>(questUxml);
            questInfo = Spawn<QuestInfoWindow>(questInfoUxml);
            settings = Spawn<SettingsWindow>(settingsUxml);
            if (quest != null) quest.infoWindow = questInfo;
            if (questInfo != null) questInfo.questWindow = quest;

            // 처음 위치(저장된 위치가 없을 때): 스킬 창 기준으로 오른쪽에 줄줄이 붙인 관계
            // → 화면이 바뀌어도 서로 붙은 채로 따라다니고, 손으로 끌면 관계가 풀린다
            if (skill != null) skill.defaultPlacement = WindowPlacement.At(new Vector2(8, 64));
            if (inventory != null) inventory.defaultPlacement = WindowPlacement.AttachedTo(nameof(SkillWindow), AttachSide.Right);
            if (quest != null) quest.defaultPlacement = WindowPlacement.AttachedTo(nameof(InventoryWindow), AttachSide.Right);
            if (questInfo != null) questInfo.defaultPlacement = WindowPlacement.AttachedTo(nameof(QuestWindow), AttachSide.Right);
            // settings: 기본값(화면 가운데)

            skill?.Show();
            inventory?.Show();
            quest?.Show();
            questInfo?.Show();

            EToast.Show("UITK 샘플 — 창을 끌어 보세요");
            m_Built = true;
        }

        T Spawn<T>(VisualTreeAsset uxml) where T : EWindow
        {
            if (uxml == null) { Debug.LogWarning("[UITK Sample] UXML이 비어 있습니다: " + typeof(T).Name); return null; }
            var container = uxml.Instantiate();
            var window = container.Q<T>();
            if (window == null) { Debug.LogError("[UITK Sample] " + uxml.name + "에 " + typeof(T).Name + "가 없습니다."); return null; }
            UIManager.Instance.GetLayer(UILayer.Popup).Add(window);
            window.Hide();
            return window;
        }

        // ----- World(이름표 데모) -----

        void EnsureCamera()
        {
            m_Camera = Camera.main;
            if (m_Camera == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                m_Camera = go.AddComponent<Camera>();
                go.transform.position = new Vector3(0, 0, -10);
            }
            m_Camera.orthographic = true;
            m_Camera.orthographicSize = 5.6f;
            m_Camera.clearFlags = CameraClearFlags.SolidColor;
            m_Camera.backgroundColor = new Color(0.16f, 0.22f, 0.2f);
        }

        void SpawnWorld()
        {
            var shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default") ?? Shader.Find("Sprites/Default");
            var mat = shader != null ? new Material(shader) : null;
            var names = new[] { "나", "초록 슬라임", "숲 늑대", "모험가 하늘", "버섯 정령", "견습 마법사", "돌 골렘", "상인 미르", "박쥐 떼", "푸른 정령", "도적 카이" };
            for (int i = 0; i < actorCount; i++)
            {
                bool player = i == 0;
                bool enemy = !player && i % 2 == 1;
                var go = new GameObject(player ? "Player" : "Actor " + i);
                var sr = go.AddComponent<SpriteRenderer>();
                var tex = SampleArt.Character(i * 13 + 5, player ? 0.58f : enemy ? 0.02f + i * 0.04f : 0.3f + i * 0.05f);
                sr.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0f), 16f);
                if (mat != null) sr.sharedMaterial = mat;
                go.transform.position = new Vector3(Random.Range(-7f, 7f), Random.Range(-4f, 3.5f), 0);
                go.transform.localScale = Vector3.one * 2f;
                m_Actors.Add(go.transform);
                m_Targets.Add(go.transform.position);
                if (player) m_Player = go.transform;
            }

            UIManager.Instance.WhenReady(() =>
            {
                for (int i = 0; i < m_Actors.Count; i++)
                {
                    bool enemy = i != 0 && i % 2 == 1;
                    var plate = UIManager.Instance.world.Register(m_Actors[i], new Vector3(0, 2.1f, 0), names[i % names.Length]);
                    plate.AddToClassList(i == 0 ? "e-nameplate--ally" : enemy ? "e-nameplate--enemy" : "e-nameplate--ally");
                    plate.showBar = i == 0 || enemy;
                    m_Plates.Add(plate);
                }
            });
        }

        void Update()
        {
            if (!m_Built) return;
            for (int i = 0; i < m_Actors.Count; i++)
            {
                var t = m_Actors[i];
                if ((t.position - m_Targets[i]).sqrMagnitude < 0.01f)
                    m_Targets[i] = new Vector3(Random.Range(-7.5f, 7.5f), Random.Range(-4.5f, 3.5f), 0);
                t.position = Vector3.MoveTowards(t.position, m_Targets[i], Time.deltaTime * (i == 0 ? 1.6f : 1f));
            }
            // 이름표 체력 데모
            for (int i = 0; i < m_Plates.Count; i++)
            {
                if (i == 0) { m_Plates[i].health = SampleGame.hp; continue; }
                if (Random.value < 0.01f) m_Plates[i].health = m_Plates[i].health <= 0.15f ? 1f : m_Plates[i].health - Random.Range(0.1f, 0.3f);
            }
            m_Hud?.Update(m_Actors, m_Player, m_Camera);
        }
    }
}
