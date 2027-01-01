using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    public sealed class TalentDef
    {
        public string Name, Short, Desc, Trait, Pref;
        public TalentDef(string n, string s, string d, string t, string p) { Name = n; Short = s; Desc = d; Trait = t; Pref = p; }
    }

    /// <summary>새 이야기, 단체에 들고 나는 일</summary>
    public sealed partial class GameSession
    {
        public static readonly Dictionary<string, TalentDef> Talents = new Dictionary<string, TalentDef>
        {
            ["org"] = new TalentDef("조직", "사람을 모은다", "영입과 임무 성공률 +5%", "조직", "cause"),
            ["arm"] = new TalentDef("무장", "앞장서 싸운다", "훈련 효과 +50%, 부대 화력 +6%", "돌격", "cause"),
            ["dip"] = new TalentDef("교섭", "말로 길을 연다", "모금 수입 +20%, 교섭 효과 +4", "교섭", "heart"),
        };
        /// <summary>고를 수 있는 얼굴과 전장에서의 모습</summary>
        public static readonly Dictionary<string, string> Faces = new Dictionary<string, string> { ["h1"] = "suit", ["h2"] = "scout", ["h3"] = "suit", ["h4"] = "officer", ["h5"] = "woman", ["h6"] = "woman", ["h7"] = "officer", ["h8"] = "suit" };
        public const int StatBase = 45, StatPool = 110, StatTop = 90;

        void SetHero(HeroSetup h)
        {
            var t = Talents[h.Talent];
            Data.People[G_Hero] = new PersonDef { Id = G_Hero, Name = h.Name, Face = h.Face, Age = 26, Role = "독립운동가", Location = "용정", Stats = h.Stats.ToArray(), Traits = new[] { t.Trait }, Pref = t.Pref, Hard = 0, Bio = "나라를 되찾겠다는 뜻 하나로 만주에 왔습니다." };
            Data.Relations.LeadSprites[G_Hero] = Faces.TryGetValue(h.Face, out var f) ? f : "suit";
        }

        public Dictionary<string, int> StartRelations(string f)
        {
            int Group(string x) => x == "seoro" || x == "dokrip" ? 1 : x == "imsi" || x == "gukhoe" ? 2 : Data.Factions.TryGetValue(x, out var z) && z.Far ? 3 : 0;
            var r = new Dictionary<string, int>();
            foreach (var k in Data.FactionIds)
            {
                if (k == f) continue;
                var side = Data.Factions[k].Side;
                r[k] = side == "J" ? 0 : side == "C" ? 38 : f == "me" ? new[] { 24, 14, 18, 14 }[Group(k)] : 30 + (Group(k) == Group(f) ? 12 : 0) + (k == "imsi" ? 6 : 0);
            }
            return r;
        }

        static Person NewPerson(PersonDef d) { bool f = !string.IsNullOrEmpty(d.Faction); return new Person { Status = f ? Status.Npc : Status.Hidden, Faction = d.Faction ?? "", Location = d.Location, Trust = f ? 30 : 45, Merit = d.Real ? 220 : 40, Rank = d.Real ? 3 : 0, Stats = d.Stats.ToArray() }; }
        FactionState NewState(string f) { var d = Data.Factions[f]; return new FactionState { Funds = d.Funds, Members = d.Side == "K" ? d.Members : 0, Arms = 2, Drill = f == "gunjeong" || f == "seoro" ? 2 : 1, Horses = f == "gunjeong" || f == "dodok" ? 6 : 3, Mg = f == "dodok" ? 1 : 0, Morale = 65 }; }

        /// <summary>판을 새로 차린다. 화면에서는 언제나 개인(man)으로 시작하고, lord는 시험에서만 쓴다. 첫 사건은 <see cref="Begin"/>에서 이어진다.</summary>
        public void Create(NewGameOptions o)
        {
            SetHero(o.Hero);
            var g = new GameState { Custom = o.Hero, Talent = o.Hero.Talent, Mode = o.Mode, Name = string.IsNullOrEmpty(o.FactionName) ? "의군단" : o.FactionName, Difficulty = o.Difficulty, Ap = Data.Balance.ActionPoints, Rep = o.Mode == "lord" ? 10 : 5, Location = string.IsNullOrEmpty(o.City) ? "안도" : o.City };
            foreach (var d in Data.People.Values)
            {
                if (d.Lord) continue;
                g.Men[d.Id] = NewPerson(d);
            }
            g.Rich["woo"] = g.Rich["jo"] = 1;
            foreach (var l in Where) { g.Owner[l] = Pl(l).Owner; g.Garrison[l] = Pl(l).Garrison; g.Base[l] = Pl(l).Base; }
            foreach (var f in Data.FactionIds) g.Factions[f] = NewState(f);
            foreach (var f in Data.KoreanFactions) { g.Hq[f] = Data.Factions[f].Home; g.Guards[f] = Pl(Data.Factions[f].Home).Garrison; }
            foreach (var i in new[] { "kang", "shin", "eom" }) g.Men[i].Status = Status.Found;
            G = g; Link();
            var me = Me; me.Status = Status.Me; me.Location = g.Location; me.Trust = 100; me.Merit = 0; me.Rank = 0; me.Faction = "";
            if (Lord)
            {
                g.FactionId = "me"; g.Funds = 130; g.Members = 12; g.Relations = StartRelations("me");
                if (g.Location == "밀산") { g.Funds += 50; g.Members += 5; g.Men["goo"].Status = Status.Found; g.Men["goo"].Will = 20; } // 외진 곳에서 시작하는 값
                g.Taken[g.Location] = g.Turn; g.Base[g.Location] = 35; me.Faction = "me";
                foreach (var (i, t) in new[] { ("choi", 52), ("yoon", 62), ("seo", 50) }) { var m = g.Men[i]; m.Status = Status.In; m.Faction = "me"; m.Trust = t; m.Location = g.Location; }
            }
            else
            {
                foreach (var i in new[] { "choi", "yoon", "seo" }) g.Men[i].Status = Status.Found;
                g.Location = me.Location = string.IsNullOrEmpty(o.FactionId) ? "용정" : Data.Factions[o.FactionId].Home;
                if (!string.IsNullOrEmpty(o.FactionId)) Enroll(o.FactionId);
            }
            Selected = g.Location; Busy = false;
        }

        /// <summary>첫 사건과 첫 회의</summary>
        public async Task Begin()
        {
            Note($"{Josa(Name(G_Hero), "이", "가")} 독립전쟁에 뛰어들다.", "event");
            Busy = true;
            await Story(Data.Events.Story[1], 1);
            if (Lord) await Council(); else if (HasFaction) await Assign();
            Busy = false; View.Save(); View.Render();
        }

        void Regroup()
        {
            foreach (var m in G.Men.Values)
                if (m.Status == Status.In || m.Status == Status.Npc) m.Status = m.Faction != "" && m.Faction == G.FactionId ? Status.In : m.Faction != "" ? Status.Npc : Status.Found;
        }

        static void CopyResources(IResources from, IResources to)
        {
            to.Funds = from.Funds; to.Members = from.Members; to.Arms = from.Arms; to.Drill = from.Drill; to.Horses = from.Horses; to.Mg = from.Mg; to.Morale = from.Morale;
        }

        void Stow()
        {
            if (!HasFaction || G.FactionId == "me") return;
            var r = G.Factions[G.FactionId]; CopyResources(StoreOf(OurSeat), r); r.Funds = AllFunds; r.Members = Troops; r.Horses = Total("horse"); r.Mg = Total("mg"); r.Relations = G.Relations;
        }

        void Enroll(string f)
        {
            var r = G.Factions[f];
            G.FactionId = f; Me.Faction = f; CopyResources(r, StoreOf(OurSeat));
            G.Relations = r.Relations ?? StartRelations(f);
            G.Allies = Data.FactionIds.Where(k => Rel(k) >= 50).ToList();
            Regroup();
            foreach (var i in Mine()) Man(i).Trust = Math.Max(Man(i).Trust, 45);
            G.Policy = null;
        }

        /// <summary>단체 탈퇴: 동료의 믿음과 신분을 잃는다.</summary>
        void Leave()
        {
            var f = G.FactionId; if (f == "") return;
            var old = Mine(); Stow(); G.Tasks.Clear();
            foreach (var i in old) { Man(i).Task = 0; Trust(i, -15); }
            G.Chiefs.Clear(); var seat = OurSeat;
            foreach (var m in G.Men.Values) m.Post = "";
            LetGo(); if (f != "me" && Lord) G.Hq[f] = seat != "" ? seat : Risky(HomeOf(f)) ? Refuge(HomeOf(f)) : HomeOf(f); // 떠난 뒤에도 단체는 남는다
            if (f == "me") { G.Hq.Remove("me"); G.Guards.Remove("me"); foreach (var i in old) Man(i).Faction = ""; }
            G.Budding = false; G.FactionId = ""; Me.Faction = ""; Me.Rank = Math.Max(0, Me.Rank - 2); Me.Merit = Posts[Me.Rank].Merit;
            G.Duty = null; G.Errand = null; G.LeftFactions[f] = G.Turn; G.Pacts.Clear(); foreach (var k in G.Next.Keys.Where(k => k.Contains(":")).ToList()) G.Next.Remove(k);
            foreach (var x in G.Stores.Values) x.Empty(); G.Convoys.Clear();
            G.Relations = new Dictionary<string, int>(); G.Businesses.Clear(); Regroup();
        }
    }
}
