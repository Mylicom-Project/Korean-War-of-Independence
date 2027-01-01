using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>고을마다 노릴 수 있는 작전</summary>
    public sealed class MissionInfo { public int Wait, Units; public BattleDef Def; }

    /// <summary>출전 준비, 전투의 뒤처리</summary>
    public sealed partial class GameSession
    {
        /// <summary>한 사람이 이끌 수 있는 병력. 지휘력의 두 배이며 1이 열 명이다.</summary>
        public int TroopCap(string i) => Math.Max(1, Man(i).Stats[0] * 2 / 10);
        public int OpSlots(string i) => Man(i).Rank >= 3 || (i == G_Hero && Lord) ? 3 : 2;
        public List<string> OpsKnown(string i) => Data.OpsOf(Man(i).Stats, Def(i).Traits);
        public string ArmOf(string i) => !string.IsNullOrEmpty(Man(i).Arm) ? Man(i).Arm : Has(i, "기마") ? "horse" : Man(i).Stats[1] < 48 ? "scout" : "rifle";

        /// <summary>그 무기를 들었을 때 가지고 나가는 특수작전</summary>
        public List<string> OpsChosen(string i, string arm)
        {
            var all = OpsKnown(i).Where(o => string.IsNullOrEmpty(Data.Army.Ops[o].Arm) || Data.Army.Ops[o].Arm == arm).ToList(); var pick = Man(i).Ops;
            if (pick == null) return all.Take(OpSlots(i)).ToList();
            var on = pick.Where(all.Contains).ToList();
            return on.Concat(all.Where(o => !pick.Contains(o))).Take(Math.Max(1, Math.Min(OpSlots(i), on.Count))).ToList();
        }

        public List<string> Ready(string loc, bool wide)
        {
            var l = Mine().Where(i => Free(i) && (wide || Man(i).Location == loc) && (Man(i).Post == "" || wide || (G.Chiefs.TryGetValue(loc, out var c) && c == i))).ToList();
            for (int a = 1; a < l.Count; a++) // 차례가 같은 사람은 순서를 지킨다
                for (int b = a; b > 0 && Before(l[b - 1], l[b]) > 0; b--) (l[b - 1], l[b]) = (l[b], l[b - 1]);
            return l;
            double Before(string a, string b) => Man(b).Stats[0] * 1.2 + Man(b).Stats[1] - Man(a).Stats[0] * 1.2 - Man(a).Stats[1];
        }

        BattleUnit Squad(string arm, string name, int[] stats, int men, int morale, params string[] ops)
        {
            var a = Data.Army.Arms[arm];
            return new BattleUnit { Kind = arm, Name = name, Stats = stats, Power = a.Power, Range = a.Range, Move = a.Move, Shots = a.Shots, Gun = a.Gun, Light = a.Light != 0, Horse = a.Horse != 0, Men = men, Morale = morale, Ops = ops.ToList(), Drill = G.Drill };
        }

        BattleUnit UnitOf(string i, string arm, int n)
        {
            var m = Man(i);
            var u = Squad(arm, Name(i), m.Stats.ToArray(), n * 10, Clamp(Round(48 + G.Morale * .28 + m.Stats[4] * .16 + (m.Trust >= 70 ? 5 : 0) + (m.Sworn ? 8 : 0) + (Perk("seoro") ? 8 : 0)), 20, 100), OpsChosen(i, arm).ToArray());
            u.PersonId = i; u.Hero = i == G_Hero; u.Sniper = Has(i, "저격"); u.Sworn = m.Sworn;
            u.LeadSprite = arm == "horse" || arm == "mg" ? "" : Data.Relations.LeadSprites.TryGetValue(i, out var s) ? s : "";
            u.Power = u.Power * (1 + .07 * (G.Arms - 1)) * (G.Talent == "arm" ? 1.06 : 1) * (arm == "horse" && Has(i, "기마") ? 1.1 : 1) * (m.Sworn ? 1.08 : 1);
            return u;
        }

        List<BattleUnit> BuildSquad(MusterPlan p)
        {
            var near = Data.Groups.Nearby.TryGetValue(p.Def.Id ?? "", out var nb) ? nb : new string[0];
            int ctl = p.Control;
            var squad = p.Slots.OrderByDescending(z => z.Who == G_Hero).Select(z => UnitOf(z.Who, z.Arm, z.Troops)).ToList();
            if (!Lord && Me.Rank < 5)
            {
                int n = 1;
                for (int k = 1; k < squad.Count; k++) if (!Heed(squad[k].PersonId) || n++ >= ctl) squad[k].Ai = true;
                foreach (var w in new[] { "제2분대", "제3분대" })
                    if (n < Math.Min(ctl, 3)) { n++; squad.Add(Squad("rifle", w, new[] { 58, 60, 52, 40, 50 }, 40, 72, "focus")); }
            }
            var fs = near.Concat(Data.KoreanFactions.Where(f => f != G.FactionId && Allied(f))).ToList();
            var guests = G.Men.Where(m => m.Value.Status == Status.Npc && m.Value.Hurt == 0 && fs.Contains(m.Value.Faction)).OrderByDescending(m => (near.Contains(m.Value.Faction) ? 40 : 0) + m.Value.Stats[0]).Select(m => m.Key).ToList();
            for (int n = 0; n < p.Allies; n++)
            {
                BattleUnit u;
                if (n < guests.Count) { u = UnitOf(guests[n], "rifle", p.Def.AllyMen > 0 ? p.Def.AllyMen : 7); u.Guest = true; u.Ops = OpsKnown(guests[n]).Where(k => k != "bomb" && k != "break").Take(2).ToList(); }
                else { u = Squad("rifle", "연합 독립군", new[] { 62, 62, 56, 50, 50 }, p.Def.AllyMen > 0 ? p.Def.AllyMen * 10 : 60, 78, "focus"); u.Drill = 1; }
                u.Kind = "ally"; u.Ai = ctl < 99; squad.Add(u);
            }
            foreach (var b in Data.Relations.Bonds)
            {
                BattleUnit x = squad.Find(u => u.PersonId == b.A), y = squad.Find(u => u.PersonId == b.B);
                if (x != null && y != null) foreach (var u in new[] { x, y }) { u.Power *= 1.05; u.Morale = Math.Min(100, u.Morale + 5); }
            }
            return squad;
        }

        /// <summary>마지막 전투에 나갔다가 남은 병력과 군마, 기관총</summary>
        (int men, int horses, int mg) force;

        /// <summary>출전 준비부터 결산까지. 물러나면 null</summary>
        async Task<BattleResult> Fight(BattleDef def0)
        {
            var p = new MusterPlan(this, def0); var def = p.Def;
            if (!await View.Muster(p)) return null;
            if (Quiet) { p.Ambush = def.Ambush == 0 && G.Intel >= 3; p.SafeRoad = p.IntelLeft >= 2; }
            var s = Take(); G.Intel = p.IntelLeft;
            var squad = BuildSquad(p); View.Save();
            double grow = Diff.Grow * (Pace - 1) + (Lord ? MergedCount * .03 - (G.Difficulty == "hard" ? .2 : .27) : 0);
            var r = await View.Fight(def, squad, new BattleOptions { FoeMen = Diff.Hp + grow, FoeAttack = Diff.Atk + grow * .5, Ambush = p.Ambush }, R);
            G.Taught = true; View.Music("camp");
            G.Battles++; G.Kills += r.Kills;
            int lost = Math.Min(Round(r.Lost / 10.0 * (r.Win ? .42 : .7) * (p.SafeRoad ? .6 : 1)), (int)Math.Ceiling(G.Members * (r.Win ? .4 : .55))); G.Members -= lost; force = (Clamp(p.Used - lost, 0, G.Members), Math.Min(G.Horses, p.Slots.Where(z => z.Arm == "horse").Sum(z => z.Troops)), Math.Min(G.Mg, p.Slots.Count(z => z.Arm == "mg")));
            var lines = new List<string>();
            foreach (var u in squad) if (u.PersonId != "" && u.PersonId != G_Hero && !u.Guest) Aftermath(u.PersonId, r, p.SafeRoad, lines);
            if (r.Down.Contains(G_Hero)) { G.Tired = true; Apply(new Effects { ["morale"] = -5 }, true); lines.Add("당신도 다쳤다. 다음 턴 행동력이 1 줄어든다."); }
            int merit = r.Win ? 16 + Math.Min(14, r.Kills) : 7; Merit(G_Hero, merit);
            var loss = new Effects { ["morale"] = -13, ["rep"] = -BattleFail(def.Reward.Get("rep"), r.Retreat), ["heat"] = 6 };
            if (r.Win) { Track("win", 1); Track("funds", def.Reward.Get("funds")); Track("rep", def.Reward.Get("rep")); G.Victories++; Apply(def.Reward, true); Support("cn", 1); } else Apply(loss, true);
            Done(s, $"<b>{def.Name}</b> {(r.Win ? "승리" : r.Retreat ? "철수" : "패배")}.", r.Win ? "good" : "bad"); View.Render();
            var res = new List<(string, string)> { ("물리친 부대", r.Kills.ToString()), ("전사·이탈", (lost * 10).ToString()), ("돌아온 부상병", (Math.Max(0, Round(r.Lost / 10.0) - lost) * 10).ToString()) };
            var text = r.Win ? def.After ?? "적이 물러났다. 연기가 걷히기 전에 자리를 떠야 한다." : "이번에는 이기지 못했다. 살아남은 사람들을 추슬러 다시 일어서야 한다.";
            await Tell(r.Win ? "승리" : r.Retreat ? "물러서다" : "패배", def.Name, "계속", r.Win ? "crowd" : "night", text + (lines.Count > 0 ? "\n" + string.Join(" ", lines) : ""), r.Win ? "win" : "lose", Block.Stats(res), SumBlock(s));
            return r;
        }

        /// <summary>싸움이 끝난 뒤의 부대장. 전투에서 죽지 않고, 부대가 무너졌으면 다치거나 드물게 붙잡힌다.</summary>
        void Aftermath(string i, BattleResult r, bool safe, List<string> lines)
        {
            string n = Josa(Name(i), "이", "가"); bool down = r.Down.Contains(i);
            if (Def(i).Real && down) { Man(i).Hurt = r.Win ? 2 : 3; Merit(i, 10); lines.Add($"{n} 부상을 입었다."); return; } // 이들은 붙잡히지도 않는다
            Merit(i, r.Win ? 16 : 6); if (!down) { if (r.Win) Trust(i, 3); return; }
            double f = R.Next() * 100 * (safe ? 1.6 : 1) * (r.Routed.Contains(i) ? 1.8 : 1);
            if (f < (r.Win ? 3 : 12)) { Arrest(i); lines.Add($"{n} 포로로 잡혔다."); }
            else { Man(i).Hurt = r.Win ? 2 : 3; lines.Add($"{n} 부상을 입었다."); }
        }

        // ── 적의 배치 ──
        static List<FoeSpawn> PlaceFoes(IEnumerable<string> kinds, int seed)
        {
            var r = new Rng(seed + 99); var used = new HashSet<(int, int)>(); var list = new List<FoeSpawn>();
            foreach (var k in kinds)
            {
                int c, q, n = 0;
                do { c = k == "off" || k == "gun" ? 10 + r.Int(2) : 8 + r.Int(4); q = 1 + r.Int(7); } while (used.Contains((c, q)) && n++ < 30);
                used.Add((c, q)); list.Add(new FoeSpawn(k, c, q));
            }
            return list;
        }

        static readonly string[] Reserve = { "inf", "jmg", "gun", "cav", "off", "inf", "cav", "inf" }, Times = { "day", "dusk", "night", "dawn" };

        /// <summary>그 고을에서 지금 할 수 있는 작전. 칠 곳이 없으면 null</summary>
        public MissionInfo MissionAt(string loc)
        {
            var L = Data.War.Missions.TryGetValue(Region(loc), out var ml) ? ml : new List<MissionDef>();
            if (L.Count == 0 || Safe(loc) || (SideOf(loc) == "C" && loc != "연길")) return null;
            if (!G.Missions.TryGetValue(loc, out var m)) G.Missions[loc] = m = new MissionSlot { Index = R.Int(L.Count), Seed = R.Int(1000000) };
            if (m.From > G.Turn) return new MissionInfo { Wait = m.From - G.Turn };
            var d = L[m.Index % L.Count];
            var kinds = d.Foes.Concat(Reserve.Take(Diff.Foes + Pace / 6)).ToList();
            var reward = new Effects(Data.War.MissionReward[Region(loc)]); foreach (var kv in d.Bonus ?? new Effects()) reward.Plus(kv.Key, kv.Value);
            return new MissionInfo
            {
                Units = kinds.Count,
                Def = new BattleDef { Id = "m", Name = d.Name, Desc = d.Desc, Seed = m.Seed, Season = Season, Time = Times[m.Seed % 4], Music = "battle", Turns = 11, Foes = PlaceFoes(kinds, m.Seed), Reward = reward, Date = $"{Today}, {loc}" },
            };
        }

        BattleDef RaidDef(string i)
        {
            var x = Data.Economy.Rich[i]; int seed = R.Int(1000000), n = Diff.Foes + Pace / 7 + (x.Wealth > 150 ? 2 : x.Wealth > 100 ? 1 : 0);
            var kinds = new[] { "guard", "guard", "guard" }.Concat(new[] { "inf", "guard", "cav", "inf", "off", "inf" }.Take(n));
            return new BattleDef
            {
                Id = "r", Name = $"{x.Name} 저택 습격", Desc = $"{x.Job} {x.Name}. {x.Desc} 저택을 지키는 군인들을 물리치고 금고를 연다.", Seed = seed, Season = Season, Time = "night", Music = "battle", Turns = 10, Guard = true,
                Foes = PlaceFoes(kinds, seed), Reward = new Effects { ["funds"] = x.Wealth, ["rep"] = 6, ["morale"] = 4, ["heat"] = 16 }, Date = $"{Today}, {x.Location}",
                After = "금고에서 나온 것은 돈과 땅문서, 그리고 팔아넘긴 사람들의 명단이었다. 땅문서는 그 자리에서 태웠다.",
            };
        }
    }
}
