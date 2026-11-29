using UnityEngine;

namespace UITK.Manager
{
    public enum UILayer
    {
        HUD = 0,
        Popup = 1,
        System = 2,
        Overlay = 3,
    }

    public enum ScreenOrientationMode
    {
        Landscape,
        Portrait,
    }

    public enum UISound
    {
        Click,
        Open,
        Close,
        Error,
    }

    /// <summary>클릭 등 UI 사운드 연결 지점. 기본은 없음(무음).</summary>
    public interface IUISoundPlayer
    {
        void Play(UISound sound);
    }

    /// <summary>가로/세로 판정과 정수배율 계산(순수 함수, 테스트 대상).</summary>
    public static class AdaptiveMath
    {
        /// <summary>가로가 길면 Landscape, 세로가 길면 Portrait, 같으면 이전 값 유지.</summary>
        public static ScreenOrientationMode ResolveOrientation(int width, int height, ScreenOrientationMode previous)
        {
            if (width > height) return ScreenOrientationMode.Landscape;
            if (height > width) return ScreenOrientationMode.Portrait;
            return previous;
        }

        /// <summary>도트가 깨지지 않는 정수배율: max(1, floor(화면 짧은 변 / 기준 짧은 변)).</summary>
        public static int ComputePixelScale(int screenWidth, int screenHeight, Vector2Int reference)
        {
            int screenShort = Mathf.Min(screenWidth, screenHeight);
            int refShort = Mathf.Max(1, Mathf.Min(reference.x, reference.y));
            return Mathf.Max(1, screenShort / refShort);
        }

        /// <summary>Screen.safeArea(픽셀, 좌하단 원점)를 패널 단위 여백(left, top, right, bottom)으로.</summary>
        public static Vector4 SafeAreaPadding(Rect safeArea, int screenWidth, int screenHeight, float scale)
        {
            if (scale <= 0f) scale = 1f;
            float left = safeArea.xMin / scale;
            float right = (screenWidth - safeArea.xMax) / scale;
            float top = (screenHeight - safeArea.yMax) / scale;
            float bottom = safeArea.yMin / scale;
            return new Vector4(Mathf.Max(0, left), Mathf.Max(0, top), Mathf.Max(0, right), Mathf.Max(0, bottom));
        }
    }
}
