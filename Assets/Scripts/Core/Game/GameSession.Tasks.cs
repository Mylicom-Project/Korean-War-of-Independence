using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>임무 하나를 보내기 전에 보여 주는 셈</summary>
    public sealed class TaskPlan
    {
        public int Chance, Risk, Days;
        public double RawRisk, Quality;
        public Effects Effects = new Effects();
        public List<Link> Bonds = new List<Link>(), Rivals = new List<Link>();
    }

    /// <summary>임무: 성공률, 위험, 결과. 파견과 몸소 하는 임무가 같은 셈을 쓴다.</summary>
    public sealed partial class GameSession
    {
        static readonly string[] Lonely = { "search", "smuggle", "scout", "hide", "spread", "rob", "lecture", "rally" };

        public int CostOf(string k, string loc, int stake = 0)
        {
            var t = Data.Tasks[k];
            return stake + Round(t.Cost * (t.ArmsDeal != 0 ? (Pl(loc).Arms != 0 ? .7 : 1) * (Perk("gukhoe") ? .75 : 1) : 1));
        }

        /// <summary>그 임무에 얼마나 알맞은 사람인가</summary>
        public double Fitness(string i, string k)
        {
            var t = Data.Tasks[k]; double a = 0;
            for (int n = 0; n < 5; n++) a += t.Weights[n] * Man(i).Stats[n];
            return a + Def(i).Traits.Count(x => Data.Rules.Traits[x].For.Contains(k)) * 9;
        }

        public List<string> Jailed() => Mine().Where(i => Man(i).Jail > 0).ToList();
        public List<string> FoundAt(string loc) => G.Men.Where(m => m.Value.Status == Status.Found && m.Value.Location == loc && m.Value.Jail == 0).Select(m => m.Key).ToList();
        public List<string> RichAt(string loc) => Data.Economy.Rich.Keys.Where(i => RichState(i) == 1 && Data.Economy.Rich[i].Location == loc).ToList();
        public int RichState(string i) => G.Rich.TryGetValue(i, out var v) ? v : 0;

        /// <summary>지금 이곳에서 할 수 없는 까닭. 할 수 있으면 빈 글자</summary>
        public string WhyNot(string k, string loc, bool ignoreCost = false)
        {
            using var here = At(loc); var t = Data.Tasks[k];
            if (Bound != "") return Bound;
            if (!HasFaction && !Lonely.Contains(k)) return "단체에 들어가야 할 수 있다";
            if (t.Regions != null && !t.Regions.Contains(Region(loc))) return $"{string.Join("·", t.Regions)}에서만 가능";
            if (k == "enlist" && NoRecruit(loc) != "") return NoRecruit(loc);
            if ((k == "lecture" || k == "abroad" || k == "conf") && Risky(loc)) return "적의 눈앞에서는 할 수 없다";
            if (k == "conf" && !Safe(loc)) return "남의 나라의 큰 도시에서만 열린다";
            if (k == "radio" && !OnAir(loc)) return Risky(loc) ? "일본군이 방송국을 쥐고 있다" : "아직 방송국이 없다";
            if (t.Nation != 0 && NationsFor(k, loc).Count == 0) return "더 끌어들일 유력자가 없다";
            if (RestLeft(k) > 0) return $"{RestLeft(k)}턴 뒤에 다시 할 수 있다";
            if (Safe(loc) && k == "drill" && !(Region(loc) == "미주" && MineAt(loc))) return "남의 나라 땅에서는 할 수 없다";
            if (k == "drill" && Risky(loc)) return "적의 눈앞에서는 할 수 없다";
            if (k == "bond" && !Allied("imsi")) return "임시정부와 협력해야 한다(관계 50)";
            if ((k == "rifle" && G.Arms >= Top("arms")) || (k == "mgun" && G.Mg >= MgTop)) return "더 늘릴 수 없다";
            if (Sent(k)) return G.Tasks.Any(x => x.Kind == k && ByHero(x)) ? "이미 직접 하고 있다. 끝난 뒤에 다시 할 수 있다" : "이미 동지를 보냈다. 돌아온 뒤에 다시 할 수 있다";
            if (t.NeedsRich != 0 && RichAt(loc).Count == 0) return "알려진 부호가 없다. 정보 수집으로 찾는다";
            if (t.NeedsJailed != 0 && Jailed().Count == 0) return "붙잡힌 동지가 없다";
            if (k == "hire" && FoundAt(loc).Count == 0) return "알려진 무소속 인물이 없다";
            if (t.NeedsFaction != 0 && TalksAt(loc).Count == 0) return "교섭할 세력이 없다";
            if (t.Ally != "" && SupportOf(t.Ally) >= Cap.Cap) return Cap.Cap >= 100 ? "더 얻을 지지가 없다" : $"지금 정세로는 {Cap.Cap}%가 한계다";
            if (Pointless(k, loc)) return NoUse;
            if (!ignoreCost && Cash < CostOf(k, loc)) return $"{(HasFaction ? "군자금" : "소지금")} {CostOf(k, loc)} 필요";
            return "";
        }

        public TaskPlan Plan(string k, IList<string> who, string loc, string arg = "", int stake = 0)
        {
            using var here = At(loc); var t = Data.Tasks[k]; var pn = new TaskPlan(); if (t.Nation != 0 && arg == "") arg = NationsFor(k, loc).FirstOrDefault() ?? "";
            var v = who.Select(i => Fitness(i, k)).OrderByDescending(x => x).ToList();
            for (int x = 0; x < who.Count; x++) for (int y = x + 1; y < who.Count; y++)
            {
                var b = Pair(Data.Relations.Bonds, who[x], who[y]); var r = Pair(Data.Relations.Rivals, who[x], who[y]);
                if (b != null) pn.Bonds.Add(b);
                if (r != null) pn.Rivals.Add(r);
            }
            int chief = G.Chiefs.TryGetValue(loc, out var c) && Man(c).Status == Status.In ? 3 + Round(Man(c).Stats[3] / 25.0) : 0;
            int policy = G.Policy != null && G.Policy.Category == t.Category ? 10 : 0;
            double score = (v.Count > 0 ? v[0] : 0) + v.Skip(1).Aggregate(0.0, (a, x) => a + x * .16) + pn.Bonds.Count * 7 - pn.Rivals.Count * 8 + chief;
            double diff = k == "rob" && arg != "" ? Data.Economy.Rich[arg].Guard : k == "hire" && arg != "" ? 42 + Def(arg).Hard - Man(arg).Will * .6 - G.Rep * .12 : t.Difficulty;
            int p = who.Count > 0 ? Round(Clamp(48 + (score - diff) * 1.2 + policy + (G.Talent == "org" ? 5 : 0) + (k == "search" || k == "hire" ? PupilHelp : 0), 8.0, 97.0)) : 0;
            double risk = t.Risk * (.4 + G.Heat / 65.0) * (Risky(loc) ? 1.3 : Safe(loc) ? .5 : 1) * (Perk("dokrip") && (Region(loc) == "국내" || Region(loc) == "서간도") ? .7 : 1) * (G.Hunters.Contains(loc) ? 1.6 : 1) * (who.Any(i => Has(i, "변장") || Has(i, "잠입")) ? .5 : 1);
            int hp = who.Count > 0 ? who.Max(i => Hops(Man(i).Location, loc)) : 0;
            int day = t.Days + (hp > 2 ? 1 : 0) + (hp > 5 ? 1 : 0);
            if (day > 1 && who.Any(i => Has(i, "운송"))) day--;
            double q = Clamp(score / 72, .6, 1.7);
            pn.Chance = p; pn.RawRisk = risk; pn.Days = day; pn.Quality = q;
            pn.Risk = Round(Math.Min(95, risk * (p * .0055 + (100 - p) * .017)));
            pn.Effects = Yield(k, q, loc, arg, stake);
            return pn;
        }

        Effects Yield(string k, double q, string loc, string arg, int stake)
        {
            var P = Pl(loc);
            double wear = Math.Pow(.68, G.Worn.TryGetValue(loc, out var w) ? w : 0), gift = (G.Talent == "dip" ? 1.2 : 1) * (Perk("fund") ? 1.1 : 1);
            switch (k)
            {
                case "enlist": return new Effects { ["members"] = Round(4.2 * q + P.Recruit), ["morale"] = 1 };
                case "donate": return new Effects { ["funds"] = Round(24 * q * (1 + P.Fund / 40.0) * wear * gift) };
                case "demand": return new Effects { ["funds"] = Round(48 * q * gift) };
                case "overseas": return new Effects { ["funds"] = Round(98 * q * gift), ["rel:imsi"] = 3 };
                case "bond": return new Effects { ["funds"] = Round((48 + G.Rep * .38) * q * Math.Pow(.78, G.BondsSold) * gift), ["rep"] = 1 };
                case "rob": return new Effects { ["funds"] = arg != "" ? Round(Data.Economy.Rich[arg].Wealth * (.8 + .2 * q)) : 0, ["rep"] = 3, ["morale"] = 3 };
                case "smuggle": return new Effects { ["funds"] = Round(stake * (1.65 + .45 * q)) };
                case "drill": return new Effects { ["drill"] = 1, ["morale"] = Round((4 + P.Train * .6) * q * (G.Talent == "arm" ? 1.5 : 1)) };
                case "rifle": return new Effects { ["arms"] = 1 };
                case "horse": return new Effects { ["horse"] = q > 1.25 ? 5 : 4 };
                case "mgun": return new Effects { ["mg"] = 1 };
                case "scout": return new Effects { ["intel"] = Round(1.7 * q + P.Intel * .6) + (Perk("willow") ? 1 : 0) };
                case "hide": return new Effects { ["heat"] = -Round(14 * q) };
                case "sweep": return new Effects { ["heat"] = -Round(22 * q), ["intel"] = 1 };
                case "spread": return new Effects { ["rep"] = Round(4.6 * q), ["morale"] = 3 };
                case "lecture": return new Effects { ["rep"] = Round(3 * q), ["pupil"] = 2 };
                case "abroad": return new Effects { ["sup:" + arg] = Round(3 * q * Backing(arg)), ["rep"] = Round(3 * q), ["pupil"] = 3 };
                case "radio": return new Effects { ["rep"] = Round(7 * q), ["morale"] = 4 };
                case "conf": return new Effects { ["supAll"] = Round(4 * q), ["rep"] = Round(8 * q) };
                case "rally": return new Effects { ["rep"] = Round(3.6 * q), ["morale"] = 2 };
                case "lobby": return new Effects { ["sup:" + arg] = 2 };
                case "dip":
                    var f = arg != "" ? arg : TalkTo(loc);
                    return f == "" ? new Effects() : new Effects { ["rel:" + f] = Round((Fac(f).Side == "C" ? 8 : 12) * q) + (G.Talent == "dip" ? 4 : 0) };
                default: return Data.Tasks[k].Ally != "" ? new Effects { ["sup:" + Data.Tasks[k].Ally] = Round(4 * q * (k == "us" ? (loc == "워싱턴" ? 1.5 : 1) * (Perk("gumi") ? 1.5 : 1) : (k == "cn" && Perk("gmd")) || (k == "su" && Perk("rus")) ? 1.3 : 1) * Backing(k)) + (G.Talent == "dip" ? 1 : 0) } : new Effects();
            }
        }

        // ── 파견 ──
        /// <summary>동지가 나가 있거나 내가 하고 있는 임무인가. 끝날 때까지 다시 보내거나 몸소 할 수 없고, 메뉴와 파견 창에서 숨는다. 다른 단체와의 교섭은 상대마다 따로 본다.</summary>
        public bool Sent(string k) => k == "squad" ? G.Tasks.Any(x => x.Kind == SquadTask) : k != "dip" && (Data.Tasks.ContainsKey(k) || Chores.Contains(k)) && G.Tasks.Any(x => x.Kind == k);
        public bool SentTo(string k, string arg) => G.Tasks.Any(x => x.Kind == k && x.Arg == arg);
        /// <summary>동지가 나가 있는 임무들의 목록</summary>
        public List<string> Away() => G.Tasks.Where(x => x.Kind != "move" && !ByHero(x)).Select(x => $"{TaskName(x.Kind)}({x.Location}, {string.Join("·", x.Who.Select(Name))}, {x.Left}턴 남음)").ToList();

        /// <summary>파견하는 임무의 갈래. 부서와 갈래의 이름은 부서의 메뉴(Menu)와 같다.</summary>
        public static readonly (string spot, string head, string[] keys)[] Errands =
        {
            ("admin", "인사", new[] { "search", "hire" }), ("admin", "교육", new[] { "lecture", "abroad" }),
            ("state", "부대", new[] { "enlist", "drill" }), ("state", "무기", new[] { "rifle", "horse", "mgun" }), ("state", "정보와 은신", new[] { "scout", "sweep", "hide" }), ("state", "붙잡힌 동지", new[] { "rescue", "bribe" }),
            ("money", "모금", new[] { "donate", "demand", "overseas", "bond" }), ("money", "거래와 탈환", new[] { "smuggle", "rob" }),
            ("foreign", "다른 단체와 이웃 세력", new[] { "dip" }), ("foreign", "연합국", new[] { "us", "su", "cn", "lobby", "conf" }), ("foreign", "여론", new[] { "spread", "radio", "rally" }),
        };
        public static string DeskOf(string k) => Errands.First(e => e.keys.Contains(k)).spot;

        /// <summary>우리 세력 범위: 우리 고을과 그 이웃(일본군 세력권은 뺀다), 우리 사업이 있는 고을. 지금 있는 곳에서 가까운 차례다.</summary>
        public List<string> Reach()
        {
            if (!HasFaction) return new List<string>(); var homes = Homes();
            return Where.Where(l => homes.Contains(l) || G.Businesses.Any(b => b.Location == l) || (!Risky(l) && homes.Any(h => Pl(h).Adjacent.Contains(l)))).OrderBy(l => l == OurSeat ? 0 : 1).ThenBy(l => Hops(G.Location, l)).ToList();
        }
        /// <summary>동지를 보낼 수 있는 고을인가. 외무는 상대가 있는 곳이면 어디든 간다.</summary>
        public bool InReach(string k, string loc) => DeskOf(k) == "foreign" || Reach().Contains(loc);

        /// <summary>특사를 보낼 수 있는 단체와 군벌. 어디에 있든 모두 고를 수 있고, 만나는 곳은 MeetAt이 정한다.</summary>
        public List<string> Envoys() => Partners().Where(f => MeetAt(f) != "" && TalksAt(MeetAt(f)).Contains(f) && WhyNot("dip", MeetAt(f)) == "").ToList();

        /// <summary>그 임무를 지금 맡길 수 있는 고을. 가까운 차례이며, 없으면 빈 목록</summary>
        public List<string> PostsFor(string k)
        {
            if (!Can(k) || Sent(k)) return new List<string>();
            if (k == "dip") return Envoys().Select(MeetAt).Distinct().ToList();
            int least = Data.Tasks[k].NeedsStake != 0 ? 30 : 0;
            return (DeskOf(k) == "foreign" ? Where.OrderBy(l => Hops(G.Location, l)).ToList() : Reach()).Where(l => !Pointless(k, l) && WhyNot(k, l) == "" && FundsAt(l) >= CostOf(k, l, least)).ToList();
        }

        public bool Order(string k, IList<string> who, string loc, string arg = "", int stake = 0)
        {
            using var here = At(loc); int c = CostOf(k, loc, stake);
            if (Busy || who.Count == 0 || who.Any(i => !Idle(i)) || Room() < 1 || !InReach(k, loc) || WhyNot(k, loc) != "" || G.Funds < c) return false;
            var pn = Plan(k, who, loc, arg, stake);
            int id = G.NextId++;
            Apply(new Effects { ["funds"] = -c }); Rested(k);
            G.Tasks.Add(new Assignment { Id = id, Kind = k, Who = who.ToList(), Location = loc, Arg = arg, Stake = stake, Left = pn.Days, Cost = c });
            foreach (var i in who) { Man(i).Task = id; Man(i).Idle = 0; }
            Note($"{string.Join(", ", who.Select(Name))}에게 {loc} {Josa(Data.Tasks[k].Name, "을", "를")} {(!Lord && who.Any(i => Def(i).Real) ? "부탁했다" : "맡겼다")}.{(c > 0 ? " " + Dn($"군자금 -{c}").TrimEnd() : "")}");
            Fx("stamp");
            return true;
        }

        public void Send(string i, string to)
        {
            if (Locked || !Idle(i) || Man(i).Location == to) return;
            int id = G.NextId++;
            G.Tasks.Add(new Assignment { Id = id, Kind = "move", Who = new List<string> { i }, Location = to, Left = (int)Math.Ceiling(Hops(Man(i).Location, to) / 3.0) });
            Man(i).Task = id;
            Note($"{Josa(Name(i), "을", "를")} {Ro(to)} 보냈다.");
        }

        public void Recall(int id)
        {
            var x = G.Tasks.Find(z => z.Id == id); if (x == null) return;
            foreach (var i in x.Who) Man(i).Task = 0;
            G.Tasks.Remove(x);
            Note(ByHero(x) ? $"하던 {Josa(TaskName(x.Kind), "을", "를")} 그만두었다. 이미 쓴 행동력과 비용은 돌아오지 않는다." : $"{TaskName(x.Kind)} 명령을 거두었다. 이미 쓴 비용은 돌아오지 않는다.");
        }

        void Vacate(string i)
        {
            var m = Man(i);
            if (m.Post == "chief") foreach (var l in G.Chiefs.Where(c => c.Value == i).Select(c => c.Key).ToList()) G.Chiefs.Remove(l);
            var b = G.Businesses.Find(z => z.Manager == i); if (b != null) b.Manager = "";
            m.Post = "";
        }
        public void Dismiss(string i) { Note($"{Name(i)}의 직책을 거두었다."); Vacate(i); }

        void Arrest(string i)
        {
            var m = Man(i);
            if (i == G_Hero)
            {
                G.Tired = true; Apply(new Effects { ["heat"] = -20, ["purse"] = -(int)Math.Ceiling(G.Purse / 2.0) }, true);
                Note("붙잡혀 고초를 겪다가 간신히 풀려났다.", "bad"); return;
            }
            Vacate(i); m.Jail = 5; m.Task = 0; m.Post = "";
            Note($"{Josa(Name(i), "이", "가")} 붙잡혔다. 다섯 턴 안에 구해야 한다.", "bad");
        }

        // ── 결과 ──
        /// <summary>임무의 성패를 가려 적용한다. 부른 쪽이 Close로 소득과 손실을 적어 마무리한다.</summary>
        TaskReport Settle(Assignment x)
        {
            if (x.Kind == "move") { Man(x.Who[0]).Location = x.Location; Man(x.Who[0]).Task = 0; return null; }
            if (x.Kind == SquadTask) return SettleSquad(x);
            if (Chores.Contains(x.Kind)) return SettleChore(x);
            string k = x.Kind; var t = Data.Tasks[k]; var pn = Plan(k, x.Who, x.Location, x.Arg, x.Stake);
            double roll = R.Next() * 100; bool ok = roll < pn.Chance, crit = ok && roll < pn.Chance * .16;
            var lead = x.Who.OrderByDescending(i => Fitness(i, k)).First();
            var r = new TaskReport
            {
                Who = new[] { lead }.Concat(x.Who.Where(i => i != lead)).ToList(), Title = $"{x.Location} · {t.Name}", Ok = ok, Great = crit,
                Text = Data.Dialogue.TaskWords[k][ok ? 0 : 1] + ".", Voice = Data.Dialogue.TaskReports[k][ok ? 0 : 1]
            };
            var e = r.Effects;
            if (ok)
            {
                foreach (var kv in pn.Effects) e[kv.Key] = kv.Value;
                if (crit) foreach (var z in new[] { "funds", "members", "rep", "intel", "morale" }) if (e.Get(z) > 0) e[z] = Round(e[z] * 1.5);
                if (crit && t.Ally != "") e["sup:" + t.Ally] = Round(e["sup:" + t.Ally] * 1.5);
            }
            else if (k == "donate" || k == "overseas") e["funds"] = Round(pn.Effects.Get("funds") * .4);
            else if (k == "enlist") e["members"] = 1;
            if (!ok) e.Plus("rep", -TaskFail(k));
            int heat = Round(t.Heat * (ok ? 1 : 1.3) * (Risky(x.Location) ? 1.25 : 1)); if (heat != 0) e.Plus("heat", heat);
            if (k == "donate") G.Worn[x.Location] = (G.Worn.TryGetValue(x.Location, out var w) ? w : 0) + 1;
            if (k == "bond" && ok) G.BondsSold++;

            if (ok) SettleOutreach(x, r);
            if (k == "search" && ok) SettleSearch(x, r, crit);
            if (k == "hire" && x.Arg != "") SettleHire(x, r, ok);
            var rich = Data.Economy.Rich;
            if (k == "rob" && ok)
            {
                G.Rich[x.Arg] = 2; var n = Josa(rich[x.Arg].Name, "이", "가");
                r.Text = $"{n} 숨겨 둔 돈을 되찾았다."; r.Voice = $"{n} 숨겨 둔 돈을 되찾아 왔습니다.";
            }
            if (k == "scout" && ok)
            {
                var hid = rich.Keys.Where(i => RichState(i) == 0).ToList(); var near = hid.Where(i => rich[i].Location == x.Location).ToList();
                var z = near.Count > 0 ? near : crit ? hid : new List<string>();
                if (z.Count > 0) { var i = R.Any(z); G.Rich[i] = 1; r.Text += $" {rich[i].Job} {rich[i].Name}의 재산을 알아냈다."; r.Voice += $" {rich[i].Job} {rich[i].Name}의 재산이 어디 있는지도 알아냈습니다."; }
            }
            if (t.NeedsJailed != 0 && ok && x.Arg != "" && Man(x.Arg).Jail > 0)
            {
                var m = Man(x.Arg); m.Jail = 0; m.Hurt = k == "rescue" ? 2 : 1; m.Location = x.Location; m.Trust = Clamp(m.Trust + 20, 0, 100);
                r.Text = $"<b>{Josa(Name(x.Arg), "을", "를")}</b> 데리고 돌아왔다."; r.Voice = $"<b>{Name(x.Arg)}</b> 동지를 데리고 돌아왔습니다."; r.FaceExtra = x.Arg;
            }
            if (ok && (k == "hide" || k == "sweep")) TakeCover(k == "sweep" ? CoverTurns + 1 : CoverTurns);
            if (k == "sweep" && ok && Man("pi").Status == Status.In && Man("pi").Trust < 60) r.Mole = true;
            if (e.Get("funds") > 0) { var key = t.Category == "fund" ? k : "etc"; G.Earned[key] = Earned(key) + e["funds"]; }
            Apply(e);
            foreach (var i in x.Who) { var m = Man(i); m.Task = 0; if (i != G_Hero) m.Location = x.Location; Merit(i, ok ? 9 + t.Days * 3 + (crit ? 8 : 0) : 3); Trust(i, ok ? 1 : -1); }
            int best = Array.IndexOf(t.Weights, t.Weights.Max());
            if (ok && R.Next() < (lead == G_Hero ? .5 : .4) && Man(lead).Stats[best] < 99) { Man(lead).Stats[best]++; r.StatUp = $"{Name(lead)} {Data.Rules.Stats[best]} +1"; }

            if (R.Next() * 100 < pn.RawRisk * (ok ? .55 : 1.7)) SettleHarm(x, r, lead);
            Tally(k, ok, e);
            if (!HasFaction && k == "smuggle" && ok) G.Purse += e.Get("funds") - Round(e.Get("funds") * .4);
            return r;
        }

        int Earned(string key) => G.Earned.TryGetValue(key, out var v) ? v : 0;

        void SettleSearch(Assignment x, TaskReport r, bool crit)
        {
            var h = G.Men.Where(m => m.Value.Status == Status.Hidden && m.Value.Location == x.Location).Select(m => m.Key).ToList();
            if (h.Count > 0 && (crit || R.Next() < .82))
            {
                var i = R.Any(h); var m = Man(i);
                m.Status = Status.Found; m.Will = crit ? 20 : 0; m.Known = crit || R.Next() < .35;
                r.Text = $"{Def(i).Role} <b>{Name(i)}</b>의 거처를 알아냈다."; r.Voice = $"{Def(i).Role} <b>{Name(i)}</b>의 거처를 알아냈습니다. 만나 보시지요."; r.FaceExtra = i;
                return;
            }
            var gain = R.Any(new[] { new Effects { ["funds"] = 22 }, new Effects { ["intel"] = 2 }, new Effects { ["members"] = 3 } });
            foreach (var kv in gain) r.Effects[kv.Key] = kv.Value;
            r.Text = "이름난 인물은 없었지만 빈손은 아니었다."; r.Voice = "이름난 인물은 없었지만 빈손은 아닙니다.";
        }

        void SettleHire(Assignment x, TaskReport r, bool ok)
        {
            var m = Man(x.Arg);
            if (m.Status != Status.Found) { r.Text = "그 사람은 이미 떠난 뒤였다."; r.Voice = "가 보니 이미 떠난 뒤였습니다."; }
            else if (ok) { Join(x.Arg, 48); var n = Josa(Name(x.Arg), "이", "가"); r.Text = $"<b>{n}</b> 뜻을 함께하기로 했다."; r.Voice = $"<b>{n}</b> 뜻을 함께하기로 했습니다. 모시고 왔습니다."; r.FaceExtra = x.Arg; }
            else m.Will += 12;
        }

        void SettleHarm(Assignment x, TaskReport r, string lead)
        {
            var i = R.Any(x.Who);
            if (R.Next() < .5)
            {
                Arrest(i); r.Lost = i;
                r.BadText = i == G_Hero ? "붙잡혔다가 가진 돈을 털리고 풀려났다." : $"{Josa(Name(i), "이", "가")} 돌아오지 못했다. 붙잡힌 것으로 보인다.";
                if (i == G_Hero) { r.VoiceBad = "붙잡혔다가 가진 돈을 털리고 풀려났습니다."; return; }
                if (i == lead) // 말하는 사람이 붙잡혔으면 다른 사람이 전한다
                {
                    var z = r.Who.Find(q => q != i);
                    if (z == null) { r.Voice = ""; return; }
                    r.Who.Remove(z); r.Who.Insert(0, z);
                }
                r.VoiceBad = $"{Name(i)} 동지가 돌아오지 못했습니다. 붙잡힌 듯합니다.";
            }
            else if (i == G_Hero) { G.Tired = true; r.BadText = "다쳐서 다음 턴 행동력이 1 줄어든다."; r.VoiceBad = "다쳐서 다음 턴에는 덜 움직여야겠습니다."; }
            else
            {
                Man(i).Hurt = 2; r.BadText = $"{Josa(Name(i), "이", "가")} 다쳐서 두 턴 쉰다.";
                r.VoiceBad = i == lead ? "저는 다쳐서 두 턴은 쉬어야겠습니다." : $"{Name(i)} 동지가 다쳐서 두 턴은 쉬어야 합니다.";
            }
        }

        void Tally(string k, bool ok, Effects e)
        {
            foreach (var z in new[] { "funds", "members", "intel", "rep" }) if (e.Get(z) > 0) Track(z, e[z]);
            if (!ok) return;
            if (k == "drill" || k == "sweep") Track(k, 1);
            if (k == "rifle" || k == "horse" || k == "mgun") Track("arms", 1);
            if (k == "hire") Track("hire", 1);
            if (k == "lecture" || k == "abroad") Track("teach", 1);
            Track("ally", e.Where(z => z.Key.StartsWith("sup")).Sum(z => z.Key == "supAll" ? z.Value * Finale.Allies.Count : z.Value));
            if (k == "dip") Track("dip", Math.Max(0, e.Count > 0 ? e.Values.Max() : 0));
        }

        void Join(string i, int trust)
        {
            var m = Man(i);
            m.Status = HasFaction ? Status.In : Status.Found; m.Faction = G.FactionId; m.Trust = trust; m.Idle = 0; m.Task = 0; m.Post = "";
            if (Def(i).Pref == "cause" && G.Rep > 40) m.Trust += 6;
            Apply(new Effects { ["morale"] = 2 }, true);
        }

        // ── 몸소 하는 임무 ──
        // 나선 턴에 행동력과 비용을 치르고, 결과는 파견처럼 턴이 지나야 나온다(GameSession.Work.cs).
        public int ApOf(string k) => k == "hire" ? 9 : Data.Tasks[k].Days > 1 ? 3 : 2;
        public string SelfWhyNot(string k)
        {
            if (Bound != "") return Bound;
            if (!Can(k)) return HasFaction ? $"{Posts[CommandRank.TryGetValue(k, out var lv) ? lv : 0].Name}부터 할 수 있다" : "단체에 들어가야 한다";
            if (k == "hire") return "사람은 숙소에서 만난다";
            var w = WhyNot(k, G.Location); if (w != "") return w;
            return G.Ap < ApOf(k) ? $"행동력 {ApOf(k)} 필요" : "";
        }

        /// <param name="aim">이미 정해 둔 상대</param>
        public async Task DoSelf(string k, string aim = "")
        {
            if (Busy || G.Over || SelfWhyNot(k) != "") return;
            var t = Data.Tasks[k]; Busy = true; string L = G.Location;
            var targets = t.NeedsRich != 0 ? RichAt(L) : t.NeedsJailed != 0 ? Jailed() : t.Nation != 0 ? NationsFor(k, L) : t.NeedsFaction != 0 ? TalksAt(L) : new List<string>(); if (targets.Contains(aim)) targets = new List<string> { aim };
            var stakes = t.NeedsStake != 0 ? new[] { 30, 60, 100 }.Where(v => v <= Cash).ToList() : new List<int>();
            if (t.NeedsStake != 0 && stakes.Count == 0) { Busy = false; View.Toast("밑천 30이 필요하다"); return; }
            if (k == "rob" && May("raid")) // 숨어들지, 부대로 칠지 먼저 정한다
            {
                var no = Why("raid"); int way = await View.Ask(new ModalRequest { Title = t.Name, Date = $"{L}, 재무", Art = "mansion", Text = "나라를 판 돈을 되찾는다. 어떻게 할 것인가.", Choices =
                    { new Choice("몰래 숨어든다", "붙잡히거나 다칠 수 있다"), new Choice("부대를 이끌고 친다", no != "" ? no : "붙잡힐 위험 대신 전투를 치른다" + Dn($"{PurseName} -10") + Dn("행동력 -2"), no != ""), Choice.Close("그만둔다") } });
                if (way != 0) { Busy = false; if (way == 1) await Act("raid"); return; }
            }
            string arg = ""; int stake = 0;
            if (!Quiet || targets.Count > 0 || stakes.Count > 0)
            {
                var list = targets.Count > 0 ? targets.Select(a => (arg: a, stake: 0, text: ArgName(k, a))).ToList()
                    : stakes.Count > 0 ? stakes.Select(v => (arg: "", stake: v, text: $"밑천 {v}을 건다")).ToList()
                    : new List<(string arg, int stake, string text)> { ("", 0, "직접 나선다") };
                var req = new ModalRequest { Title = t.Name, Style = "picks", Date = $"{L}, 행동력 {ApOf(k)}", Text = t.Desc + (SelfDays(k) is var span && span > 1 ? $"\n{span}턴이 걸린다. 그동안 이 고을을 떠날 수 없고, 이어지는 턴마다 행동력 {TieAp}이 든다." : "\n이번 턴을 마치면 결과가 나온다.") };
                foreach (var z in list)
                {
                    var p = Plan(k, new[] { G_Hero }, L, z.arg, z.stake); int c = CostOf(k, L, z.stake);
                    var d = Describe(WithHeat(!HasFaction && k == "smuggle" ? new Effects { ["purse"] = p.Effects.Get("funds") } : p.Effects, t.Heat));
                    req.Choices.Add(new Choice(z.text, $"성공 {p.Chance}%, 체포·부상 {p.Risk}%. {(d != "" ? d + OutreachGain(k) : Up("동지 발견"))}{(c > 0 ? Dn($"{PurseName} -{c}") : "")}{Shame(TaskFail(k))}", style: targets.Count + stakes.Count == 0 ? Choice.Do : ""));
                }
                req.Choices.Add(Choice.Close("그만둔다"));
                int i = await View.Ask(req);
                if (i >= list.Count) { Busy = false; return; }
                arg = list[i].arg; stake = list[i].stake;
            }
            int days = Plan(k, new[] { G_Hero }, L, arg, stake).Days, cost = CostOf(k, L, stake);
            G.Ap -= ApOf(k); Apply(new Effects { ["funds"] = -cost }); Rested(k); TakeOn(k, arg, stake, cost, days);
            Busy = false; if (await Settled()) return; View.Save(); View.Render();
        }

        static Effects WithHeat(Effects e, int heat) { var x = new Effects(e); if (heat != 0) x.Plus("heat", heat); return x; }

        // ── 화면에 보이는 얻는 것 ──
        static readonly Dictionary<string, string> GainNames = new Dictionary<string, string> { ["search"] = "숨은 인물", ["hire"] = "새 동지", ["enlist"] = "대원", ["donate"] = "군자금", ["demand"] = "군자금", ["overseas"] = "군자금", ["bond"] = "군자금", ["rob"] = "군자금", ["smuggle"] = "군자금", ["drill"] = "훈련도", ["rifle"] = "무장 +1", ["horse"] = "군마 +40", ["mgun"] = "기관총 +1", ["scout"] = "정보", ["hide"] = "경계도 낮춤", ["sweep"] = "경계도 낮춤", ["spread"] = "명성", ["rescue"] = "붙잡힌 동지", ["bribe"] = "붙잡힌 동지", ["dip"] = "단체 관계", ["lecture"] = "명성과 제자", ["abroad"] = "지지와 제자", ["radio"] = "명성", ["conf"] = "세 나라의 지지", ["rally"] = "명성", ["lobby"] = "유력자" };
        /// <summary>얻는 것 뒤에 드는 돈까지 붙인 글. 화면은 Ko.Sort로 갈라 양쪽에 나누어 적는다.</summary>
        public string TaskDeal(string k, TaskPlan pn, int cost, bool open = false) => TaskGain(k, pn) + (cost > 0 ? Dn($"{PurseName} -{cost}") : "") + (open && Data.Tasks[k].NeedsStake != 0 ? Dn("투자금 30부터") : "") + Shame(TaskFail(k));
        public string ActDeal(ActionDef a) => a.Gain() + (a.Cost > 0 ? Dn($"{PurseName} -{a.Cost}") : "") + a.Loss();
        string PurseName => Lord ? "군자금" : HasFaction ? "단체 군자금" : "소지금";

        public string TaskGain(string k, TaskPlan pn)
        {
            var t = Data.Tasks[k];
            if (pn == null) return GainNames.TryGetValue(k, out var n) ? Up(n) : "";
            var e = k == "smuggle" ? new Effects() : new Effects(pn.Effects); e.Plus("heat", (k == "smuggle" ? pn.Effects.Get("heat") : 0) + t.Heat);
            return (k == "search" || k == "hire" || k == "rescue" || k == "bribe" ? Up(GainNames[k]) : k == "smuggle" ? Up("투자금의 약 2배") : "") + Describe(Real(e)) + (k == "scout" ? Up("부호의 재산") : "") + OutreachGain(k);
        }
    }
}
