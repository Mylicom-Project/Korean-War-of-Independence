using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace IndependenceWar.Editor
{
    /// <summary>
    /// 프로젝트를 열면 바로 플레이할 수 있게 맞춘다.
    /// 어떤 씬을 열어 두었든 플레이를 누르면 Main 씬에서 시작한다.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string ScenePath = "Assets/Scenes/Main.unity", PanelPath = "Assets/UI/GamePanel.asset", TextPath = "Assets/UI/GameText.asset", ThemePath = "Assets/UI/Theme.tss";
        const string AnyScene = "IndependenceWar.PlayAnyScene", Menu = "대한독립전쟁/";

        static ProjectSetup() { EditorApplication.delayCall += Ready; }

        static void Ready()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return; Dress();
            if (!File.Exists(ScenePath)) { if (Application.isBatchMode) return; Build(); }
            var main = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            EditorSceneManager.playModeStartScene = EditorPrefs.GetBool(AnyScene, false) ? null : main;
            var now = EditorSceneManager.GetActiveScene(); // 처음 열면 빈 씬이 떠 있다
            if (!Application.isBatchMode && main && string.IsNullOrEmpty(now.path) && !now.isDirty) EditorSceneManager.OpenScene(ScenePath);
        }

        /// <summary>실행 파일의 아이콘과 처음 뜰 때의 커서를 맞춘다. 작은 크기에는 무늬를 줄인 그림을 쓴다.</summary>
        public static void Dress()
        {
            Texture2D Load(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p); var big = Load("Assets/Icon/icon.png"); var small = Load("Assets/Icon/icon_small.png"); var arrow = Load("Assets/Resources/UI/Cursor/cur_arrow.png"); if (!big || !small || !arrow) return;
            var to = UnityEditor.Build.NamedBuildTarget.Standalone; var want = PlayerSettings.GetIconSizes(to, IconKind.Any).Select(n => n > 64 ? big : small).ToArray();
            if (!PlayerSettings.GetIcons(to, IconKind.Any).SequenceEqual(want)) PlayerSettings.SetIcons(to, want, IconKind.Any);
            if (PlayerSettings.defaultCursor != arrow) { PlayerSettings.defaultCursor = arrow; PlayerSettings.cursorHotspot = Pointer.Tips["arrow"]; }
        }

        [MenuItem(Menu + "메인 씬 열기", priority = 0)]
        static void Open() { if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(ScenePath); }

        [MenuItem(Menu + "언제나 메인 씬에서 플레이", priority = 1)]
        static void Toggle() { EditorPrefs.SetBool(AnyScene, !EditorPrefs.GetBool(AnyScene, false)); Ready(); }
        [MenuItem(Menu + "언제나 메인 씬에서 플레이", true)]
        static bool ToggleMark() { UnityEditor.Menu.SetChecked(Menu + "언제나 메인 씬에서 플레이", !EditorPrefs.GetBool(AnyScene, false)); return true; }

        [MenuItem(Menu + "저장 폴더 열기", priority = 20)]
        static void Saves() => EditorUtility.RevealInFinder(Application.persistentDataPath);

        [MenuItem(Menu + "메인 씬과 화면 설정 다시 만들기", priority = 21)]
        static void Rebuild() { if (EditorUtility.DisplayDialog("다시 만들기", "Main 씬을 처음 상태로 되돌린다. 씬에 직접 더한 것은 사라진다.", "되돌린다", "그만둔다")) Build(); }

        /// <summary>메인 씬, 화면 설정, 빌드 설정을 만든다. 명령줄에서도 부른다.</summary>
        public static void Build()
        {
            Directory.CreateDirectory("Assets/Scenes"); Directory.CreateDirectory("Assets/UI");
            var text = LoadOrCreate<PanelTextSettings>(TextPath); var ts = new SerializedObject(text); var hangul = ts.FindProperty("m_UnicodeLineBreakingRules.m_UseModernHangulLineBreakingRules");
            if (hangul != null) { hangul.boolValue = true; ts.ApplyModifiedPropertiesWithoutUndo(); } else Debug.LogWarning("한글 줄바꿈 설정을 찾지 못했습니다.");
            var panel = LoadOrCreate<PanelSettings>(PanelPath); panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath); panel.textSettings = text;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize; panel.referenceResolution = new Vector2Int(1600, 900); panel.screenMatchMode = PanelScreenMatchMode.Expand; EditorUtility.SetDirty(panel);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cam = new GameObject("카메라", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }; cam.transform.position = new Vector3(0, 0, -10); var c = cam.GetComponent<Camera>(); c.orthographic = true; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color32(18, 18, 15, 255);
            var game = new GameObject("게임", typeof(UIDocument)); game.GetComponent<UIDocument>().panelSettings = panel; game.AddComponent<GameApp>();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "대한독립전쟁"; PlayerSettings.defaultScreenWidth = 1600; PlayerSettings.defaultScreenHeight = 900; PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true; PlayerSettings.runInBackground = true;
            AssetDatabase.SaveAssets(); Debug.Log("메인 씬과 화면 설정을 만들었습니다.");
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path); if (a) return a;
            a = ScriptableObject.CreateInstance<T>(); AssetDatabase.CreateAsset(a, path); return a;
        }
    }
}
