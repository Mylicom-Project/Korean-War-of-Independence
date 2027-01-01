using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>역사 사건. 대표는 스스로 정하고, 대원은 명을 받거나 청하고, 무소속은 제 힘으로 돕는다.</summary>
    public sealed partial class GameSession
    {
        static readonly Dictionary<string, string> Site = new Dictionary<string, string> { ["bongo"] = "봉오동", ["baek"] = "청산리", ["milsan"] = "밀산" };

        async Task Story(StoryEvent st, int n)
        {
            if (st.Fall > 1) Shift(st.Fall);
            if (st.Fall == 1 && !Risky("신한촌") && !(Lord && Freed("신한촌")))
            {
                bool there = G.Location == "신한촌"; AddBase("신한촌", -20); foreach (var f in OrgsAt("신한촌")) G.Guards[f] = Math.Max(3, GuardsOf(f) / 2); // 큰 피해를 입지만 고을과 단체는 남는다
                Note("<b>신한촌이 일본군에게 짓밟혔다. 많은 동포가 목숨을 잃었다.</b>", "bad"); if (there) Note("불타는 신한촌에서 밤새 다친 사람을 날랐다.", "bad");
            }
            if (Bound != "") { await HearStory(st); return; }
            if (!string.IsNullOrEmpty(st.Mission)) { await EventMission(st); return; }
            if (!string.IsNullOrEmpty(st.Battle)) { await (Lord ? LeaderWar(st) : MemberWar(st)); return; }
            if (n == 13 && G.History.TryGetValue("bongo", out var hb) && hb == "lose")
            {
                var a = Data.Events.AfterDefeat; st = st.Clone();
                st.Title = a.Title ?? st.Title; st.Art = a.Art ?? st.Art; st.Desc = a.Desc ?? st.Desc; st.Music = a.Music ?? st.Music; if (a.Choices.Count > 0) st.Choices = a.Choices;
            }
            IEnumerable<EventChoice> Own1() => st.Choices.Select(EventChoice.From);
            IEnumerable<EventChoice> Small() => Data.Events.MemberStory[n].Select(c => { var x = EventChoice.From(c); if (!HasFaction && !string.IsNullOrEmpty(c.Alone)) x.Text = c.Alone; return x; });
            EventChoice Pass(string text, string sub) => new EventChoice { Text = text, Sub = sub };
            EventRequest ev;
            if (Lord) ev = EventRequest.From(st, Own1().Append(Pass("나서지 않는다", "지켜보기만 한다. 얻는 것도 잃는 것도 없다")));
            else if (!HasFaction) ev = EventRequest.From(st, Small().Append(Pass("하던 일을 계속한다", "지켜보기만 한다")));
            else if (Me.Rank > 4)
            {
                ev = EventRequest.From(st, Own1().Select(c => { c.E = new Effects(c.E ?? new Effects()) { ["merit"] = 6 }; return c; }).Append(Pass("의견을 내지 않는다", "지도부에 맡긴다")));
                ev.Blocks.Add(Ord(Data.Line(Leader, "opinion")));
            }
            else
            {
                var can = st.Choices.Where(c => G.Funds + (c.Effects?.Get("funds") ?? 0) >= 0).ToList(); int k = R.Int(can.Count); // 조직의 일은 대표가 정한다
                var c1 = can.Count > 0 ? can[k] : st.Choices[0]; var s = Take(); Apply(c1.Effects ?? new Effects(), true); Done(s, $"{st.Title}: 지도부가 뜻을 정했다. {c1.Text}.");
                ev = EventRequest.From(st, Small().Append(Pass("맡은 일에만 힘쓴다", "따로 나서지 않는다")));
                ev.Blocks.Add(Ord(Data.Line(Leader, "decide", 0, c1.Text), c1.Effects)); ev.Blocks.Add(Block.Heading("당신은 무엇을 하겠는가?"));
            }
            await RunEvent(ev);
        }

        /// <summary>역사의 흐름에 따라 지도가 바뀐다.</summary>
        void Shift(int kind)
        {
            if (kind == 2) // 일본군이 연해주에서 물러난다
            {
                foreach (var l in Cities("pojo")) { G.Owner[l] = ""; G.Garrison[l] = 4; }
                if (Alive("gukhoe") && !(Lord && G.FactionId == "gukhoe")) GoHome("gukhoe");
                Note("일본군이 연해주에서 물러났다.", "good"); return;
            }
            foreach (var l in Cities("bong").Concat(Cities("gil"))) G.Garrison[l] = Math.Max(10, Round(G.Garrison[l] * .6)); // 만주사변
            foreach (var l in Cities("gwandong")) G.Garrison[l] += 8;
            Note("<b>관동군이 만주를 침략했다.</b> 물러서지 않은 중국군이 손을 내민다.", "bad");
        }

        /// <summary>단체가 처음 머물던 고을로 돌아간다.</summary>
        void GoHome(string f) { bool here = f == G.FactionId && Bound == "" && G.Location == SeatOf(f); var to = HomeOf(f); Carry(f, to); G.Guards[f] = Math.Max(9, GuardsOf(f)); if (here) Go(to); }

        BattleDef HistoricBattle(string id, bool optional) { var d = Data.War.Battles[id].Clone(); d.Id = id; d.Story = true; d.Optional = optional; d.Wide = true; return d; }

        /// <summary>역사 전투를 치르고 있던 곳으로 돌아온다. 물러나면 false</summary>
        async Task<bool> War(StoryEvent st, bool optional)
        {
            string home = G.Location, id = st.Battle; using var from = At(home); Go(Site[id]); // 떠나온 고을의 부대와 정보로 싸운다
            var r = await Fight(HistoricBattle(id, optional)); if (r == null) { Go(home); return false; }
            G.History[id] = r.Win ? "win" : "lose";
            if (!string.IsNullOrEmpty(st.Next) && r.Win && !G.Over)
            {
                var d = HistoricBattle(st.Next, optional); bool boss = Lord || Me.Rank > 4; var skip = boss ? new Effects { ["morale"] = -3, ["heat"] = -5 } : new Effects { ["trustAll"] = 3, ["merit"] = 4 };
                var req = new ModalRequest { Title = "쉬지 않고 어랑촌으로", Date = d.Date, Art = "march", Text = "적의 본대가 어랑촌으로 몰려온다. 고지를 먼저 차지하면 막을 수 있다. 밤새 걸은 다리가 떨린다. 그래도 아무도 멈추자고 하지 않는다." };
                if (!boss) req.Blocks.Add(Ord(Data.Line(Leader, "hill")));
                req.Choices.Add(new Choice(boss ? "고지로 달려간다" : "명을 따라 달린다", Describe(d.Reward), G.Members < 4, style: "go")); req.Choices.Add(new Choice(boss ? "부상자를 데리고 물러난다" : "부상자를 업고 뒤따르겠다고 한다", Describe(skip)));
                if (await View.Ask(req) == 0) await Fight(d); else { var s = Take(); Apply(skip); Done(s, "고지로 가지 않고 부상자를 데리고 물러났다.", "event", "부상자를 데리고 물러났다"); }
            }
            if (G.Location == Site[id] && home != Site[id] && SideOf(home) != "J") { Go(home); Note($"싸움을 마치고 {Ro(home)} 돌아왔다."); }
            return true;
        }

        string Crossroad => $"갈림길, {Today}";

        async Task LeaderWar(StoryEvent st)
        {
            View.Music(st.Music ?? "epic"); var sp = st.Support;
            while (true)
            {
                bool can = G.Members >= 4; var req = new ModalRequest { Title = st.Title, Art = st.Art, Text = st.Desc, Date = Crossroad };
                req.Choices.Add(new Choice("부대를 이끌고 참가한다", can ? Describe(Data.War.Battles[st.Battle].Reward) : "대원 40명이 필요하다", !can, style: "go"));
                if (sp != null) req.Choices.Add(new Choice(sp.Text, Describe(sp.Effects), G.Funds < -sp.Effects.Get("funds") || G.Members + sp.Effects.Get("members") < 4));
                req.Choices.Add(new Choice("참가하지 않는다", "하던 일을 계속한다. 세상은 당신 없이도 흘러간다"));
                int i = await View.Ask(req);
                if (i == 0) { if (await War(st, true)) return; continue; }
                if (i == 1 && sp != null) { var s = Take(); Apply(sp.Effects); Done(s, $"{st.Title}: {sp.Text}.", "event", sp.Text); } else Note($"{st.Title}: 참가하지 않았다.", "event");
                return;
            }
        }

        static readonly Dictionary<string, string> FarNews = new Dictionary<string, string>
        {
            ["bongo"] = "봉오동에서 이겼다는 소식이 산길을 타고 내려왔다. 사람들이 서로의 어깨를 붙잡고 소리 없이 울었다.", ["baek"] = "백운평과 어랑촌에서 적을 꺾었다고 한다. 며칠 뒤, 이긴 부대들은 옷이 얼어붙은 채 숲에서 걸어 나왔다.",
            ["milsan"] = "뒤를 막아 준 이들 덕에 본대는 얼어붙은 강을 건넜다.",
        };

        /// <summary>싸움에 나가지 않고 소식을 듣는다.</summary>
        async Task FromAfar(string id, bool sent)
        {
            var s = Take(); G.History[id] = "far"; if (sent) Apply(new Effects { ["members"] = -2, ["morale"] = 4, ["rep"] = 2 }, true);
            await Tell("들려온 소식", Crossroad, "고개를 숙인다", "march", FarNews[id] + (sent ? $"\n{Josa(Fac(G.FactionId).Name, "은", "는")} 대원 스무 명을 잃었다." : ""), "", sent ? SumBlock(s) : null);
            if (sent) Done(s, $"{Josa(Fac(G.FactionId).Name, "이", "가")} 싸움을 치르고 돌아왔다.");
        }

        async Task MemberWar(StoryEvent st)
        {
            View.Music(st.Music ?? "epic"); string id = st.Battle, l = Leader;
            ModalRequest Req(params Choice[] c) => new ModalRequest { Title = st.Title, Art = st.Art, Text = st.Desc, Date = Crossroad, Choices = c.ToList() };
            if (!HasFaction)
            {
                var care = new Effects { ["rep"] = 3, ["trustAll"] = 3 }; var carry = new Effects { ["rep"] = 5, ["heat"] = 6, ["tired"] = 1 };
                int k = await View.Ask(Req(new Choice("마을에서 부상자를 돌본다", Describe(care)), new Choice("밤길로 탄약을 나른다", Describe(carry)), new Choice("하던 일을 계속한다", "총을 들고 싸우려면 단체에 들어가야 한다")));
                var s = Take(); if (k < 2) Apply(k == 1 ? carry : care);
                var did = new[] { "부상자를 돌보았다", "탄약을 날랐다", "지켜보았다" }[k]; Done(s, $"{st.Title}: {did}.", "event", did); await FromAfar(id, false); return;
            }
            int trust = TrustOf(l); bool boss = Me.Rank > 4, enough = G.Members >= 4; var win = "이겼을 때: " + Describe(new Effects { ["merit"] = 16, ["rep"] = Data.War.Battles[id].Reward.Get("rep") });
            if (Data.Groups.Called[id].Contains(G.FactionId) && enough) // 우리 단체가 나서는 싸움
            {
                int p = Round(Clamp(45 + (trust - 45) * .7 + (G.Tired ? 15 : 0), 15.0, 90.0));
                var q = Req(new Choice("명을 따라 출전한다", win, style: "go"), new Choice("뒤에 남아 부상자를 돌보겠다고 청한다", $"허락받을 가망 {p}%. 싸우지 않지만 신임이 조금 깎인다")); q.Blocks.Add(Ord(Data.Line(l, boss ? "sortie5" : "sortie")));
                if (await View.Ask(q) != 0)
                {
                    var s = Take(); Trust(l, -4);
                    if (R.Next() * 100 < p) { Apply(new Effects { ["merit"] = 3, ["trustAll"] = 2 }); Done(s, $"{st.Title}: 후방에 남았다.", "event", "후방에 남았다"); await FromAfar(id, true); return; }
                    Done(s, $"{st.Title}: 뒤에 남겠다는 청이 받아들여지지 않았다."); await Tell("허락하지 않다", Crossroad, "총을 메고 따라나선다", null, "", "story", Speak(l, Data.Line(l, "deny")), SumBlock(s));
                }
                await War(st, false); return;
            }
            int ask = Round(Clamp(22 + Me.Rank * 11 + (trust - 45) * .5, 8.0, 90.0));
            var r = Req(new Choice(boss ? "지금이라도 보내야 한다고 건의한다" : "지원대로 보내 달라고 청한다", enough ? $"받아들일 가망 {ask}%. {win}" : "보낼 대원이 모자란다", !enough), new Choice("맡은 자리를 지킨다", "소식을 기다린다")); r.Blocks.Add(Ord(Data.Line(l, "hold")));
            if (await View.Ask(r) == 0)
            {
                if (R.Next() * 100 < ask) { Note($"{st.Title}: 지원대를 이끌고 나섰다.", "event"); await War(st, false); return; }
                var s = Take(); Trust(l, -1); Done(s, $"{st.Title}: 지원대로 가겠다는 청이 받아들여지지 않았다.", "", "청이 받아들여지지 않았다");
            }
            Note($"{st.Title}: 자리를 지켰다.", "event"); await FromAfar(id, false);
        }
    }
}
