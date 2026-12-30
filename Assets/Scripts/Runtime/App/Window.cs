using UnityEngine;

namespace IndependenceWar
{
    /// <summary>전체 화면과 창 모드. 고른 방식은 유니티가 기억해 다음에 켤 때도 이어진다.</summary>
    public static class Window
    {
        /// <summary>편집기의 게임 창은 크기를 바꿀 수 없다.</summary>
        public static bool Fixed => Application.isEditor;
        public static bool Full => Screen.fullScreen;
        public static string Label => Full ? "창 모드로" : "전체 화면으로";

        public static void Toggle()
        {
            var d = Screen.mainWindowDisplayInfo;
            if (Full) { var s = Fit(d.workArea.width, d.workArea.height); Screen.SetResolution(s.x, s.y, FullScreenMode.Windowed); }
            else Screen.SetResolution(d.width, d.height, FullScreenMode.FullScreenWindow);
        }

        /// <summary>창의 크기. 기본은 1600x900이고, 화면이 작으면 제목 줄까지 들어가게 16:9로 줄인다.</summary>
        public static Vector2Int Fit(int width, int height)
        {
            float k = Mathf.Min(1, width * .95f / 1600, height * .92f / 900);
            return new Vector2Int(Mathf.RoundToInt(1600 * k), Mathf.RoundToInt(900 * k));
        }
    }
}
