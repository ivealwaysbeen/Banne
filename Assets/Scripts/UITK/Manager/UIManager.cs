using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;
using UITK.Element;

namespace UITK.Manager
{
    /// <summary>
    /// UITK 시스템 관리자(씬당 1개).
    /// - 패널 2개: World(이름표, sortingOrder 0, 입력 판정 없음) / Screen(sortingOrder 10)
    /// - Screen 레이어: HUD / Popup / System / Overlay
    /// - 가로/세로 판정(.landscape / .portrait), 도트용 정수배율, Safe Area
    /// - Esc(다이얼로그 → 맨 앞 창 순서로 닫기), KeyBoard, 드래그 앤 드롭, 툴팁, 토스트, World UI
    /// 창을 "여는" API는 제공하지 않는다(게임 쪽 책임). EWindow.Show()로 Popup 레이어에 붙는다.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    [DisallowMultipleComponent]
    public class UIManager : MonoBehaviour
    {
        public const string LandscapeClass = "landscape";
        public const string PortraitClass = "portrait";
        public const string RootClass = "e-root";
        public const string LayerClass = "e-layer";

        [Tooltip("UITK 설정(테마, 기준 해상도, 입력 시간값 등)")]
        public UITKConfig config;
        [Tooltip("World UI(이름표)를 그릴 카메라. 비우면 Camera.main")]
        public Camera worldCamera;

        public static UIManager Instance { get; private set; }
        public static IUISoundPlayer Sound { get; set; }
        public static event Action<ScreenOrientationMode> OrientationChanged;

        public bool isReady => m_ScreenRoot != null && m_ScreenRoot.panel != null;
        public ScreenOrientationMode orientation => m_Orientation;
        public int pixelScale => m_PixelScale;
        public VisualElement screenRoot => m_ScreenRoot;
        public VisualElement worldRoot => m_WorldLayer;
        public IPanel screenPanel => m_ScreenRoot?.panel;
        public IWindowPositionStore windowPositionStore { get; set; } = new PlayerPrefsWindowPositionStore();

        public DragDropService dragDrop { get; private set; }
        public TooltipService tooltip { get; private set; }
        public ToastService toast { get; private set; }
        public WorldUIManager world { get; private set; }
        public WindowLayoutService windowLayout { get; private set; }

        PanelRenderer m_ScreenRenderer;
        PanelRenderer m_WorldRenderer;
        PanelSettings m_ScreenSettings;
        PanelSettings m_WorldSettings;
        VisualElement m_ScreenRoot;
        VisualElement m_WorldPanelRoot;
        VisualElement m_SafeArea;
        VisualElement m_WorldLayer;
        readonly VisualElement[] m_Layers = new VisualElement[4];
        readonly List<Action> m_ReadyCallbacks = new List<Action>();

        ScreenOrientationMode m_Orientation = ScreenOrientationMode.Landscape;
        int m_PixelScale = 1;
        int m_LastWidth = -1, m_LastHeight = -1;
        Rect m_LastSafeArea;
        bool m_OrientationInitialized;
        FontAsset m_Font;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogWarning("[UITK] UIManager가 두 개 있습니다. 나중 것은 제거합니다.", this);
                Destroy(gameObject);
                return;
            }
            Instance = this;

            CreateLayerElements();
            dragDrop = new DragDropService(this);
            tooltip = new TooltipService(this);
            toast = new ToastService(this);
            world = new WorldUIManager(this);
            windowLayout = new WindowLayoutService(this);

