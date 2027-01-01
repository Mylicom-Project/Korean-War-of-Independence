using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace IndependenceWar
{
    /// <summary>마우스 커서. 누를 수 있는 곳, 끄는 중, 칠 수 있는 적 위에서 모양이 바뀐다.</summary>
    public static class Pointer
    {
        /// <summary>모양마다 가리키는 점. 그림은 Resources/UI/Cursor에 있다.</summary>
        public static readonly Dictionary<string, Vector2> Tips = new Dictionary<string, Vector2> { ["arrow"] = new Vector2(2, 2), ["point"] = new Vector2(11, 2), ["grab"] = new Vector2(16, 16), ["target"] = new Vector2(16, 16) };
        public static string Now { get; private set; } = "";
        public static Texture2D Art(string kind) => Resources.Load<Texture2D>("UI/Cursor/cur_" + kind);

        public static void Show(string kind) { if (kind == Now) return; Now = kind; Cursor.SetCursor(Art(kind), Tips[kind], CursorMode.Auto); }
        public static void Clear() { Now = ""; Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto); }

        /// <summary>그 자리에 누를 수 있는 단추나 여닫이가 있는가</summary>
        public static bool Pressable(IPanel panel, Vector2 at)
        {
            for (var e = panel?.Pick(at); e != null; e = e.parent) if (e is Button || e is Toggle || e is Slider || e is DropdownField) return e.enabledInHierarchy;
            return false;
        }
    }
}
