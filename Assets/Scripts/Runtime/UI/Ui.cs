using System;
using System.Collections.Generic;
using IndependenceWar.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace IndependenceWar
{
    /// <summary>화면을 짜는 작은 도구들. 모양은 Resources/UI/Game.uss가 정한다.</summary>
    public static class Ui
    {
        public static GameApp App;

        public static VisualElement El(string classes, params VisualElement[] children) => Fill(new VisualElement(), classes, children);

        static T Fill<T>(T e, string classes, params VisualElement[] children) where T : VisualElement
        {
            foreach (var c in (classes ?? "").Split(' ')) if (c != "") e.AddToClassList(c);
            foreach (var k in children) if (k != null) e.Add(k);
            return e;
        }

        public static Label Text(string text, string classes = "") => Fill(new Label(text) { pickingMode = PickingMode.Ignore }, "txt " + classes);

        /// <summary>누르면 소리가 나는 단추</summary>
        public static Button Tile(string classes, Action click, string sound, params VisualElement[] children)
        {
            var b = new Button { text = "" };
            b.clicked += () => { if (!string.IsNullOrEmpty(sound)) App.Audio.Fx(sound); click?.Invoke(); };
            foreach (var c in children) c?.Query().ForEach(e => e.pickingMode = PickingMode.Ignore);
            return Fill(b, classes, children);
        }

        public static Button Btn(string text, Action click, string classes = "btn", bool enabled = true, string sound = "click")
        {
            var b = Tile(classes, click, sound); b.text = text; b.SetEnabled(enabled);
            return b;
        }

        /// <summary>제목과 설명이 있는 단추</summary>
        public static Button Btn2(string title, string sub, Action click, string classes, bool enabled = true, string sound = "click")
        {
            var b = Tile(classes, click, sound, Text(title, "t"), Caption(sub)); b.SetEnabled(enabled);
            return b;
        }

        /// <summary>단추에 적는 설명. 얻는 것은 왼쪽, 잃는 것은 오른쪽에 나누어 적는다.</summary>
        public static VisualElement Caption(string sub)
        {
            if (string.IsNullOrEmpty(sub)) return null;
            var (plain, deals) = Ko.Sort(sub); if (deals.Count == 0) return Text(sub, "s");
            var e = El("cap"); if (plain != "") e.Add(Text(plain, "s"));
            foreach (var d in deals)
            {
                if (d.Label != "") e.Add(Text(d.Label, "when"));
                e.Add(El("deal", Side("get", "획득", d.Gains), Side("pay", "손실", d.Losses)));
            }
            return e;
        }
        static VisualElement Side(string side, string head, List<string> lines)
        {
            var e = El("side-" + side); if (lines.Count > 0) e.Add(Text(head, "dh")); foreach (var l in lines) e.Add(Text(l, "dl")); return e;
        }

        public static VisualElement Image(Texture2D t, string classes = "im")
        {
            var e = El(classes); e.pickingMode = PickingMode.Ignore; e.style.backgroundImage = new StyleBackground(t);
            return e;
        }

        public static VisualElement Face(string who, string classes = "")
        {
            var e = El("ph " + classes, Image(GameAssets.Portrait(App.Data, who))); e.pickingMode = PickingMode.Ignore;
            return e;
        }

        public static VisualElement Flag(string faction, string classes = "")
        {
            if (string.IsNullOrEmpty(faction)) { var n = El("flag none " + classes); n.pickingMode = PickingMode.Ignore; return n; }
            var f = App.Game != null && App.Game.G != null ? App.Game.Fac(faction) : App.Data.Factions[faction];
            var e = Text(f.Mark, "flag " + classes);
            if (ColorUtility.TryParseHtmlString(f.Color, out var c)) e.style.backgroundColor = c;
            return e;
        }

        /// <summary>값 뒤에 한계를 작고 흐리게 붙인다.</summary>
        public static string Of(string key, int v) => $"{v}{Limit(GameSession.Top(key))}";
        public static string Limit(int top) => $"<size=68%><color={Ko.Muted}>/{top}</color></size>";

        public static VisualElement Gauge(float percent, string classes = "")
        {
            var v = El("v"); v.style.width = Length.Percent(Mathf.Clamp(percent, 0, 100));
            var g = El("gauge " + classes, v); g.pickingMode = PickingMode.Ignore;
            return g;
        }

        public static VisualElement Gems(int n) { var g = El("gems"); for (int i = 0; i < n; i++) g.Add(El("")); return g; }

        /// <summary>눌러야 펼쳐지는 덜 중요한 정보. 펼친 상태를 기억한다.</summary>
        public static VisualElement Fold(string title, Action<VisualElement> build, string key = null)
        {
            key ??= title;
            var body = El("fold-b"); Button head = null;
            void Show()
            {
                bool on = opened.Contains(key);
                head.text = (on ? "−  " : "+  ") + title;
                body.Clear(); body.EnableInClassList("hidden", !on);
                if (on) build(body);
            }
            head = Btn("", () => { if (!opened.Remove(key)) opened.Add(key); Show(); }, "fold-h", true, "select");
            Show();
            return El("", head, body);
        }
        static readonly HashSet<string> opened = new HashSet<string>();

        public static VisualElement Ledger(string key, string value) => El("led", Text(key, "k"), Text(value, "v"));

        public static ScrollView Scroll(string classes, params VisualElement[] children)
        {
            var s = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            Smooth(s);
            return Fill(s, classes, children);
        }

        /// <summary>휠 한 칸에 움직이는 거리(화면 높이 900 기준)와 따라가는 빠르기. 빠르기가 클수록 빨리 멎는다.</summary>
        public const float WheelStep = 90, WheelEase = 14;

        /// <summary>목표까지 남은 거리를 프레임 속도와 상관없이 같은 비율로 좁힌다.</summary>
        public static float Glide(float from, float to, float dt) => Mathf.Abs(to - from) < .5f ? to : Mathf.Lerp(to, from, Mathf.Exp(-WheelEase * dt));

        /// <summary>휠을 굴리면 단번에 건너뛰지 않고 미끄러지듯 움직인다.</summary>
        static void Smooth(ScrollView s)
        {
            s.mouseWheelScrollSize = 0;
            float goal = 0, last = 0; IVisualElementScheduledItem run = null;
            void Step()
            {
                // 그사이 막대를 끌었거나 자리가 바뀌었으면 그쪽을 따른다
                if (Mathf.Abs(s.scrollOffset.y - last) > 1) { run.Pause(); return; }
                goal = Mathf.Clamp(goal, 0, Mathf.Max(0, s.verticalScroller.highValue));
                s.scrollOffset = new Vector2(0, Glide(last, goal, Mathf.Min(Time.unscaledDeltaTime, .05f))); last = s.scrollOffset.y;
                if (Mathf.Abs(goal - last) < .01f) run.Pause();
            }
            s.RegisterCallback<WheelEvent>(e =>
            {
                bool moving = run != null && run.isActive && Mathf.Abs(s.scrollOffset.y - last) <= 1;
                if (!moving) goal = last = s.scrollOffset.y;
                float to = Mathf.Clamp(goal + Mathf.Clamp(e.delta.y, -1, 1) * WheelStep, 0, Mathf.Max(0, s.verticalScroller.highValue));
                if (Mathf.Approximately(to, goal) && !moving) return; // 끝에 닿았으면 바깥 목록에 넘긴다
                goal = to; e.StopPropagation();
                if (run == null) run = s.schedule.Execute(Step).Every(1); else run.Resume();
            });
        }

        public static bool OnIf(this VisualElement e, bool on, string name = "on") { e.EnableInClassList(name, on); return on; }
        public static T Also<T>(this T e, Action<T> f) where T : VisualElement { f(e); return e; }

        /// <summary>끝나지 않은 일이 오류를 삼키지 않도록 기록에 남긴다.</summary>
        public static async void Run(System.Threading.Tasks.Task task)
        {
            try { await task; }
            catch (Exception e) { Debug.LogException(e); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { App = null; opened.Clear(); }
    }
}
