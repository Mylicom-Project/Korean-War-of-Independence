using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 단체의 특수작전. 단원은 지도부의 허락을 받아 단체의 이름으로 직접 나서고(mandate),
    /// 중대장부터와 단체의 대표는 동지를 뽑아 특수임무를 맡긴다(squad).
    /// 절차와 결말은 개인의 의거(GameSession.Strikes.cs)와 같고, 돕는 손과 얻는 것이 다르다.
    /// </summary>
    public sealed partial class GameSession
    {
        const string SquadTask = "strike";
        const int SquadFare = 15, SquadTop = 3, TeamMerit = 70, LoneMerit = 35, TeamClue = 1;

        /// <summary>단체의 이름으로 나선 작전인가</summary>
        public bool TeamOp => InOp && G.Plot.Team;
        /// <summary>함께 나선 동지. 혼자면 빈 글자</summary>
        public string Mate => InOp && G.Men.ContainsKey(G.Plot.Mate ?? "") ? G.Plot.Mate : "";
        double StrikeFit(string i, string kind) { var s = Man(i).Stats; return kind == "kill" ? s[1] * .6 + s[2] * .4 : s[2] * .6 + s[1] * .4; }
        int MateHelp(string i, string kind) => Clamp(Round((StrikeFit(i, kind) - 40) / 5), 3, 10);
        /// <summary>단체의 이름으로 한 일은 공을 단체와 나누므로 제 이름은 덜 오른다.</summary>
        int OpRep(string id) => TeamOp ? Round(StrikeRep(id) * .7) : StrikeRep(id);
        int OpMerit => !HasFaction ? 0 : TeamOp ? TeamMerit : LoneMerit;
        /// <summary>단체가 변호사를 대면 한 턴 일찍 나온다.</summary>
        int JailFor(bool team) => Finale.JailTurns - (team ? 1 : 0);

        /// <summary>단체 특수작전에 성공하고 붙잡혔을 때 갇혀 있는 턴. 단체가 빼내므로 여기서 이야기가 끝나지 않는다.</summary>
        int TeamJail => Finale.JailTurns + 2;

        List<string> Mates() => Mine().Where(i => i != Leader && Idle(i) && Man(i).Location == G.Location).OrderByDescending(i => Man(i).Stats[1] + Man(i).Stats[2]).Take(6).ToList();

        /// <summary>단체의 이름으로 나설 때 함께 갈 동지를 고르고 지원을 받는다.</summary>
        async Task TeamUp()
        {
            var t = OpTarget; int cost = FundNeed(t); var L = Mates(); string mate = "";
            if (L.Count > 0)
            {
                var ask = new ModalRequest { Title = "누구와 함께 갈 것인가", Style = "picks", Date = $"{G.Location}, {OpName}", Text = "지도부가 뜻을 받아들였다. 곁에 있는 동지 한 사람을 데려갈 수 있다." };
                foreach (var i in L) ask.Choices.Add(new Choice(Name(i), Up($"거사 성공률 +{MateHelp(i, t.Kind)}%") + Up("탈출률 +5%"), who: i));
                ask.Choices.Add(new Choice("혼자 간다", style: Choice.Side)); int n = await View.Ask(ask); if (n < L.Count) mate = L[n];
            }
            var s = Take(); Apply(new Effects { ["funds"] = -cost });
            G.Plot.Team = true; G.Plot.Mate = mate; G.Plot.Clue = TeamClue; G.Plot.Fund = cost;
            if (mate != "") { Man(mate).Task = -1; Man(mate).Idle = 0; }
            Done(s, $"단체가 거사 자금 {cost}과 정보 하나를 내주었다.{(mate != "" ? $" {Josa(Name(mate), "이", "가")} 함께 간다." : "")}", "event");
        }

        /// <summary>함께 갔던 동지가 돌아온다.</summary>
        void MateBack(string mate, bool ok, bool caught)
        {
            if (mate == "") return; var m = Man(mate); if (m.Task < 0) m.Task = 0; if (m.Status != Status.In) return;
            if (OurSeat != "") m.Location = OurSeat;
            Trust(mate, ok ? 8 : 4); if (ok) Merit(mate, 18);
            if (caught) Note($"{Josa(Name(mate), "은", "는")} 먼저 빠져나가 돌아왔다.");
            else if (!ok && R.Next() < .35) { m.Hurt = 2; Note($"{Josa(Name(mate), "이", "가")} 다쳐서 두 턴 쉰다.", "bad"); }
        }

        // ── 특수임무 명령 ──
        /// <summary>이미 맡겨 보낸 목표는 뺀다.</summary>
        List<string> SquadTargets() => Where.SelectMany(TargetsAt).Where(i => G.Tasks.All(x => x.Kind != SquadTask || x.Arg != i)).OrderBy(i => Finale.Targets[i].Guard).ToList();
        int SquadCost(string id, int n) => FundNeed(Finale.Targets[id]) + SquadFare * n;
        int SquadDays(string id, IEnumerable<string> who) => 3 + who.Max(i => Hops(Man(i).Location, Finale.Targets[id].Location)) / 4;

        public int SquadChance(string id, IList<string> who, string from = "")
        {
            var t = Finale.Targets[id]; var v = who.Select(i => StrikeFit(i, t.Kind)).OrderByDescending(x => x).ToList();
            double score = v[0] + v.Skip(1).Sum() * .12;
            return Round(Clamp(58 + (score - t.Guard) * 1.1 + Math.Min(6, IntelAt(from != "" ? from : G.Location)) * 2 - G.Heat * .15 + (who.Any(i => Has(i, "잠입") || Has(i, "변장")) ? 5 : 0), 5.0, 90.0));
        }
        public int SquadEscape(string id, IList<string> who)
        {
            var t = Finale.Targets[id];
            return Round(Clamp(68 + (who.Max(i => Man(i).Stats[2]) - 60) * .5 - (t.Guard - 60) * .7 - G.Heat * .2 + Aid(t.Location) - (who.Count - 1) * 4, 8.0, 90.0));
        }
        static int SquadRep(int full) => Round(full * .6);

        async Task<bool> SendSquad()
        {
            var ids = SquadTargets(); string id = await PickTarget("특수임무를 어디에서 벌일 것인가", "동지들이 정보와 무기를 갖추고 숨어들어 거사를 치른다. 결과는 몇 턴 뒤에 온다.", ids.Select(i => Finale.Targets[i].Location).Distinct().OrderBy(l => Hops(G.Location, l)).ToList(), ids.Contains,
                i => { var best = Crew().Where(Idle).OrderByDescending(x => StrikeFit(x, Finale.Targets[i].Kind)).Take(1).ToList(); return $"{Finale.Targets[i].Desc} 알맞은 사람을 보내면 성공 {SquadChance(i, best)}%. 해내면: {Up($"명성 +{SquadRep(StrikeRep(i))}")}{Up($"{Finale.Targets[i].Location} 동포 지지 +{StrikeFavor}")}{Dn($"{PurseName} -{SquadCost(i, 1)}")}"; }, i => G.Funds < SquadCost(i, 1));
            if (id == "") return false;
            var t = Finale.Targets[id]; var who = new List<string>();
            while (who.Count < SquadTop)
            {
                var L = Crew().Where(i => Idle(i) && !who.Contains(i)).OrderByDescending(i => StrikeFit(i, t.Kind)).Take(6).ToList(); bool poor = G.Funds < SquadCost(id, who.Count + 1); if (who.Count > 0 && (L.Count == 0 || poor)) break;
                var ask = new ModalRequest { Style = "picks", Title = who.Count == 0 ? "누구에게 맡길 것인가" : "더 보낼 것인가", Date = $"{t.Location}, {t.Name} {StrikeName(t.Kind)}", Text = who.Count == 0 ? "위험한 길이다. 붙잡힌 동지는 다섯 턴 안에 구해야 한다." : $"가는 사람: {string.Join(", ", who.Select(Name))}. 셋까지 보낼 수 있다. 사람이 많으면 해내기는 쉽고 빠져나오기는 어렵다." };
                if (who.Count > 0) ask.Choices.Add(new Choice("이대로 보낸다", $"성공 {SquadChance(id, who)}%, 탈출 {SquadEscape(id, who)}%, {SquadDays(id, who)}턴 뒤 결과{Dn($"{PurseName} -{SquadCost(id, who.Count)}")}{Shame(StrikeFail(SquadRep(StrikeRep(id))))}", style: Choice.Do));
                foreach (var i in L) { var w = who.Append(i).ToList(); ask.Choices.Add(new Choice(Name(i), $"성공 {SquadChance(id, w)}%, 탈출 {SquadEscape(id, w)}%, {SquadDays(id, w)}턴{Dn($"{PurseName} -{SquadCost(id, w.Count)}")}", who: i)); }
                ask.Choices.Add(Choice.Close("그만둔다")); int c = await View.Ask(ask);
                if (c == ask.Choices.Count - 1) return false;
                if (who.Count > 0) { if (c == 0) break; c--; }
                who.Add(L[c]);
            }
            int cost = SquadCost(id, who.Count), no = G.NextId++; Apply(new Effects { ["funds"] = -cost });
            G.Tasks.Add(new Assignment { Id = no, Kind = SquadTask, From = G.Location, Who = who, Location = t.Location, Arg = id, Left = SquadDays(id, who), Cost = cost });
            foreach (var i in who) { Man(i).Task = no; Man(i).Idle = 0; }
            Note($"{string.Join(", ", who.Select(Name))}, {Ro(t.Location)} 떠났다. 목표는 {t.Name}. {Dn($"군자금 -{cost}").TrimEnd()}", "event"); View.Toast("특수임무를 맡은 동지들이 떠났다"); Fx("stamp");
            return true;
        }

        TaskReport SettleSquad(Assignment x)
        {
            var t = Finale.Targets[x.Arg]; int chance = SquadChance(x.Arg, x.Who, x.From), run = SquadEscape(x.Arg, x.Who); var lead = x.Who.OrderByDescending(i => StrikeFit(i, t.Kind)).First();
            foreach (var i in x.Who) Man(i).Task = 0;
            var r = new TaskReport { Who = new[] { lead }.Concat(x.Who.Where(i => i != lead)).ToList(), Title = $"{x.Location} · {t.Name} {StrikeName(t.Kind)}" };
            if (G.Strikes.Contains(x.Arg)) { r.Text = "이미 다른 동지가 해낸 뒤였다."; r.Voice = "가 보니 이미 끝난 일이었습니다."; return r; }
            bool ok = r.Ok = R.Next() * 100 < chance;
            r.Text = ok ? t.Success : "마지막 순간에 들켜 뜻을 이루지 못했다."; r.Voice = ok ? "해냈습니다. 온 거리에 소문이 퍼졌습니다." : "해내지 못했습니다. 면목이 없습니다.";
            var e = r.Effects = ok ? new Effects { ["rep"] = SquadRep(StrikeRep(x.Arg)), ["morale"] = 6, ["sup:cn"] = 3, ["supAll"] = 1, ["heat"] = 18, ["merit"] = 25 } : new Effects { ["heat"] = 12, ["morale"] = -3, ["rep"] = -StrikeFail(SquadRep(StrikeRep(x.Arg))) };
            if (ok) { G.Strikes.Add(x.Arg); G.Prep.Remove(x.Arg); Inspire(t.Location); Track("strike", 1); Track("rep", e["rep"]); }
            Apply(e); foreach (var i in x.Who) { Merit(i, ok ? 30 : 8); Trust(i, ok ? 4 : 0); }
            if (R.Next() * 100 >= run)
            {
                Arrest(lead); r.Lost = lead; r.BadText = $"{Josa(Name(lead), "이", "가")} 붙잡혔다. 다섯 턴 안에 구해야 한다."; var z = r.Who.Find(q => q != lead);
                if (z == null) r.Voice = ""; else { r.Who.Remove(z); r.Who.Insert(0, z); r.VoiceBad = $"{Name(lead)} 동지가 붙잡혔습니다. 서둘러 구해야 합니다."; }
            }
            return r;
        }

        /// <summary>파견한 일의 이름</summary>
        public string TaskName(string kind) => kind == "move" ? "이동" : kind == SquadTask ? "특수임무" : Actions.TryGetValue(kind, out var a) && Chores.Contains(kind) ? a.Name : Data.Tasks[kind].Name;
    }
}
