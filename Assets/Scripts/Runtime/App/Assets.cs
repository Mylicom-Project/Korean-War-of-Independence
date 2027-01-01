using System.Collections.Generic;
using IndependenceWar.Core;
using UnityEngine;

namespace IndependenceWar
{
    /// <summary>Resources에 든 그림과 데이터를 불러온다. 한 번 읽은 것은 기억해 둔다.</summary>
    public static class GameAssets
    {
        static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        static readonly Dictionary<string, Sprite> sprites = new Dictionary<string, Sprite>();

        public static Texture2D Texture(string path)
        {
            if (textures.TryGetValue(path, out var t) && t) return t;
            t = Resources.Load<Texture2D>(path);
            if (!t) Debug.LogWarning($"그림이 없습니다: {path}");
            return textures[path] = t;
        }

        public static GameData LoadData() => GameData.Load(n => Resources.Load<TextAsset>("Data/" + n).text);
        public static Texture2D Portrait(GameData d, string who) => Texture("Art/Portraits/" + (d.People.TryGetValue(who, out var p) && !string.IsNullOrEmpty(p.Face) ? p.Face : who));
        /// <summary>네 부서의 놋쇠 아이콘</summary>
        public static Texture2D Desk(string name) => Texture("UI/ico_" + name);
        public static Texture2D Scene(string name) => Texture("Art/Scenes/" + name);

        // ── 전장의 사람과 물건 ──
        const int UnitPoses = 10, PropColumns = 6, FxColumns = 4;
        static readonly Dictionary<string, int> UnitRow = new Dictionary<string, int> { ["band"] = 0, ["rifle"] = 5, ["scout"] = 1, ["bomber"] = 2, ["mg"] = 3, ["ally"] = 4, ["rider"] = 5, ["suit"] = 7, ["woman"] = 9, ["officer"] = 10, ["inf"] = 11, ["guard"] = 11, ["off"] = 13, ["cav"] = 14, ["horse"] = 15, ["jmg"] = 11, ["gun"] = 11 };
        static readonly string[] Props = { "jmg", "gun", "pine0", "pine1", "pine2", "spine0", "spine1", "spine2", "leaf0", "leaf1", "leaf2", "leaf3", "hut", "shut", "post", "depot", "sdepot", "jmgb", "gunb" };

        /// <summary>발밑이 기준점이고 너비가 1인 그림</summary>
        /// <param name="back">화면 위쪽을 향해 등을 보인다</param>
        public static Sprite Unit(string kind, int pose, bool hit = false, bool back = false)
        {
            if (back) pose += UnitPoses / 2; string key = $"u{kind}{pose}{hit}";
            if (sprites.TryGetValue(key, out var s) && s) return s;
            var t = Texture(hit ? "Art/Battle/units_hit" : "Art/Battle/units");
            return sprites[key] = Cut(t, pose, UnitRow[kind], t.width / UnitPoses, .085f);
        }

        static readonly int[] AimRows = { 0, 1, 4, 5, 7, 9, 10, 11 };
        /// <summary>그 병사가 총을 겨눈 그림의 줄. 총이 없으면 -1</summary>
        public static int AimRow(string kind) => kind == "horse" ? HorseRow : System.Array.IndexOf(AimRows, UnitRow[kind]);
        /// <summary>기관총을 겨눈 그림의 줄</summary>
        public static int MgRow => AimRows.Length;
        /// <summary>말 위에서 소총을 겨눈 그림의 줄</summary>
        public static int HorseRow => MgRow + 1;
        /// <summary>여러 각도로 총을 겨눈 그림. 각도와 총구 자리는 AimTable에 있다.</summary>
        public static Sprite Aim(int row, int col)
        {
            string key = $"a{row}.{col}"; if (sprites.TryGetValue(key, out var s) && s) return s;
            var t = Texture("Art/Battle/units_aim"); int cell = t.width / 12;
            return sprites[key] = Sprite.Create(t, new Rect(col * cell, t.height - (row + 1) * cell, cell, cell), new Vector2(.5f - AimTable.Left, .085f), cell, 0, SpriteMeshType.FullRect);
        }

        /// <param name="scenery">풍경에 어울리게 가라앉힌 색을 쓴다</param>
        public static Sprite Prop(string kind, bool scenery = false)
        {
            string key = $"p{kind}{scenery}";
            if (sprites.TryGetValue(key, out var s) && s) return s;
            int i = System.Array.IndexOf(Props, kind); var t = Texture(scenery ? "Art/Battle/props_dim" : "Art/Battle/props");
            return sprites[key] = Cut(t, i % PropColumns, i / PropColumns, t.width / PropColumns, .055f);
        }

        /// <summary>전투 이펙트 한 칸. 가운데 기준, 너비 1.</summary>
        public static Sprite Fx(int i)
        {
            string key = "fx" + i; if (sprites.TryGetValue(key, out var s) && s) return s;
            var t = Texture("Art/Battle/fx"); int cell = t.width / FxColumns; s = Cut(t, i % FxColumns, i / FxColumns, cell, .5f); return sprites[key] = s;
        }

        static Sprite Cut(Texture2D t, int col, int row, int cell, float foot) =>
            Sprite.Create(t, new Rect(col * cell, t.height - (row + 1) * cell, cell, cell), new Vector2(.5f, foot), cell, 0, SpriteMeshType.FullRect);

        /// <summary>UI 그림을 전장에서 쓴다. 너비 1, 가운데 기준.</summary>
        public static Sprite Shape(string name)
        {
            if (sprites.TryGetValue(name, out var s) && s) return s;
            var t = Texture("UI/" + name);
            return sprites[name] = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(.5f, .5f), t.width, 0, SpriteMeshType.FullRect);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Clear() { textures.Clear(); sprites.Clear(); }
    }
}
