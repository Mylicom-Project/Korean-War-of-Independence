using System;
using System.Collections.Generic;
using System.Linq;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>수송 명령서. 화면은 이 객체를 고치고, 규칙은 Ship으로 보낸다. 병력과 군마는 1이 열이다.</summary>
    public sealed class HaulPlan { public string From = "", To = ""; public int Funds, Members, Horses, Mg; public bool Empty => Funds + Members + Horses + Mg <= 0; }

    /// <summary>
    /// 고을마다 따로 쌓이고 쓰이는 자원. 세력권의 고을에는 저마다 창고가 있고, 그 밖의 고을에서 하는 일은 가장 가까운 세력권 고을의 창고로 셈한다.
    /// 정보와 제자는 얻은 고을에 그대로 남는다. 명성과 경계도만 주인공을 따라다닌다.
    /// G.Funds나 G.Members는 지금 일이 벌어지는 고을의 창고다. 주인공이 없는 고을의 일은 using (At(고을)) 안에서 셈한다.
    /// </summary>
    public sealed partial class GameSession
    {
        readonly struct Spot : IDisposable
        {
            readonly GameState g; readonly string was;
            public Spot(GameState state, string l) { g = state; was = g.At; g.At = string.IsNullOrEmpty(l) ? null : l; }
            public void Dispose() { g.At = was; }
        }
        /// <summary>그 고을의 창고로 셈한다. 빈 글자면 주인공이 있는 고을이다.</summary>
        Spot At(string l) => new Spot(G, l);
        string Here_ => G.At ?? G.Location;

        /// <summary>규칙과 저장을 잇는다. 판을 새로 차리거나 읽은 뒤에 부른다.</summary>
        void Link() => G.Route = org => org ? StoreKey(Here_) : Here_;

        /// <summary>그 고을의 일을 셈하는 창고. 아직 세력권이 없으면 대표가 지니고 다니는 것(빈 글자)이다.</summary>
        public string StoreKey(string l)
        {
            var seat = Lord && HasFaction ? Nearest(l) : OurSeat; if (seat == "") return "";
            if (G.Stores.TryGetValue("", out var bag)) { G.Stores.Remove(""); Pour(bag, G.StoreAt(seat)); } // 세력권이 생기면 지니고 다니던 것을 푼다
            return Held(l) ? l : seat;
        }
        public Store StoreOf(string l) => G.StoreAt(StoreKey(l));
        public int FundsAt(string l) => StoreOf(l).Funds;
        public int IntelAt(string l) => G.StoreAt(l).Intel;
        /// <summary>창고가 있는 고을. 대표가 있는 곳에서 가까운 세력권이 먼저다.</summary>
        public List<string> StoreKeys() => !HasFaction ? new List<string>() : OurSeat == "" ? new List<string> { "" } : new[] { OurSeat }.Concat(Lands().Where(l => l != OurSeat)).ToList();
        IEnumerable<Store> AllStores => G.Stores.Values.Concat(G.Convoys.Select(c => c.Load));
        /// <summary>모든 고을과 길 위의 것을 더한 수</summary>
        public int Troops => AllStores.Sum(x => x.Members);
        public int AllFunds => AllStores.Sum(x => x.Funds);
        int Total(string k) => AllStores.Sum(x => x.Get(k));

        static int Blend(int a, int na, int b, int nb) => Round((a * (double)na + b * (double)nb) / (na + nb));

        /// <summary>한 창고의 것을 다른 창고에 모두 옮긴다. 사기와 훈련도, 무장은 병력을 따라가며 섞인다.</summary>
        static void Pour(Store from, Store to)
        {
            if (from == to) return; int a = to.Members, b = from.Members;
            if (a == 0) { to.Morale = from.Morale; to.Drill = Math.Max(to.Drill, from.Drill); to.Arms = Math.Max(to.Arms, from.Arms); }
            else if (b > 0) { to.Morale = Blend(to.Morale, a, from.Morale, b); to.Drill = Blend(to.Drill, a, from.Drill, b); to.Arms = Blend(to.Arms, a, from.Arms, b); }
            to.Funds = Clamp(to.Funds + from.Funds, 0, 9999); to.Members += b; to.Horses += from.Horses; to.Mg += from.Mg; from.Empty();
        }

        /// <summary>창고에서 덜어 낸 짐. 병력이 모두 떠난 고을에는 무장과 훈련도가 남지 않는다.</summary>
        static Store Draw(Store from, int funds, int members, int horses, int mg)
        {
            var x = new Store { Funds = Clamp(funds, 0, from.Funds), Members = Clamp(members, 0, from.Members), Horses = Clamp(horses, 0, from.Horses), Mg = Clamp(mg, 0, from.Mg), Morale = from.Morale };
            if (x.Members > 0) { x.Arms = from.Arms; x.Drill = from.Drill; }
            from.Funds -= x.Funds; from.Members -= x.Members; from.Horses -= x.Horses; from.Mg -= x.Mg; if (x.Members > 0 && from.Members == 0) from.Rest();
            return x;
        }

        /// <summary>창고가 없어진 고을에 남은 것을 옮긴다.</summary>
        void Gather() { if (!HasFaction) return; var keys = StoreKeys(); foreach (var k in G.Stores.Where(x => x.Value.Stocked && !keys.Contains(x.Key)).Select(x => x.Key).ToList()) Pour(G.StoreAt(k), G.StoreAt(keys[0])); }

        // ── 수송 ──
        public static string StoreName(string key) => key == "" ? "대표의 짐" : key;
        public int HaulDays(string from, string to) => Math.Max(1, (int)Math.Ceiling(Hops(from, to) / 3.0));
        public List<string> HaulFrom() => StoreKeys().Where(k => G.StoreAt(k) is var x && x.Funds + x.Members + x.Horses + x.Mg > 0).ToList();
        /// <summary>보낼 곳과 짐을 처음 정해 준다. 지금 있는 고을에서 가장 가까운 고을로 보낸다.</summary>
        public HaulPlan NewHaul()
        {
            var at = StoreKey(G.Location); var from = HaulFrom().Contains(at) ? at : HaulFrom().FirstOrDefault() ?? "";
            return new HaulPlan { From = from, To = StoreKeys().Where(k => k != from).OrderBy(k => Hops(from, k)).FirstOrDefault() ?? "" };
        }

        /// <summary>짐을 떠나보낸다. 다음 턴부터 거리에 따라 닿는다.</summary>
        public bool Ship(HaulPlan p)
        {
            var keys = StoreKeys(); if (p == null || p.Empty || p.From == p.To || !keys.Contains(p.From) || !keys.Contains(p.To) || p.From == "") return false;
            var x = Draw(G.StoreAt(p.From), p.Funds, p.Members, p.Horses, p.Mg); if (x.Funds + x.Members + x.Horses + x.Mg <= 0) return false;
            int n = HaulDays(p.From, p.To); G.Convoys.Add(new Convoy { From = p.From, To = p.To, Left = n, Load = x });
            var t = $"{p.From}에서 {Ro(p.To)} {LoadText(x)} 보냈다. {n}턴 뒤에 닿는다."; Note(t); View.Toast(t); Fx("stamp"); return true;
        }
        public static string LoadText(Store x)
        {
            var t = string.Join(", ", new[] { (x.Funds, $"군자금 {x.Funds}"), (x.Members, $"대원 {x.Members * 10}명"), (x.Horses, $"군마 {x.Horses * 10}필"), (x.Mg, $"기관총 {x.Mg}정") }.Where(z => z.Item1 > 0).Select(z => z.Item2));
            return Josa(t, "을", "를");
        }

        /// <summary>길 위의 짐이 한 턴 나아간다. 그사이 고을을 잃었으면 가까운 세력권 고을로 간다.</summary>
        void Haul(List<string> news)
        {
            foreach (var c in G.Convoys.ToList())
            {
                if (--c.Left > 0) continue; G.Convoys.Remove(c);
                var t = $"{c.From}에서 보낸 {LoadText(c.Load)} {StoreKey(c.To)}에서 받았다."; Pour(c.Load, StoreOf(c.To)); Note(t, "good"); news.Add(t);
            }
        }
    }
}
