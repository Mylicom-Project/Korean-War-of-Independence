using System;
using System.Collections.Generic;
using System.Linq;

namespace IndependenceWar.Core
{
    public sealed class MusterSlot { public string Who, Arm; /* 1이 열 명 */ public int Troops; }

    /// <summary>출전 편성: 누구에게 병력을 얼마나 맡길 것인가. 화면은 이 객체를 고치고 다시 그린다.</summary>
    public sealed class MusterPlan
    {
        readonly GameSession s;
        public BattleDef Def;
        public int Allies, Total, Control;
        /// <summary>신분이 낮아 편성을 바꿀 수 없다</summary>
        public bool Fixed;
        public bool Ambush, SafeRoad;
        public List<string> People;
        public List<MusterSlot> Slots = new List<MusterSlot>();
        public string Current = GameSession.G_Hero;

        public MusterPlan(GameSession session, BattleDef def)
        {
            s = session; var G = s.G; Def = def.Clone();
            bool map = def.Map != null;
            if (map)
            {
                int x = s.Diff.Foes; Def.Scale = 1.12;
                Def.Waves = def.Waves.Select(w => new Wave { Turn = w.Turn, Foes = w.Foes.Concat(w.Foes.Take(x).Select((f, i) => new FoeSpawn(i > 0 ? "cav" : "inf", f.C, f.R))).ToList() }).ToList();
            }
            Allies = Math.Min(Math.Max(4, def.Allies), def.Allies + s.Data.KoreanFactions.Where(f => s.Data.Factions[f].PerkKey == "ally" && f != G.FactionId && s.Allied(f)).Take(2).Count() + Math.Min(2, s.BattlePacts) + (def.Allies > 0 && G.Talent == "dip" ? 1 : 0));
            int limit = def.Limit > 0 ? def.Limit : map ? 52 : 22;
            Fixed = !s.May("squad"); Control = s.Lord ? 99 : s.Posts[s.Me.Rank].Units;
            People = s.Ready(G.Location, def.Wide).ToList(); Total = G.Members;
            if (!map) Def.Scale = Num.Clamp(.35 + (double)Math.Min(Total, limit) / limit * .65, .6, 1) * def.Might; // 적은 인원으로 나서면 그만큼 작은 목표를 고른다

            // 병력을 모두 맡길 만큼 부대장을 세운다. 한 부대가 서른 명은 되게 하고, 사람이 있으면 적어도 다섯 부대를 꾸린다.
            int room = 0, most = Num.Clamp(Total / 3, 1, People.Count + 1);
            foreach (var i in new[] { GameSession.G_Hero }.Concat(People).Take(most))
            {
                if (Slots.Count >= 5 && room >= Total) break;
                var z = new MusterSlot { Who = i, Arm = Arm(i) }; int riders = Slots.Where(q => q.Arm == "horse").Sum(q => s.TroopCap(q.Who)); Slots.Add(z);
                room += z.Arm == "horse" ? Num.Clamp(G.Horses - riders, 0, s.TroopCap(i)) : s.TroopCap(i);
            }
            if (G.Mg > GunCount)
            {
                var g = People.Select(Slot).Where(z => z != null && z.Arm == "rifle").OrderByDescending(z => s.Has(z.Who, "병기")).ThenByDescending(z => s.Man(z.Who).Stats[1]).FirstOrDefault();
                if (g != null && string.IsNullOrEmpty(s.Man(g.Who).Arm)) g.Arm = "mg";
            }
            int left = Total;
            for (bool go = true; left > 0 && go;) { go = false; foreach (var z in Slots) if (left > 0 && z.Troops < Cap(z)) { z.Troops++; left--; go = true; } }
            foreach (var z in Slots) if (z.Troops == 0) z.Troops = 1;
        }

