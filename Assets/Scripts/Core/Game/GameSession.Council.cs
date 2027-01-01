using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>회의: 지휘관은 방침을 정하고, 대원은 임무를 받는다.</summary>
    public sealed partial class GameSession
    {
        public static readonly Dictionary<string, (string name, string why)> PolicyWords = new Dictionary<string, (string, string)>
        {
            ["fund"] = ("군자금을 늘리자", "돈이 없으면 총도 밥도 없습니다."), ["arms"] = ("군비를 갖추자", "다음 싸움은 지금보다 클 것입니다."), ["men"] = ("사람을 모으자", "결국 사람이 하는 일입니다."),
            ["intel"] = ("눈과 귀를 넓히자", "모르고 싸우면 지고, 알고 피하면 삽니다."), ["dip"] = ("다른 부대와 손잡자", "흩어져서는 이길 수 없습니다."),
        };

        IEnumerable<string> Leanings(string i)
        {
            var s = Man(i).Stats;
            return new[] { ("fund", s[3] + 4.0), ("arms", Math.Max(s[0], s[1]) - 4.0), ("men", s[4] - 2.0), ("intel", (double)s[2]), ("dip", (s[2] + s[3]) / 2.0 + 2) }.OrderByDescending(v => v.Item2).Select(v => v.Item1);
        }

        List<string> AtHand() => Mine().Where(i => Man(i).Jail == 0 && Man(i).Task == 0).ToList();
        Task Council() => Lord ? SetPolicy() : Monthly();

        async Task SetPolicy()
        {
            var S = new List<(string who, string cat)>();
            foreach (var i in R.Shuffle(AtHand())) { var c0 = Leanings(i).FirstOrDefault(z => S.All(x => x.cat != z)); if (c0 != null && S.Count < 3) S.Add((i, c0)); }
            if (S.Count < 2) return;
            View.Music("camp");
            int c = await View.Ask(new ModalRequest
            {
                Title = "회의", Date = Today, Art = "meeting", Text = "다음 회의까지의 방침을 정한다. 채택한 분야의 임무는 다음 회의까지 성공률이 10% 오른다.",
                Choices = S.Select(x => new Choice($"{Name(x.who)}: {PolicyWords[x.cat].name}", $"“{PolicyWords[x.cat].why}” {Up(Data.Work.Categories[x.cat] + " 임무 +10%")}{Up("신뢰 +5")}", who: x.who)).ToList(),
            });
            for (int n = 0; n < S.Count; n++) Trust(S[n].who, n == c ? 5 : -1);
            G.Policy = new Policy { Category = S[c].cat, By = S[c].who }; Note($"회의에서 {Name(S[c].who)}의 뜻을 받아들였다. {PolicyWords[S[c].cat].name}.", "event");
        }

        Block Speak(string i, string words, string text = null, string effects = null) => Block.Mug(i, Name(i), Fac(G.FactionId).Title, new[] { words }, text, effects);
        Block Ord(string words, Effects e = null) => Block.Order(Leader, Name(Leader), Fac(G.FactionId).Title, words, e == null ? null : Describe(e));

        async Task Monthly()
        {
            if (!HasFaction) return;
            View.Music("camp"); if (G.DutyHeld && G.Duty != null && G.Duty.Got < G.Duty.Need) { Note("특수작전으로 자리를 비워, 맡았던 임무는 거두고 새로 받는다."); G.Duty = null; }
            G.DutyHeld = false; if (G.Duty != null) await ReviewDuty();
            while (Me.Rank < 5 && Me.Merit >= Posts[Me.Rank + 1].Merit) await RankUp();
            if (Me.Rank == 5 && Me.Merit >= 900 && !G.Asked && await OfferCommand()) return;
            if (Me.Rank >= 5) await SetPolicy();
            await Assign();
        }

        async Task ReviewDuty()
        {
            var d = G.Duty; var l = Leader; var def = Data.Work.Duties[d.Kind];
            bool done = d.Got >= d.Need, over = d.Got >= d.Need * 1.5; int v = done ? Round(d.Merit * (over ? 1.35 : 1)) : -10, pay = done ? 16 + Me.Rank * 6 : 0;
            Me.Merit = Math.Max(Posts[Me.Rank].Merit, Me.Merit + v); Trust(l, done ? (over ? 9 : 6) : -5);
            if (done) { G.DutiesDone++; Apply(new Effects { ["purse"] = pay, ["rep"] = over ? 3 : 1 }, true); }
            int shame = done ? 0 : Math.Min(DutyFail, G.Rep); if (!done) Apply(new Effects { ["rep"] = -DutyFail }, true);
            G.Duty = null; Note($"회의: {def.Name} {(done ? "완수" : "미완")}. 공적 {Signed(v)}.{(shame > 0 ? $" 명성 -{shame}." : "")}", done ? "good" : "bad");
            await Tell(done ? (over ? "기대를 뛰어넘다" : "임무를 다하다") : "임무를 다하지 못하다", $"회의, {Today}", "물러난다", null, "", "story",
                Speak(l, Data.Line(l, done ? over ? "over" : "done" : "fail"), $"{def.Name} <b>{Shown(d.Kind, d.Got)}</b> / {Shown(d.Kind, d.Need)}", Describe(new Effects { ["merit"] = v, ["purse"] = pay, ["rep"] = -shame })));
        }

        async Task RankUp()
        {
            var f = Fac(G.FactionId); Me.Rank++; var r = Posts[Me.Rank];
            Note($"<b>{r.Name}에 오르다.</b>", "good"); Fx("win"); Apply(new Effects { ["rep"] = 3 }, true); foreach (var i in Mine()) Trust(i, 3);
            var news = CommandRank.Where(k => k.Value == Me.Rank).Select(k => CommandName(k.Key)).ToList();
            await Tell($"{r.Name}에 임명하다", $"회의, {f.Name}", "무거운 마음으로 받는다", "meeting", $"{Josa(Name(f.Leader), "이", "가")} 임명장을 읽었다. 모인 사람들이 자리에서 일어나 경례했다.", "",
                new Block { Kind = Block.Type.Seal, Title = f.Name, Name = Name(G_Hero), Text = $"{r.Name}에 임함" }, Block.Heading("새로 할 수 있는 일"), Block.Rich(string.Join("   ", news.Select(B))),
                Block.Rich(Up($"급료 {r.Pay}") + Up(r.Units > 20 ? "전군 지휘" : $"직접 지휘 {r.Units}개 부대")));
        }

        /// <summary>참모장의 공적이 쌓이면 단체를 물려받을 수 있다. 맡으면 true</summary>
        async Task<bool> OfferCommand()
        {
            var f = Fac(G.FactionId); G.Asked = true;
            int c = await View.Ask(new ModalRequest { Title = "모두를 맡아 주게", Date = $"회의, {f.Name}", Art = "meeting", Text = $"{Name(f.Leader)} {Josa(f.Title, "이", "가")} 부대의 모든 지휘권을 당신에게 맡기겠다고 한다. 이제부터 사람을 앉히고 보내는 일, 싸울 곳을 정하는 일이 모두 당신의 몫이다.", Choices = { new Choice("총사령을 맡는다", Up("단체 전체를 지휘한다")), new Choice("지금의 자리에서 돕겠다고 한다", Up("공적 +40")) } });
            if (c != 0) { Apply(new Effects { ["merit"] = 40 }); return false; }
            Stow(); G.Mode = "lord"; Plant(); G.Crowned = true; G.Funds += G.Purse; G.Purse = 0; foreach (var i in Mine()) Trust(i, 8);
            G.Duty = null; Note("<b>총사령에 올라 단체를 이끌게 되었다.</b>", "event"); await SetPolicy();
            return true;
        }

        // ── 다가오는 큰 싸움 ──
        static readonly Dictionary<int, string> BigBattles = new Dictionary<int, string> { [7] = "bongo", [16] = "baek", [20] = "milsan" };
        /// <summary>다음 큰 싸움의 턴. 더 없으면 0</summary>
        int NextBig() => BigBattles.Keys.Where(t => t > G.Turn || (t == G.Turn && t == FirstYearEnd)).DefaultIfEmpty(0).Min();
        /// <summary>큰 싸움이 코앞이라 소문이 도는가. 화면에는 이름과 날짜를 알리지 않는다.</summary>
        public bool WarNear => NextBig() is var t && t > 0 && t - G.Turn <= 2;
        /// <summary>싸움터로 부름받을 수 있는 사건인가</summary>
        static bool IsBattle(int big) => BigBattles.ContainsKey(big);

        /// <summary>지금 있는 곳 둘레에서 기한 안에 할 수 있는 일만 맡긴다.</summary>
        bool Doable(string k)
        {
            var near = Where.Where(l => Hops(G.Location, l) <= 2).ToList(); bool Any(params string[] ks) => near.Any(l => ks.Any(t => WhyNot(t, l, true) == ""));
            int big = NextBig();
            switch (k)
            {
                case "drill": return G.Drill < 6 && Any("drill");
                case "win": return (IsBattle(big) && big - G.Turn < TurnsToCouncil && Data.Groups.Called[BigBattles[big]].Contains(G.FactionId)) || (Troops >= 8 && near.Any(l => MissionAt(l)?.Wait == 0));
                case "hire": return G.Men.Values.Any(m => (m.Status == Status.Hidden || m.Status == Status.Found) && near.Contains(m.Location));
                case "strike": return OurSeat != "" && Hops(G.Location, OurSeat) <= 3 && FundsAt(OurSeat) >= 80 && OpCities().Count > 0;
                case "dip": return Where.Any(l => Hops(G.Location, l) <= 3 && TalkTo(l) != "" && Rel(TalkTo(l)) < 90);
                default: return Any(DutyCommands[k]);
            }
        }

        static readonly Dictionary<string, string[]> BentDuties = new Dictionary<string, string[]> { ["fund"] = new[] { "funds" }, ["arms"] = new[] { "drill", "arms", "strike" }, ["men"] = new[] { "members", "hire", "teach" }, ["intel"] = new[] { "intel", "sweep", "strike" }, ["dip"] = new[] { "dip", "ally", "rep" } };

        /// <summary>남은 턴에 맞춘 임무의 목표. 사람과 관계, 지지도는 지금 닿을 수 있는 만큼만 맡긴다.</summary>
        int DutyGoal(string k, int rank, int days)
        {
            if (k == "strike") return 1;
            int n = (int)Math.Ceiling(Data.DutyNeed(k, rank) * days / 3.0), top = n;
            if (k == "hire") top = G.Men.Values.Count(m => (m.Status == Status.Hidden || m.Status == Status.Found) && Hops(G.Location, m.Location) <= 2);
            else if (k == "dip") top = Where.Where(l => Hops(G.Location, l) <= 3 && TalkTo(l) != "").Select(TalkTo).Distinct().Sum(f => 100 - (Rel(f) ?? 100));
            else if (k == "ally") top = Finale.Allies.Keys.Where(c => Where.Any(l => Hops(G.Location, l) <= 2 && WhyNot(c, l, true) == "")).Sum(c => Cap.Cap - SupportOf(c));
            return Math.Max(1, Math.Min(n, top));
        }

        /// <summary>새 임무 셋 중 하나를 받는다.</summary>
        async Task Assign()
        {
            var f = Fac(G.FactionId); int r = Me.Rank, days = TurnsToCouncil;
            var pool = Data.Work.Duties.Keys.Where(k => !(k == "dip" && !Data.KoreanFactions.Any(x => x != G.FactionId && Alive(x))) && k != G.LastDuty && r >= DutyRank[k] && Doable(k)).ToList();
            var pref = (BentDuties.TryGetValue(f.Bent ?? "", out var b) ? b : new string[0]).Where(pool.Contains).ToList(); var S = new List<string>();
            if (pref.Count > 0) S.Add(R.Any(pref));
            if (pool.Contains("win") && R.Next() < .6) S.Add("win");
            foreach (var k in R.Shuffle(pool)) if (S.Count < 3 && !S.Contains(k)) S.Add(k);
            if (S.Count == 0) return;
            var offers = S.Select(k => new Duty { Kind = k, Need = DutyGoal(k, r, days), Merit = Round((Data.Work.Duties[k].Merit + r * 5) * Math.Max(.6, days / 3.0)), Faction = G.FactionId }).ToList();
            string Title(Duty z) => $"{Data.Work.Duties[z.Kind].Name} {Shown(z.Kind, z.Need)}{Data.Work.Duties[z.Kind].Unit}";
            int c = await View.Ask(new ModalRequest
            {
                Title = "이번에 맡을 임무", Date = $"회의, {Today}", Style = "story", Blocks = { Speak(f.Leader, $"{Data.Line(f.Leader, "ask")} {Data.Line(f.Leader, "due", days)}") },
                Choices = offers.Select(z => new Choice(Title(z), $"“{Data.DutyWords(f.Leader, z.Kind)[0]}” {Up("공적 +" + z.Merit)}")).ToList(),
            });
            G.Duty = offers[c]; G.LastDuty = G.Duty.Kind; Note($"임무를 맡았다: {Title(G.Duty)}.", "event");
        }

        public async Task ShowDuty()
        {
            var d = G.Duty; if (d == null) return; var l = Leader;
            await Tell(Data.Work.Duties[d.Kind].Name, $"{Fac(G.FactionId).Name}의 임무", "알겠다", null, "", "story", Speak(l, $"{string.Join(" ", Data.DutyWords(l, d.Kind))} {Data.Line(l, "due", TurnsToCouncil)} {Data.Line(l, "bonus")}", $"진행 <b>{Shown(d.Kind, d.Got)}</b> / {Shown(d.Kind, d.Need)}", Up("공적 +" + d.Merit)));
        }

        // ── 사람 때문에 생기는 일 ──
        EventRequest PeopleEvent()
        {
            var L = AtHand(); var E = new List<EventRequest>();
            void Add(string title, string art, string text, params EventChoice[] c) => E.Add(new EventRequest { Title = title, Art = art, Text = text, Choices = c.ToList() });
            if (L.Count > 2)
            {
                var rv = Data.Relations.Rivals.Find(r => L.Contains(r.A) && L.Contains(r.B)); string a, b;
                if (rv != null) { a = rv.A; b = rv.B; } else { var s = R.Shuffle(L); a = s[0]; b = s[1]; }
                EventChoice Side(string x, string y) => new EventChoice { Who = x, Text = $"{Name(x)}의 편을 든다", Sub = $"“{Data.Line(x, "side")}” {Up(Name(x) + " 신뢰 +9")}{Dn(Name(y) + " 신뢰 -11")}", Then = () => { Trust(x, 9); Trust(y, -11); } };
                var drink = new Effects { ["funds"] = -15, ["morale"] = 2 };
                Add("막사의 고성", "camp", $"{Josa(Name(a), "과", "와")} {Josa(Name(b), "이", "가")} 멱살을 잡았다. {(rv != null ? rv.Why + "이라 처음부터 위태로웠다." : "작전 방향을 두고 의견이 갈렸다.")} 모두가 당신을 본다.",
                    Side(a, b), Side(b, a), new EventChoice { Text = "술을 내고 둘을 마주 앉힌다", E = drink, Sub = Describe(drink) + Up("두 사람 신뢰 +3"), Then = () => { Trust(a, 3); Trust(b, 3); } });
            }
            if (L.Count > 1)
            {
                var a = R.Any(L);
                Add("고향에서 온 기별", "village", $"{Name(a)}의 어머니가 위독하다는 소식이다. 다녀오려면 두 턴은 걸린다. {Josa(Name(a), "은", "는")} 아무 말도 하지 않고 서 있다.",
                    new EventChoice { Text = "다녀오라고 한다", Sub = Up("신뢰 +16") + Dn("두 턴 자리를 비움"), Then = () => { Trust(a, 16); Vacate(a); Man(a).Hurt = 2; } }, new EventChoice { Text = "지금은 보낼 수 없다", Sub = Dn("신뢰 -12"), Then = () => Trust(a, -12) });
            }
            var g = L.Where(i => Def(i).Pref == "gain").ToList();
            if (g.Count > 0)
            {
                var a = R.Any(g); var pay = new Effects { ["funds"] = -25 };
                Add("굶는 식솔", "village", $"{Josa(Name(a), "이", "가")} 어렵게 입을 뗐다. “내 뜻이야 변함없소. 다만 식구들이 굶고 있소.”", new EventChoice { Text = "넉넉히 챙겨 준다", E = pay, Sub = Describe(pay) + Up("신뢰 +15"), Then = () => Trust(a, 15) }, new EventChoice { Text = "모두가 어렵다고 말한다", Sub = Dn("신뢰 -12"), Then = () => Trust(a, -12) });
            }
            var h = G.Men.Where(m => m.Value.Status == Status.Hidden).Select(m => m.Key).ToList();
            if (h.Count > 0 && G.Rep >= 15)
            {
                var a = R.Any(h);
                Add("소문을 듣고 온 사람", "market", $"{Def(a).Role} {Josa(Name(a), "이", "가")} 당신을 찾는다는 말이 들린다. 지금은 {Man(a).Location}에 머문다고 한다.\n“{Def(a).Say}”", new EventChoice { Text = "거처를 적어 둔다", Sub = Up($"무소속 인물 {Name(a)} 발견") + Up("영입이 쉬워짐"), Then = () => { Man(a).Status = Status.Found; Man(a).Will = 14; } });
            }
            if (G.Rich.ContainsValue(1)) Add("부호의 봉투", "mansion", "친일 부호의 비서라는 자가 봉투를 밀어 놓는다. 더는 찾아오지 말아 달라는 뜻이다. 동지들이 당신의 손을 보고 있다.", new EventChoice { Text = "봉투를 받는다", E = new Effects { ["funds"] = 55, ["rep"] = -6, ["trustAll"] = -4 } }, new EventChoice { Text = "봉투를 돌려준다", E = new Effects { ["rep"] = 3, ["trustAll"] = 3 } });
            var cc = Cities(G.FactionId).FirstOrDefault(l => Region(l) == "간도" && Rel("gil") < 45);
            if (cc != null)
            {
                var e = new Effects { ["rel:gil"] = 9 };
                Add("중국 관리의 부탁", "town", $"길림에서 온 관리가 {Josa(cc, "을", "를")} 찾았다. 일본 영사가 날마다 항의한다며, 군영을 옮기는 시늉이라도 해 달라고 한다. 목소리를 낮추고 덧붙인다. “우리도 살아야 하지 않겠소.”",
                    new EventChoice { Text = "밤에만 움직이겠다고 약속한다", E = e, Sub = Describe(e) + Dn($"{cc} 기반 -8"), Then = () => AddBase(cc, -8) }, new EventChoice { Text = "노자를 보태 돌려보낸다", E = new Effects { ["funds"] = -30, ["rel:gil"] = 13 } }, new EventChoice { Text = "거절한다", E = new Effects { ["morale"] = 3, ["rel:gil"] = -10 } });
            }
            if (G.Businesses.Count > 0)
            {
                var b = R.Any(G.Businesses);
                Add("가게에 온 순사", "market", $"{b.Location} {Data.Economy.Business[b.Kind].Name}에 순사가 들러 장부를 뒤적인다. 눈치가 돈을 바라는 듯하다.", new EventChoice { Text = "봉투를 쥐여 준다", E = new Effects { ["funds"] = -18, ["heat"] = -3 } }, new EventChoice { Text = "떳떳하게 장부를 보여 준다", Chance = b.Manager != "" ? 72 : 45, Ok = new Effects { ["rep"] = 1 }, Ng = new Effects { ["heat"] = 9, ["funds"] = -10 } });
            }
            return E.Count > 0 ? R.Any(E) : null;
        }

        EventRequest LifeEvent()
        {
            if (!HasFaction) // 단체의 막사가 아니라 홀로 다니는 길에서 겪는 일
            {
                var z = Data.Events.LoneLives; if (G.SeenLone.Count >= z.Count) G.SeenLone.Clear();
                int k = R.Any(Enumerable.Range(0, z.Count).Where(i => !G.SeenLone.Contains(i)).ToList()); G.SeenLone.Add(k); return EventRequest.From(z[k]);
            }
            var L = Enumerable.Range(0, Data.Events.Lives.Count).Where(i => !G.SeenLives.Contains(i)).ToList(); if (L.Count == 0) return null;
            var n = R.Any(L); G.SeenLives.Add(n); return EventRequest.From(Data.Events.Lives[n]);
        }
    }
}
