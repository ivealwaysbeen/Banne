using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using UITK.Manager;
using UITK.Samples;

namespace UITK.Editor
{
    /// <summary>
    /// 설정 에셋(UITKConfig)과 샘플 씬을 만든다.
    /// 처음 컴파일될 때 없으면 자동으로 한 번 만들고, 메뉴 Tools/UITK에서 다시 만들 수 있다.
    /// 현재 열려 있는 씬은 건드리지 않는다(추가 씬으로 만들고 저장 후 닫음).
    /// </summary>
    [InitializeOnLoad]
    public static class UITKSetup
    {
        public const string Root = "Assets/Scripts/UITK";
        public const string ConfigPath = Root + "/Settings/UITKConfig.asset";
        public const string ThemePath = Root + "/Themes/UITKDefault.tss";
        public const string SamplesUxml = Root + "/Samples/UXML";
        public const string ScenePath = Root + "/Samples/UITKSample.unity";
        const string AutoKey = "UITK.Setup.AutoDone";

        static UITKSetup()
        {
            EditorApplication.delayCall += AutoSetup;
        }

        static void AutoSetup()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SessionState.GetBool(AutoKey, false)) return;
            SessionState.SetBool(AutoKey, true);
            bool missing = !File.Exists(ConfigPath) || !File.Exists(ScenePath);
            if (!missing) return;
            if (HasUntitledScene())
            {
                Debug.Log("[UITK] 샘플 씬을 만들려면 메뉴 Tools/UITK/Create Config And Sample Scene 을 실행하세요.");
                EnsureConfig();
                return;
            }
            CreateAll();
        }

        static bool HasUntitledScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (string.IsNullOrEmpty(SceneManager.GetSceneAt(i).path)) return true;
            return false;
        }

        [MenuItem("Tools/UITK/Create Config And Sample Scene")]
        public static void CreateAll()
        {
            var config = EnsureConfig();
            if (HasUntitledScene())
            {
                // 저장되지 않은 씬이 있으면 추가 씬을 만들 수 없으므로 저장을 묻고 단독 씬으로 만든다
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                var single = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                PopulateScene(config);
                EditorSceneManager.SaveScene(single, ScenePath);
                Debug.Log("[UITK] 샘플 씬 생성: " + ScenePath);
                return;
            }
            CreateSampleScene(config);
        }

        [MenuItem("Tools/UITK/Open Sample Scene")]
        public static void OpenSampleScene()
        {
            if (!File.Exists(ScenePath)) CreateAll();
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }

        public static UITKConfig EnsureConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<UITKConfig>(ConfigPath);
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            if (config == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ConfigPath));
                config = ScriptableObject.CreateInstance<UITKConfig>();
                config.theme = theme;
                AssetDatabase.CreateAsset(config, ConfigPath);
                Debug.Log("[UITK] 설정 에셋 생성: " + ConfigPath);
            }
            else if (config.theme == null && theme != null)
            {
                config.theme = theme;
                EditorUtility.SetDirty(config);
            }
            if (theme == null) Debug.LogWarning("[UITK] 테마를 찾지 못했습니다: " + ThemePath);
            AssetDatabase.SaveAssets();
            return config;
        }

        static T Load<T>(string file) where T : Object => AssetDatabase.LoadAssetAtPath<T>(SamplesUxml + "/" + file);

        public static void CreateSampleScene(UITKConfig config)
        {
            var active = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                PopulateScene(config);
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[UITK] 샘플 씬 생성: " + ScenePath + "  (Tools/UITK/Open Sample Scene)");
            }
            finally
            {
                if (active.IsValid()) SceneManager.SetActiveScene(active);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static void PopulateScene(UITKConfig config)
        {
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                var cam = camGo.AddComponent<Camera>();
                cam.orthographic = true;
                cam.orthographicSize = 5.6f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.16f, 0.22f, 0.2f);
                camGo.transform.position = new Vector3(0, 0, -10);

                var uiGo = new GameObject("UITK");
                var mgr = uiGo.AddComponent<UIManager>();
                mgr.config = config;
                mgr.worldCamera = cam;

                var sampleGo = new GameObject("UITK Sample");
                var boot = sampleGo.AddComponent<SampleBootstrap>();
                boot.hudUxml = Load<VisualTreeAsset>("SampleHud.uxml");
                boot.skillUxml = Load<VisualTreeAsset>("SkillWindow.uxml");
                boot.inventoryUxml = Load<VisualTreeAsset>("InventoryWindow.uxml");
                boot.questUxml = Load<VisualTreeAsset>("QuestWindow.uxml");
                boot.questInfoUxml = Load<VisualTreeAsset>("QuestInfoWindow.uxml");
                boot.settingsUxml = Load<VisualTreeAsset>("SettingsWindow.uxml");
                boot.menuLandscape = Load<VisualTreeAsset>("SampleMenuLandscape.uxml");
                boot.menuPortrait = Load<VisualTreeAsset>("SampleMenuPortrait.uxml");
                boot.sampleStyle = Load<StyleSheet>("Sample.uss");
            }
        }
    }
}
