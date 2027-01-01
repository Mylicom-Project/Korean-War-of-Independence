using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 일의 결과를 소득과 손실로 적는다. 예고한 수치가 아니라 일을 하기 전과 뒤의 상태를 견주어, 실제로 바뀐 것만 적는다.
    /// 쓰는 법: var s = Take(); 일을 한다; Done(s, "한 일", "good", "알림");
    /// </summary>
    public sealed partial class GameSession
    {
        sealed class Snap
        {
            public string Faction, Hide, Seat, At; public Dictionary<string, int[]> Kept; public HashSet<string> Taken; public Dictionary<string, int> Patrons; public bool Tired; public int Level; public Dictionary<string, int> Favor; public int Jail, Rank, Hunters, Shops, Clue, Fund, Arm, Prep, Got; public Policy Policy; public Duty Duty; public string Op;
            public Dictionary<string, int> Num, Rel, Support, Base, Rich; public HashSet<string> Allies;
            public Dictionary<string, Was> Men;
        }
        struct Was { public string Status; public int Trust, Will, Hurt, Jail, Rank, Merit; public int[] Stats; }

        static readonly string[] Counted = { "funds", "purse", "members", "morale", "rep", "heat", "intel", "arms", "drill", "horse", "mg", "merit", "pupil" };

        int Value(string k)
        {
            switch (k)
            {
                case "funds": return G.Funds; case "purse": return G.Purse; case "members": return G.Members; case "morale": return G.Morale; case "rep": return G.Rep; case "heat": return G.Heat;
                case "intel": return G.Intel; case "arms": return G.Arms; case "drill": return G.Drill; case "horse": return G.Horses; case "mg": return G.Mg; case "merit": return Me.Merit; case "pupil": return G.Pupils;
                default: throw new ArgumentException($"셀 수 없는 값: {k}");
            }
        }

        /// <summary>모든 고을의 것을 더해 견주는 값. 나머지는 그 고을의 값만 본다.</summary>
        static readonly string[] Summed = { "funds", "members", "horse", "mg" };
        int Whole(string k) => Summed.Contains(k) ? Total(k) : Value(k);
        /// <summary>창고가 여럿일 때, 늘거나 준 고을이 하나면 그 이름을 적는다.</summary>
        string Whose(Snap a, string k)
        {
            int n = Array.IndexOf(Summed, k); if (n < 0 || StoreKeys().Count < 2) return "";
            var L = G.Stores.Where(x => x.Value.Get(k) != (a.Kept.TryGetValue(x.Key, out var was) ? was[n] : 0)).Select(x => x.Key).ToList(); return L.Count == 1 && L[0] != "" ? $" ({L[0]})" : "";
        }

        /// <summary>일을 하기 전의 상태를 적어 둔다.</summary>
        Snap Take() => new Snap
        {
            At = Here_, Kept = G.Stores.ToDictionary(x => x.Key, x => Summed.Select(x.Value.Get).ToArray()), Faction = G.FactionId, Seat = OurSeat, Taken = new HashSet<string>(G.Taken.Keys), Patrons = new Dictionary<string, int>(G.Patrons), Tired = G.Tired, Level = FameLevel, Favor = new Dictionary<string, int>(G.Favor), Jail = G.Jail, Rank = Me.Rank, Hunters = G.Hunters.Count, Shops = G.Businesses.Count, Policy = G.Policy, Duty = G.Duty, Got = G.Duty?.Got ?? 0,
            Op = G.Op, Clue = G.Plot.Clue, Fund = G.Plot.Fund, Arm = G.Plot.Arm, Hide = G.Plot.Hide, Prep = PrepOf(G.Op),
            Num = Counted.ToDictionary(k => k, Whole), Rel = new Dictionary<string, int>(G.Relations), Support = Finale.Allies.Keys.ToDictionary(k => k, SupportOf), Base = new Dictionary<string, int>(G.Base),
            Rich = new Dictionary<string, int>(G.Rich), Allies = new HashSet<string>(G.Allies),
            Men = G.Men.ToDictionary(m => m.Key, m => new Was { Status = m.Value.Status, Trust = m.Value.Trust, Will = m.Value.Will, Hurt = m.Value.Hurt, Jail = m.Value.Jail, Rank = m.Value.Rank, Merit = m.Value.Merit, Stats = m.Value.Stats.ToArray() }),
        };

        /// <summary>그 뒤로 실제로 바뀐 것. good이면 소득, 아니면 손실이다.</summary>
        List<(string text, bool good)> Changes(Snap a)
        {
            using var here = At(a.At); var L = new List<(string text, bool good)>(); bool same = a.Faction == G.FactionId;
            void Add(string t, bool good) => L.Add((t, good)); string Tail(string now) => now != "" ? $" ({now})" : "";
            foreach (var k in Counted)
            {
                int v = Whole(k) - a.Num[k]; if (v == 0 || Skipped(k) || (!same && k != "purse" && k != "rep" && k != "heat" && k != "intel" && k != "pupil")) continue;
                Add($"{Label(k)} {Signed(Shown(k, v))}{Tail(NowOf(k))}{Whose(a, k)}", k == "heat" ? v < 0 : v > 0);
            }
            for (int n = 0; n < 5; n++) { int v = Me.Stats[n] - a.Men[G_Hero].Stats[n]; if (v != 0) Add($"{Data.Rules.Stats[n]} {Signed(v)} ({Of("stat", Me.Stats[n])})", v > 0); }
            if (G.Tired && !a.Tired) Add("부상으로 다음 턴 행동력 -1", false);
            if (G.Jail > 0 && a.Jail == 0) Add($"형무소에서 {G.Jail}턴", false);
            if (G.Hunters.Count < a.Hunters) Add("추격대를 떨쳐 냄", true);

            if (InOp && a.Op == G.Op)
            {
                var t = OpTarget; var p = G.Plot;
                if (p.Clue > a.Clue) Add($"작전 정보 +{p.Clue - a.Clue} ({p.Clue}/{ClueNeed(t)})", true);
                if (p.Arm != a.Arm) Add($"{WeaponName(t)} {(p.Arm > 0 ? "마련" : "잃음")}", p.Arm > 0);
                if (p.Fund != a.Fund) Add($"거사 자금 {Signed(p.Fund - a.Fund)}{(p.Arm > 0 ? "" : $" ({p.Fund}/{FundNeed(t)})")}", p.Fund > a.Fund);
                if (p.Hide != "" && p.Hide != a.Hide) Add($"{p.Hide} 은신처", true);
                if (PrepOf(G.Op) > a.Prep) Add($"현장 답사 +1 ({PrepOf(G.Op)}/{PrepTop})", true);
            }

            foreach (var c in a.Support) { int v = SupportOf(c.Key) - c.Value; if (v != 0) Add($"{Label("sup:" + c.Key)} {Signed(v)} ({SupportText(c.Key)})", v > 0); }
            foreach (var g in G.Favor.Select(f => (l: f.Key, v: f.Value - (a.Favor.TryGetValue(f.Key, out var o) ? o : FavorStart))).Where(f => f.v != 0).GroupBy(f => f.v).OrderByDescending(g => g.Key)) Add($"{(g.Count() > 5 ? $"고을 {g.Count()}곳" : string.Join("·", g.Select(f => f.l)))} 동포 지지 {Signed(g.Key)}{(g.Count() == 1 ? $" ({Of("favor", FavorOf(g.First().l))})" : "")}", g.Key > 0);
            if (FameLevel > a.Level) Add($"명성 {Of("fame", FameLevel)}단계, 추적이 심해짐", false);
            if (!same) return L;

            if (HasFaction)
            {
                var rel = a.Rel.Where(r => r.Key != G.FactionId && Alive(r.Key) && G.Relations.ContainsKey(r.Key)).Select(r => (name: Fac(r.Key).Short, now: G.Relations[r.Key], v: G.Relations[r.Key] - r.Value)).Where(r => r.v != 0).ToList();
                foreach (var g in rel.GroupBy(r => r.v)) Add($"{(g.Count() > 3 ? $"단체 {g.Count()}곳" : string.Join("·", g.Select(r => r.name)))} 관계 {Signed(g.Key)}{(g.Count() == 1 ? $" ({Of("rel", g.First().now)})" : "")}", g.Key > 0);
                foreach (var f in G.Allies.Where(f => !a.Allies.Contains(f) && Alive(f))) Add($"{Josa(Fac(f).Short, "과", "와")} 협력", true);
                if (!Lord && OurSeat != a.Seat && OurSeat != "") Add($"단체가 머무는 곳 {OurSeat}", a.Seat == "" || !Risky(a.Seat));
                foreach (var l in Homes().Where(l => a.Base.ContainsKey(l) && (a.Taken.Contains(l) || l == a.Seat) && G.Base[l] != a.Base[l])) Add($"{l} 기반 {Signed(G.Base[l] - a.Base[l])} ({Of("base", G.Base[l])})", G.Base[l] > a.Base[l]);
                foreach (var l in Where)
                {
                    bool held = G.Taken.ContainsKey(l), was = a.Taken.Contains(l);
                    if (held != was) Add($"{l} {(held ? "세력권 편입" : "세력권 상실")}", held);
                }
                foreach (var c in G.Patrons) if (c.Value > (a.Patrons.TryGetValue(c.Key, out var had) ? had : 0)) Add($"{Finale.Allies[c.Key].Name} 유력자 {Of("patron", c.Value)}명", true);
                int shops = G.Businesses.Count - a.Shops; if (shops != 0) Add($"사업장 {Signed(shops)}", shops > 0);
            }
            if (!Lord && Me.Rank != a.Rank) Add($"신분 {Posts[a.Rank].Name}에서 {Ro(Posts[Me.Rank].Name)}", Me.Rank > a.Rank);
            if (G.Policy != null && G.Policy != a.Policy) Add($"방침 채택으로 {Data.Work.Categories[G.Policy.Category]} 임무 성공률 +10%", true);
            if (G.Duty != null && G.Duty == a.Duty && G.Duty.Got > a.Got) Add($"맡은 임무 {Shown(G.Duty.Kind, G.Duty.Got)}/{Shown(G.Duty.Kind, G.Duty.Need)}{(G.Duty.Got >= G.Duty.Need ? " 달성" : "")}", true);
            foreach (var r in G.Rich) if (r.Value == 1 && !(a.Rich.TryGetValue(r.Key, out var old) && old > 0)) Add($"{Data.Economy.Rich[r.Key].Job} {Data.Economy.Rich[r.Key].Name}의 재산 파악", true);
            People(a, Add);
            return L;
        }

        /// <summary>사람에게 생긴 변화. 같은 변화가 셋을 넘으면 한데 묶는다.</summary>
        void People(Snap a, Action<string, bool> add)
        {
            var all = new List<(string who, string what, bool good, string now)>();
            foreach (var x in G.Men)
            {
                if (x.Key == G_Hero || !a.Men.TryGetValue(x.Key, out var w)) continue;
                var m = x.Value; void P(string t, bool good, string now = "") => all.Add((Name(x.Key), t, good, now));
                bool ours = m.Status == Status.In || w.Status == Status.In || (HasFaction && m.Faction == G.FactionId);
                if (m.Status != w.Status)
                {
                    if (m.Status == Status.In) { P("합류", true); continue; }
                    if (m.Status == Status.Dead) { P("전사", false); continue; }
                    if (w.Status == Status.Hidden && m.Status == Status.Found) { P("거처 파악", true); continue; }
                    if (w.Status == Status.In) { P("떠남", false); continue; }
                }
                if (ours && m.Jail > 0 && w.Jail == 0) P($"체포, {m.Jail}턴 안에 구출해야 함", false);
                if (ours && m.Jail == 0 && w.Jail > 0) P("구출", true);
                if (ours && m.Hurt > w.Hurt) P($"{m.Hurt}턴 동안 움직이지 못함", false);
                if (m.Trust != w.Trust && Around(m)) P($"{TrustName(x.Key)} {Signed(m.Trust - w.Trust)}", m.Trust > w.Trust, $" ({Of("trust", m.Trust)})");
                if (m.Will > w.Will && m.Status == Status.Found) P($"다음 권유 성공률 +{m.Will - w.Will}%", true);
                if (m.Rank > w.Rank) P($"{Data.Rules.Ranks[m.Rank].Name} 진급", true);
                if (Lord && m.Merit > w.Merit && m.Status == Status.In) P($"공적 +{m.Merit - w.Merit}", true);
                if (ours) for (int n = 0; n < 5; n++) if (m.Stats[n] > w.Stats[n]) P($"{Data.Rules.Stats[n]} +{m.Stats[n] - w.Stats[n]}", true, $" ({Of("stat", m.Stats[n])})");
            }
            foreach (var g in all.GroupBy(p => (p.what, p.good))) add($"{(g.Count() > 3 ? $"동지 {g.Count()}명" : string.Join("·", g.Select(p => p.who)))} {g.Key.what}{(g.Count() == 1 ? g.First().now : "")}", g.Key.good);
        }

        /// <summary>소득과 손실을 한 줄로 적는다.</summary>
        static string Sum(List<(string text, bool good)> L)
        {
            if (L.Count == 0) return $"<color={Muted}>소득도 손실도 없다.</color>";
            string Part(string head, bool good) { var z = L.Where(x => x.good == good).Select(x => x.text).ToList(); return z.Count == 0 ? "" : $"{head}: {string.Join(", ", z)}"; }
            string up = Part("소득", true), dn = Part("손실", false);
            return ((up != "" ? Up(up) : "") + (dn != "" ? Dn(dn) : "")).TrimEnd();
        }
        string Sum(Snap a) => Sum(Changes(a));

        /// <summary>창 안에 두 줄로 적는 소득과 손실</summary>
        Block SumBlock(Snap a)
        {
            var L = Changes(a); string Part(bool good) { var z = L.Where(x => x.good == good).Select(x => x.text).ToList(); return z.Count == 0 ? $"<color={Muted}>없음</color>" : (good ? Up(string.Join(", ", z)) : Dn(string.Join(", ", z))).TrimEnd(); }
            return Block.Ledger(new List<(string, string)> { ("소득", Part(true)), ("손실", Part(false)) });
        }

        /// <summary>한 일을 소득, 손실과 함께 기록한다. toast가 있으면 화면에도 알린다.</summary>
        void Done(Snap a, string text, string tone = "", string toast = null)
        {
            var s = Sum(a); Note($"{text} {s}", tone);
            if (toast != null) View.Toast($"{toast}\n{s}");
        }

        /// <summary>성패가 갈리는 일의 결과를 창으로 알린다.</summary>
        async Task Verdict(Snap a, bool ok, string title, string text)
        {
            Note($"{title}: {(ok ? "성공" : "실패")}. {text} {Sum(a)}", ok ? "good" : "bad"); Fx(ok ? "good" : "bad"); View.Render();
            await Tell(ok ? "성공" : "실패", title, "확인했다", null, text, "", SumBlock(a));
        }

        /// <summary>임무 보고를 마무리한다. paid는 나설 때 미리 치른 비용이다.</summary>
        void Close(TaskReport r, Snap a, int paid = 0)
        {
            var L = Changes(a); if (paid > 0) L.Add(($"{(HasFaction ? "군자금" : "소지금")} -{paid} (미리 치른 비용)", false));
            r.Result = Sum(L);
            Note($"{r.Title} {(r.Ok ? "성공" : "실패")}: {r.Text}{(r.BadText != null ? " " + r.BadText : "")} {r.Result}", r.BadText != null ? "bad" : r.Ok ? "good" : "");
        }
    }
}
