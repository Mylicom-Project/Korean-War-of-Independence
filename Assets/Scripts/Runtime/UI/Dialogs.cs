using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>대화창. 한 번에 하나만 뜨고, 고른 번호를 돌려준다.</summary>
    public sealed class Dialogs
    {
        readonly VisualElement veil;
        TaskCompletionSource<int> open;
        List<Button> buttons = new List<Button>(), plain = new List<Button>();
        Button esc;
        public bool IsOpen => open != null;
        /// <summary>자동으로 돌려 보는 시험에서 쓴다.</summary>
        public IReadOnlyList<Button> Buttons => buttons;
        public VisualElement Box { get; private set; }

        public Dialogs(VisualElement root) { veil = El("fill veil hidden"); root.Add(veil); }

        public Task<int> Ask(ModalRequest r)
        {
            var body = new List<VisualElement>();
            foreach (var p in (r.Text ?? "").Split('\n')) if (p != "") body.Add(Text(p, "p"));
            foreach (var b in r.Blocks) body.Add(BlockView.Build(b));
            bool picks = r.Style.Contains("picks") && r.Choices.Any(c => !c.Off && !c.Back && !c.Style.Contains("bar")); // 늘어놓고 고를 것이 없으면 글의 길이에 맞춘다
            string size = r.Style.Contains("end") ? "wide end" : picks ? "mid" : r.Style.Contains("wide") ? "wide" : r.Style.Contains("nar") ? "nar" : "";
            return Show(r.Title, r.Date, r.Art, body, r.Choices, size, picks);
        }

        /// <summary>창의 차림은 어디서나 같다. 제목은 위, 닫기는 오른쪽 위, 고를 것은 가운데, 확인과 보내기는 아래 오른쪽.</summary>
        /// <param name="foot">아래 막대에 함께 놓을 것</param>
        public Task<int> Show(string title, string date, string art, IEnumerable<VisualElement> body, List<Choice> choices, string size = "", bool columns = false, VisualElement foot = null)
        {
            if (open != null) throw new InvalidOperationException("대화창이 이미 떠 있습니다.");
            var done = open = new TaskCompletionSource<int>();
            if (columns || size.Contains("mid")) size += " fix"; // 목록을 고르는 창은 담긴 수와 상관없이 크기가 같다
            Box = El("frame modal " + size); buttons = new List<Button>(); plain = new List<Button>(); esc = null; Button shut = null, prev = null;
            var list = El("chs" + (columns ? " cols" : "")); var side = El("row"); var main = El("row"); var said = El("grow");
            for (int i = 0; i < choices.Count; i++)
            {
                int n = i; var c = choices[i]; if (c.Off && !c.Style.Contains(Choice.Keep)) { buttons.Add(new Button()); continue; } // 고를 수 없는 것은 보이지 않는다. 번호는 그대로 지킨다
                bool only = choices.Count == 1 && !c.Back && c.Who == null, bar = only || c.Style.Contains("bar"), go = only || c.Style.Contains("go"); Button b;
                if (c.Back) b = shut = Btn("닫기", () => Close(n), "btn sm shut", true, "close");
                else if (bar) { b = Tile("btn act" + (go ? " go" : ""), () => Close(n), "click", Text(c.Text, "t")); (go ? main : side).Add(b); if (!string.IsNullOrEmpty(c.Sub)) said.Add(Caption(c.Sub)); if (c.Style == Choice.Prev) prev = b; }
                else { b = Tile("btn line " + c.Style, () => Close(n), "click", c.Who != null ? Face(c.Who) : null, El("col", Text(c.Text, "t"), Caption(c.Sub))); list.Add(b); }
                b.SetEnabled(!c.Off); buttons.Add(b); if (!c.Back) plain.Add(b);
            }
            esc = prev ?? shut ?? (buttons.Count == 1 && choices[0].Style != Choice.Must ? buttons[0] : null);
            if (!string.IsNullOrEmpty(art))
            {
                if (art == "village" && App.Game?.G != null && App.Game.Season == "winter") art = "villagesnow";
                Box.Add(Image(GameAssets.Scene(art), "art" + (list.childCount > 1 ? " short" : "")));
            }
            var desk = GameSession.Ministries.FirstOrDefault(m => size.Contains("dep-" + m)); // 부서의 창에는 그 부서의 아이콘을 단다
            if (!string.IsNullOrEmpty(date) || !string.IsNullOrEmpty(title)) Box.Add(El("top" + (shut != null && string.IsNullOrEmpty(art) ? " room" : "") + (desk != null ? " desk" : ""), desk != null ? Image(GameAssets.Desk(desk), "ico") : null, El("", string.IsNullOrEmpty(date) ? null : Text(date, "dt"), string.IsNullOrEmpty(title) ? null : Text(title, "tt"))));
            var inner = Scroll("in"); foreach (var e in body) if (e != null) inner.Add(e);
            if (list.childCount > 0) inner.Add(list); if (inner.contentContainer.childCount > 0) Box.Add(inner); // 길면 본문과 고를 것이 함께 밀리고, 제목과 아래 막대는 제자리에 있다
            if (foot != null || side.childCount + main.childCount > 0) Box.Add(El("acts", foot ?? said, side, main)); else Box.Add(El("end-gap"));
            if (shut != null) Box.Add(shut);
            veil.Clear(); veil.Add(Box); veil.RemoveFromClassList("hidden"); veil.BringToFront(); App.KeepToast(); App.Audio.Fx("popup");
            return done.Task;
        }

        public void Close(int choice)
        {
            var d = open; if (d == null) return;
            open = null; veil.AddToClassList("hidden"); veil.Clear(); Box = null; buttons = new List<Button>();
            d.TrySetResult(choice);
        }

        /// <summary>숫자로 고르고 Esc로 닫는다. 앞 단계가 있으면 Esc는 앞 단계로 간다.</summary>
        public void Keys(bool typing)
        {
            for (int i = 0; i < 9 && !typing; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) { if (i < plain.Count && plain[i].enabledSelf && plain[i].resolvedStyle.display != DisplayStyle.None) { App.Audio.Fx("click"); Close(buttons.IndexOf(plain[i])); } return; }
            if (Input.GetKeyDown(KeyCode.Escape) && esc != null && esc.enabledSelf) { App.Audio.Fx("close"); Close(buttons.IndexOf(esc)); }
        }
    }

    /// <summary>규칙이 넘긴 내용 덩어리를 그린다.</summary>
    static class BlockView
    {
        public static VisualElement Build(Block b)
        {
            switch (b.Kind)
            {
                case Block.Type.Mug:
                    var m = El("grow", Text(b.Name, "nm"), string.IsNullOrEmpty(b.Title) ? null : Text(b.Title, "muted"));
                    foreach (var q in b.Quotes) m.Add(Text($"“{q}”", "quote"));
                    if (!string.IsNullOrEmpty(b.Text)) m.Add(Text(b.Text).Also(e => e.style.marginTop = 10));
                    if (!string.IsNullOrEmpty(b.Effects)) m.Add(Text(b.Effects).Also(e => e.style.marginTop = 10));
                    return El("mug", Face(b.Who), m);
                case Block.Type.Order:
                    return El("ord", Face(b.Who), El("grow", El("row", Text(b.Name, "strong"), Text("  " + b.Title, "muted small")), Text($"“{b.Text}”", "strong"), string.IsNullOrEmpty(b.Effects) ? null : Text(b.Effects, "small")));
                case Block.Type.Heading: return Text(b.Text, "h3");
                case Block.Type.Stats:
                    var s = El("big"); foreach (var (k, v) in b.Pairs) s.Add(El("c", Text(v, "v"), Text(k, "k"))); return s;
                case Block.Type.Seal: return El("seal", Text(b.Title), Text(b.Name, "nm"), Text(b.Text));
                case Block.Type.Ledger: var l = El(""); foreach (var (k, v) in b.Pairs) l.Add(Ledger(k, v)); return l;
                case Block.Type.Report: var r = El(""); foreach (var x in b.Reports) r.Add(Report(x)); return r;
                case Block.Type.Gallery:
                    var g = El("gal"); foreach (var (who, cap, dim) in b.Faces) g.Add(El("f", Face(who, dim ? "dim" : ""), Text(cap))); return g;
                default: return Text(b.Text).Also(e => e.style.marginBottom = 8);
            }
        }

        static VisualElement Report(TaskReport r)
        {
            var faces = El("row"); foreach (var i in r.Who) faces.Add(Face(i));
            if (r.FaceExtra != null) { faces.Add(Text("  +  ", "gold")); faces.Add(Face(r.FaceExtra)); }
            bool talk = !string.IsNullOrEmpty(r.Voice);
            var said = talk ? $"“{r.Voice}{(r.VoiceBad != null ? $" <color={Ko.Bad}>{r.VoiceBad}</color>" : "")}”" : $"{r.Text} <color={Ko.Bad}>{r.BadText}</color>";
            var head = $"<b>{(r.Great ? "대성공" : r.Ok ? "성공" : "실패")}</b>   <color={Ko.Muted}>{r.Title}, {(talk ? App.Data.People[r.Who[0]].Name : "들려온 소식")}</color>";
            var fx = r.Result != "" ? r.Result : App.Game.Describe(r.Effects) + (r.StatUp != null ? Ko.Up(r.StatUp) : "");
            return El("report " + (r.BadText != null ? "bad" : r.Ok ? "ok" : ""), faces, El("grow", Text(head, "small"), Text(said, "strong"), fx != "" ? Text(fx, "small") : null).Also(e => e.style.marginLeft = 14));
        }
    }
}
