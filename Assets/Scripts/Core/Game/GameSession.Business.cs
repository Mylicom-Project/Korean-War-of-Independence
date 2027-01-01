using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>직접 하는 사업과 고을 책임자</summary>
    public sealed partial class GameSession
    {
        /// <summary>그 고을에서 하는 사업. 고을마다 정해진 업종 하나만 꾸릴 수 있다. 없으면 null</summary>
        public Business BusinessAt(string loc) => G.Businesses.Find(b => b.Location == loc);
        public int BusinessCost(string k, int level = 0) => Round(Data.Economy.Business[k].Cost * (level > 0 ? .75 * level : 1));
        /// <summary>그 고을의 사업을 열거나 한 단계 키우는 비용</summary>
        int BizCost(string loc) => BusinessCost(Pl(loc).Trade, BusinessAt(loc)?.Level ?? 0);

        /// <param name="average">true면 흔들림을 뺀 예상 수입</param>
        public int BusinessIncome(Business b, bool average)
        {
            if (b.Shut > 0) return 0;
            var z = Data.Economy.Business[b.Kind]; double k = .5;
            if (b.Manager != "")
            {
                k = .55 + Man(b.Manager).Stats[z.Stat] / 130.0;
                foreach (var t in Def(b.Manager).Traits)
                    k += t == "회계" ? .3 : t == "장사" ? (b.Kind == "trade" || b.Kind == "mill" ? .3 : 0) : t == "농사" ? (b.Kind == "farm" || b.Kind == "mill" ? .4 : 0) : t == "의술" ? (b.Kind == "clinic" ? .4 : 0) : 0;
            }
            int harvest = b.Kind == "farm" && Month(G.Turn) >= 9 && Month(G.Turn) <= 10 ? 5 : 1;
            return Round(z.Income * k * (1 + .6 * (b.Level - 1)) * harvest * (Region(b.Location) == "중국" && Perk("trade") ? 1.2 : 1) * (average ? 1 : 1 + (R.Next() * 2 - 1) * z.Swing * (b.Kind == "trade" ? 1.15 : 1)));
        }

        public int BusinessRisk(Business b) => Round(Data.Economy.Business[b.Kind].Risk * (.4 + G.Heat / 45.0) * (Risky(b.Location) ? 1.6 : Safe(b.Location) ? .4 : 1) * (G.Hunters.Contains(b.Location) ? 2.5 : 1) * (G.Chiefs.ContainsKey(b.Location) ? .65 : 1) * (b.Manager != "" ? 1.15 - Man(b.Manager).Stats[2] / 160.0 : 1.4));

        public bool OpenBusiness(string loc, bool acting = false)
        {
            using var here = At(loc); string k = Pl(loc).Trade; int c = BusinessCost(k);
            if ((Locked && !acting) || !May("biz") || G.Funds < c || BusinessAt(loc) != null) return false;
            var s = Take(); Apply(new Effects { ["funds"] = -c });
            G.Businesses.Add(new Business { Id = G.NextId++, Kind = k, Location = loc, Shut = 1 }); // 자리를 마련하는 데 한 턴이 걸린다
            Done(s, $"{loc}에 {Josa(Data.Economy.Business[k].Name, "을", "를")} 차리기 시작했다. 다음 턴에 문을 연다.", "good", $"{Data.Economy.Business[k].Name} 개업 준비"); Fx("coin");
            return true;
        }

        public bool GrowBusiness(int id, bool acting = false)
        {
            var b = G.Businesses.Find(z => z.Id == id); if ((Locked && !acting) || b == null || b.Level >= ShopTop || b.Age == 0) return false; using var here = At(b.Location);
            int c = BusinessCost(b.Kind, b.Level); if (G.Funds < c) return false;
            int before = BusinessIncome(b, true); var s = Take(); Apply(new Effects { ["funds"] = -c }); b.Level++;
            Done(s, $"{b.Location} {Josa(Data.Economy.Business[b.Kind].Name, "을", "를")} {b.Level}단계로 키웠다. {Up($"예상 수입 {Signed(BusinessIncome(b, true) - before)}").TrimEnd()}", "good", $"{Data.Economy.Business[b.Kind].Name} {b.Level}단계"); Fx("coin");
            return true;
        }

        public void AssignManager(string i, Business b)
        {
            if (Locked || !Free(i)) return;
            var s = Take(); Vacate(i); if (b.Manager != "") Man(b.Manager).Post = "";
            b.Manager = i; Trust(i, 2); Man(i).Post = "biz"; Man(i).Location = b.Location;
            Note($"{Josa(Name(i), "을", "를")} {b.Location} {Data.Economy.Business[b.Kind].Name}의 책임자로 앉혔다. {Up($"{TrustName(i)} +{Man(i).Trust - s.Men[i].Trust}").TrimEnd()}");
        }

        public void AssignChief(string i, string loc)
        {
            if (Locked) return; bool asked = Wanting == loc; var s = Take();
            if (Seat(i, loc) && asked) Done(s, $"{loc} 책임자 임명 임무를 마쳤다.", "good", "책임자 임명 임무 완수");
        }

        // ── 책임자 임명 임무 ──
        const int ErrandTurns = 4, ErrandRest = 3, ErrandBase = 10, ErrandFavor = 4;
        static readonly Effects ErrandGift = new Effects { ["morale"] = 3 };
        /// <summary>책임자를 기다리는 고을. 임무가 없거나 이미 쓸모없어졌으면 빈 글자</summary>
        public string Wanting => G.Errand != null && Orphan(G.Errand.Location) ? G.Errand.Location : "";
        /// <summary>임무가 끝날 때까지 남은 턴</summary>
        public int ErrandLeft => G.Errand == null ? 0 : G.Errand.Until - G.Turn;
        /// <summary>세력권이면서 책임자가 없고, 우리가 앉힐 수 있는 고을인가</summary>
        bool Orphan(string l) => May("gov") && Freed(l) && !G.Chiefs.ContainsKey(l);

        /// <summary>기한이 지났거나 쓸모없어진 임무를 거둔다.</summary>
        void CloseErrand()
        {
            if (G.Errand == null || (Wanting != "" && ErrandLeft > 0)) return;
            if (Wanting != "" && Bound == "" && Heads().Count > 0) { var s = Take(); Apply(new Effects { ["rep"] = -DutyFail }); Done(s, $"{Wanting} 책임자 임명 임무의 기한이 지났다.", "bad", "책임자 임명 임무 실패"); }
            G.Errand = null; G.ErrandRest = G.Turn + ErrandRest;
        }

        /// <summary>이번 턴에 책임자를 청해 올 고을. 없으면 빈 글자</summary>
        string Calling()
        {
            if (G.Errand != null || G.Turn < 3 || G.Turn < G.ErrandRest) return "";
            var L = Lands().Where(Orphan).ToList(); return L.Count == 0 || Heads().Count == 0 || R.Next() >= .35 ? "" : R.Any(L);
        }

        /// <summary>책임자가 없는 고을에서 사람을 보내 온다. 그 자리에서 앉히거나, 임무로 받아 두고 기한 안에 앉힌다.</summary>
        Task ErrandEvent(string l)
        {
            G.Errand = new Errand { Location = l, Until = G.Turn + ErrandTurns }; var gift = Up($"기반 +{ErrandBase}") + Up($"동포 지지 +{ErrandFavor}") + Describe(ErrandGift);
            var C = Heads().OrderByDescending(i => Man(i).Stats[3]).Take(3).Select(i => new EventChoice { Who = i, Text = $"{Josa(Name(i), "을", "를")} 앉힌다", Sub = $"{Data.Rules.Stats[3]} {Man(i).Stats[3]}. {string.Join("·", Def(i).Traits)}", Then = () => Seat(i, l) }).ToList();
            C.Add(new EventChoice { Text = "임무로 받아 두고 천천히 고른다", Sub = $"{ErrandTurns}턴 안에 앉히면 얻는 것은 같다{Shame(DutyFail, "기한을 넘기면")}" });
            return RunEvent(new EventRequest { Title = $"{l}에서 온 사람", Art = "village", Text = $"{l}에서 사람이 찾아왔다. 고을을 맡아 줄 이가 없어 일이 자꾸 밀린다고 한다. 책임자를 한 사람 보내 달라는 부탁이다.\n앉히면 얻는 것: {gift}", Choices = C });
        }

        /// <summary>고을에 책임자를 앉힌다. 임무로 기다리던 고을이면 보상이 따른다.</summary>
        bool Seat(string i, string loc)
        {
            if (!Free(i) || !Held(loc)) return false;
            bool asked = Wanting == loc; var s = Take(); Vacate(i); if (G.Chiefs.TryGetValue(loc, out var old)) Man(old).Post = "";
            G.Chiefs[loc] = i; Trust(i, 4); Man(i).Post = "chief"; Man(i).Location = loc;
            Note($"{Josa(Name(i), "을", "를")} {loc} 책임자로 임명했다. {Up($"{TrustName(i)} +{Man(i).Trust - s.Men[i].Trust}").TrimEnd()}", "good");
            if (asked) { G.Errand = null; G.ErrandRest = G.Turn + ErrandRest; AddBase(loc, ErrandBase); AddFavor(loc, ErrandFavor); using (At(loc)) Apply(ErrandGift, true); }
            return true;
        }

        /// <summary>턴마다 사업을 정산한다. 보고할 줄을 돌려준다.</summary>
        List<string> RunBusinesses()
        {
            var lines = new List<string>();
            foreach (var b in G.Businesses)
            {
                var z = Data.Economy.Business[b.Kind]; b.Age++;
                if (b.Shut > 0) { b.Shut--; if (b.Shut == 0) lines.Add($"{b.Location} {Josa(z.Name, "이", "가")} {(b.Age == 1 ? "" : "다시 ")}문을 열었다."); continue; }
                int v = BusinessIncome(b, false);
                using (At(b.Location)) Apply(new Effects { ["funds"] = v }, true); G.Earned["biz"] = Earned("biz") + v;
                var s = $"{b.Location} {z.Name} {(v < 0 ? Dn(v.ToString()) : Up("+" + v))}";
                if (b.Kind == "clinic" && FavorOf(b.Location) < ClinicFavor) { AddFavor(b.Location, 1); s += Up("동포 지지 +1"); }
                if (b.Manager != "") Merit(b.Manager, 3);
                if (R.Next() * 100 < BusinessRisk(b))
                {
                    b.Shut = 2; s += Dn("수색을 받아 두 턴 문을 닫는다");
                    if (b.Manager != "" && R.Next() < .3) { s += Dn($"{Name(b.Manager)} 체포"); Arrest(b.Manager); }
                    Note($"{b.Location} {Josa(z.Name, "이", "가")} 수색을 받았다.", "bad");
                }
                lines.Add(s);
            }
            return lines;
        }

        /// <summary>유지비의 크기. 병력 100명에 약 6.3, 동지 한 사람에 1.6과 직급마다 1이 든다.</summary>
        const double UpkeepRate = 2;
        public int Upkeep() => StoreKeys().Sum(Upkeep);
        /// <summary>그 창고에서 나가는 유지비. 그곳의 대원과, 그 고을이나 창고가 없는 고을에 머무는 동지의 몫이다.</summary>
        public int Upkeep(string key) => Lord ? Round(UpkeepRate * (G.StoreAt(key).Members / 3.2 + Mine().Where(i => StoreKey(Man(i).Location) == key).Aggregate(0.0, (a, i) => a + .8 + Man(i).Rank * .5)) * (Perk("seoro") ? .75 : 1) * Math.Pow(.9, Math.Min(4, G.Businesses.Count(b => b.Kind == "farm" && b.Shut == 0)))) : 0;
        /// <summary>문을 연 병원이 있으면 부상자가 한 턴 빨리 낫는다.</summary>
        bool Clinic => G.Businesses.Any(b => b.Kind == "clinic" && b.Shut == 0);
        const int ClinicFavor = 60, GiftFavor = 40;
        /// <summary>고을의 살림. 기반이 튼튼할수록, 동포의 지지가 높은 고을과 합친 단체가 많을수록 더 들어온다.</summary>
        public int PlaceIncome() => StoreKeys().Sum(PlaceIncome);
        /// <summary>그 창고에 턴마다 들어오는 돈. 고을의 수입은 그 고을로, 성금과 도움은 대표가 있는 곳의 창고로 들어온다.</summary>
        public int PlaceIncome(string key)
        {
            if (!Lord) return 0; var own = key != "" ? Yield(key) : 0; if (key != OurSeat) return own;
            return own + Math.Min(12, Where.Count(l => FavorOf(l) >= GiftFavor) * 2) + MergedCount * 3 + (Perk("imsi") ? 10 : 0) + (Perk("hawaii") ? 6 : 0);
        }
        /// <summary>세력권 고을 하나가 턴마다 내는 돈. 기반 20마다 3이고, 남의 나라 큰 도시와 조계가 아니면 적어도 3은 낸다.</summary>
        public int Yield(string l) => Math.Max(Safe(l) ? 0 : 3, G.Base[l] / 20 * 3);
        public int BusinessTotal() => G.Businesses.Sum(b => BusinessIncome(b, true));
        public int BusinessTotal(string key) => G.Businesses.Where(b => StoreKey(b.Location) == key).Sum(b => BusinessIncome(b, true));
        /// <summary>그 창고의 군자금이 턴마다 늘거나 주는 어림값</summary>
        public int NetOf(string key) => PlaceIncome(key) + BusinessTotal(key) - Upkeep(key);
    }
}
