using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>고을에서 내리는 명령 하나의 설명</summary>
    public sealed class ActionDef
    {
        public string Name, Info; public int Ap, Cost;
        /// <summary>형편에 따라 달라지는 이름과 설명. 없으면 Name과 Info를 쓴다</summary>
        public Func<string> Title, About;
        public Func<string> Gain = () => "", Loss = () => "", Detail = () => "", Blocked = () => "";
        public ActionDef(string name, int ap, int cost, string info) { Name = name; Ap = ap; Cost = cost; Info = info; }
    }

    /// <summary>고을 명령: 권한, 설명, 실행</summary>
    public sealed partial class GameSession
    {
        /// <summary>명령마다 필요한 신분(0 대원 … 5 참모장)</summary>
        public static readonly Dictionary<string, int> CommandRank = new Dictionary<string, int>
        {
            ["duty"] = 0, ["covert"] = 0, ["mandate"] = 0, ["courier"] = 0, ["clue"] = 0, ["fund"] = 0, ["arm"] = 0, ["ready"] = 0, ["strike"] = 0, ["self"] = 0, ["lecture"] = 0, ["work"] = 0, ["rumor"] = 0, ["quest"] = 0, ["rest"] = 0, ["rally"] = 0, ["donate"] = 0, ["enlist"] = 0, ["drill"] = 0,
            ["propose"] = 1, ["talk"] = 1, ["feast"] = 1, ["scout"] = 1, ["spread"] = 1,
            ["op"] = 2, ["demand"] = 2, ["sweep"] = 2, ["rifle"] = 2, ["horse"] = 2, ["us"] = 2, ["su"] = 2, ["cn"] = 2, ["abroad"] = 2, ["radio"] = 2, ["rob"] = 2,
            ["orders"] = 3, ["squad"] = 3, ["biz"] = 3, ["smuggle"] = 3, ["search"] = 3, ["mgun"] = 3, ["hide"] = 3, ["rescue"] = 3, ["bribe"] = 3, ["dip"] = 3, ["lobby"] = 3,
            ["patrol"] = 4, ["haul"] = 4, ["chief"] = 4, ["overseas"] = 4, ["bond"] = 4, ["conf"] = 4,
            ["annex"] = 5, ["siege"] = 5, ["unify"] = 5,
        };
        static readonly string[] LoneCommands = { "work", "quest", "rumor", "self", "lecture", "rally", "rest", "feast", "join", "raise", "courier", "covert", "clue", "fund", "arm", "ready", "strike" };
        /// <summary>단체에 속해야 할 수 있는 일. 나머지는 개인이 하는 일이다.</summary>
        public static bool IsGroupWork(string k) => !LoneCommands.Contains(k);
        /// <summary>부서마다 단체에 속해야 열리는 일</summary>
        public static readonly Dictionary<string, string[]> GroupWork = new Dictionary<string, string[]>
        {
            ["admin"] = new[] { "duty", "propose", "orders", "squad", "search", "abroad", "annex", "patrol", "haul", "chief" },
            ["state"] = new[] { "mandate", "enlist", "drill", "scout", "op", "rifle", "horse", "mgun", "sweep", "rescue", "bribe", "siege" },
            ["money"] = new[] { "biz", "donate", "demand", "overseas", "bond", "rob", "smuggle" },
            ["foreign"] = new[] { "us", "su", "cn", "lobby", "conf", "spread", "radio", "talk", "dip", "unify" },
        };
        /// <summary>지금의 처지. 화면 위에 늘 보인다.</summary>
        public string Standing => !HasFaction ? "개인 활동" : Lord ? "단체 대표" : "단체 소속";
        /// <summary>단체에 속하지 않은 사람에게 보이는 부서의 소개</summary>
        static readonly Dictionary<string, (string brief, string desc)> LoneSpots = new Dictionary<string, (string, string)>
        {
            ["admin"] = ("교육·인연·소속", "몸을 갈고닦고, 학생을 가르치고, 들어갈 단체를 고르거나 스스로 단체를 세운다."), ["state"] = ("의거·정보", "홀로 의거에 나서고, 소문을 듣는다. 경계도도 이곳에서 낮춘다."),
            ["money"] = ("품팔이·의뢰", "품을 팔거나 어려운 사람의 부탁을 들어주고 소지금을 번다."), ["foreign"] = ("연락원·연설", "단체와 단체 사이의 편지를 나르고, 사람들 앞에서 연설한다. 교섭과 협정은 단체의 이름으로 한다."),
        };
        public string SpotBrief(string k) => !HasFaction && LoneSpots.TryGetValue(k, out var v) ? v.brief : Spots[k].brief;
        public string SpotDesc(string k) => !HasFaction && LoneSpots.TryGetValue(k, out var v) ? v.desc : Spots[k].desc;
        /// <summary>회의에서 받은 임무를 이루는 데 쓰는 명령. 임무를 맡은 동안에는 신분이 낮아도 할 수 있다.</summary>
        static readonly Dictionary<string, string[]> DutyCommands = new Dictionary<string, string[]> { ["funds"] = new[] { "donate" }, ["members"] = new[] { "enlist" }, ["drill"] = new[] { "drill" }, ["intel"] = new[] { "scout" }, ["arms"] = new[] { "rifle", "horse", "mgun" }, ["rep"] = new[] { "spread", "rally" }, ["sweep"] = new[] { "sweep" }, ["win"] = new[] { "op" }, ["hire"] = new[] { "search" }, ["dip"] = new[] { "dip" }, ["strike"] = new[] { "mandate" }, ["teach"] = new[] { "lecture", "abroad" }, ["ally"] = new[] { "us", "su", "cn" } };
        static readonly Dictionary<string, int> DutyRank = new Dictionary<string, int> { ["funds"] = 0, ["members"] = 0, ["drill"] = 0, ["intel"] = 1, ["rep"] = 1, ["arms"] = 2, ["sweep"] = 2, ["win"] = 2, ["hire"] = 3, ["dip"] = 1, ["ally"] = 2, ["strike"] = 1, ["teach"] = 0 };

        public bool Can(string k) => Lord || (!HasFaction ? LoneCommands.Contains(k) : !CommandRank.TryGetValue(k, out var lv) || Me.Rank >= lv || (G.Duty != null && DutyCommands[G.Duty.Kind].Contains(k)));
        /// <summary>때에 따라 달라지는 이름까지 친 명령의 이름</summary>
        public string CommandTitle(string k) => Actions.TryGetValue(k, out var a) && a.Title != null ? a.Title() : CommandName(k);
        public string CommandName(string k) => Actions.TryGetValue(k, out var a) ? a.Name : Data.Tasks[k].Name;

        // ── 부서와 길 ──
        /// <summary>일을 맡는 네 부서</summary>
        public static readonly string[] Ministries = { "admin", "state", "money", "foreign" };
        /// <summary>부서와 숙소, 역참. 숙소와 역참은 일이 아니라 사람과 길을 다루므로 화면에서 따로 놓는다.</summary>
        public static readonly string[] SpotKeys = Ministries.Concat(new[] { "home", "post" }).ToArray();
        public static readonly Dictionary<string, (string name, string brief, string desc)> Spots = new Dictionary<string, (string, string, string)>
        {
            ["admin"] = ("내무", "인사·교육·고을", "맡은 임무를 확인하고, 동지를 찾아 파견하고, 사람을 가르치고, 고을을 돌본다."),
            ["state"] = ("군무", "모집·작전·무기", "대원을 모집하고 부대를 키워 싸우고, 특수작전과 정보를 다룬다. 경계도도 이곳에서 낮춘다."),
            ["money"] = ("재무", "모금·사업·거래", "사업과 모금으로 군자금이나 소지금을 마련한다. 크게 벌수록 위험하다."),
            ["foreign"] = ("외무", "단체·연합국·여론", "다른 단체와 이웃 세력, 연합국을 상대하고 뜻을 널리 알린다."),
            ["home"] = ("숙소", "사람 사귀기", "이곳에 머무는 사람을 만난다. 친해지면 배우고, 함께 싸우고, 동지로 맞을 수 있다."),
            ["post"] = ("역참", "이동", "이웃 고을로 떠난다. 고을마다 만날 사람과 할 일이 다르다."),
        };
        public bool IsAction(string k) => Actions.ContainsKey(k);

        /// <summary>그 부서에서 지금 신분으로 내릴 수 있는 명령과 임무</summary>
        public List<string> CommandsAt(string spot, string loc) => Menu(spot, loc).SelectMany(g => g.keys).ToList();

        /// <summary>지금 바로 고를 수 있는 명령인가. 화면에는 이런 명령만 보인다.</summary>
        public bool Usable(string k, string loc)
        {
            if (k == "orders") return Can(k) && Why(k) == ""; // 파견은 다른 고을을 살피면서도 보낸다
            if (loc != G.Location) return false;
            return IsAction(k) ? Why(k) == "" : SelfWhyNot(k) == "" && (Data.Tasks[k].NeedsStake == 0 || Cash >= CostOf(k, loc, 30));
        }
        /// <summary>메뉴에서 지금 고를 수 있는 명령만 남긴 차림. 사업과 단체 외교는 저마다 창이 있어 따로 본다.</summary>
        public List<(string head, List<string> keys)> OpenMenu(string spot, string loc) => Menu(spot, loc).Select(g => (g.head, keys: g.keys.Where(k => k != "biz" && !(spot == "foreign" && HasFaction && (k == "talk" || k == "dip" || k == "unify")) && Usable(k, loc)).ToList())).Where(g => g.keys.Count > 0).ToList();
        /// <summary>사업 창에서 할 일이나 볼 것이 있는가</summary>
        public bool ShopOpen(string loc) => Bound == "" && May("biz") && (G.Businesses.Count > 0 || CanOpenShop(loc));
        public bool CanOpenShop(string loc) => BusinessAt(loc) == null && FundsAt(loc) >= BusinessCost(Pl(loc).Trade);
        /// <summary>지금 할 수 있는 일이 하나라도 있는 교섭 상대</summary>
        public List<string> OpenPartners(string loc) => Bound != "" || loc != G.Location ? new List<string>() : Partners().Where(f => Deals(f).Any(d => d.No == "")).ToList();
        /// <summary>부서에 지금 고를 것이 있는가. 없으면 부서의 단추도 숨긴다.</summary>
        public bool SpotOpen(string spot, string loc) => OpenMenu(spot, loc).Count > 0 || (spot == "money" && ShopOpen(loc)) || (spot == "foreign" && OpenPartners(loc).Count > 0);
        /// <summary>역참에서 지금 바로 갈 수 있는 이웃 고을</summary>
        public List<string> Roads(string from) => from != G.Location || InJail || Tied ? new List<string>() : Pl(from).Adjacent.Where(to => G.Ap >= Fare(from, to)).ToList();
        /// <summary>맡은 임무의 명령이 이곳의 메뉴에 있으나 아직 할 수 없을 때, 무엇이 모자란지</summary>
        public string DutyLack(string spot, string loc)
        {
            if (loc != G.Location || Bound != "") return ""; var L = CommandsAt(spot, loc).Where(Assigned).ToList(); if (L.Count == 0 || L.Any(k => Usable(k, loc))) return "";
            var w = IsAction(L[0]) ? Why(L[0]) : SelfWhyNot(L[0]); return w == "" ? "" : $"맡은 임무인 {CommandTitle(L[0])}: {w}";
        }
        /// <summary>이 고을이라서 못 하는 부서의 임무와, 그 일을 할 수 있는 가장 가까운 고을. 메뉴에서 숨은 까닭을 알린다.</summary>
        public List<(string name, string near)> Elsewhere(string spot, string loc)
        {
            var a = new List<(string, string)>(); if (loc != G.Location || Bound != "") return a;
            foreach (var k in CommandsAt(spot, loc).Where(k => !IsAction(k) && k != "dip" && WhyNot(k, loc, true) != ""))
                if (Where.Where(l => l != loc && Hops(loc, l) > 0 && WhyNot(k, l, true) == "").OrderBy(l => Hops(loc, l)).FirstOrDefault() is string near) a.Add((Data.Tasks[k].Name, near));
            return a;
        }
        /// <summary>고을이나 사업의 책임자로 앉힐 수 있는 사람. 이미 어느 자리든 맡은 사람은 빠진다.</summary>
        public List<string> Heads() => Mine().Where(i => Idle(i) && (i != Leader || Lord) && Heed(i)).ToList();

        /// <summary>부서의 명령을 갈래마다 묶은 차림. 빈 갈래는 빠진다.</summary>
        public List<(string head, List<string> keys)> Menu(string spot, string loc)
        {
            bool L = Lord, at = MineAt(loc), fid = HasFaction, op = InOp && loc == G.Location; bool korean = HostAt(loc) != "";
            var all = new List<(string head, List<string> keys)>();
            void Group(string head, params (bool when, string key)[] ks) { var a = ks.Where(k => k.when && Can(k.key) && !Pointless(k.key, loc) && !Sent(k.key)).Select(k => k.key).ToList(); if (a.Count > 0) all.Add((head, a)); }
            switch (spot)
            {
                case "admin":
                    Group("세력권", (Vacant(loc), "annex"));
                    Group("임무", (!L && fid, "duty"), (!L && fid && at && Me.Rank < 5, "propose"), (true, "orders"), (fid && !InOp, "squad"));
                    Group("인사", (true, "search"), (true, "feast"));
                    Group("교육", (true, "self"), (true, "lecture"), (true, "abroad"));
                    Group("고을", (Held(loc), "patrol"), (Held(loc), "chief"), (fid, "haul"));
                    Group("소속", (korean && !L, "join"), (!fid, "raise"), (!L && fid, "quit")); break;
                case "state":
                    Group("특수작전", (!L && fid && !InOp, "mandate"), (!L && !InOp, "covert"), (op, "clue"), (op, "arm"), (op, "rest"), (op, "ready"), (op, "strike"));
                    Group("부대", (true, "enlist"), (true, "drill"));
                    Group("작전", (true, "op"), (true, "siege"));
                    Group("무기", (true, "rifle"), (true, "horse"), (true, "mgun"));
                    Group("정보와 은신", (true, "scout"), (!Can("scout"), "rumor"), (true, "sweep"), (!op, "rest"));
                    Group("붙잡힌 동지", (true, "rescue"), (true, "bribe")); break;
                case "money":
                    Group("거사 자금", (op, "fund"));
                    Group("사업", (true, "biz"));
                    Group("모금", (true, "donate"), (true, "demand"), (true, "overseas"), (true, "bond"));
                    Group("거래와 탈환", (true, "smuggle"), (true, "rob"));
                    Group("벌이", (!L, "work"), (true, "quest")); break;
                case "foreign":
                    Group("다른 단체와 이웃 세력", (fid, "talk"), (TalkTo(loc) != "" && fid, "dip"), (HostAt(loc) != "" && fid, "unify"));
                    Group("연합국", Finale.Allies.Keys.Select(k => (fid && Data.Tasks[k].Regions.Contains(Region(loc)), k)).Append((fid && Finale.Allies.Keys.Any(k => Data.Tasks[k].Regions.Contains(Region(loc))), "lobby")).Append((fid && Data.Tasks["conf"].Regions.Contains(Region(loc)), "conf")).ToArray());
                    Group("여론", (true, "spread"), (fid && Pl(loc).Radio > 0, "radio"), (true, "rally"));
                    Group("연락", (!fid || LetterTo != "", "courier")); break;
            }
            return all;
        }

        public string PlaceHead(string l)
        {
            if (G.Chiefs.TryGetValue(l, out var c)) return Name(c);
            if (Held(l)) return !Lord && MineAt(l) ? Name(Leader) : "없음";
            var o = OrgsAt(l); return o.Count > 0 ? Name(Fac(o[0]).Leader) : Own(l) != "" ? "수비대장" : "없음";
        }

        static readonly string[] SnowScenes = { "village", "farm", "forest", "ravine", "camp" };
        public string SceneOf(string l)
        {
            var s = Pl(l).Scene;
            return Own(l) == "joseon" && Pl(l).Owner != "joseon" ? "burning" : Season == "winter" && Pl(l).Latitude > 36 && SnowScenes.Contains(s) ? "villagesnow" : s;
        }

        // ── 셈 ──
        /// <summary>바닷길을 뺀 이웃 고을</summary>
        IEnumerable<string> ByLand(string l) => Pl(l).Adjacent.Where(n => !Pl(l).Sea.Contains(n));
        /// <summary>부대가 걸어서 그 거점으로 쳐들어갈 수 있는 고을. 일본군이 없는 곳이어야 한다. 배를 타거나 숨어들어 적의 땅 한가운데를 칠 수는 없다.</summary>
        public List<string> Front(string l) => ByLand(l).Where(n => !Risky(n)).ToList();
        public List<string> Raidable() => Where.Where(l => Risky(l) && (l == G.Location || ByLand(G.Location).Contains(l)) && Front(l).Count > 0).ToList();
        public int UnifyChance(string f) => Round(Clamp(12 + ((Rel(f) ?? 0) - 75) * 1.5 + Math.Min(150, G.Rep) * .2 - MergedCount * 7 + (Me.Stats[4] - 60) * .3, 5.0, 95.0));
        public int TrainChance(int n) => Round(Clamp(62 - (Me.Stats[n] - 50) * .8, 8.0, 70.0));
        /// <summary>새 단체에 함께할 수 있는 사람. 어디에 있든 친밀도만 넘으면 된다. 단체를 이끄는 대표와 일본 쪽 인물은 빠진다.</summary>
        public List<string> Pals() => G.Men.Where(m => (m.Value.Status == Status.Npc || m.Value.Status == Status.Found) && m.Value.Trust >= FoundTrust && m.Value.Jail == 0 && (m.Value.Faction == "" || (Data.Factions[m.Value.Faction].Side == "K" && Fac(m.Value.Faction).Leader != m.Key))).OrderByDescending(m => m.Value.Trust).Select(m => m.Key).ToList();
        /// <summary>함께할 사람을 고르는 창에 적는 한 줄</summary>
        public string PalNote(string i) { var m = Man(i); return $"{m.Location}, 친밀도 {Of("trust", m.Trust)}. {(m.Faction == "" ? "무소속" : $"{Fac(m.Faction).Short}에서 나온다. 그 단체와의 관계 -{PoachCost}")}"; }
        /// <summary>이곳에서 쓸 수 있는 대원이 모자랄 때의 안내</summary>
        string Short(int n) => $"이곳에서 쓸 수 있는 대원 {n * 10}명이 필요하다" + (Troops >= n && StoreKeys().Count > 1 ? ". 내무의 수송으로 데려올 수 있다" : "");
        int FeastCost() { int n = Math.Min(6, Folk(G.Location).Count(Here)); return Lord ? 8 + n * 4 : 6 + n * 2; }
        int SiegeUnits(string l) => Clamp(3 + Round(G.Garrison[l] / 6.0) + Diff.Foes, 4, 12);
        Effects SiegeReward(string l) => new Effects { ["rep"] = 14 + Round(G.Garrison[l] / 4.0) + (Pl(l).Thrust != "" ? 4 : 0), ["morale"] = 10, ["funds"] = 50 + G.Garrison[l] * 2, ["relAll"] = 3, ["heat"] = 24 };

        Dictionary<string, ActionDef> actions;
        public Dictionary<string, ActionDef> Actions => actions ??= BuildActions();

        Dictionary<string, ActionDef> BuildActions()
        {
            string L() => G.Location;
            string NotOurs() => Held(L()) ? "" : "우리 세력권이 아니다";
            Business Shop() => BusinessAt(L()); BusinessDef Trade() => Data.Economy.Business[Pl(L()).Trade];
            string Home() => HostAt(L());
            RichDef FirstRich() { var z = RichAt(L()); return z.Count > 0 ? Data.Economy.Rich[z[0]] : null; }
            return new Dictionary<string, ActionDef>
            {
                ["op"] = new ActionDef("작전 지휘", 2, 20, "일본군 부대나 시설을 친다. 전투를 치른다")
                {
                    Gain = () => { var m = MissionAt(L()); return m != null && m.Wait == 0 ? Describe(m.Def.Reward) : ""; },
                    Detail = () => { var m = MissionAt(L()); return m != null && m.Wait == 0 ? $"{m.Def.Name}. 적 {m.Units}개 부대 안팎" : ""; },
                    Blocked = () => { var m = MissionAt(L()); return !HasFaction ? "단체에 들어가야 한다" : m == null ? "이곳에는 칠 곳이 없다" : m.Wait > 0 ? $"{m.Wait}턴 뒤 새 작전" : G.Members < 4 ? Short(4) : ""; },
                },
                ["siege"] = new ActionDef("거점 공격", 3, 30, "육로로 이어진 일본군 거점을 쳐서 고을을 우리 세력권에 넣는다")
                {
                    Gain = () => Up("고을을 세력권에 편입") + (Raidable().Count > 0 ? Describe(SiegeReward(Raidable()[0])) : ""),
                    Detail = () => Raidable().Count > 0 ? string.Join(", ", Raidable().Select(l => $"{l} 적 약 {Defenders(l)}명")) : "육로로 칠 수 있는 일본군 거점이 없다",
                    Blocked = () => !May("siege") ? "참모장부터 할 수 있다" : Raidable().Count == 0 ? "육로로 칠 수 있는 일본군 거점이 없다" : G.Members < 14 ? Short(14) : "",
                },
                ["raid"] = new ActionDef("친일 부호 습격", 2, 10, "부대를 이끌고 친일 부호의 재산을 되찾는다. 전투를 치른다")
                {
                    Gain = () => { var z = FirstRich(); return z != null ? Describe(new Effects { ["funds"] = z.Wealth, ["heat"] = 16 }) : Up("군자금"); },
                    Detail = () => FirstRich() != null ? $"{FirstRich().Name} 등 {RichAt(L()).Count}곳" : "",
                    Blocked = () => !May("raid") ? "소대장부터 할 수 있다" : RichAt(L()).Count == 0 ? "알려진 부호가 없다" : G.Members < 4 ? Short(4) : "",
                },
                ["mandate"] = new ActionDef("단체 특수작전", 1, 0, "지도부의 허락을 받아 단체의 이름으로 요인 암살이나 기관 폭파에 나선다. 단체가 자금과 정보, 함께 갈 동지를 댄다")
                {
                    Gain = () => Up("거사 자금 전액") + Up($"정보 +{TeamClue}") + Up("동행할 동지 1명") + Up($"해내면 공적 +{TeamMerit}") + Dn("회의와 다른 일은 멈춤") + Dn("거사 자금만큼 단체 군자금"), Detail = () => "직접 나선다. 명성은 개인의 의거보다 덜 오른다",
                    Blocked = () => !MineAt(L()) ? OurSeat == "" ? "단체 대표를 만나야 허락받을 수 있다" : $"{OurSeat}에 머무는 단체 대표에게 허락받아야 한다" : OpCities().Count == 0 ? "지금은 노릴 곳이 없다" : OpCities().SelectMany(TargetsAt).All(i => FundNeed(Finale.Targets[i]) > G.Funds) ? "단체의 군자금이 모자란다" : "",
                },
                ["squad"] = new ActionDef("특수임무 명령", 1, 0, "동지를 셋까지 뽑아 요인 암살이나 기관 폭파를 맡긴다. 나는 하던 일을 이어 가고, 몇 턴 뒤 결과가 온다")
                {
                    Gain = () => Up("명성") + Up($"거사한 고을의 동포 지지 +{StrikeFavor}") + Describe(new Effects { ["morale"] = 6, ["supAll"] = 1 }) + Dn("자금과 노자"), Detail = () => $"손이 빈 동지 {Crew().Count(Idle)}명. 붙잡히면 구해야 한다",
                    Blocked = () => Room() < 1 ? "더 보낼 수 없다" : !Crew().Any(Idle) ? "보낼 수 있는 동지가 없다" : G.Tasks.Any(x => x.Kind == SquadTask) ? "이미 특수임무를 나간 동지가 있다" : SquadTargets().Count == 0 ? "지금은 노릴 곳이 없다" : SquadTargets().All(i => SquadCost(i, 1) > G.Funds) ? "군자금이 모자란다" : "",
                },
                ["talk"] = new ActionDef("단체·이웃 세력 외교", 0, 0, "상대를 골라 서신, 지원, 협정, 통합을 의논한다") { Gain = () => Up("관계 상승"), Blocked = () => Partners().Count == 0 ? "이야기할 상대가 없다" : "" },
                ["courier"] = new ActionDef("연락원", 1, 0, "한 단체의 편지를 다른 단체의 대표에게 전한다")
                {
                    Title = () => LetterTo != "" ? "편지 전달" : "편지 맡기", Gain = () => LetterTo != "" ? Up($"소지금 +{G.LetterPay}") + Up("명성") + Up("대표와 친밀도") : Up("소지금") + Up("명성") + Up("대표와 친밀도"),
                    Detail = () => LetterTo != "" ? $"받을 곳은 {SeatOf(LetterTo)}의 {Fac(LetterTo).Name}" : "",
                    Blocked = () => LetterTo != "" ? SeatOf(LetterTo) != L() ? $"{Ro(SeatOf(LetterTo))} 가서 전해야 한다" : "" : HostAt(L()) == "" ? "단체의 대표가 머무는 고을에서 맡는다" : CourierRoads().Count == 0 ? "맡길 편지가 없다" : "",
                },
                ["covert"] = new ActionDef("개인 의거", 1, 0, "누구의 명도 받지 않고 홀로 요인 암살이나 기관 폭파에 나선다. 거사를 치를 때까지 다른 일은 할 수 없다")
                {
                    Gain = () => Up("특수작전 수행 모드") + Dn(HasFaction ? "회의와 다른 일은 멈춤" : "다른 일은 멈춤"), Detail = () => $"노릴 곳이 있는 고을: {string.Join(", ", OpCities())}",
                    Blocked = () => Risky(L()) ? "적의 눈앞에서는 모의할 수 없다. 다른 고을에서 착수한다" : OpCities().Count == 0 ? "지금은 노릴 곳이 없다" : "",
                },
                ["clue"] = new ActionDef("거사 정보 입수", 1, 0, "목표의 습관과 경비를 아는 사람을 찾는다. 목표에 가까울수록 잘 들린다")
                {
                    Gain = () => Up("정보 +1"), Detail = () => InOp ? $"정보 {G.Plot.Clue}/{ClueNeed(OpTarget)}, 알아낼 가망 {ClueChance()}%" : "", Blocked = () => !InOp ? "특수작전에 착수해야 한다" : G.Plot.Clue >= ClueNeed(OpTarget) ? "알아낼 것은 다 알아냈다" : "",
                },
                ["fund"] = new ActionDef("거사 자금 마련", 1, 0, "무기 값과 노자, 은신처 삯을 모은다")
                {
                    Gain = () => Up("거사 자금"), Detail = () => InOp ? $"자금 {G.Plot.Fund}/{FundNeed(OpTarget)}" : "", Blocked = () => !InOp ? "특수작전에 착수해야 한다" : G.Plot.Arm > 0 || G.Plot.Fund >= FundNeed(OpTarget) ? "자금은 넉넉하다" : "",
                },
                ["arm"] = new ActionDef("무기 마련", 1, 0, "거사에 쓸 무기를 구한다. 하얼빈, 신한촌, 상하이나 우리 무기고에는 좋은 것이 있다")
                {
                    Gain = () => InOp ? Up(WeaponName(OpTarget)) + (OurStock() || ArmsTown(L()) ? Up("성공률 +6%") : "") : "", Loss = () => InOp ? Dn($"거사 자금 -{FundNeed(OpTarget)}") : "", Detail = () => InOp ? $"구할 가망 {ArmChance()}%" : "",
                    Blocked = () => InOp && G.Plot.Arm > 0 ? "이미 마련했다" : OpWait("arm") != "" ? OpWait("arm") : Risky(L()) ? "적의 땅에서는 구할 수 없다" : "",
                },
                ["ready"] = new ActionDef("현장 답사", 1, 0, "경비가 바뀌는 시간과 빠져나갈 골목을 익힌다. 한 번은 꼭 해야 한다")
                {
                    Gain = () => Up("성공률 +10%") + Up("탈출률 +5%"), Loss = () => G.Purse > 0 ? Dn($"소지금 -{Math.Min(PrepCost, G.Purse)}") : "", Detail = () => $"답사 {PrepOf(G.Op)}/{PrepTop}, 해낼 가망 {PrepChance()}%",
                    Blocked = () => OpWait("ready") != "" ? OpWait("ready") : PrepOf(G.Op) >= PrepTop ? "살필 것은 다 살폈다. 거사만 남았다" : "",
                },
                ["strike"] = new ActionDef("의열 거사", 3, 0, "마침내 결행한다. 성공하든 실패하든 붙잡힐 수 있다")
                {
                    Gain = () => (InOp ? StrikeHope(G.Op) : "") + Describe(new Effects { ["merit"] = OpMerit, ["supAll"] = 1, ["heat"] = 28 }),
                    Detail = () => InOp ? $"{OpName} {StrikeChance(G.Op)}%, 탈출 {EscapeChance(G.Op, true)}%" : "", Blocked = () => OpWait("strike") != "" ? OpWait("strike") : G.Heat >= 45 ? "경계가 삼엄하다. 잠행으로 경계도를 45 아래로 낮춰야 한다" : "",
                },
                ["self"] = new ActionDef("수련", 1, 0, "다섯 능력 가운데 하나를 골라 갈고닦는다")
                {
                    Gain = () => Up("고른 능력 +1"),
                    Detail = () => { var p = Enumerable.Range(0, 5).Select(TrainChance).ToList(); return $"오를 가망 {p.Min()}~{p.Max()}%"; },
                },
                ["biz"] = new ActionDef("사업 운영", 1, 0, "고을마다 정해진 업종 하나를 꾸려 턴마다 수입을 얻는다")
                {
                    Title = () => $"{Trade().Name} 운영", About = () => Trade().Desc,
                    Gain = () => Shop() == null ? Up($"턴마다 수입 {Trade().Income}") : Shop().Level >= ShopTop ? "" : Up("수입 증가"),
                    Loss = () => Shop() == null || Shop().Level < ShopTop ? Dn($"{PurseName} -{BizCost(L())}") : "",
                    Detail = () => Shop() == null ? $"수색 위험 {(Trade().Risk < 3 ? "낮음" : "보통")}" : $"{Of("shop", Shop().Level)}단계, {(Shop().Age == 0 ? "다음 턴에 문을 연다" : $"수입 {BusinessIncome(Shop(), true)}")}",
                    Blocked = () => Shop() != null && Shop().Age == 0 ? "다음 턴에 문을 연다" : Shop() != null && Shop().Level >= ShopTop ? "더 키울 수 없다" : G.Funds < BizCost(L()) ? $"군자금 {BizCost(L())} 필요" : "",
                },
                ["haul"] = new ActionDef("수송", 1, 0, "한 고을에 쌓아 둔 군자금과 대원, 군마, 기관총을 다른 고을로 보낸다")
                {
                    Gain = () => Up("받는 고을의 자원"), Loss = () => Dn("보내는 고을의 자원"), Detail = () => "거리에 따라 1턴부터",
                    Blocked = () => StoreKeys().Count < 2 ? "창고가 있는 고을이 둘은 되어야 한다" : HaulFrom().Count == 0 ? "보낼 것이 없다" : "",
                },
                ["patrol"] = new ActionDef("고을 정비", 1, 0, "고을을 돌며 사람들을 다독이고 살림을 살핀다")
                {
                    Gain = () => (Math.Min(10, Top("base") - G.Base[L()]) is var grow && grow > 0 ? Up($"기반 +{grow}") : "") + Describe(Real(new Effects { ["morale"] = 3, ["merit"] = 3 })), Detail = () => $"{Span(1)}. 지금 기반 {Of("base", G.Base[L()])}", Blocked = NotOurs,
                },
                ["chief"] = new ActionDef("고을 책임자", 0, 0, "이 고을을 맡을 동지를 앉힌다. 기반이 저절로 자라고 이곳의 임무가 쉬워진다")
                {
                    Gain = () => Up("기반 성장") + Up("임무 성공률"), Detail = () => G.Chiefs.TryGetValue(L(), out var c) ? $"지금은 {Name(c)}" : "지금은 비어 있다",
                    Blocked = () => NotOurs() != "" ? NotOurs() : !May("gov") ? "대대장부터 할 수 있다" : !G.Chiefs.ContainsKey(L()) && Heads().Count == 0 ? "맡길 수 있는 동지가 없다" : "",
                },
                ["orders"] = new ActionDef("파견 명령", 0, 0, "동지에게 임무를 맡겨 보낸다. 내 행동력은 쓰지 않는다")
                {
                    Detail = () => $"손이 빈 동지 {Crew().Count(Idle)}명", Blocked = () => !May("orders") ? "중대장부터 할 수 있다" : Room() < 1 ? "동료는 두 무리까지 보낼 수 있다" : !Crew().Any(Idle) ? "보낼 수 있는 동지가 없다" : "",
                },
                ["annex"] = new ActionDef("세력권 편입", 1, 0, "주인 없는 이 고을을 우리 세력권에 넣는다. 지도에 단체 이름이 걸리고 동지를 파견할 수 있다")
                {
                    Gain = () => Up($"{L()} 세력권 편입") + (Lord && Yield(L()) > 0 ? Up($"턴마다 군자금 +{Yield(L())}") : ""), Blocked = () => !Vacant(L()) ? "주인이 없는 고을에서만 할 수 있다" : !May("siege") ? "참모장부터 할 수 있다" : "",
                },
                ["unify"] = new ActionDef("통합 제의", 2, 0, "관계가 깊은 단체에 하나가 되자고 제의한다")
                {
                    Gain = () => Up("대원과 사람") + Describe(new Effects { ["rep"] = 12, ["morale"] = 8 }),
                    Detail = () => Home() != "" ? $"{Fac(Home()).Short}, 받아들일 가망 {UnifyChance(Home())}%" : "단체를 하나로 묶는다",
                    Blocked = () => Home() == "" ? "제의할 독립군 단체가 없다" : !May("unify") ? "참모장부터 할 수 있다" : Rel(Home()) < 75 ? $"관계 75가 필요하다. 지금 {Rel(Home())}" : "",
                },
                ["duty"] = new ActionDef("임무 확인", 0, 0, "이번에 맡은 임무와 하는 법을 다시 듣는다")
                {
                    Gain = () => G.Duty != null ? Describe(new Effects { ["merit"] = G.Duty.Merit }) : "",
                    Detail = () => G.Duty != null ? $"{Data.Work.Duties[G.Duty.Kind].Name} {Shown(G.Duty.Kind, G.Duty.Got)}/{Shown(G.Duty.Kind, G.Duty.Need)}" : "다음 회의에서 받는다", Blocked = () => G.Duty != null ? "" : "맡은 임무가 없다",
                },
                ["propose"] = new ActionDef("건의", 1, 0, "다음 회의까지의 방침을 제안한다. 그 분야 임무의 성공률이 오른다")
                {
                    Gain = () => Describe(new Effects { ["merit"] = 14 }), Detail = () => "받아들여졌을 때 얻는다", Blocked = () => !MineAt(L()) ? "단체 대표가 머무는 고을에서 한다" : G.Used.Contains("propose") ? "이미 건의했다" : "",
                },
                ["join"] = new ActionDef("단체 가입", 1, 0, "이 단체의 대원이 된다. 회의마다 임무를, 턴마다 급료를 받는다")
                {
                    Gain = () => Up("공적과 승진") + Up("급료"), Detail = () => Home() != "" ? $"{Fac(Home()).Name}에 들어간다" : "독립군 단체에 들어간다",
                    Blocked = () => Home() == "" ? "이곳에는 머무는 단체가 없다" : G.LeftFactions.ContainsKey(Home()) ? "한 번 떠난 단체는 다시 받아 주지 않는다" : "",
                },
                ["quit"] = new ActionDef("단체 탈퇴", 1, 0, "단체를 떠나 무소속으로 돌아간다. 신분이 두 단계 내려간다"),
                ["raise"] = new ActionDef("단체 설립", 3, 0, "뜻이 맞는 사람들을 골라 새 단체를 세운다. 병력과 세력권은 그 뒤에 스스로 마련한다")
                {
                    Gain = () => Up("내 단체") + Dn("병력 0명, 세력권 없음") + Dn("소지금을 군자금으로"), Detail = () => $"소지금 {FoundPurse}, 친밀도 {FoundTrust} 이상인 사람 {FoundPeople}명부터. 지금 {Pals().Count}명, 어디에 있든 부를 수 있다",
                    Blocked = () => Risky(L()) ? "적의 눈앞에서는 할 수 없다" : G.Purse < FoundPurse ? "소지금이 모자란다" : Pals().Count < FoundPeople ? "뜻을 함께할 동지가 모자란다" : "",
                },
                ["work"] = new ActionDef("품팔이", 1, 0, "부두와 장터에서 짐을 나르고 품삯을 받는다") { Gain = () => Up("소지금 +5~10") },
                ["rumor"] = new ActionDef("탐문", 1, 0, "사람이 모이는 곳에서 소문을 듣는다. 셋 가운데 하나를 알아낸다") { Gain = () => Up("숨은 인물") + Up("부호의 재산") + Up("정보 +1") },
                ["quest"] = new ActionDef("의뢰", 2, 0, "어려운 사람의 부탁을 들어준다. 실패하면 얻는 것이 없다")
                {
                    Detail = () => Span(1),
                    Gain = () => Up($"{(Lord ? "군자금" : "소지금")} +5~{(Lord ? 27 : 18)}") + Up("명성 +2~4"), Blocked = () => G.Used.Contains("quest") ? "이번 턴에는 더 없다" : "",
                },
                ["feast"] = new ActionDef("식사 모임", 1, 0, "곁에 있는 사람들과 상을 차리고 어울린다")
                {
                    Gain = () => Up($"{(Lord ? "신뢰" : "친밀도")} +6~9") + Describe(Real(new Effects { ["morale"] = 3 })), Loss = () => Dn($"{(Lord ? "군자금" : "소지금")} -{FeastCost()}"), Detail = () => $"곁의 {Folk(L()).Count(Here)}명",
                    Blocked = () => !Folk(L()).Any(Here) ? "곁에 사람이 없다" : G.Used.Contains("feast") ? "이번 턴에 열었다" : Wallet < FeastCost() ? "돈이 모자란다" : "",
                },
                ["rest"] = new ActionDef("잠행", 1, 0, "며칠 몸을 숨긴다. 두 턴 동안 밀정이 찾지 못하고 새 추격대도 나서지 않는다") { Gain = () => Describe(Real(new Effects { ["heat"] = -RestHeat })) + (InOp ? "" : Up("두 턴 동안 자취를 감춤")), Detail = () => InOp ? $"지금 경계도 {Of("heat", G.Heat)}" + (AtTarget && G.Plot.Arm > 0 && G.Plot.Hide != L() ? ". 은신처를 마련한다" : "") : $"지금 경계도 {Of("heat", G.Heat)}, {ChaseAt}부터 추격. {(Covered ? "이미 자취를 감추었다" : $"동포 지지 {Of("favor", FavorOf(L()))}")}" },
            };
        }

        /// <summary>명령을 내릴 수 없는 까닭. 내릴 수 있으면 빈 글자</summary>
        public string Why(string k)
        {
            var a = Actions[k];
            if (Chores.Contains(k) && Sent(k)) return "이미 하고 있다. 턴을 마치면 끝난다";
            if (Parting.Contains(k) && OnHand().Count > 0) return "맡은 일을 먼저 끝내거나 그만두어야 한다";
            if (Bound != "" && (InJail || !OpCommands.Contains(k))) return Bound;
            if (!Can(k)) return HasFaction ? $"{Posts[CommandRank[k]].Name}부터 할 수 있다" : "단체에 들어가야 한다";
            if (G.Ap < a.Ap) return $"행동력 {a.Ap} 필요";
            if (a.Cost > 0 && HasFaction && G.Funds < a.Cost) return $"군자금 {a.Cost} 필요";
            var no = a.Blocked(); return no != "" ? no : Pointless(k, G.Location) ? NoUse : "";
        }
        public bool CanAct(string k) => !Busy && !G.Over && Why(k) == "";

        /// <summary>명령을 실행한다. 파견(orders)과 책임자 임명(chief)은 화면이 따로 받는다.</summary>
        public async Task Act(string k)
        {
            if (k == "orders" || k == "chief" || !CanAct(k)) return;
            if (k == "duty") { await ShowDuty(); return; }
            if (k == "talk") { await Address(); return; }
            Busy = true; bool ok = true; string L = G.Location; var s = Take();
            switch (k)
            {
                case "feast":
                    var guests = Folk(L).Where(Here).OrderByDescending(i => Man(i).Status == Status.In).Take(6).ToList();
                    Pay(FeastCost()); Apply(new Effects { ["morale"] = 3 });
                    foreach (var i in guests) Trust(i, Def(i).Pref == "heart" ? 9 : 6);
                    Done(s, $"{L}에서 상을 차리고 둘러앉았다.", "good", "한 상에 둘러앉았다"); Fx("heal");
                    foreach (var i in guests) await Tale(i);
                    break;
                case "patrol":
                    TakeOn(k, "", 0, 0, 1); break;
                case "rest": Apply(new Effects { ["heat"] = -RestHeat }); TakeCover(); if (AtTarget && G.Plot.Arm > 0 && G.Plot.Hide != L) { G.Plot.Hide = L; Done(s, $"{L}의 뒷골목에 은신처를 마련했다.", "good", "은신처를 마련했다"); } else Done(s, "잠시 몸을 숨겼다.", "", "몸을 숨겼다"); Fx("paper"); break;
                case "annex": G.Taken[L] = G.Turn; Done(s, $"<b>{Josa(L, "을", "를")} {Fac(G.FactionId).Short} 세력권에 넣었다.</b>", "good", "세력권에 넣었다"); Fx("stamp"); break;
                case "biz": if (BusinessAt(L) is Business shop) GrowBusiness(shop.Id, true); else OpenBusiness(L, true); break;
                case "haul": var plan = NewHaul(); ok = await View.Haul(plan) && Ship(plan); break;
                case "self": ok = await Train(); break;
                case "work":
                    int pay = 5 + R.Int(4) + Round(Me.Stats[1] / 40.0); Apply(new Effects { ["purse"] = pay });
                    Done(s, "장터에서 짐을 나르고 품삯을 받았다.", "", "품삯을 받았다"); Fx("coin"); break;
                case "rumor": await Rumor(); break;
                case "quest": ok = await Quest(); break;
                case "propose": ok = await Propose(); break;
                case "join": ok = await JoinFaction(HostAt(L)); break;
                case "quit": ok = await Quit(); break;
                case "raise": ok = await Found(); break;
                case "unify": await Unify(HostAt(L)); break;
                case "covert": ok = await BeginOp(false); break;
                case "mandate": ok = await BeginOp(true); break;
                case "squad": ok = await SendSquad(); break;
                case "courier": ok = await Courier(); break;
                case "clue": ok = await SeekClue(); break;
                case "fund": ok = await RaiseOpFund(); break;
                case "arm": ok = await GetWeapon(); break;
                case "ready": ok = PrepareStrike(); break;
                case "strike": ok = await Strike(); break;
                case "op":
                    var m = MissionAt(L); var r = await Fight(m.Def);
                    if (r == null) { ok = false; break; }
                    s = Take(); Apply(new Effects { ["funds"] = -20 }, true);
                    G.Missions[L] = new MissionSlot { Index = R.Int(Data.War.Missions[Region(L)].Count), Seed = R.Int(1000000), From = G.Turn + (r.Win ? 3 : 2) };
                    if (r.Win && MineAt(L)) AddBase(L, 8);
                    Done(s, "출전에 쓴 식량과 탄약 값을 치렀다.", "", "출전 뒤처리");
                    break;
                case "siege": ok = await Siege(); break;
                case "raid": ok = await Raid(); break;
            }
            if (ok) { G.Ap = Math.Max(0, G.Ap - Actions[k].Ap); G.Used.Add(k); }
            Busy = false; if (await Settled()) return; View.Save(); View.Render();
        }

        static readonly string[] TrainWords = { "병서를 읽고 대형을 그린다", "사격과 총검술을 되풀이한다", "지도와 암호를 익힌다", "장부와 법률을 공부한다", "사람들 앞에서 말하는 법을 연습한다" };

        async Task<bool> Train()
        {
            var S = Data.Rules.Stats;
            var req = new ModalRequest { Title = "무엇을 갈고닦을까", Date = $"{G.Location}, 수련", Style = "picks" };
            var can = Enumerable.Range(0, 5).Where(i => Me.Stats[i] < Top("stat")).ToList();
            foreach (var i in can) req.Choices.Add(new Choice($"{S[i]} {Of("stat", Me.Stats[i])}", $"{TrainWords[i]}. 오를 가망 {TrainChance(i)}%"));
            req.Choices.Add(Choice.Close("그만둔다"));
            int pick = await View.Ask(req); if (pick >= can.Count) return false; int n = can[pick];
            var s = Take(); bool w = R.Next() * 100 < TrainChance(n); if (w) GrowStat(G_Hero, n);
            Done(s, $"{S[n]} 수련에 힘썼다.{(w ? "" : " 아직 몸에 붙지 않았다.")}", w ? "good" : "", w ? "수련 성공" : "아직 몸에 붙지 않았다"); Fx(w ? "good" : "step");
            return true;
        }

        static readonly string[] SmallRumors = { "순사들이 다음 장날에 무리를 지어 움직인다고 한다.", "국경 나루의 배가 며칠째 묶여 있다고 한다.", "열차에 군복 입은 사람이 부쩍 늘었다고 한다." };

        static readonly string[] FarRumors = { "신문 귀퉁이에 만주의 싸움 이야기가 실렸다고 한다.", "농장마다 품삯에서 조금씩 떼어 고국으로 부칠 돈을 모은다고 한다.", "일본 영사관 사람이 동포들의 모임을 엿보고 다닌다고 한다." };

        async Task Rumor()
        {
            var h = G.Men.Where(m => m.Value.Status == Status.Hidden && m.Value.Location == G.Location).Select(m => m.Key).ToList();
            var z = Data.Economy.Rich.Keys.Where(i => RichState(i) == 0 && Data.Economy.Rich[i].Location == G.Location).ToList();
            double p = R.Next() * 100, q = 42 + Me.Stats[2] / 4.0 + (Has(G_Hero, "정탐") ? 10 : 0) + PupilHelp; string t, found = null; var s = Take();
            if (h.Count > 0 && p < q) { found = R.Any(h); Man(found).Status = Status.Found; t = $"{Def(found).Role} {Josa(Name(found), "이", "가")} 이 고을에 머문다는 이야기를 들었다."; }
            else if (z.Count > 0 && p < q + 25) { var r = R.Any(z); G.Rich[r] = 1; var d = Data.Economy.Rich[r]; t = $"{d.Job} {d.Name}의 재산 이야기를 들었다. {d.Desc}"; }
            else if (p < 78) { Apply(new Effects { ["intel"] = 1 }); Track("intel", 1); t = R.Any(Region(G.Location) == "미주" ? FarRumors : SmallRumors); }
            else t = "술잔이 비도록 들을 만한 이야기가 없었다.";
            Done(s, t, found != null ? "good" : "");
            await Tell("들은 소문", G.Location, "기억해 둔다", "market", t, "", found != null ? Mug(found, null) : null, SumBlock(s));
        }

        async Task<bool> Quest()
        {
            var q = Data.Events.Quests[(G.Turn * 7 + Array.IndexOf(Where, G.Location) * 3) % Data.Events.Quests.Count];
            if (await View.Ask(new ModalRequest { Title = q.Name, Date = $"{G.Location}, 어려운 부탁", Art = "village", Text = $"“{q.Ask}”", Choices = { new Choice("맡는다", $"{Data.Rules.Stats[q.Stat]} {Me.Stats[q.Stat]}, 성공 {QuestChance(q)}%. {Describe(QuestGain(q))}{Shame(EventFail)}이번 턴을 마치면 결과가 나온다", style: Choice.Do), Choice.Close("돌아선다") } }) != 0) return false;
            TakeOn("quest", Data.Events.Quests.IndexOf(q).ToString(), 0, 0, 1);
            return true;
        }
        int QuestChance(QuestDef q) => Round(Clamp(54 + (Me.Stats[q.Stat] - q.Difficulty) * 1.2, 10.0, 95.0));
        Effects QuestGain(QuestDef q) => new Effects { [Lord ? "funds" : "purse"] = Round(q.Pay * (Lord ? 1.5 : 1)), ["rep"] = q.Rep };

        async Task<bool> Propose()
        {
            var f = Fac(G.FactionId); var l = f.Leader; var K = Data.Work.Categories.Keys.ToList();
            int Chance(string k) => Round(Clamp(28 + Me.Stats[2] * .35 + (k == f.Bent ? 25 : 0) + (TrustOf(l) - 50) * .4, 5.0, 95.0));
            var req = new ModalRequest { Title = "건의", Date = $"{G.Location}, {f.Name}", Art = "meeting", Text = $"{Name(l)} {f.Title} 앞에서 다음 회의까지의 방침을 제안한다. 받아들여지면 그 분야의 임무 성공률이 10% 오른다." };
            foreach (var k in K) req.Choices.Add(new Choice(PolicyWords[k].name, $"받아들일 가망 {Chance(k)}%"));
            req.Choices.Add(Choice.Close("물러난다"));
            int c = await View.Ask(req); if (c >= K.Count) return false;
            bool ok = R.Next() * 100 < Chance(K[c]); var s = Take();
            if (ok) { G.Policy = new Policy { Category = K[c], By = G_Hero }; Merit(G_Hero, 14); Trust(l, 5); } else Trust(l, -2);
            Done(s, $"건의: {PolicyWords[K[c]].name}. {(ok ? "방침으로 받아들여졌다." : "받아들여지지 않았다.")}", ok ? "good" : "", ok ? "건의가 받아들여졌다" : "건의가 받아들여지지 않았다"); Fx(ok ? "stamp" : "bad");
            return true;
        }
        int TrustOf(string i) => G.Men.TryGetValue(i, out var m) ? m.Trust : 50;

        async Task<bool> JoinFaction(string f)
        {
            var z = Fac(f);
            var words = new List<string> { FactionSay(f), Data.Line(z.Leader, "welcome") }; if (HasFaction) words.Add(Data.Line(z.Leader, "leave"));
            if (await View.Ask(new ModalRequest { Title = $"{z.Name}에 들어간다", Date = G.Location, Style = "story", Blocks = { Block.Mug(z.Leader, Name(z.Leader), z.Title, words) }, Choices = { new Choice("뜻을 함께하겠다고 말한다", style: Choice.Do), Choice.Close("돌아선다") } }) != 0) return false;
            if (HasFaction) Leave();
            Enroll(f); G.Duty = null; Note($"<b>{z.Name}</b>에 들어갔다. 신분은 {Posts[Me.Rank].Name}.", "event"); Fx("stamp");
            await Assign(); if (!Quiet) await ShowDuty();
            return true;
        }

        async Task<bool> Quit()
        {
            if (await View.Ask(new ModalRequest { Title = "단체를 떠날 것인가", Text = Lord ? "부대는 흩어지고, 당신은 다시 혼자가 된다." : "신분이 두 단계 내려가고 동료들의 믿음을 잃는다. 떠난 단체에는 다시 들어갈 수 없다.", Choices = { new Choice("떠난다", style: Choice.Do), Choice.Close("남는다") } }) != 0) return false;
            var s = Take(); var old = Fac(G.FactionId).Name; bool led = Lord; if (led) Disband(); else Leave();
            Done(s, $"{Josa(old, "을", "를")} 떠나 무소속으로 돌아갔다. {Dn(led ? "거느리던 부대와 세력권을 모두 내려놓음" : "동료 친밀도 -15").TrimEnd()}", "event", "단체를 떠났다");
            return true;
        }

        /// <summary>단체를 내려놓고 무소속이 된다.</summary>
        void Disband() { Leave(); G.Mode = "man"; G.Crowned = false; Me.Rank = 0; Me.Merit = 0; G.Purse = Math.Max(G.Purse, 20); }

        public const int FoundTrust = 60, FoundPeople = 2, FoundPurse = 50;
        const int FoundGift = 15, PoachCost = 4;

        /// <summary>무소속일 때 늘 보여 주는 단체 설립 조건과 지금의 형편. 단체에 몸담았거나 갇혔거나 특수작전 중이면 비어 있다.</summary>
        public List<(string name, string value, bool ok)> FoundNeeds()
        {
            var t = new List<(string, string, bool)>(); if (HasFaction || InJail || InOp) return t;
            int pals = Pals().Count, ap = Actions["raise"].Ap; bool open = !Risky(G.Location);
            t.Add(("소지금", $"{G.Purse}/{FoundPurse}", G.Purse >= FoundPurse)); t.Add(($"친밀도 {FoundTrust} 이상 동지", $"{pals}/{FoundPeople}명", pals >= FoundPeople));
            t.Add(("고을", open ? $"{G.Location} 가능" : $"{Josa(G.Location, "은", "는")} 일본군 세력권이라 불가", open)); t.Add(("행동력", $"{G.Ap}/{ap}", G.Ap >= ap));
            return t;
        }

        /// <summary>새 단체에 함께할 사람을 고르고 이름을 지어 단체를 세운다. 사람은 어디에 있든 기별을 받고 모인다.
        /// 병력도 세력권도 없이 시작하므로, 대원을 모으고 빈 고을을 세력권에 넣어야 한다.</summary>
        async Task<bool> Found()
        {
            var L = await View.PickFounders(Pals(), FoundPeople); if (L == null || L.Count < FoundPeople) return false;
            var name = await View.AskFactionName("의군단"); Leave();
            var left = L.Select(i => Man(i).Faction).Where(f => f != "").ToList();
            foreach (var i in L) { var m = Man(i); m.Faction = "me"; m.Status = Status.In; m.Location = G.Location; m.Post = ""; m.Task = m.Idle = 0; }
            G.Funds = G.Purse + L.Count * FoundGift; G.Purse = 0; G.Mode = "lord"; G.FactionId = "me"; G.Name = name; G.Members = 0; G.Budding = true; G.Morale = 65; G.Arms = 1; G.Drill = G.Horses = G.Mg = 0;
            G.Relations = StartRelations("me"); foreach (var f in left) if (G.Relations.ContainsKey(f)) G.Relations[f] = Math.Max(0, G.Relations[f] - PoachCost);
            G.Allies = new List<string>(); G.Duty = null; Me.Faction = "me"; Me.Rank = 0;
            Note($"<b>{G.Location}에서 {Josa(name, "을", "를")} 세웠다.</b> 함께한 사람: {string.Join(", ", L.Select(Name))}.", "event"); Fx("cheer");
            await Tell($"{name}, 첫걸음", G.Location, "앞에 선다", "meeting", $"{string.Join(", ", L.Select(Name))}. 기별을 받은 사람들이 한자리에 모여 이름을 적었다. 아직 병사도 머물 고을도 없다. 뜻을 함께하는 사람들뿐이다.", "", Block.Rich(Up($"동지 {L.Count}명") + Up($"군자금 {G.Funds}") + Dn("병력 0명") + Dn("세력권 없음")), Block.Rich("<size=16>군무에서 대원을 모집하고, 빈 고을을 찾아가 내무에서 세력권에 넣자. 조계와 일본군 세력권에서는 대원을 모집할 수 없다.</size>"));
            return true;
        }

        async Task Unify(string f)
        {
            var z = Fac(f); var s = Take();
            if (!(R.Next() * 100 < UnifyChance(f)))
            {
                RelUp(f, -6); Done(s, $"{Josa(z.Name, "이", "가")} 통합을 미루었다.");
                await Tell("아직은 때가 아니다", G.Location, "다시 찾아오겠다", "meeting", $"{Name(z.Leader)} {Josa(z.Title, "은", "는")} 오래 말이 없었다. 뜻은 같으나 따르는 이들의 마음이 아직 모이지 않았다고 한다.", "", SumBlock(s)); return;
            }
            var r = G.Factions[f]; r.Merged = true; var seat = SeatOf(f); Fold(f, G.FactionId);
            foreach (var m in G.Men.Values.Where(m => m.Faction == f)) { m.Faction = G.FactionId; m.Status = Status.In; m.Trust = Math.Max(52, m.Trust); m.Idle = 0; m.Post = ""; }
            var gain = new Effects { ["members"] = Round(r.Members * .35), ["funds"] = Round(r.Funds * .5), ["horse"] = r.Horses, ["mg"] = Math.Min(1, r.Mg) };
            Welcome(f, seat, gain); Apply(new Effects { ["rep"] = 12, ["morale"] = 8 }, true); Merit(G_Hero, 60);
            Done(s, $"<b>{Josa(z.Name, "이", "가")} {Josa(Fac(G.FactionId).Name, "과", "와")} 하나가 되었다.</b>", "good"); Fx("cheer");
            await Tell("하나의 이름 아래", G.Location, "함께 가자", "meeting", $"밤을 새운 회의 끝에 {Josa(z.Name, "이", "가")} 뜻을 합쳤다. {seat}의 사람들이 이제 당신과 함께 움직이고, 그곳은 우리 세력권이 되었다. 그쪽의 대원과 돈은 그 고을 창고에 있다.", "", SumBlock(s));
        }

        static readonly string[] SiegeForce = { "inf", "inf", "jmg", "guard", "gun", "off", "cav", "inf", "inf", "gun", "jmg", "inf" };

        // ── 국내 진공 ──
        /// <summary>국내로 함께 들어갈 수 있는 세력. 미주를 뺀 독립군 단체와 만주의 중국 세력이다.</summary>
        IEnumerable<string> Comrades => Others.Concat(Warlords);
        public int Joined => HasFaction ? Comrades.Count(Allied) : 0;
        public int JoinedTop => Comrades.Count();
        double Union => (double)Joined / Math.Max(1, JoinedTop);
        bool Inland(string l) => Region(l) == "국내";
        /// <summary>함께 싸우러 오는 연합 부대의 수</summary>
        public int Rally(string l) => l == Finale.City ? Round(8 * Union) : Inland(l) ? Round(3 * Union) : 0;
        /// <summary>싸우는 동안 몰려오는 일본군 증원의 수. 손잡은 세력이 곳곳에서 일본군을 붙들어 두면 줄어든다. 경성은 맞닿은 고을에 일본군이 남아 있는 만큼 더 온다.</summary>
        public int Relief(string l) => l == Finale.City ? Pl(l).Adjacent.Count(Risky) + Round(6 * (1 - Union)) : Inland(l) ? Round(3 * (1 - Union)) : 0;
        double Might(string l) => l == Finale.City ? 2.4 + 3.6 * (1 - Union) * (1 - Union) : Inland(l) ? 1 + .6 * (1 - Union) : 1; // 경성은 홀로 치면 여섯 배, 모두 손잡으면 두 배 남짓
        /// <summary>처음부터 지키고 있는 일본군의 수. 열 명 단위로 어림한다.</summary>
        public int Defenders(string l) => Round(SiegeForce.Take(SiegeUnits(l)).Sum(k => Data.Army.Foes[k].Men) * Might(l) * Diff.Hp / 10.0) * 10;
        List<Wave> Reinforce(string l, int seed)
        {
            var kinds = Enumerable.Range(0, Relief(l)).Select(n => SiegeForce[n % 4 == 3 ? 6 : n % 4]).ToList(); var r = new Rng(seed + 7);
            return kinds.Select((k, n) => (k, n)).GroupBy(x => x.n / 3).Select(g => new Wave { Turn = 3 + g.Key * 2, Foes = g.Select(x => new FoeSpawn(x.k, 11, 1 + r.Int(7))).ToList() }).ToList();
        }

        public BattleDef SiegeDef(string l, int seed)
        {
            bool capital = l == Finale.City;
            return new BattleDef
            {
                Id = "s", Limit = capital ? 1 : 36, Might = Might(l), Allies = Rally(l), AllyMen = capital ? 10 : 0, Name = capital ? $"{l} 탈환전" : $"{l} 공격", Desc = capital ? $"{l}에서 일본군을 모두 몰아낸다. {Pl(l).Desc}" : $"{l}의 일본군 수비대를 물리친다. {Pl(l).Desc}", Seed = seed, Season = Season, Time = "dawn", Music = "epic", Turns = capital ? 16 : 12, Guard = true, Waves = Reinforce(l, seed),
                Foes = PlaceFoes(SiegeForce.Take(SiegeUnits(l)), seed), Reward = SiegeReward(l), Date = $"{Today}, {l}",
                After = $"{l}에 태극기가 올랐다. 장터의 사람들이 처음에는 문틈으로, 이윽고 길가로 나와 깃발을 올려다보았다.",
            };
        }

        async Task<bool> Siege()
        {
            var L = Raidable();
            var req = new ModalRequest { Title = "어디를 공격할 것인가", Date = G.Location, Art = "march", Text = "일본군 거점을 쳐서 고을을 우리 세력권에 넣는다. 이겨도 일본군이 곧 되찾으러 온다. 정면으로 붙는 만큼 위험이 크다. 부대는 육로로만 나아간다. 국내에서는 손잡은 단체와 중국 세력이 많을수록 함께 싸우는 부대가 늘고, 일본군의 증원이 줄어든다." };
            foreach (var x in L) req.Choices.Add(new Choice(x, $"{(Pl(x).Thrust != "" && x != Finale.City ? "국내 진공의 목표. " : "")}적 {SiegeUnits(x)}개 부대, 약 {Defenders(x)}명. {Describe(SiegeReward(x))}{(Rally(x) > 0 ? Up($"연합 부대 {Rally(x)}개가 함께 싸움") : "")}{(Relief(x) > 0 ? Dn($"일본군 증원 {Relief(x)}개 부대") : "")}{Shame(BattleFail(SiegeReward(x)["rep"], false), "패하면")}"));
            req.Choices.Add(Choice.Close("그만둔다"));
            int c = await View.Ask(req); if (c >= L.Count) return false;
            var l = L[c]; bool capital = l == Finale.City; var r = await Fight(SiegeDef(l, R.Int(1000000)));
            if (r == null) return false;
            var s = Take(); Apply(new Effects { ["funds"] = -30 }, true);
            if (r.Win)
            {
                var f = Own(l); var camp = StoreOf(G.Location); G.Owner[l] = ""; G.Garrison[l] = 0; G.Base[l] = Math.Min(100, Round(G.Base[l] * .6) + Aid(l) * 3); G.Taken[l] = G.Turn; Merit(G_Hero, 40); Apply(new Effects { ["supAll"] = capital ? 6 : 2 }, true); if (!capital) await Station(l, camp); Go(l);
                Done(s, $"<b>{Josa(l, "을", "를")} {Fac(f).Short}에게서 되찾아 {Fac(G.FactionId).Short} 세력권에 넣었다.</b>", "good", $"{l} 탈환");
            }
            else { if (!capital) G.Garrison[l] = Math.Max(6, G.Garrison[l] - 4); Done(s, $"{l} 공격에 든 식량과 탄약 값을 치렀다. {(capital ? "총독부는 곧바로 빈자리를 다른 군대로 채웠다" : "적의 수비대가 줄었다")}.", "", $"{l} 공격 실패"); }
            return true;
        }

        /// <summary>되찾은 고을에 싸운 부대를 얼마나 남길지 정한다. 나머지는 떠나온 고을로 돌아간다.</summary>
        async Task Station(string l, Store camp)
        {
            var (men, horses, mg) = force; if (men < 1 || camp == StoreOf(l)) return; int half = (men + 1) / 2;
            string Sub(int n) => n == 0 ? Dn($"{Josa(l, "을", "를")} 지킬 병력이 없음") : Up($"{l} 대원 {n * 10}명") + (men > n ? $"나머지 {(men - n) * 10}명은 돌아간다" : "군마와 기관총도 함께 머문다");
            int c = await View.Ask(new ModalRequest { Title = "얼마나 남겨 둘 것인가", Date = l, Art = "crowd", Text = $"{l}에 창고가 생겼다. 고을은 그곳에 머무는 대원이 지킨다. 남긴 대원의 유지비도 {l}에서 나간다.", Choices = { new Choice("절반을 남긴다", Sub(half)), new Choice("모두 남긴다", Sub(men)), new Choice("남기지 않는다", Sub(0)) } });
            if (c == 2) return; bool all = c == 1; Pour(Draw(camp, 0, all ? men : half, all ? horses : horses / 2, all ? mg : mg / 2), StoreOf(l));
        }

        async Task<bool> Raid()
        {
            var z = RichAt(G.Location); var rich = Data.Economy.Rich;
            var req = new ModalRequest { Title = "누구를 칠 것인가", Date = G.Location, Art = "mansion", Text = "부대를 이끌고 가면 동지가 붙잡힐 위험 대신 전투를 치른다." };
            foreach (var i in z) req.Choices.Add(new Choice($"{rich[i].Job} {rich[i].Name}", $"{rich[i].Desc} {Describe(new Effects { ["funds"] = rich[i].Wealth, ["heat"] = 16 })}"));
            req.Choices.Add(Choice.Close("돌아간다"));
            int c = await View.Ask(req); if (c >= z.Count) return false;
            var r = await Fight(RaidDef(z[c])); if (r == null) return false;
            var s = Take(); Apply(new Effects { ["funds"] = -10 }, true);
            if (r.Win) { G.Rich[z[c]] = 2; G.Earned["rob"] = Earned("rob") + rich[z[c]].Wealth; }
            Done(s, "출전에 쓴 식량과 탄약 값을 치렀다.", "", "출전 뒤처리");
            return true;
        }

        // ── 이동 ──
        void Go(string l) { G.Location = l; Me.Location = l; Selected = l; }

        /// <summary>행동력이 닿는 데까지 가고, 남은 길은 기억해 둔다. 도착하면 true</summary>
        public async Task<bool> Travel(string to, string spot = "")
        {
            if (Busy || InJail || G.Over || to == G.Location) return false;
            if (Tied) { View.Toast("맡은 일이 끝날 때까지 떠날 수 없다"); return false; }
            if (G.Ap < 1) { View.Toast("행동력이 없다"); return false; }
            int need = NextFare(to); if (need == 0) { View.Toast($"{Ro(to)} 가는 길이 없다"); return false; }
            if (G.Ap < need) { G.Destination = to; G.DestinationSpot = spot ?? ""; View.Toast($"먼 길이라 행동력 {need}이 필요하다. 다음 턴에 이어서 떠난다"); View.Save(); View.Render(); return false; }
            G.Destination = to; G.DestinationSpot = spot ?? "";
            foreach (var s in Route(G.Location, to))
            {
                if (G.Ap < Fare(G.Location, s) || G.Over) break;
                var was = G.Location; int arm = G.Plot.Arm; await Move(s);
                if (G.Location != s || G.Location == was || G.Plot.Arm < arm) break; // 검문에서 무기를 잃으면 멈춘다
            }
            if (G.Over) return false;
            bool there = G.Location == to;
            if (there) G.Destination = G.DestinationSpot = ""; else if (G.Destination != "") View.Toast($"{Ro(to)} 가는 길. 행동력 {Hops(G.Location, to)}이 더 든다");
            Selected = G.Location; View.Save(); View.Render();
            return there;
        }

        public async Task Move(string to)
        {
            if (Busy || InJail || G.Over || Tied || to == G.Location) return;
            if (!Pl(G.Location).Adjacent.Contains(to)) { View.Toast($"{G.Location}에서 {Ro(to)} 바로 가는 길이 없다"); return; }
            int fare = Fare(G.Location, to); if (G.Ap < fare) { View.Toast(G.Ap < 1 ? "행동력이 없다" : $"행동력 {fare}이 필요하다"); return; }
            Busy = true; var from = G.Location; Go(to); G.Ap -= fare; G.Plot.Hide = ""; G.Cover = 0;
            Fx(Safe(to) || Safe(from) || Region(to) == "만주" || Region(to) == "중국" || Region(to) == "국내" ? "whistle" : "step");
            if (Pl(to).Heat != 0 && Risky(to)) Apply(new Effects { ["heat"] = Pl(to).Heat * 2 + FameLevel });
            Note($"{from}에서 {Ro(to)} 이동했다."); View.Render();
            if (InOp && G.Plot.Arm > 0 && (Risky(to) || AtTarget)) await Gate();
            await Intercept(); Busy = false; if (await Settled()) return; View.Save(); View.Render();
        }
    }
}