            m_WorldSettings = CreatePanelSettings("UITK_World", 0f);
            m_ScreenSettings = CreatePanelSettings("UITK_Screen", 10f);
            m_WorldRenderer = CreateRenderer("UITK World Panel", m_WorldSettings, OnWorldRootReloaded);
            m_ScreenRenderer = CreateRenderer("UITK Screen Panel", m_ScreenSettings, OnScreenRootReloaded);
            UpdateScreenMetrics(force: true);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            KeyBoard.UnbindAll();
            windowLayout?.Dispose();
            if (m_ScreenSettings != null) Destroy(m_ScreenSettings);
            if (m_WorldSettings != null) Destroy(m_WorldSettings);
            if (m_Font != null) Destroy(m_Font);
        }

        PanelSettings CreatePanelSettings(string name, float sortingOrder)
        {
            var cfg = UITKConfig.Active;
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            ps.name = name;
            ps.themeStyleSheet = cfg.theme;
            ps.scaleMode = PanelScaleMode.ConstantPixelSize;
            ps.scale = 1f;
            ps.sortingOrder = sortingOrder;
            ps.clearColor = false;
            if (cfg.theme == null)
                Debug.LogWarning("[UITK] UITKConfig.theme이 비어 있습니다. 엔진 기본 컨트롤 스타일이 적용되지 않습니다.");
            return ps;
        }

        PanelRenderer CreateRenderer(string name, PanelSettings settings, PanelRenderer.VersionedUIReloadCallback onReload)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(transform, false);
            var r = go.AddComponent<PanelRenderer>();
            r.panelSettings = settings;
            r.visualTreeAsset = ScriptableObject.CreateInstance<VisualTreeAsset>(); // 빈 트리: 루트만 생성
            r.RegisterUIReloadCallback(onReload);
            go.SetActive(true);
            return r;
        }

        void CreateLayerElements()
        {
            m_SafeArea = new VisualElement { name = "e-safe-area", pickingMode = PickingMode.Ignore };
            m_SafeArea.AddToClassList("e-safe-area");
            StretchFull(m_SafeArea);
            for (int i = 0; i < m_Layers.Length; i++)
            {
                var layer = new VisualElement { name = "e-layer-" + ((UILayer)i).ToString().ToLowerInvariant(), pickingMode = PickingMode.Ignore };
                layer.AddToClassList(LayerClass);
                layer.AddToClassList("e-layer--" + ((UILayer)i).ToString().ToLowerInvariant());
                StretchFull(layer);
                m_Layers[i] = layer;
                m_SafeArea.Add(layer);
            }
            m_WorldLayer = new VisualElement { name = "e-world-layer", pickingMode = PickingMode.Ignore };
            StretchFull(m_WorldLayer);
        }

        internal static void StretchFull(VisualElement ve)
        {
            ve.style.position = Position.Absolute;
            ve.style.left = 0; ve.style.top = 0; ve.style.right = 0; ve.style.bottom = 0;
        }

        void OnScreenRootReloaded(PanelRenderer renderer, VisualElement root, int version)
        {
            if (root == m_ScreenRoot && m_SafeArea.parent == root) return; // 같은 UI면 다시 할 일 없음
            m_ScreenRoot = root;
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList(RootClass);
            StretchFull(root);
            root.Add(m_SafeArea);
            ApplyFont(root);
            ApplyOrientationClass();
            RaiseReady();
        }

        void OnWorldRootReloaded(PanelRenderer renderer, VisualElement root, int version)
        {
            if (root == m_WorldPanelRoot && m_WorldLayer.parent == root) return;
            m_WorldPanelRoot = root;
            root.pickingMode = PickingMode.Ignore;
            root.AddToClassList(RootClass);
            root.AddToClassList("e-root--world");
            StretchFull(root);
            root.Add(m_WorldLayer);
            ApplyFont(root);
        }

        void ApplyFont(VisualElement root)
        {
            if (m_Font == null)
            {
                var names = UITKConfig.Active.osFontNames;
                if (names == null || names.Length == 0) return;
                try
                {
                    var installed = new HashSet<string>(Font.GetOSInstalledFontNames());
                    foreach (var n in names)
                    {
                        if (string.IsNullOrEmpty(n) || !installed.Contains(n)) continue;
                        var font = Font.CreateDynamicFontFromOSFont(n, 16);
                        m_Font = FontAsset.CreateFontAsset(font);
                        if (m_Font != null) break;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[UITK] OS 폰트를 불러오지 못했습니다: " + e.Message);
                }
            }
            if (m_Font != null) root.style.unityFontDefinition = FontDefinition.FromSDFFont(m_Font);
        }

        void RaiseReady()
        {
            if (!isReady) return;
            var callbacks = m_ReadyCallbacks.ToArray();
            m_ReadyCallbacks.Clear();
            foreach (var cb in callbacks) cb?.Invoke();
        }

        /// <summary>Screen 패널이 준비되면 실행(이미 준비됐으면 즉시).</summary>
        public void WhenReady(Action action)
        {
            if (action == null) return;
            if (isReady) action();
            else m_ReadyCallbacks.Add(action);
        }

        public VisualElement GetLayer(UILayer layer) => m_Layers[(int)layer];

        public static void PlaySound(UISound sound) => Sound?.Play(sound);

        int m_FallbackFrames;

        void Update()
        {
            if (m_ScreenRoot == null || m_WorldPanelRoot == null) TryRootFallback();
            UpdateScreenMetrics(force: false);
            if (isReady)
            {
                KeyBoard.Tick(screenPanel);
                HandleEscape();
            }
            toast.Update();
            tooltip.Update();
        }

        void LateUpdate()
        {
            world.LateUpdate(worldCamera != null ? worldCamera : Camera.main);
        }

        /// <summary>
        /// 안전장치: 재로드 콜백이 오지 않으면(엔진 버전 차이 등) 몇 프레임 뒤 PanelRenderer 내부 루트를 직접 읽는다.
        /// </summary>
        void TryRootFallback()
        {
            if (++m_FallbackFrames < 3) return;
            if (m_ScreenRoot == null) { var r = ReadRoot(m_ScreenRenderer); if (r != null) OnScreenRootReloaded(m_ScreenRenderer, r, 0); }
            if (m_WorldPanelRoot == null) { var r = ReadRoot(m_WorldRenderer); if (r != null) OnWorldRootReloaded(m_WorldRenderer, r, 0); }
            if (m_FallbackFrames == 30 && m_ScreenRoot == null)
                Debug.LogError("[UITK] PanelRenderer 루트를 얻지 못했습니다. PanelSettings/테마 설정을 확인하세요.");
        }

        static VisualElement ReadRoot(PanelRenderer renderer)
        {
            if (renderer == null) return null;
            var field = typeof(PanelRenderer).GetField("m_RootVisualElement",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var root = field?.GetValue(renderer) as VisualElement;
            return root != null && root.panel != null ? root : null;
        }

        void HandleEscape()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            if (KeyBoard.IsTextInputFocused(screenPanel))
            {
                (screenPanel.focusController.focusedElement as VisualElement)?.Blur();
                return;
            }
            if (EDialog.CancelTop()) return;
            if (EDropdown.CloseOpen()) return;
            var popup = GetLayer(UILayer.Popup);
            for (int i = popup.childCount - 1; i >= 0; i--)
            {
                if (popup[i] is EWindow w && w.isShown && w.closable)
                {
                    w.Close();
                    return;
                }
            }
        }

        void UpdateScreenMetrics(bool force)
        {
            int w = Screen.width, h = Screen.height;
            var safe = Screen.safeArea;
            if (!force && w == m_LastWidth && h == m_LastHeight && safe == m_LastSafeArea) return;
            m_LastWidth = w; m_LastHeight = h; m_LastSafeArea = safe;

            var cfg = UITKConfig.Active;
            m_PixelScale = AdaptiveMath.ComputePixelScale(w, h, cfg.referenceResolution);
            if (m_ScreenSettings != null) m_ScreenSettings.scale = m_PixelScale;
            if (m_WorldSettings != null) m_WorldSettings.scale = m_PixelScale;

            var pad = AdaptiveMath.SafeAreaPadding(safe, w, h, m_PixelScale);
            m_SafeArea.style.left = pad.x;
            m_SafeArea.style.top = pad.y;
            m_SafeArea.style.right = pad.z;
            m_SafeArea.style.bottom = pad.w;

            var next = AdaptiveMath.ResolveOrientation(w, h, m_Orientation);
            bool changed = next != m_Orientation || !m_OrientationInitialized;
            m_Orientation = next;
            m_OrientationInitialized = true;
            ApplyOrientationClass();
            if (changed) OrientationChanged?.Invoke(m_Orientation);
        }

        void ApplyOrientationClass()
        {
            if (m_ScreenRoot == null) return;
            bool land = m_Orientation == ScreenOrientationMode.Landscape;
            m_ScreenRoot.EnableInClassList(LandscapeClass, land);
            m_ScreenRoot.EnableInClassList(PortraitClass, !land);
        }

        /// <summary>현재 방향 이름("landscape"/"portrait"), 창 위치 저장 키 등에 사용.</summary>
        public static string OrientationKey =>
            Instance != null && Instance.m_Orientation == ScreenOrientationMode.Portrait ? PortraitClass : LandscapeClass;
    }
}
