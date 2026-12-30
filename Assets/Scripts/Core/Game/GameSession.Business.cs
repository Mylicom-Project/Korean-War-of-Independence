using System;
using System.Collections.Generic;
using System.Linq;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>직접 하는 사업과 본부 책임자</summary>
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
            string k = Pl(loc).Trade; int c = BusinessCost(k);
            if ((Locked && !acting) || !May("biz") || G.Funds < c || BusinessAt(loc) != null) return false;
            var s = Take(); Apply(new Effects { ["funds"] = -c });
            G.Businesses.Add(new Business { Id = G.NextId++, Kind = k, Location = loc });
            Done(s, $"{loc}에 {Josa(Data.Economy.Business[k].Name, "을", "를")} 열었다.", "good", $"{Data.Economy.Business[k].Name} 개업"); Fx("coin");
            return true;
        }

        public bool GrowBusiness(int id, bool acting = false)
        {
            var b = G.Businesses.Find(z => z.Id == id); if ((Locked && !acting) || b == null || b.Level >= ShopTop) return false;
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
            if (Locked || !Free(i) || !MineAt(loc)) return;
            var s = Take(); Vacate(i); if (G.Chiefs.TryGetValue(loc, out var old)) Man(old).Post = "";
            G.Chiefs[loc] = i; Trust(i, 4); Man(i).Post = "chief"; Man(i).Location = loc;
            Note($"{Josa(Name(i), "을", "를")} {loc} 본부 책임자로 임명했다. {Up($"{TrustName(i)} +{Man(i).Trust - s.Men[i].Trust}").TrimEnd()}", "good");
        }

        /// <summary>턴마다 사업을 정산한다. 보고할 줄을 돌려준다.</summary>
        List<string> RunBusinesses()
        {
            var lines = new List<string>();
            foreach (var b in G.Businesses)
            {
                var z = Data.Economy.Business[b.Kind]; b.Age++;
                if (b.Shut > 0) { b.Shut--; if (b.Shut == 0) lines.Add($"{b.Location} {Josa(z.Name, "이", "가")} 다시 문을 열었다."); continue; }
                int v = BusinessIncome(b, false);
                Apply(new Effects { ["funds"] = v }, true); G.Earned["biz"] = Earned("biz") + v;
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
        public int Upkeep() => Lord ? Round(UpkeepRate * (G.Members / 3.2 + Mine().Aggregate(0.0, (a, i) => a + .8 + Man(i).Rank * .5)) * (Perk("seoro") ? .75 : 1) * Math.Pow(.9, Math.Min(4, G.Businesses.Count(b => b.Kind == "farm" && b.Shut == 0)))) : 0;
        /// <summary>문을 연 병원이 있으면 부상자가 한 턴 빨리 낫는다.</summary>
        bool Clinic => G.Businesses.Any(b => b.Kind == "clinic" && b.Shut == 0);
        const int ClinicFavor = 60, GiftFavor = 40;
        /// <summary>본부의 살림. 기반이 튼튼할수록, 동포의 지지가 높은 고을과 합친 단체가 많을수록 성금이 더 들어온다.</summary>
        public int PlaceIncome() => Lord ? (OurSeat != "" ? G.Base[OurSeat] / 20 * 3 : 0) + Math.Min(12, Where.Count(l => FavorOf(l) >= GiftFavor) * 2) + Lands().Count(l => !Safe(l)) * 3 + MergedCount * 3 + (Perk("imsi") ? 10 : 0) + (Perk("hawaii") ? 6 : 0) : 0;
        public int BusinessTotal() => G.Businesses.Sum(b => BusinessIncome(b, true));
    }
}
