using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IndependenceWar.Core
{
    /// <summary>스스로 움직이는 부대의 판단. 적군, 동료 부대, 자동 전투가 함께 쓴다.</summary>
    public sealed partial class BattleSim
    {
        sealed class Plan { public PathMap Reach; public Hex Pos; public BattleUnit Target; }

        Plan Think(BattleUnit u)
        {
            var reach = Reach(u);
            bool P = u.Side == 'P';
            var foes = Live(Foe(u));
            int near = foes.Aggregate(99, (m, f) => Math.Min(m, Dist(u, f)));
            if (!P && u.Guard > 0 && near > Math.Max(4, u.Range) && Turn < u.Guard) return new Plan { Reach = reach, Pos = u.Pos };
            var target = foes.OrderBy(f => Dist(u, f)).FirstOrDefault();
            var toward = target != null ? Paths(u, target.Pos, 99, false) : null;

            Plan best = null; double bestV = 0;
            foreach (var cell in reach.Entries)
            {
                var p = cell.Pos; var T = Map.Ter(p);
                double cover = (T.Cover * .035 + (T.High ? .8 : 0)) * (near > 6 ? .35 : 1);
                double danger = foes.Count(f => { int d = Hex.Distance(f.Pos, p); return InRange(f, f.Pos, p) || d <= f.Move + f.Range - 1; }) * (P ? (u.Hero ? .7 : .3) : u.Artillery ? .6 : .06);
                double far = toward != null && toward.TryGet(p, out var e) ? e.Cost : 60;
                double s = cover - danger * ((double)u.Men / u.MaxMen < .4 ? 2 : 1) - far * (P ? .5 : .65);
                BattleUnit act = null; double actV = 0;
                foreach (var t in foes)
                {
                    if (!CanHit(u, t, p)) continue;
                    var f = Calc(u, t, 1, 0, p);
                    double ex = f.Damage;
                    double v = ex / t.MaxMen * 22 + (ex >= t.Men || f.Morale >= t.Morale ? 6 : ex * 2 >= t.Men ? 1.5 : 0) + (t.Hero ? 1.5 : 0) + (t.Boss ? 1 : 0) + (t.Artillery ? 5 : 0) + 3; // 포병부터 없앤다
                    if (ex < t.Men && t.Power != 0 && InRange(t, t.Pos, p)) v -= Calc(t, u, .5, 0, null, p).Damage / u.MaxMen * 12;
                    if (s + v > (act != null ? actV : -1e9)) { act = t; actV = s + v; }
                }
                double value = act != null ? actV : s;
                if (best == null || value > bestV) { bestV = value; best = new Plan { Reach = reach, Pos = p, Target = act }; }
            }
            return best;
        }

        static double Ratio(BattleUnit a) => (double)a.Men / a.MaxMen;

        /// <summary>때에 맞는 특수작전을 골라 쓴다. 썼으면 true</summary>
        async Task<bool> AutoOp(BattleUnit u)
        {
            if (u.Acted || u.Ops == null || (u.Side == 'E' && rng.Next() < .35)) return false;
            foreach (var k in u.Ops.ToList())
            {
                if (OpBlocked(u, k) != "") continue;
                var L = Targets(u, k);
                var al = Live(u.Side);
                var E = Live(Foe(u));
                int nr = E.Aggregate(99, (m, f) => Math.Min(m, Dist(f, u)));
                BattleUnit t;
                switch (k)
                {
                    case "rally": t = al.Count(a => Dist(a, u) <= 2 && a.Morale < 72) > 1 ? u : null; break;
                    case "dig": t = nr <= 3 && Ratio(u) < .55 ? u : null; break;
                    case "ambush": t = nr > 2 && nr < 7 ? u : null; break;
                    case "medic": t = L.Where(a => Ratio(a) < .7).OrderBy(Ratio).FirstOrDefault(); break;
                    case "relay": t = L.OrderByDescending(a => a.Men * a.Power).FirstOrDefault(); break;
                    case "joint": t = L.Where(f => al.Count(a => CanHit(a, f)) > 2).OrderByDescending(f => f.Men).FirstOrDefault(); break;
                    case "bomb": t = L.FirstOrDefault(f => E.Count(x => Dist(x, f) <= 1) > 1); break;
                    case "confuse":
                    case "snipe": t = L.OrderByDescending(f => f.Artillery).ThenByDescending(f => f.Boss).ThenByDescending(f => f.Men).FirstOrDefault(); break;
                    case "charge": t = Ratio(u) > .5 ? L.OrderByDescending(f => f.Artillery).ThenBy(f => f.Men).FirstOrDefault() : null; break;
                    default: t = L.OrderByDescending(f => f.Artillery).ThenBy(f => f.Men).FirstOrDefault(); break;
                }
                if (t != null) { await UseOp(u, t, k); return true; }
            }
            return false;
        }

        async Task Act(BattleUnit u)
        {
            if (!u.Alive || u.Hidden > 0) return;
            if (u.Confused) { Float(u, "혼란", "#b9a6c9"); u.Acted = u.Moved = true; await Wait(260); return; }
            if (await AutoOp(u) && u.Acted) return;
            var p = Think(u);
            if (!u.Moved && p.Pos != u.Pos)
            {
                u.Moved = true;
                if (!await MoveUnit(u, p.Reach.PathTo(p.Pos))) return;
            }
            if (!u.Acted && u.Alive && await AutoOp(u)) return;
            if (u.Alive && p.Target != null && p.Target.Alive && !u.Acted && CanHit(u, p.Target)) await Fire(u, p.Target);
            else if (u.Alive && u.Power != 0 && !u.Acted) u.Defending = true;
            u.Acted = u.Moved = true;
        }
    }
}