        public bool CanWithdraw => !Def.Story || Def.Optional;
        public MusterSlot Slot(string i) => Slots.Find(z => z.Who == i);
        int GunCount => Slots.Count(z => z.Arm == "mg");
        /// <summary>기마 부대 하나가 되려면 적어도 말 서른 필이 있어야 스스로 말을 탄다.</summary>
        string Arm(string i) { var k = s.ArmOf(i); return (k == "mg" && GunCount >= s.G.Mg) || (k == "horse" && (HorsesFor(i) < 3 || (Slots.Count(z => z.Arm == "horse") + 1) * 3 > s.G.Horses)) ? "rifle" : k; }
        /// <summary>그 사람의 부대가 탈 수 있는 군마(1이 열 필). 다른 기마 부대가 타는 말은 뺀다.</summary>
        public int HorsesFor(string i) => Math.Max(0, s.G.Horses - Slots.Where(z => z.Arm == "horse" && z.Who != i).Sum(z => z.Troops));
        /// <summary>그 부대에 맡길 수 있는 병력의 끝. 기마 부대는 군마의 수를 넘지 못한다.</summary>
        public int Cap(MusterSlot z) => z.Arm == "horse" ? Math.Min(s.TroopCap(z.Who), HorsesFor(z.Who)) : s.TroopCap(z.Who);
        public int Used => Slots.Sum(z => z.Troops);
        public int IntelLeft => s.G.Intel - (Ambush ? 3 : 0) - (SafeRoad ? 2 : 0);
        public bool CanEdit(string i) => i == GameSession.G_Hero || (!Fixed && s.Heed(i));
        public int MaxTroops(string i) { var z = Slot(i); return z == null ? 0 : Math.Min(Cap(z), z.Troops + Total - Used); }
        public bool ArmLocked(string i, string arm) => !CanEdit(i) || (arm == "mg" && Slot(i)?.Arm != "mg" && GunCount >= s.G.Mg) || (arm == "horse" && HorsesFor(i) < 1);

        public Dictionary<string, int> FoeCounts()
        {
            var d = new Dictionary<string, int>();
            foreach (var f in Def.Foes) { var n = f.Name ?? s.Data.Army.Foes[f.Kind].Name; d[n] = (d.TryGetValue(n, out var v) ? v : 0) + 1; }
            return d;
        }

        public void Share(bool byCommand)
        {
            foreach (var z in Slots) z.Troops = 0;
            for (int left = Total; left > 0; left--)
            {
                var c = Slots.Where(z => z.Troops < Cap(z)).OrderBy(z => (double)z.Troops / (byCommand ? s.TroopCap(z.Who) : 1)).FirstOrDefault();
                if (c == null) break;
                c.Troops++;
            }
            foreach (var z in Slots) if (z.Troops == 0) z.Troops = 1;
        }

        /// <summary>내보내거나 쉬게 한다. 나누어 줄 병력이 없으면 false</summary>
        public bool Toggle(string i)
        {
            var z = Slot(i); if (z != null) { Slots.Remove(z); return true; }
            int free = Total - Used;
            if (free < 2) { var big = Slots.OrderByDescending(q => q.Troops).First(); int t = big.Troops / 2; big.Troops -= t; free += t; }
            if (free < 1) return false;
            z = new MusterSlot { Who = i, Arm = Arm(i) }; z.Troops = Math.Min(Cap(z), free); Slots.Add(z);
            return true;
        }

        public void SetArm(string i, string arm) { if (ArmLocked(i, arm)) return; var z = Slot(i); z.Arm = s.Man(i).Arm = arm; z.Troops = Math.Max(1, Math.Min(z.Troops, Cap(z))); }

        public void ToggleOp(string i, string op)
        {
            var on = s.OpsChosen(i, Slot(i).Arm);
            if (!on.Contains(op)) { on.Add(op); s.Man(i).Ops = on.Skip(Math.Max(0, on.Count - s.OpSlots(i))).ToList(); }
            else if (on.Count > 1) s.Man(i).Ops = on.Where(q => q != op).ToList();
        }
    }
}
