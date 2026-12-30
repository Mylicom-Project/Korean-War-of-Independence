using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace IndependenceWar.Editor
{
    /// <summary>
    /// 자료와 코드에 나오는 글자를 모아 글꼴을 미리 굽는다.
    /// 실행 중에 새 글자를 만날 때마다 글꼴 파일을 다시 읽으면 메모리가 계속 늘기 때문이다.
    /// 굽지 않은 글자(직접 지은 이름 등)는 GameApp이 만드는 예비 글꼴로 나온다.
    /// </summary>
    public static class FontBaker
    {
        const string Folder = "Assets/Resources/Fonts/";
        static readonly Dictionary<string, string> Fonts = new Dictionary<string, string> { ["Body"] = "Paperlogy-5Medium", ["Head"] = "Paperlogy-7Bold", ["Title"] = "Paperlogy-8ExtraBold" };

        [MenuItem("대한독립전쟁/글꼴 다시 굽기", priority = 22)]
        public static void Bake()
        {
            var letters = Letters();
            foreach (var f in Fonts)
            {
                var path = Folder + f.Key + ".asset"; var source = AssetDatabase.LoadAssetAtPath<Font>(Folder + f.Value + ".ttf");
                var font = FontAsset.CreateFontAsset(source, 54, 6, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, true);
                font.TryAddCharacters(letters, out var missing);
                font.atlasPopulationMode = AtlasPopulationMode.Static;
                var info = font.faceInfo; info.ascentLine = 54 * 1.16f; info.descentLine = -54 * .288f; info.lineHeight = 54 * 1.448f; font.faceInfo = info; // 글꼴의 줄 높이가 좁아 긴 글이 빽빽하다. 읽기 좋게 넓힌다
                var guid = File.Exists(path + ".meta") ? File.ReadAllText(path + ".meta") : null; // 참조가 끊기지 않게 한다
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(font, path);
                foreach (var t in font.atlasTextures.Where(t => t)) { t.name = f.Key + " 글자판"; AssetDatabase.AddObjectToAsset(t, font); }
                font.material.name = f.Key + " 재질"; AssetDatabase.AddObjectToAsset(font.material, font);
                AssetDatabase.SaveAssets();
                if (guid != null) { File.WriteAllText(path + ".meta", guid); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate); }
                Debug.Log($"글꼴 {f.Key}: {letters.Length}자, 글자판 {font.atlasTextures.Length}장, 빠진 글자 [{missing}]");
            }
            // <b>는 획을 억지로 부풀리지 않고 굵은 글꼴로 그린다
            var bold = AssetDatabase.LoadAssetAtPath<FontAsset>(Folder + "Head.asset");
            var body = AssetDatabase.LoadAssetAtPath<FontAsset>(Folder + "Body.asset"); body.fontWeightTable[7].regularTypeface = bold; EditorUtility.SetDirty(body);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        }

        static string Letters()
        {
            var set = new HashSet<char>(Enumerable.Range(32, 95).Select(i => (char)i));
            var files = Directory.GetFiles("Assets/Resources/Data", "*.json", SearchOption.AllDirectories).Concat(Directory.GetFiles("Assets/Scripts/Core", "*.cs", SearchOption.AllDirectories)).Concat(Directory.GetFiles("Assets/Scripts/Runtime", "*.cs", SearchOption.AllDirectories));
            foreach (var f in files) foreach (var c in File.ReadAllText(f)) if (!char.IsControl(c) && !char.IsSurrogate(c) && c != '\uFEFF') set.Add(c);
            return new string(set.OrderBy(c => c).ToArray());
        }
    }
}
