using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 단체의 자리. 본부를 따로 두지 않는다. 대표가 이끄는 우리 단체는 세력권의 고을이 모두 같은 자격을 가지고, 대표는 어디든 다닌다.
    /// 다른 단체와, 우리가 대원으로 몸담은 단체는 대표가 머무는 고을 하나(G.Hq)에서 만난다.
    /// 고을의 주인(G.Owner)은 일본군과 중국 세력, 러시아의 새 정부뿐이며, 우리가 일본군을 몰아낸 고을은 G.Taken에 남아 우리 세력권이 된다.
    /// </summary>
    public sealed partial class GameSession
    {
        // ── 단체가 있는 곳 ──
        /// <summary>그 단체의 대표가 머무는 고을. 아직 없으면 빈 글자</summary>
        public string SeatOf(string f) => Lord && HasFaction && f == G.FactionId ? OurSeat : G.Hq.TryGetValue(f, out var l) ? l : "";
        /// <summary>우리가 이끄는 단체면 대표에게서 가장 가까운 세력권 고을, 대원이면 단체의 대표가 머무는 고을. 없으면 빈 글자</summary>
        public string OurSeat => !HasFaction ? "" : Lord ? Nearest(G.Location) : SeatOf(G.FactionId);
        /// <summary>그곳이 세력권이면 그곳, 아니면 가장 가까운 세력권 고을. 세력권이 없으면 빈 글자</summary>
        string Nearest(string l) { if (string.IsNullOrEmpty(l)) l = G.Location; return Freed(l) ? l : Lands().OrderBy(x => Hops(l, x)).FirstOrDefault() ?? ""; }
        /// <summary>단체의 일을 그 자리에서 볼 수 있는가. 대표에게는 세력권의 모든 고을, 대원에게는 대표가 머무는 고을이다.</summary>
        public bool MineAt(string l) => HasFaction && (Lord ? Freed(l) : OurSeat == l);
        /// <summary>책임자를 앉히고 돌볼 수 있는 우리 고을들</summary>
        public List<string> Homes() => StoreKeys().Where(k => k != "").ToList();

        /// <summary>대표가 된 사람의 단체와 옛 저장의 본부를 세력권의 고을로 바꾼다. 지니고 있던 것은 그 고을의 창고에 푼다.</summary>
        void Plant()
        {
            if (!Lord || !HasFaction || !G.Hq.TryGetValue(G.FactionId, out var l)) return;
            G.Hq.Remove(G.FactionId); if (l == "" || Risky(l)) return;
            if (!G.Taken.ContainsKey(l)) G.Taken[l] = G.Turn; G.Garrison[l] = 0;
            if (G.Stores.TryGetValue("", out var bag)) { G.Stores.Remove(""); Pour(bag, G.StoreAt(l)); }
        }

        /// <summary>그곳에 대표가 머무는 다른 독립군 단체. 한 고을에 여럿이 머물 수도 있다.</summary>
        public List<string> OrgsAt(string l) => Data.KoreanFactions.Where(f => f != G.FactionId && Alive(f) && SeatOf(f) == l).ToList();
        /// <summary>지도에 꽂을 깃발. 우리 고을, 다른 단체가 머무는 곳, 고을의 주인 차례다.</summary>
        public string FlagAt(string l) => Held(l) ? G.FactionId : OrgsAt(l).FirstOrDefault() ?? Own(l);
        /// <summary>단체를 지키는 병력. 우리는 그 고을에 머무는 대원이 지킨다.</summary>
        public int GuardsOf(string f) => f != "" && f == G.FactionId ? Math.Min(24, Round(StoreOf(OurSeat).Members / 3.0)) : G.Guards.TryGetValue(f, out var v) ? v : 0;
        /// <summary>우리 세력권에 넣은 고을인가. 일본군을 몰아냈거나, 빈 고을을 편입했거나, 통합한 단체가 머물던 곳이다.</summary>
        public bool Freed(string l) => HasFaction && G.Taken.ContainsKey(l) && !Risky(l);
        /// <summary>우리 단체의 이름이 걸리는 고을인가. 세력권과, 대원일 때 대표가 머무는 고을이다.</summary>
        public bool Held(string l) => MineAt(l) || Freed(l);
        /// <summary>주인도, 머무는 단체도 없어 세력권에 넣을 수 있는 고을인가</summary>
        public bool Vacant(string l) => HasFaction && Own(l) == "" && !Held(l) && OrgsAt(l).Count == 0;
        /// <summary>세력권에 넣은 고을들. 되찾은 차례다.</summary>
        public List<string> Lands() => G.Taken.OrderBy(t => t.Value).Select(t => t.Key).Where(Freed).ToList();
        /// <summary>그곳을 지키는 병력. 우리 고을은 그곳에 머무는 대원이, 나머지는 그곳의 경비나 수비대가 지킨다.</summary>
        public int GuardAt(string l) => Held(l) ? Math.Min(24, Round(StoreOf(l).Members / 3.0)) : OrgsAt(l) is var o && o.Count > 0 ? GuardsOf(o[0]) : G.Garrison[l];

        /// <summary>단체의 대표가 다른 고을로 옮겨 간다. 그곳에 있던 사람과 창고의 것, 기반, 책임자가 함께 간다. 사업은 그 고을에 남는다.</summary>
        void Carry(string f, string to, double keep = .8)
        {
            if (Lord && f == G.FactionId) { Relocate(G.Seat, to); return; }
            var from = SeatOf(f); if (from == to) return; G.Hq[f] = to; if (!G.Guards.ContainsKey(f)) G.Guards[f] = 0;
            if (from == "") return;
            if (f == G.FactionId) Pour(G.StoreAt(from), G.StoreAt(to));
            G.Base[to] = Math.Max(G.Base[to], Round(G.Base[from] * keep));
            foreach (var m in G.Men.Values) if ((m.Status == Status.In || m.Status == Status.Npc) && m.Location == from && m.Faction == f && m.Jail == 0 && m.Post != "biz") m.Location = to;
            if (f == G.FactionId && G.Chiefs.TryGetValue(from, out var c)) { G.Chiefs.Remove(from); G.Chiefs[to] = c; }
        }

        /// <summary>세력권의 한 고을에서 다른 고을로 사람과 창고의 것을 모두 옮긴다. 떠난 고을은 세력권에서 빠진다.</summary>
        void Relocate(string from, string to)
        {
            if (from == to || !Freed(from)) return; G.Taken.Remove(from); G.Taken[to] = G.Turn; Pour(G.StoreAt(from), G.StoreAt(to)); G.Base[to] = Math.Max(G.Base[to], G.Base[from]);
            foreach (var m in G.Men.Values) if (m.Status == Status.In && m.Location == from && m.Jail == 0 && m.Post != "biz") m.Location = to;
            if (G.Chiefs.TryGetValue(from, out var c)) { G.Chiefs.Remove(from); G.Chiefs[to] = c; }
        }

        /// <summary>쫓겨난 사람들이 갈 만한 가까운 안전한 고을. 비어 있는 곳이 먼저다.</summary>
        string Refuge(string from) => Where.Where(l => l != from && !Risky(l) && Region(l) != "국내" && Pl(l).Zone == Pl(from).Zone).OrderBy(l => OrgsAt(l).Count > 0 || Held(l) ? 1 : 0).ThenBy(l => Hops(l, from)).First();

        /// <summary>
        /// 세력권의 고을을 잃는다. 대표가 그곳에 있으면 창고의 것을 챙겨 물러나고, 없으면 대원의 6할만 가까운 세력권 고을로 물러나며 돈과 말, 기관총은 빼앗긴다.
        /// 남은 세력권이 없으면 대표가 지니고 다닌다.
        /// </summary>
        void Lose(string l)
        {
            if (!G.Taken.Remove(l) || !HasFaction || (!Lord && MineAt(l))) return;
            bool here = Lord && Bound == "" && G.Location == l; var to = Lord ? Nearest(l) : OurSeat; var flee = to != "" ? to : Refuge(l);
            if (G.Stores.TryGetValue(l, out var x) && x.Stocked)
            {
                int men = here ? x.Members : Round(x.Members * .6); bool any = x.Funds + x.Members + x.Horses + x.Mg > 0;
                Pour(here ? x : Draw(x, 0, men, 0, 0), G.StoreAt(to)); x.Empty();
                if (any) Note(here ? $"{l}의 창고를 챙겨 {Ro(flee)} 물러났다." : $"{l}의 창고를 빼앗겼다.{(men > 0 ? $" 남은 대원 {men * 10}명은 {Ro(flee)} 물러났다." : "")}", "bad");
            }
            if (G.Chiefs.TryGetValue(l, out var c)) { G.Chiefs.Remove(l); Man(c).Post = ""; }
            foreach (var m in G.Men.Values) if (m.Status == Status.In && m.Location == l && m.Jail == 0 && m.Post != "biz") m.Location = flee;
            if (here) Go(flee);
        }

        /// <summary>우리가 대원으로 몸담은 단체나 다른 단체가 쫓겨나 가까운 안전한 고을로 옮긴다. 옮긴 곳을 돌려준다.</summary>
        string Evict(string f)
        {
            var from = SeatOf(f); bool ours = f == G.FactionId, here = ours && G.Location == from;
            var to = Where.Where(l => l != from && !Risky(l) && Region(l) != "국내" && Pl(l).Zone == Pl(from).Zone).OrderBy(l => OrgsAt(l).Count > 0 || (ours ? MineAt(l) : Held(l)) ? 1 : 0).ThenBy(l => Hops(l, from)).First();
            Carry(f, to, .55); G.Guards[f] = Math.Max(3, GuardsOf(f) / 3); if (here) Go(to);
            return to;
        }

        /// <summary>일본군이 고을을 차지한다. 그곳의 단체는 모두 떠나고 우리 사업장은 문을 닫는다.</summary>
        void Overrun(string l, string by, int troops)
        {
            var orgs = Data.KoreanFactions.Append("me").Where(f => !(Lord && f == G.FactionId) && SeatOf(f) == l).ToList(); bool mine = Held(l); Lose(l);
            G.Owner[l] = by; G.Garrison[l] = troops; G.Taken.Remove(l); G.Missions.Remove(l);
            foreach (var f in orgs) Evict(f); G.Base[l] = Round(G.Base[l] * .55);
            foreach (var x in G.Tasks.Where(x => x.Location == l && x.Kind != "move")) foreach (var i in x.Who) Man(i).Task = 0;
            G.Tasks.RemoveAll(x => x.Location == l && x.Kind != "move");
            foreach (var b in G.Businesses.Where(b => b.Location == l && b.Manager != "")) { Man(b.Manager).Post = ""; if (mine) Man(b.Manager).Location = OurSeat != "" ? OurSeat : G.Location; }
            G.Businesses.RemoveAll(b => b.Location == l);
            if (G.Location == l && !HasFaction) Go(Pl(l).Adjacent.OrderBy(Risky).First());
        }

        /// <summary>합쳐진 단체의 경비 절반을 데려온다. 우리와 합치면 그 고을의 창고에 들어오고, 머물던 고을은 우리 세력권이 된다.</summary>
        void Fold(string f, string into)
        {
            if (!(Lord && into == G.FactionId) && SeatOf(into) == "" && SeatOf(f) != "") G.Hq[into] = SeatOf(f);
            var seat = SeatOf(f); int half = GuardsOf(f) / 2; if (into != G.FactionId) G.Guards[into] = GuardsOf(into) + half; G.Hq.Remove(f); G.Guards.Remove(f);
            if (into == G.FactionId && seat != "" && !Risky(seat) && !G.Taken.ContainsKey(seat)) G.Taken[seat] = G.Turn;
            if (into == G.FactionId) Welcome(f, seat, new Effects { ["members"] = half });
        }

        /// <summary>합쳐진 단체의 것을 그 단체가 머물던 고을의 창고에 넣는다.</summary>
        void Welcome(string f, string seat, Effects e)
        {
            using var here = At(seat); var r = G.Factions[f];
            if (G.Members == 0) { G.Arms = Math.Max(G.Arms, r.Arms); G.Drill = Math.Max(G.Drill, r.Drill); }
            Apply(e, true);
        }

        /// <summary>지키던 고을에서 손을 뗀다. 본디 일본군이 있던 곳에는 다시 일본군이 들어온다.</summary>
        void LetGo() { foreach (var l in G.Taken.Keys.ToList()) if (Own(l) == "") { if (Region(l) == "국내") G.Owner[l] = "joseon"; else if (RulerOf(l) is var who && who != "" && Data.Factions[who].Side == "C") G.Owner[l] = who; G.Garrison[l] = Safe(l) ? Pl(l).Garrison : Math.Max(4, Pl(l).Garrison / 2); } G.Taken.Clear(); }

        // ── 고을마다 다른 기능 ──
        /// <summary>외국의 치외법권이 미치는 조계인가</summary>
        public bool Concession(string l) => Pl(l).Realm == "조계" && !Fallen(l);

        /// <summary>대원을 모집할 수 없는 까닭. 모집할 수 있으면 빈 글자</summary>
        public string NoRecruit(string l) => Concession(l) ? "조계에서는 병력을 모집할 수 없다" : Risky(l) ? "일본군 세력권에서는 병력을 모집할 수 없다" : "";

        /// <summary>그 고을에서 되고 안 되는 일. good이면 이로운 점이다.</summary>
        public List<(string text, bool good)> Features(string l)
        {
            var L = new List<(string text, bool good)>(); var p = Pl(l); void Add(bool when, string t, bool good) { if (when) L.Add((t, good)); }
            Add(Freed(l), "우리 세력권", true); Add(Vacant(l), "세력권에 넣을 수 있음", true); Add(Safe(l), Concession(l) ? "추격을 받지 않음" : "추격대가 들어오지 못함", true); Add(NoRecruit(l) != "", "대원 모집 불가", false);
            Add(Risky(l) && p.Heat > 0, "들어설 때 경계도 증가", false);
            Add(Risky(l) || (Safe(l) && Region(l) != "미주"), "부대 훈련 불가", false);
            Add(p.Recruit > 0 && NoRecruit(l) == "", $"대원 모집 +{p.Recruit * 10}명", true); Add(p.Train > 0 && !Safe(l) && !Risky(l), "훈련 효과가 큼", true); Add(p.Fund >= 6, "모금이 잘되는 곳", true);
            Add(p.Arms > 0, "무기를 싸게 구함", true); Add(p.Intel > 0, "정보가 많음", true); Add(OnAir(l), "라디오 방송국", true);
            return L;
        }
        public string FeatureText(string l) => string.Concat(Features(l).Select(f => f.good ? Up(f.text) : Dn(f.text))).TrimEnd();
    }
}
