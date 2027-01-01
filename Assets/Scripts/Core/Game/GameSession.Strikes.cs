using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 직접 나서는 특수작전. 개인의 의거와 단체 특수작전이 같은 절차를 밟는다. 착수하면 '특수작전 수행' 모드가 되어 작전과 상관없는 일은 모두 막힌다.
    /// 성공과 실패, 탈출과 체포를 따로 가린다. 성공하고 붙잡히면 옥중의 광복, 실패하고 붙잡히면 형무소에서 몇 턴을 보낸다.
    /// 탈출하면 모드가 끝나고 소속으로 돌아간다.
    /// </summary>
    public sealed partial class GameSession
    {
        public const int PrepTop = 3;
        const int PrepCost = 4;
        /// <summary>특수작전 중에도 할 수 있는 명령</summary>
        static readonly string[] OpCommands = { "clue", "fund", "arm", "rest", "ready", "strike" };

        public static string StrikeName(string kind) => kind == "kill" ? "암살" : "폭파";
        public int PrepOf(string id) => G.Prep.TryGetValue(id, out var v) ? v : 0;

        /// <summary>특수작전 수행 모드인가</summary>
        public bool InOp => G.Op != "";
        /// <summary>형무소에 갇혀 있는가</summary>
        public bool InJail => G.Jail > 0;
        /// <summary>특수작전이나 옥살이로 다른 일을 할 수 없는 까닭. 자유로우면 빈 글자</summary>
        public string Bound => G == null ? "" : InJail ? $"형무소에 갇혀 있다. {G.Jail}턴 뒤 석방" : InOp ? "특수작전 수행 중" : "";
        /// <summary>작전과 상관없는 단추를 누를 수 없는가</summary>
        public bool Locked => Busy || Bound != "";
        /// <summary>지금 노리는 목표의 이름</summary>
        public string OpName => InOp ? $"{Finale.Targets[G.Op].Name} {StrikeName(Finale.Targets[G.Op].Kind)}" : "";

        /// <summary>그 고을에서 지금 노릴 수 있는 목표</summary>
        public List<string> TargetsAt(string loc) => !(Risky(loc) || Safe(loc)) ? new List<string>()
            : Finale.Targets.Where(t => t.Value.Location == loc && t.Value.From <= G.Turn && !G.Strikes.Contains(t.Key) && !SentTo(SquadTask, t.Key)).Select(t => t.Key).ToList();

        public int PrepChance() => Round(Clamp(58 + (Me.Stats[2] - 55) * .8 + (Has(G_Hero, "정탐") || Has(G_Hero, "잠입") ? 8 : 0) - G.Heat * .2, 15.0, 95.0));

        public int StrikeChance(string id)
        {
            var t = Finale.Targets[id]; var s = Me.Stats; double v = t.Kind == "kill" ? s[1] * .6 + s[2] * .4 : s[2] * .6 + s[1] * .4;
            double help = (InOp && G.Op == id && G.Plot.Arm > 1 ? 6 : 0) + (InOp && G.Op == id && Mate != "" ? MateHelp(Mate, t.Kind) : 0) + (G.Talent == "arm" ? 5 : 0) + (TrustOf("wonbong") >= 60 ? 6 : 0) + (t.Kind == "blast" && TrustOf("gyeongsin") >= 60 ? 6 : 0); // 폭탄과 화약을 아는 동지의 도움
            return Round(Clamp(44 + (v - t.Guard) * 1.1 + PrepOf(id) * 10 + Math.Min(6, IntelAt(t.Location)) * 2 + help - G.Heat * .15, 5.0, 93.0));
        }

        public int EscapeChance(string id, bool done)
        {
            var t = Finale.Targets[id];
            return Round(Clamp(62 + (Me.Stats[2] - 60) * .5 - (t.Guard - 60) * .7 + PrepOf(id) * 5 - G.Heat * .25 + Aid(t.Location) + (InOp && G.Op == id && Mate != "" ? 5 : 0) - (done ? 0 : 6), 8.0, 90.0));
        }

        /// <summary>고을을 고르고, 그 고을의 목표를 고른다. 그만두면 빈 글자를 돌려준다.</summary>
        async Task<string> PickTarget(string title, string text, List<string> cities, Func<string, bool> open, Func<string, string> note, Func<string, bool> poor)
        {
            const int page = 7; int from = 0;
            while (true)
            {
                var ask = new ModalRequest { Style = "picks", Title = title, Date = $"{G.Location}, {(title.StartsWith("특수임무") ? "특수임무" : "특수작전")}", Text = text };
                var part = cities.Skip(from).Take(page).ToList(); foreach (var l in part) { var T = TargetsAt(l).Where(open).ToList(); ask.Choices.Add(new Choice(l, T.All(poor) ? "단체의 군자금이 모자란다" : $"거리 {Hops(G.Location, l)}. {string.Join(", ", T.Select(i => Finale.Targets[i].Name))}", T.All(poor))); }
                bool more = cities.Count > page; if (more) ask.Choices.Add(new Choice(from + page < cities.Count ? "더 먼 고을을 본다" : "가까운 고을부터 다시 본다", $"목표가 있는 고을 {cities.Count}곳 가운데 {from + 1}~{from + part.Count}번째", style: Choice.Side));
                ask.Choices.Add(Choice.Close("그만둔다"));
                int n = await View.Ask(ask); if (more && n == part.Count) { from = from + page < cities.Count ? from + page : 0; continue; }
                if (n >= part.Count) return "";
                var L = TargetsAt(part[n]).Where(open).ToList(); var req = new ModalRequest { Title = "무엇을 노릴 것인가", Date = $"{part[n]}, {(title.StartsWith("특수임무") ? "특수임무" : "특수작전")}", Art = "night", Text = "경비가 두터울수록 알아낼 것도, 들 돈도 많다." };
                foreach (var i in L) { var t = Finale.Targets[i]; req.Choices.Add(new Choice($"{t.Name} {StrikeName(t.Kind)}", poor(i) ? "단체의 군자금이 모자란다" : note(i), poor(i))); }
                req.Choices.Add(new Choice("다른 고을을 본다", style: Choice.Prev)); req.Choices.Add(Choice.Close("그만둔다"));
                int c = await View.Ask(req); if (c < L.Count) return L[c]; if (c > L.Count) return "";
            }
        }

        /// <summary>목표를 고르고 특수작전에 들어간다. 준비는 GameSession.Plot.cs의 절차를 따른다.</summary>
        /// <param name="team">단체의 이름으로 나서는가. 지원은 GameSession.Squads.cs에 있다</param>
        async Task<bool> BeginOp(bool team)
        {
            var id = await PickTarget("어디로 갈 것인가", "착수하면 거사를 치를 때까지 다른 일은 할 수 없" + (HasFaction ? "고 회의에도 나가지 못한다" : "다") + ". 정보와 자금, 무기를 갖추고 그 고을에 숨어들어 때를 기다려야 한다.", OpCities(), i => true,
                i => { var t = Finale.Targets[i]; int rep = team ? Round(StrikeRep(i) * .7) : StrikeRep(i); return $"{t.Desc} 정보 {ClueNeed(t)}, 자금 {FundNeed(t)}, {WeaponName(t)} 필요. 답사 전 성공 {StrikeChance(i)}%. 해내면: {Up($"명성 +{rep}")}{Up($"{t.Location} 동포 지지 +{StrikeFavor}")}{(HasFaction ? Up($"공적 +{(team ? TeamMerit : LoneMerit)}") : "")}{(team ? Dn($"단체 군자금 -{FundNeed(t)}") : "")}"; }, i => team && G.Funds < FundNeed(Finale.Targets[i]));
            if (id == "") return false;
            G.Op = id; G.Plot = new OpPlot(); G.Prep.Remove(G.Op); G.Destination = G.DestinationSpot = ""; G.Hunters.Clear(); G.DutyHeld |= G.Duty != null;
            Note($"<b>특수작전에 들어갔다. 목표는 {OpTarget.Location}의 {OpName}.</b>", "event"); if (team) await TeamUp(); View.Toast("특수작전 수행"); Fx("stamp");
            return true;
        }

        /// <summary>노릴 목표가 있는 다른 고을. 가까운 곳부터</summary>
        List<string> OpCities() => Where.Where(l => l != G.Location && TargetsAt(l).Count > 0).OrderBy(l => Hops(G.Location, l)).ToList();

        bool PrepareStrike()
        {
            var id = G.Op; var t = Finale.Targets[id]; var s = Take(); Apply(new Effects { ["purse"] = -PrepCost });
            bool ok = R.Next() * 100 < PrepChance();
            if (ok) G.Prep[id] = PrepOf(id) + 1; else Apply(new Effects { ["heat"] = 7, ["rep"] = -ScoutFail });
            Done(s, $"{t.Name}: {(ok ? "경비와 골목을 살폈다." : "살피다가 의심을 샀다.")}", ok ? "good" : "bad", ok ? "답사 성공" : "답사 실패, 의심을 샀다"); Fx(ok ? "paper" : "whistle");
            return true;
        }

        async Task<bool> Strike()
        {
            var id = G.Op; var t = Finale.Targets[id]; string what = OpName;
            var ask = new ModalRequest { Title = "거사의 날", Date = $"{Today}, {G.Location}", Art = "night", Text = $"목표는 {what}. 한 번 나서면 되돌릴 수 없다. 해내더라도 빠져나올 수 있을지는 알 수 없다." };
            ask.Choices.Add(new Choice("결행한다", $"성공 {StrikeChance(id)}%. 탈출은 성공했을 때 {EscapeChance(id, true)}%, 실패했을 때 {EscapeChance(id, false)}%. {Shame(StrikeFail(OpRep(id)))}", style: Choice.Do)); ask.Choices.Add(Choice.Close("더 살핀다"));
            if (await View.Ask(ask) != 0) return false;

            bool ok = R.Next() * 100 < StrikeChance(id); int run = EscapeChance(id, ok);
            var s = Take(); if (G.Intel > 0) Apply(new Effects { ["intel"] = -Math.Min(3, G.Intel) });
            bool team = TeamOp; var mate = Mate; var e = ok ? new Effects { ["rep"] = OpRep(id), ["merit"] = OpMerit, ["morale"] = team ? 10 : 6, ["sup:cn"] = 3, ["supAll"] = 1, ["heat"] = 28 } : new Effects { ["heat"] = 18, ["morale"] = -2, ["rep"] = -StrikeFail(OpRep(id)) };
            if (ok) { G.Strikes.Add(id); G.Prep.Remove(id); Inspire(t.Location); } else G.Prep[id] = 0;
            if (team) { if (ok) e["relAll"] = 3; else e["merit"] = -Clamp(Me.Merit - Posts[Me.Rank].Merit, 0, 10); Trust(Leader, ok ? 8 : -3); }
            Apply(e, true); if (ok) Track("strike", 1);
            Track("rep", e.Get("rep")); Done(s, $"<b>{what}</b>{(ok ? "에 성공했다." : "에 실패했다.")}", ok ? "good" : "bad"); Fx(ok ? t.Kind == "blast" ? "boom" : "rifle" : "miss"); View.Music("battle");
            var req = new ModalRequest { Title = ok ? "해냈다" : "일이 틀어지다", Date = $"{Today}, {G.Location}", Art = ok && t.Kind == "blast" ? "townfire" : "night", Text = (ok ? t.Success : "마지막 순간에 누군가 소리쳤다. 경비병들이 몰려나온다.") + "\n호각 소리가 사방에서 들린다.", Blocks = { SumBlock(s) } };
            req.Choices.Add(new Choice("골목으로 몸을 피한다", $"빠져나갈 가망 {run}%. {(ok && team ? $"붙잡히면 형무소에서 {TeamJail}턴을 보내고, 그사이 단체가 빼낼 길을 찾는다" : ok ? "붙잡히면 이번에는 풀려날 길이 없다" : $"붙잡히면 형무소에서 {JailFor(team)}턴을 보낸다")}"));
            if (ok) req.Choices.Add(new Choice("그 자리에 서서 대한독립만세를 외친다", Up("우리의 뜻을 온 세상에 알린다") + Dn("체포되어 더는 움직일 수 없다")));

            bool stand = await View.Ask(req) == 1; G.Op = "";
            if (stand) { G.Captive = true; Note("<b>거사의 자리에서 만세를 부르고 붙잡혔다.</b>", "event"); }
            else if (R.Next() * 100 < run) { MateBack(mate, ok, false); await Escaped(ok); }
            else if (ok && !team) { G.Captive = true; Note("<b>끝내 붙잡혔다.</b> 이번에는 빠져나올 길이 없다.", "event"); }
            else { MateBack(mate, ok, true); await Imprison(ok ? TeamJail : JailFor(team)); }
            View.Music("camp"); return true;
        }

        /// <summary>소속 단체의 가장 가까운 고을로 돌아간다. 무소속이거나 단체에 고을이 없으면 가까운 안전한 고을로 간다.</summary>
        void GoBack()
        {
            var ours = HasFaction ? Homes() : new List<string>(); if (ours.Count == 0) ours = Where.Where(l => !Risky(l)).ToList();
            var to = ours.OrderBy(l => Hops(l, G.Location)).FirstOrDefault(); if (to != null) Go(to); G.Cover = 0;
        }

        async Task Escaped(bool ok)
        {
            GoBack(); Note($"추격을 따돌리고 {Ro(G.Location)} 돌아왔다. 특수작전이 끝났다.", "good"); Fx("good");
            await Tell("추격을 따돌리다", $"{Today}, {G.Location}", "다시 일상으로", "forest", (ok ? "사흘 밤을 걸었다. 뒤를 돌아볼 때마다 멀리서 연기가 가늘어졌다." : "사흘 밤을 걸었다. 해내지 못한 일이 발걸음마다 따라왔다.") + (HasFaction ? $"\n{Fac(G.FactionId).Name} 사람들이 말없이 물 한 그릇을 내밀었다." : "\n불 켜진 주막에서 아무도 이름을 묻지 않았다."), "", Block.Rich(Up("특수작전 종료") + Up("모든 일을 다시 할 수 있음")));
        }

        async Task Imprison(int turns)
        {
            var s = Take(); G.Jail = turns; G.Hunters.Clear(); Apply(new Effects { ["purse"] = -(int)Math.Ceiling(G.Purse / 2.0) }, true);
            Done(s, $"붙잡혀 형무소에 갇혔다. {G.Jail}턴 뒤에 풀려난다.", "bad"); Fx("bad");
            await Tell("쇠창살의 밤", Today, "이를 악문다", "night", "며칠을 매질 속에서 보냈다. 끝까지 이름 하나 대지 않자 재판은 짧게 끝났고, 붉은 벽돌담의 문이 등 뒤에서 닫혔다.", "lose", SumBlock(s));
        }

        async Task Release()
        {
            var s = Take(); G.Jail = 0; G.Heat = Math.Min(G.Heat, 20); GoBack(); Done(s, $"<b>형기를 마치고 석방되어 {Ro(G.Location)} 돌아왔다.</b>", "good"); Fx("good");
            await Tell("문밖의 바람", $"{Today}, {G.Location}", "다시 걷는다", "villagesnow", "문이 열리고 바람이 먼저 들어왔다. 간수가 돌려준 보따리는 들어올 때보다 가벼웠다." + (HasFaction ? $"\n{Fac(G.FactionId).Name} 사람이 고개 너머에서 기다리고 있었다." : "\n기다리는 사람은 없었지만, 갈 곳은 알고 있었다."), "", Block.Rich(Up("석방") + Up("모든 일을 다시 할 수 있음")), SumBlock(s));
        }

        /// <summary>특수작전이나 옥살이 중에 찾아온 역사 사건. 고를 것 없이 소식만 듣는다. 조직의 일은 지도부가 정한다.</summary>
        async Task HearStory(StoryEvent st)
        {
            if (!string.IsNullOrEmpty(st.Battle)) { await FromAfar(st.Battle, HasFaction && Troops >= 4 && Data.Groups.Called[st.Battle].Contains(G.FactionId)); return; }
            var did = ""; Block sum = null;
            if (HasFaction)
            {
                var can = st.Choices.Where(c => G.Funds + (c.Effects?.Get("funds") ?? 0) >= 0).ToList();
                if (can.Count > 0) { var c = R.Any(can); var s = Take(); Apply(c.Effects ?? new Effects(), true); sum = SumBlock(s); did = $"\n지도부는 뜻을 정했다. {c.Text}."; Done(s, $"{st.Title}: 지도부가 뜻을 정했다. {c.Text}."); }
            }
            await Tell(st.Title, Today, InJail ? "벽에 기대어 듣는다" : "작전을 이어 간다", st.Art, st.Desc + did, "", sum);
        }
    }
}
