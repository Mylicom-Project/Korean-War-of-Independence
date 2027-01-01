using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>인물 문서: 능력과 인연을 보고, 만나고, 맡긴다.</summary>
    static class PersonDialog
    {
        const int Acted = 9;

        public static async Task Run(GameApp app, string who, Action done)
        {
            var s = app.Game; var G = s.G; if (!G.Men.ContainsKey(who)) return;
            string mode = ""; Func<Task> next = null; var box = El("two");
            void Leave(Func<Task> what) { next = what; app.Dialogs.Close(Acted); }

            void Draw()
            {
                box.Clear(); var m = s.Man(who); var d = s.Def(who); bool self = who == GameSession.G_Hero, ours = !self && s.Lord && m.Status == Status.In;
                var right = El("grow"); right.style.marginLeft = 26;
                var face = Face(who); face.style.width = 236; face.style.height = 289; box.Add(face); box.Add(right);
                right.Add(Text((self ? s.HeroTitle : d.Role) + (!self && m.Faction != "" ? ", " + s.Fac(m.Faction).Short : ""), "muted small"));
                right.Add(Text(s.Name(who), "tt"));
                if (!self) right.Add(El("row", Text($"{s.TrustName(who)} {Of("trust", m.Trust)}", "strong"), Gauge(m.Trust, "heart"), m.Sworn ? Text("맹세한 동지", "gold small") : null));
                bool seen = m.Status != Status.Found || m.Known;
                if (seen) for (int i = 0; i < 5; i++) right.Add(El("row", Text(app.Data.Rules.Stats[i], "muted").Also(e => e.style.width = 64), Gauge(m.Stats[i], "st" + i), Text(Of("stat", m.Stats[i]), "strong").Also(e => { e.style.width = 58; e.style.unityTextAlign = UnityEngine.TextAnchor.MiddleRight; })));
                else right.Add(Text("이야기를 나누면 능력을 알 수 있다.", "tip"));

                var on = El("chips"); // 지금 할 수 없는 일은 보이지 않는다
                void A(string name, string sub, bool can, Action act, bool active = false) { if (can) on.Add(Btn2(name, sub, act, "btn sm" + (active ? " on" : ""), true, "select")); }
                if (!self)
                {
                    bool ok = s.Here(who) && G.Ap > 0; string wait = s.Bound != "" ? s.Bound : m.Location != G.Location ? $"{m.Location}에 있음" : G.Ap < 1 ? "행동력 1 필요" : s.Here(who) ? "" : "지금은 어렵다", one = wait != "" ? wait : "행동력 1";
                    if (!s.PointlessTalk(who)) A("대화", one, ok, () => Leave(() => s.Talk(who)));
                    if (m.Status == Status.Found && s.HasFaction && !s.SentTo("hire", who)) A("합류 권유", one, ok, () => Leave(() => s.Woo(who)));
                    if (!s.PointlessGift(who)) A(s.Lord ? "살림을 돕는다" : "선물", m.Gift == G.Turn ? "이번 턴에 했음" : !s.Lord && wait != "" ? wait : Ko.Up(s.TrustName(who)) + Ko.Dn($"{(s.Lord ? "군자금" : "소지금")} -{s.GiftCost}"), s.CanGift(who), () => { s.Gift(who); Draw(); });
                    A("겨루기", one, ok, () => Leave(() => s.Spar(who)));
                    if (!s.PointlessLesson(who)) A("가르침을 청한다", wait != "" ? wait : m.Trust < 50 ? "친밀도 50 필요" : "행동력 1, 능력 상승", ok && m.Trust >= 50, () => Leave(() => s.Learn(who)));
                    if (!s.PointlessOath(who)) A("맹세", wait != "" ? wait : m.Trust >= 90 ? "행동력 1" : $"{s.TrustName(who)} 90 필요", ok && m.Trust >= 90 && !m.Sworn, () => Leave(() => s.Oath(who)));
                    if (ours)
                    {
                        void Mode(string k) { mode = mode == k ? "" : k; Draw(); }
                        if (s.OurSeat != "") A("고을 책임자로", $"{s.OurSeat} 기반 성장", s.Idle(who), () => Mode("chief"), mode == "chief");
                        if (G.Businesses.Count > 0) A("사업 책임자로", "수입 증가", s.Idle(who), () => Mode("biz"), mode == "biz");
                        A("다른 고을로", "한두 턴", s.Idle(who), () => Mode("send"), mode == "send");
                        if (m.Rank < 3) A("진급", s.CanRank(who) ? Ko.Up("신뢰 +12") + Ko.Dn("군자금 -10") : $"공적 {app.Data.Rules.Ranks[m.Rank + 1].Merit} 필요", s.CanRank(who) && G.Funds >= 10, () => { s.Promote(who); Draw(); });
                        if (m.Post != "") A("직책을 거둔다", "대기 상태로", true, () => { s.Dismiss(who); Draw(); });
                        if (m.Task > 0) A("명령을 거둔다", "비용은 사라짐", true, () => { s.Recall(m.Task); Draw(); });
                    }
                    if (on.childCount == 0) on.Add(Text(wait != "" ? wait : "지금 할 수 있는 일이 없다.", "tip"));
                    right.Add(on);
                }
                else if (s.OnHand().Count > 0)
                {
                    right.Add(Text("맡은 일", "h3"));
                    foreach (var x in s.OnHand()) { int id = x.Id; A($"{s.TaskName(x.Kind)} 그만두기", $"{x.Location}, {x.Left}턴 남음. 비용은 사라짐", !s.Locked, () => { s.Recall(id); Draw(); }); }
                    right.Add(on);
                }
                if (mode != "")
                {
                    var pick = El("chips");
                    if (mode == "biz") foreach (var z in G.Businesses) pick.Add(Btn($"{z.Location} {app.Data.Economy.Business[z.Kind].Name}{(z.Manager != "" ? $" ({s.Name(z.Manager)})" : "")}", () => { s.AssignManager(who, z); mode = ""; Draw(); }, "btn sm"));
                    else foreach (var l in mode == "chief" ? s.Homes() : app.Data.PlaceNames.Where(l => l != m.Location).ToList())
                        pick.Add(Btn(l + (mode == "chief" && G.Chiefs.TryGetValue(l, out var c) ? $" ({s.Name(c)})" : ""), () => { if (mode == "chief") s.AssignChief(who, l); else s.Send(who, l); mode = ""; Draw(); }, "btn sm"));
                    right.Add(Text("어디로", "h3")); right.Add(pick);
                }
                if (seen) right.Add(Fold("특수작전과 특기", x =>
                {
                    foreach (var k in s.OpsKnown(who)) x.Add(Ledger(app.Data.Army.Ops[k].Name, app.Data.Army.Ops[k].Desc));
                    if (self) { var t = GameSession.Talents[G.Talent]; x.Add(Ledger(t.Name, t.Desc)); }
                    foreach (var t in d.Traits) if (t != "이중첩자" || m.Trust >= 60) x.Add(Ledger(t, app.Data.Rules.Traits[t].Desc));
                }));
                right.Add(Fold("살아온 길", x =>
                {
                    x.Add(Text($"“{app.Data.Intro(who)}”", "quote"));
                    if (d.Real) x.Add(Text("지어낸 인물이다.", "small muted"));
                    x.Add(Ledger("지금", self ? $"{G.Location}에 있다" : ours || m.Hurt > 0 || m.Jail > 0 ? s.Doing(who) : $"{m.Location}에 있다"));
                    if (!self) x.Add(Ledger("중시", m.Known ? app.Data.Rules.Prefs[d.Pref] : "아직 모른다"));
                    if (ours) x.Add(Ledger("공적", $"{app.Data.Rules.Ranks[m.Rank].Name}, {m.Merit}"));
                    string Other(Link l) { var o = l.A == who ? l.B : l.A; return !G.Men.TryGetValue(o, out var z) || z.Status == Status.Hidden ? "아직 만나지 못한 사람" : s.Name(o); }
                    var ties = app.Data.Relations.Bonds.Where(l => l.A == who || l.B == who).Select(l => $"<color={Ko.Good}>{Other(l)}</color> {l.Why}").Concat(app.Data.Relations.Rivals.Where(l => l.A == who || l.B == who).Select(l => $"<color={Ko.Bad}>{Other(l)}</color> {l.Why}")).ToList();
                    if (ties.Count > 0) x.Add(Ledger("인연", string.Join("\n", ties)));
                }));
            }

            Draw();
            await app.Dialogs.Show("", "", null, new[] { box }, new List<Choice> { Choice.Close("닫는다") }, "mid");
            if (next != null) await next();
            done();
        }
    }

    /// <summary>책임자를 고르는 창</summary>
    static class Forms
    {
        /// <summary>새 단체에 함께할 사람을 여럿 고른다. 그만두면 null</summary>
        public static async Task<List<string>> PickFounders(GameApp app, List<string> people, int min)
        {
            var s = app.Game; var who = new List<string>(); var box = El("");
            void Draw()
            {
                box.Clear(); box.Add(Text($"친밀도 {GameSession.FoundTrust} 이상이면 어디에 있든 기별을 받고 모인다. {min}명 이상 고른다.", "tip")); box.Add(Text($"고른 사람 {who.Count}명", "h3"));
                var list = El("people founders");
                foreach (var i in people)
                    list.Add(Tile("btn line" + (who.Contains(i) ? " on" : ""), () => { if (!who.Remove(i)) who.Add(i); Draw(); }, "select", Face(i), El("col", Text(s.Name(i), "t"), Text(string.Join(" · ", s.Man(i).Stats.Select((v, n) => $"{app.Data.Rules.Stats[n]} {v}")), "s"), Text(s.PalNote(i), "s"))));
                box.Add(list); app.Dialogs.Buttons[0].style.display = who.Count >= min ? DisplayStyle.Flex : DisplayStyle.None;
            }
            while (true)
            {
                var wait = app.Dialogs.Show("누구와 함께할 것인가", $"{s.G.Location}, 단체 설립", null, new[] { box }, new List<Choice> { new Choice("단체를 세운다", style: Choice.Do), Choice.Close("그만둔다") }, "mid"); Draw(); int c = await wait;
                if (c != 0) return null; if (who.Count >= min) return who; app.Toast($"{min}명 이상 골라야 한다");
            }
        }

        public static Task ChooseChief(GameApp app, string loc, Action done)
        {
            var s = app.Game; s.G.Chiefs.TryGetValue(loc, out var now);
            return Choose(app, $"{loc} 책임자", "고을의 기반을 키운다. 행정력이 높을수록 빨리 자란다.", now, 3, i => s.AssignChief(i, loc), done);
        }

        public static Task ChooseManager(GameApp app, Business z, Action done)
        {
            var b = app.Data.Economy.Business[z.Kind];
            return Choose(app, $"{z.Location} {b.Name} 책임자", "능력과 특기에 따라 수입이 달라진다.", z.Manager, b.Stat, i => app.Game.AssignManager(i, z), done);
        }

        static async Task Choose(GameApp app, string title, string text, string now, int stat, Action<string> assign, Action done)
        {
            var s = app.Game; if (s.Busy || app.Dialogs.IsOpen) return;
            var L = s.Heads().OrderByDescending(i => s.Man(i).Stats[stat]).Take(8).ToList();
            var r = new ModalRequest { Title = title, Text = L.Count > 0 ? text : text + "\n지금 맡길 수 있는 사람이 없다. 이미 자리를 맡은 동지는 그 자리를 비워야 고를 수 있다.", Style = "picks" };
            foreach (var i in L) r.Choices.Add(new Choice(s.Name(i), $"{app.Data.Rules.Stats[stat]} {s.Man(i).Stats[stat]}. {string.Join("·", s.Def(i).Traits)}. {s.Doing(i)}", false, i));
            bool vacate = !string.IsNullOrEmpty(now); if (vacate) r.Choices.Add(new Choice("자리를 비운다", style: Choice.Side));
            r.Choices.Add(Choice.Close("그만둔다"));
            int c = await app.Dialogs.Ask(r);
            if (c < L.Count) assign(L[c]); else if (vacate && c == L.Count) s.Dismiss(now);
            done();
        }
    }
}
