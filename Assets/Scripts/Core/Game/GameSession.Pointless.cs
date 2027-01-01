using System.Linq;

namespace IndependenceWar.Core
{
    /// <summary>해도 달라지는 것이 없는 일. 메뉴와 파견 창, 외교 창, 인물 창에서 숨긴다.</summary>
    public sealed partial class GameSession
    {
        const string NoUse = "지금은 해도 달라지는 것이 없다";
        bool Full(string k) => Value(k) >= Top(k);
        /// <summary>끝난 임무가 아니라면, 맡은 임무로 셈하는 일은 수치가 가득 차도 남겨 둔다.</summary>
        public bool Assigned(string k) => G.Duty != null && G.Duty.Got < G.Duty.Need && DutyCommands[G.Duty.Kind].Contains(k);

        /// <summary>돈과 행동력, 신분이 모자란 것과는 다르다. 할 수 있더라도 얻을 것이 없으면 true</summary>
        public bool Pointless(string k, string loc)
        {
            using var here = At(loc); var rich = Data.Economy.Rich;
            switch (k)
            {
                // 특수작전
                case "clue": return InOp && G.Plot.Clue >= ClueNeed(OpTarget);
                case "fund": return InOp && (G.Plot.Arm > 0 || G.Plot.Fund >= FundNeed(OpTarget));
                case "arm": return InOp && G.Plot.Arm > 0;
                case "ready": return InOp && PrepOf(G.Op) >= PrepTop;
                // 군무
                case "rest": return G.Heat <= 0 && !(InOp && loc == OpTarget.Location && G.Plot.Arm > 0 && G.Plot.Hide != loc);
                case "hide": return G.Heat <= 0;
                case "sweep": return G.Heat <= 0 && Full("intel") && !Assigned(k) && !(Man("pi").Status == Status.In && Man("pi").Trust < 60);
                case "drill": return Full("drill") && Full("morale") && !Assigned(k);
                case "rifle": return Full("arms");
                case "mgun": return G.Mg >= MgTop;
                case "scout": return Full("intel") && !Assigned(k) && rich.Keys.All(i => RichState(i) > 0);
                case "rumor": return Full("intel") && !G.Men.Values.Any(m => m.Status == Status.Hidden && m.Location == loc) && !rich.Any(r => RichState(r.Key) == 0 && r.Value.Location == loc);
                case "rescue": case "bribe": return Jailed().Count == 0;
                // 내무
                case "duty": return G.Duty == null;
                case "self": return Me.Stats.All(v => v >= Top("stat"));
                case "feast": var near = Folk(loc).Where(Here).ToList(); return near.Count > 0 && near.All(i => Man(i).Trust >= Top("trust") && Man(i).Told) && (!HasFaction || Full("morale"));
                // 재무
                case "biz": return BusinessAt(loc) is Business b && b.Level >= ShopTop;
                // 외무
                case "talk": return Partners().Count == 0;
                case "dip": return TalksAt(loc).All(f => (Rel(f) ?? 0) >= Top("rel"));
                case "lobby": return Finale.Allies.Keys.Where(c => Data.Tasks[c].Regions.Contains(Region(loc))).All(c => PatronsOf(c) >= PatronTop);
                default: return Data.Tasks.TryGetValue(k, out var t) && t.Ally != "" && SupportOf(t.Ally) >= Cap.Cap;
            }
        }

        /// <summary>그 상대와 더 나눌 것이 없는 외교</summary>
        bool IdleDeal(string key, int rel)
        {
            switch (key)
            {
                case "talk": case "letter": case "aid": case "guns": return rel >= Top("rel");
                case "info": return rel >= Top("rel") && Full("intel");
                case "train": return Full("drill") && Full("morale") && rel >= Top("rel");
                default: return false;
            }
        }

        // ── 사람 ──
        const int SwornTop = 3;
        public bool PointlessTalk(string i) => Man(i).Trust >= Top("trust") && Man(i).Known && Man(i).Told;
        public bool PointlessGift(string i) => Man(i).Trust >= Top("trust");
        /// <summary>배울 것이 없고 더 친해질 수도 없다.</summary>
        public bool PointlessLesson(string i) => Man(i).Trust >= Top("trust") && Enumerable.Range(0, 5).All(n => Man(i).Stats[n] <= Me.Stats[n]);
        /// <summary>맹세는 한 사람과 한 번, 모두 셋까지다.</summary>
        public bool PointlessOath(string i) => Man(i).Sworn || G.Men.Values.Count(m => m.Sworn) >= SwornTop;
    }
}
