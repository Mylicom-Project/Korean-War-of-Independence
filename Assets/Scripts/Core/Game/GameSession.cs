using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>저장 하나를 알아보는 데 필요한 것</summary>
    public sealed class SaveSummary { public string Name, Face, Side, Post, Date, Difficulty, Location; }

    /// <summary>
    /// 전략 단계의 규칙 전체. 분야별로 파일이 나뉘어 있다.
    /// 유니티를 참조하지 않으므로 에디터 없이도 시험할 수 있다.
    /// </summary>
    public sealed partial class GameSession
    {
        public readonly GameData Data;
        public readonly IGameView View;
        public Rng R;
        public GameState G;
        /// <summary>명령이 진행 중이면 true. 그동안 다른 명령을 받지 않는다.</summary>
        public bool Busy;
        /// <summary>화면에서 고른 고을</summary>
        public string Selected = "안도";

        public GameSession(GameData data, IGameView view, int seed) { Data = data; View = view; R = new Rng(seed); }

        bool Quiet => View.Headless;
        void Fx(string s) { if (!Quiet) View.Fx(s); }

        // ── 짧은 이름 ──
        public PersonDef Def(string i) => Data.People[i];
        public Person Man(string i) => G.Men[i];
        public Person Me => G.Men[G_Hero];
        public const string G_Hero = "hero";
        public Place Pl(string l) => Data.Places[l];
        public bool Lord => G.Mode == "lord";
        public bool HasFaction => G.FactionId != "";
        string[] Where => Data.PlaceNames;
        public PostDef[] Posts => Data.Rules.Posts;
        public Difficulty Diff => Data.Balance.Difficulty[G.Difficulty];
        public string Name(string i) => Def(i).Name;

        // ── 세력과 고을 ──
        public Faction Fac(string f) => f != "me" ? NewLook(f) ?? Soviet(f) ?? Data.Factions[f] : new Faction { Id = "me", Name = G.Name, Short = G.Name, Mark = string.IsNullOrEmpty(G.Name) ? "의" : G.Name.Substring(0, 1), Side = "K", Color = "#8f3527", Leader = G_Hero, Title = "대표", Desc = "우리가 뜻을 모아 세운 단체다.", Home = "" };
        Faction soviet;
        /// <summary>러시아의 새 정부는 1923년부터 소련이라 부른다.</summary>
        Faction Soviet(string f)
        {
            if (f != "rus" || G.Turn < TurnOf(1923, 1)) return null; var d = Data.Factions[f];
            return soviet ??= new Faction { Id = d.Id, Name = "소련", Short = "소련", Mark = d.Mark, Side = d.Side, Color = d.Color, Leader = d.Leader, Title = d.Title, Members = d.Members, Funds = d.Funds, Home = d.Home, Bent = d.Bent, Desc = "혁명 뒤에 여러 나라가 모여 세운 연방. 일본군이 물러간 연해주를 다스린다.", Perk = d.Perk, PerkKey = d.PerkKey, Intro = d.Intro };
        }
        public bool Russian(string f) => f == "rus";
        public string Own(string l) => G.Owner[l];
        public string SideOf(string l) => Own(l) != "" ? Fac(Own(l)).Side : "";
        /// <summary>군벌과 일본군은 다스리는 고을, 우리가 이끄는 단체는 세력권, 다른 독립군 단체는 대표가 머무는 고을 하나</summary>
        public List<string> Cities(string f) => Lord && HasFaction && f == G.FactionId ? Lands() : Fac(f).Side == "K" ? SeatOf(f) != "" ? new List<string> { SeatOf(f) } : new List<string>() : Where.Where(l => Own(l) == f).ToList();
        string Region(string l) => Pl(l).Region;
        public bool Risky(string l) => SideOf(l) == "J";
        public bool Alive(string f) => f == G.FactionId || (G.Factions.TryGetValue(f, out var s) && !s.Merged && s.Into == "");
        /// <summary>우리와 하나가 되었는가. 개편으로 우리에게 들어온 단체도 셈한다</summary>
        public bool Merged(string f) { var r = Root(f); return (r != f && HasFaction && r == G.FactionId) || (G.Factions.TryGetValue(r, out var s) && s.Merged); }
        /// <summary>우리와 그 세력의 관계. 정해지지 않았으면 null</summary>
        public int? Rel(string f) => G.Relations.TryGetValue(f, out var v) ? v : (int?)null;
        public bool Allied(string f) => HasFaction && (f == G.FactionId || Merged(f) || (Alive(Root(f)) && Rel(Root(f)) >= 50));
        public bool Perk(string k) => Data.KoreanFactions.Concat(Chinese).Any(f => Data.Factions[f].PerkKey == k && Allied(f));
        /// <summary>지금 고을을 다스리는 이웃 세력. 중국의 군벌과 국민당, 러시아의 새 정부다.</summary>
        public IEnumerable<string> Chinese => Data.FactionIds.Where(f => Data.Factions[f].Side == "C" && Cities(f).Count > 0);
        public int MergedCount => Data.KoreanFactions.Count(Merged);
        public int AlliedCount => Data.KoreanFactions.Count(f => f != G.FactionId && Allied(f));
        /// <summary>그 고을에서 만날 수 있는 다른 세력. 머무는 단체가 먼저고, 없으면 고을을 다스리는 군벌이다.</summary>
        public string FacOf(string l) => OrgsAt(l).FirstOrDefault() ?? (SideOf(l) == "C" ? Own(l) : "");
        IResources Res(string f) => f == G.FactionId ? (IResources)StoreOf(OurSeat) : G.Factions.TryGetValue(f, out var s) ? s : null;
        public int TroopsOf(string f) => (Fac(f).Side == "K" ? 0 : Cities(f).Sum(l => G.Garrison[l])) + (f != "" && f == G.FactionId ? Troops : Res(f)?.Members ?? 0);
        public string SideName(string l) { var who = (!Lord && MineAt(l) ? new[] { "우리 대표가 있는 곳" } : new string[0]).Concat(OrgsAt(l).Select(f => Fac(f).Short + " 대표가 있는 곳")).Append(LandName(l)); return string.Join(", ", who); }
        void AddBase(string l, int n) => G.Base[l] = Clamp(G.Base[l] + n, 0, Top("base"));

        /// <summary>이웃한 고을로 가는 데 드는 행동력. 태평양을 건너는 길은 멀다.</summary>
        public int Fare(string from, string to) => Pl(from).Long.TryGetValue(to, out var v) ? v : 1;
        /// <summary>다음 걸음에 드는 행동력. 길이 없으면 0</summary>
        public int NextFare(string to) { var r = Route(G.Location, to); return r.Count > 0 ? Fare(G.Location, r[0]) : 0; }
        /// <summary>지금 이동을 시작할 수 있는가</summary>
        public bool CanGo(string to) => !Busy && !InJail && !Tied && to != G.Location && NextFare(to) > 0 && G.Ap >= NextFare(to);

        readonly Dictionary<string, Dictionary<string, int>> _far = new Dictionary<string, Dictionary<string, int>>();
        /// <summary>가장 가까운 길로 가는 데 드는 행동력. 거리를 재는 자로도 쓴다.</summary>
        public int Hops(string a, string b)
        {
            if (!_far.TryGetValue(a, out var d))
            {
                _far[a] = d = new Dictionary<string, int> { [a] = 0 }; var open = new List<string> { a };
                while (open.Count > 0)
                {
                    var l = open.OrderBy(x => d[x]).First(); open.Remove(l);
                    foreach (var n in Pl(l).Adjacent) { int c = d[l] + Fare(l, n); if (d.TryGetValue(n, out var old) && old <= c) continue; d[n] = c; if (!open.Contains(n)) open.Add(n); }
                }
            }
            return d.TryGetValue(b, out var v) ? v : 99;
        }

        /// <summary>되도록 토벌대와 적의 고을을 비켜 가는 가장 가까운 길</summary>
        public List<string> Route(string a, string b)
        {
            var cost = new Dictionary<string, double> { [a] = 0 };
            var from = new Dictionary<string, string>();
            var open = new List<string> { a };
            while (open.Count > 0)
            {
                open = open.OrderBy(x => cost[x]).ToList();
                var l = open[0]; open.RemoveAt(0);
                if (l == b) break;
                foreach (var n in Pl(l).Adjacent)
                {
                    double c = cost[l] + Fare(l, n) + (n != b && Risky(n) ? .2 : 0) + (G.Hunters.Contains(n) ? .3 : 0);
                    if (cost.TryGetValue(n, out var old) && c >= old - 1e-9) continue;
                    cost[n] = c; from[n] = l; open.Add(n);
                }
            }
            var path = new List<string>();
            for (var l = b; l != a; l = from[l]) { path.Insert(0, l); if (!from.ContainsKey(l)) break; }
            return path;
        }

        // ── 권한: 지휘관은 모두, 개인은 신분에 따라 ──
        static readonly Dictionary<string, int> Authority = new Dictionary<string, int> { ["orders"] = 3, ["squad"] = 3, ["raid"] = 2, ["biz"] = 3, ["gov"] = 4, ["siege"] = 5, ["dipl"] = 0, ["policy"] = 5, ["unify"] = 5 };
        public bool May(string k) => Lord || (HasFaction && Me.Rank >= Authority[k]);

        public List<string> Mine() => G.Men.Where(m => m.Value.Status == Status.In).Select(m => m.Key).ToList();
        public bool Free(string i) { var m = Man(i); return m.Status == Status.In && m.Task == 0 && m.Hurt == 0 && m.Jail == 0; }
        public bool Idle(string i) => Free(i) && Man(i).Post == "";
        public bool Has(string i, string trait) => Def(i).Traits.Contains(trait);
        public string Leader => HasFaction ? Fac(G.FactionId).Leader : "";
        /// <summary>손윗사람은 친해져야 청을 들어준다.</summary>
        public bool Heed(string i) => Lord || Me.Rank > 4 || (i != Leader && Man(i).Trust >= (Def(i).Real ? Me.Rank > 3 ? 50 : 60 : 40));
        public List<string> Crew() => Bound != "" ? new List<string>() : Lord ? Mine() : May("orders") ? Mine().Where(i => i != Leader && Heed(i)).ToList() : new List<string>();
        /// <summary>더 보낼 수 있는 임무 수</summary>
        public int Room() => Lord || Me.Rank > 3 ? 9 : 2 - G.Tasks.Count(x => x.Kind != "move" && !ByHero(x));
        public int Cash => HasFaction ? G.Funds : G.Purse;
        static Link Pair(List<Link> list, string a, string b) => list.Find(x => (x.A == a && x.B == b) || (x.B == a && x.A == b));

        // ── 저장 ──
        /// <summary>이어 할 수 있는 저장인가. 7판과 8판은 읽은 뒤에 모자란 것을 채운다.</summary>
        static bool Readable(GameData data, GameState g) => g != null && g.Version >= 7 && g.Version <= GameState.CurrentVersion && !g.Over && g.Custom?.Stats != null && data.Places.ContainsKey(g.Location ?? "") && g.Men.ContainsKey(G_Hero);

        /// <summary>저장을 고르는 화면에 보일 요약. 판을 열지 않고 읽으며, 이어 할 수 없으면 null</summary>
        public static SaveSummary Summarize(GameData data, string json)
        {
            try
            {
                var g = JsonConvert.DeserializeObject<GameState>(json); if (g != null) Upgrade(g);
                if (!Readable(data, g)) return null;
                bool lord = g.Mode == "lord"; string f = g.FactionId, side = f == "" ? "무소속" : f == "me" ? g.Name : data.Factions[f].Name;
                if (g.Renamed.TryGetValue(f, out var key)) { var p = key.Split('.').Select(int.Parse).ToArray(); side = data.Reforms[p[0]].Choices[p[1]].Make[p[2]].Name; }
                return new SaveSummary { Name = g.Custom.Name, Face = g.Custom.Face, Side = side, Post = f == "" ? "" : lord ? (f == "me" ? "대표" : "총사령") : data.Rules.Posts[g.Men[G_Hero].Rank].Name, Date = $"{Year(g.Turn)}년 {DateOf(g.Turn)}", Difficulty = data.Balance.Difficulty[g.Difficulty].Name, Location = g.Location };
            }
            catch (Exception e) when (e is JsonException || e is KeyNotFoundException || e is NullReferenceException || e is ArgumentException || e is FormatException) { return null; } // 손상된 글
        }

        public string Serialize() => JsonConvert.SerializeObject(G);

        /// <summary>저장된 글을 읽어 이어 한다. 읽을 수 없으면 false</summary>
        public bool Restore(string json)
        {
            try
            {
                var g = JsonConvert.DeserializeObject<GameState>(json);
                if (g != null) Upgrade(g);
                if (!Readable(Data, g)) return false;
                SetHero(g.Custom); G = g; Link(); if (g.Version < GameState.CurrentVersion) Fill(); Selected = g.Location; Busy = false;
                return true;
            }
            catch (JsonException) { return false; }
        }
    }
}
