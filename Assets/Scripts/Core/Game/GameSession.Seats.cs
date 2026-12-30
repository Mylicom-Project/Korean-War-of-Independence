using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 단체의 본부. 단체는 땅을 다스리지 않고, 필요에 따라 본부를 옮겨 다닌다.
    /// 고을의 주인(G.Owner)은 일본군과 중국 세력, 러시아의 새 정부뿐이며, 우리가 일본군을 몰아낸 고을은 G.Taken에 남아 우리 세력권이 된다.
    /// </summary>
    public sealed partial class GameSession
    {
        // ── 본부 ──
        /// <summary>그 단체의 본부가 있는 고을. 아직 없으면 빈 글자</summary>
        public string SeatOf(string f) => G.Hq.TryGetValue(f, out var l) ? l : "";
        /// <summary>우리 본부가 있는 고을</summary>
        public string OurSeat => HasFaction ? SeatOf(G.FactionId) : "";
        public bool MineAt(string l) => HasFaction && OurSeat == l;
        /// <summary>그곳에 본부를 둔 다른 독립군 단체. 한 고을에 여럿이 머물 수도 있다.</summary>
        public List<string> OrgsAt(string l) => Data.KoreanFactions.Where(f => f != G.FactionId && Alive(f) && SeatOf(f) == l).ToList();
        /// <summary>지도에 꽂을 깃발. 우리 본부와 세력권, 다른 단체의 본부, 고을의 주인 차례다.</summary>
        public string FlagAt(string l) => Held(l) ? G.FactionId : OrgsAt(l).FirstOrDefault() ?? Own(l);
        /// <summary>본부를 지키는 병력. 우리는 따로 경비를 떼어 두지 않고 본대가 지키므로 대원 수를 따른다.</summary>
        public int GuardsOf(string f) => f != "" && f == G.FactionId ? Math.Min(24, Round(G.Members / 3.0)) : G.Guards.TryGetValue(f, out var v) ? v : 0;
        /// <summary>우리 세력권에 넣은 고을인가. 일본군을 몰아냈거나, 빈 고을을 편입했거나, 통합한 단체가 머물던 곳이다.</summary>
        public bool Freed(string l) => HasFaction && G.Taken.ContainsKey(l) && !Risky(l);
        /// <summary>우리 단체의 이름이 걸리는 고을인가. 본부와 세력권이다.</summary>
        public bool Held(string l) => MineAt(l) || Freed(l);
        /// <summary>주인도, 본부를 둔 단체도 없어 세력권에 넣을 수 있는 고을인가</summary>
        public bool Vacant(string l) => HasFaction && Own(l) == "" && !Held(l) && OrgsAt(l).Count == 0;
        /// <summary>세력권에 넣은 고을들. 되찾은 차례다.</summary>
        public List<string> Lands() => G.Taken.OrderBy(t => t.Value).Select(t => t.Key).Where(Freed).ToList();
        /// <summary>그곳을 지키는 병력. 우리 본부와 되찾은 고을은 본대가, 나머지는 그곳의 경비나 수비대가 지킨다.</summary>
        public int GuardAt(string l) => MineAt(l) ? GuardsOf(G.FactionId) : Freed(l) ? GuardsOf(G.FactionId) / 2 : OrgsAt(l) is var o && o.Count > 0 ? GuardsOf(o[0]) : G.Garrison[l];

        public const int MoveCost = 30, MoveRest = 6;
        /// <summary>본부를 이곳에 둘 수 없는 까닭. 둘 수 있으면 빈 글자</summary>
        string NoSeat(string l) => MineAt(l) ? "이미 우리 본부가 있다" : Risky(l) ? "일본군 세력권에는 본부를 둘 수 없다" : SideOf(l) == "C" && Rel(Own(l)) < 30 ? $"{Josa(Fac(Own(l)).Short, "과", "와")} 관계 30이 필요하다" : "";
        int MoveWait => OurSeat == "" || G.Moved == 0 ? 0 : Math.Max(0, G.Moved + MoveRest - G.Turn);

        /// <summary>본부를 옮긴다. 그곳에 있던 사람과 기반, 책임자가 함께 간다. 사업은 그 고을에 남는다.</summary>
        void Carry(string f, string to, double keep = .8)
        {
            var from = SeatOf(f); if (from == to) return; G.Hq[f] = to; if (!G.Guards.ContainsKey(f)) G.Guards[f] = 0;
            if (from == "") return;
            G.Base[to] = Math.Max(G.Base[to], Round(G.Base[from] * keep));
            foreach (var m in G.Men.Values) if ((m.Status == Status.In || m.Status == Status.Npc) && m.Location == from && m.Faction == f && m.Jail == 0 && m.Post != "biz") m.Location = to;
            if (f == G.FactionId && G.Chiefs.TryGetValue(from, out var c)) { G.Chiefs.Remove(from); G.Chiefs[to] = c; }
        }

        /// <summary>쫓겨난 단체가 가까운 안전한 고을로 본부를 옮긴다. 옮긴 곳을 돌려준다.</summary>
        string Evict(string f)
        {
            var from = SeatOf(f); bool ours = f == G.FactionId, here = ours && G.Location == from;
            var to = Where.Where(l => l != from && !Risky(l) && Region(l) != "국내" && Pl(l).Zone == Pl(from).Zone).OrderBy(l => OrgsAt(l).Count > 0 || (ours ? MineAt(l) : Held(l)) ? 1 : 0).ThenBy(l => Hops(l, from)).First();
            Carry(f, to, .55); G.Guards[f] = Math.Max(3, GuardsOf(f) / 3); if (ours) G.Moved = 0; if (here) Go(to);
            return to;
        }

        /// <summary>일본군이 고을을 차지한다. 그곳의 단체는 모두 떠나고 우리 사업장은 문을 닫는다.</summary>
        void Overrun(string l, string by, int troops)
        {
            var orgs = Data.KoreanFactions.Append("me").Where(f => SeatOf(f) == l).ToList(); bool mine = MineAt(l);
            G.Owner[l] = by; G.Garrison[l] = troops; G.Taken.Remove(l); G.Missions.Remove(l);
            foreach (var f in orgs) Evict(f); G.Base[l] = Round(G.Base[l] * .55);
            foreach (var x in G.Tasks.Where(x => x.Location == l && x.Kind != "move")) foreach (var i in x.Who) Man(i).Task = 0;
            G.Tasks.RemoveAll(x => x.Location == l && x.Kind != "move");
            foreach (var b in G.Businesses.Where(b => b.Location == l && b.Manager != "")) { Man(b.Manager).Post = ""; if (mine) Man(b.Manager).Location = OurSeat; }
            G.Businesses.RemoveAll(b => b.Location == l);
            if (G.Location == l && !HasFaction) Go(Pl(l).Adjacent.OrderBy(Risky).First());
        }

        /// <summary>합쳐진 단체의 본부를 닫고, 경비 절반을 데려온다. 우리와 합치면 본대에 들어오고, 머물던 고을은 우리 세력권이 된다.</summary>
        void Fold(string f, string into)
        {
            if (SeatOf(into) == "" && SeatOf(f) != "") G.Hq[into] = SeatOf(f);
            var seat = SeatOf(f); int half = GuardsOf(f) / 2; if (into == G.FactionId) G.Members += half; else G.Guards[into] = GuardsOf(into) + half; G.Hq.Remove(f); G.Guards.Remove(f);
            if (into == G.FactionId && seat != "" && !Risky(seat) && !G.Taken.ContainsKey(seat)) G.Taken[seat] = G.Turn;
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
            Add(Risky(l), "본부를 둘 수 없음", false); Add(Risky(l) && p.Heat > 0, "들어설 때 경계도 증가", false);
            Add(Risky(l) || (Safe(l) && Region(l) != "미주"), "부대 훈련 불가", false);
            Add(p.Recruit > 0 && NoRecruit(l) == "", $"대원 모집 +{p.Recruit * 10}명", true); Add(p.Train > 0 && !Safe(l) && !Risky(l), "훈련 효과가 큼", true); Add(p.Fund >= 6, "모금이 잘되는 곳", true);
            Add(p.Arms > 0, "무기를 싸게 구함", true); Add(p.Intel > 0, "정보가 많음", true); Add(OnAir(l), "라디오 방송국", true);
            return L;
        }
        public string FeatureText(string l) => string.Concat(Features(l).Select(f => f.good ? Up(f.text) : Dn(f.text))).TrimEnd();
    }
}
