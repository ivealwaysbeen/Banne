using UnityEngine;
using UnityEngine.UIElements;

namespace UITK.Manager
{
    /// <summary>UITK 전역 설정. Assets/Scripts/UITK/Settings/UITKConfig.asset</summary>
    [CreateAssetMenu(menuName = "UITK/Config", fileName = "UITKConfig")]
    public class UITKConfig : ScriptableObject
    {
        [Header("Theme / Panel")]
        [Tooltip("두 패널(Screen, World)에 적용할 테마")]
        public ThemeStyleSheet theme;
        [Tooltip("정수배율 기준 해상도. 배율 = max(1, floor(화면 짧은 변 / 기준 짧은 변))")]
        public Vector2Int referenceResolution = new Vector2Int(1280, 720);
        [Tooltip("OS 폰트 이름(앞에서부터 시도). 비우면 테마 기본 폰트 사용")]
        public string[] osFontNames = { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "Noto Sans KR" };

        [Header("Pointer")]
        public float longPressTime = 0.5f;
        public float doubleClickTime = 0.3f;
        [Tooltip("터치에서 아이템을 '집는' 시간")]
        public float liftTime = 0.3f;
        [Tooltip("드래그로 판정하는 최소 이동 거리(패널 단위)")]
        public float dragThreshold = 8f;

        [Header("Window")]
        [Tooltip("창 스냅 거리(기준 단위 px)")]
        public float snapDistance = 12f;
        [Tooltip("세로 모드에서 동시에 보이는 팝업 최대 개수. 넘으면 가장 오래 안 만진 창을 닫는다(0 = 제한 없음)")]
        public int portraitMaxWindows = 2;
        [Tooltip("겹친 창을 비켜 놓을 빈 자리가 없을 때 계단식 간격")]
        public float windowCascadeStep = 24f;

        [Header("Tooltip / Toast")]
        public float tooltipHoverDelay = 0.3f;
        public float toastDuration = 2f;
        public int toastMax = 3;

        [Header("World UI")]
        [Tooltip("화면 아래쪽(앞) 캐릭터의 이름표를 위에 그린다")]
        public bool worldSortByScreenY = true;

        static UITKConfig s_Default;

        /// <summary>UIManager의 설정, 없으면 기본값.</summary>
        public static UITKConfig Active
        {
            get
            {
                var m = UIManager.Instance;
                if (m != null && m.config != null) return m.config;
                if (s_Default == null)
                {
                    s_Default = CreateInstance<UITKConfig>();
                    s_Default.hideFlags = HideFlags.HideAndDontSave;
                }
                return s_Default;
            }
        }
    }
}
