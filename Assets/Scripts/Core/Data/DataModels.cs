using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace IndependenceWar.Core
{
    /// <summary>효과 묶음. "funds": 30, "heat": -5, "rel:hong": 10 처럼 항목 이름과 변화량을 담는다.</summary>
    public sealed class Effects : Dictionary<string, int>
    {
        public Effects() { }
        public Effects(IDictionary<string, int> other) : base(other) { }
        public int Get(string key) => TryGetValue(key, out var v) ? v : 0;
        public void Plus(string key, int v) => this[key] = Get(key) + v;
    }

    // ── 균형 ──
    public sealed class Difficulty
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("hp")] public double Hp;
        [JsonProperty("atk")] public double Atk;
        [JsonProperty("grow")] public double Grow;
        [JsonProperty("foes")] public int Foes;
    }

    public sealed class BalanceFile
    {
        [JsonProperty("ap")] public int ActionPoints;
        [JsonProperty("turns")] public int Turns;
        [JsonProperty("difficulty")] public Dictionary<string, Difficulty> Difficulty;
    }

    // ── 고을과 세력 ──
    public sealed class Place
    {
        /// <summary>지도판. 태평양이 너무 넓어 동아시아(빈 글자)와 미주(us)를 따로 그린다. tools/worldmap.py와 같은 값이다.</summary>
        public static readonly Dictionary<string, MapZone> Zones = new Dictionary<string, MapZone>
        {
            [""] = new MapZone { Name = "동아시아", File = "map", Width = 3000, Height = 3500, Cols = 3, Rows = 4, FirstZoom = 2, MaxZoom = 3.4f, Port = "상하이" },
            ["us"] = new MapZone { Name = "미주", File = "map_us", Width = 11100, Height = 4860, Cols = 2, Rows = 1, FirstZoom = .17f, MaxZoom = .5f, Port = "하와이" },
        };

        /// <summary>놓인 지도판</summary>
        [JsonProperty("zone")] public string Zone = "";
        /// <summary>멀어서 행동력이 더 드는 이웃. 없으면 1이 든다</summary>
        [JsonProperty("long")] public Dictionary<string, int> Long = new Dictionary<string, int>();

        [JsonProperty("reg")] public string Region;
        [JsonProperty("x")] public float X;
        [JsonProperty("y")] public float Y;
        [JsonProperty("own")] public string Owner = "";
        /// <summary>실제 역사에 따라 주인이 바뀌는 때. "1927-03b:gmd"는 1927년 3월 하순에 국민당으로 바뀐다는 뜻이다. 첫 주인은 own에 있다.</summary>
        [JsonProperty("rule")] public string[] Rule = new string[0];
        (int At, string Who)[] reign;
        /// <summary>주인이 바뀌는 턴과 새 주인. 이른 차례다.</summary>
        [JsonIgnore] public (int At, string Who)[] Reign => reign ??= Rule.Select(x => { var p = x.Split(':'); bool late = p[0].EndsWith("b"); var d = p[0].TrimEnd('b').Split('-'); return (GameSession.TurnOf(int.Parse(d[0]), int.Parse(d[1]), late), p[1]); }).ToArray();
        [JsonProperty("gar")] public int Garrison;
        [JsonProperty("base")] public int Base;
        [JsonProperty("adj")] public string[] Adjacent;
        [JsonProperty("lab")] public string LabelSide;
        [JsonProperty("sc")] public string Scene;
        [JsonProperty("desc")] public string Desc;
        [JsonProperty("train")] public int Train;
        [JsonProperty("recruit")] public int Recruit;
        [JsonProperty("fund")] public int Fund;
        [JsonProperty("intel")] public int Intel;
        [JsonProperty("heat")] public int Heat;
        [JsonProperty("arms")] public int Arms;
        /// <summary>이 고을에서 꾸릴 수 있는 사업 하나. economy.json의 열쇠</summary>
        [JsonProperty("biz")] public string Trade;
        /// <summary>우리말 방송을 할 수 있는 해. 0이면 방송국이 없다</summary>
        [JsonProperty("radio")] public int Radio;
        [JsonProperty("safe")] public int SafeFlag;
        /// <summary>조계, 중국 땅, 러시아 땅처럼 일본군이 들어오지 못하는 곳을 부르는 말</summary>
        [JsonProperty("realm")] public string Realm = "";
        /// <summary>지역 이름만으로는 알 수 없는 땅의 나라. 추격이 없는 곳은 Realm에 적는다.</summary>
        [JsonProperty("land")] public string Land = "";
        /// <summary>일본군에게 넘어가는 턴. 0이면 넘어가지 않는다</summary>
        [JsonProperty("fall")] public int Fall;
        [JsonProperty("lon")] public float Longitude;
        [JsonProperty("lat")] public float Latitude;
        /// <summary>이웃 가운데 바닷길로 이어진 곳</summary>
        [JsonProperty("sea")] public string[] Sea = new string[0];
        /// <summary>이곳에서 있었던 실제 역사</summary>
        [JsonProperty("hist")] public string History = "";
        /// <summary>13도 가운데 이 도시가 대표하는 도. 아니면 빈 글자</summary>
        [JsonProperty("do")] public string Province = "";
        /// <summary>국내 진공 작전의 목표였던 까닭. 아니면 빈 글자</summary>
        [JsonProperty("jin")] public string Thrust = "";
        [JsonProperty("gov")] public SeatDef Gov;
        /// <summary>외국 땅인가. 점령까지 따지려면 GameSession.Safe를 쓴다</summary>
        [JsonIgnore] public bool Safe => SafeFlag != 0;
    }

    /// <summary>축척이 고른 지도 한 판. 너비와 높이는 km, 배율은 1km가 차지하는 화면 크기다.</summary>
    public sealed class MapZone
    {
        public string Name, File, Port; public float Width, Height, FirstZoom, MaxZoom; public int Cols, Rows;
    }

    /// <summary>임시정부가 머문 도시. At 턴에 옮겨 온다.</summary>
    public sealed class SeatDef
    {
        [JsonProperty("at")] public int At;
        [JsonProperty("t")] public string Text;
    }

    public sealed class Faction
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("n")] public string Name;
        [JsonProperty("s")] public string Short;
        [JsonProperty("h")] public string Mark;
        /// <summary>K 독립군, C 중국과 러시아 세력, J 일본군</summary>
        [JsonProperty("side")] public string Side;
        [JsonProperty("col")] public string Color;
        [JsonProperty("lead")] public string Leader;
        [JsonProperty("t")] public string Title;
        [JsonProperty("members")] public int Members;
        [JsonProperty("funds")] public int Funds;
        [JsonProperty("home")] public string Home;
        [JsonProperty("bent")] public string Bent = "";
        [JsonProperty("d")] public string Desc;
        [JsonProperty("perk")] public string Perk = "";
        [JsonProperty("pk")] public string PerkKey = "";
        /// <summary>바다 건너의 단체. 경성 탈환의 연합에는 셈하지 않는다</summary>
        [JsonProperty("far")] public int FarFlag;
        [JsonIgnore] public bool Far => FarFlag != 0;
        /// <summary>개편으로 이름을 바꾼 단체의 소개말. 자료에는 없고 실행 중에만 채운다</summary>
        [JsonIgnore] public string Intro;
        public Faction Clone() => (Faction)MemberwiseClone();
    }

    /// <summary>단체 개편 사건(reforms.json). 턴마다 하나</summary>
    public sealed class ReformEvent
    {
        [JsonProperty("t")] public string Title;
        [JsonProperty("art")] public string Art;
        [JsonProperty("mus")] public string Music;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("c")] public List<ReformChoice> Choices = new List<ReformChoice>();
    }

    public sealed class ReformChoice
    {
        [JsonProperty("t")] public string Text;
        [JsonProperty("note")] public string Note = "";
        [JsonProperty("e")] public Effects Effects;
        /// <summary>새로 서는 단체. 비어 있으면 아무 단체도 바뀌지 않는다</summary>
        [JsonProperty("make")] public List<ReformMake> Make = new List<ReformMake>();
    }

    public sealed class ReformMake
    {
        /// <summary>모이는 단체. 앞에 있을수록 먼저 새 이름을 잇는다</summary>
        [JsonProperty("from")] public List<string> From = new List<string>();
        [JsonProperty("n")] public string Name;
        [JsonProperty("s")] public string Short;
        [JsonProperty("h")] public string Mark;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("say")] public string Say;
    }

    public sealed class GroupsFile
    {
        [JsonProperty("relationGroups")] public Dictionary<string, string[]> RelationGroups;
        [JsonProperty("relationNames")] public Dictionary<string, string> RelationNames;
        [JsonProperty("nearby")] public Dictionary<string, string[]> Nearby;
        [JsonProperty("called")] public Dictionary<string, string[]> Called;
        [JsonProperty("holdTo")] public Dictionary<string, int> HoldTo;
    }

    // ── 사람 ──
    public sealed class PersonDef
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("face")] public string Face;
        [JsonProperty("age")] public int Age;
        [JsonProperty("role")] public string Role;
        [JsonProperty("loc")] public string Location;
        [JsonProperty("st")] public int[] Stats;
        [JsonProperty("tr")] public string[] Traits;
        [JsonProperty("pref")] public string Pref;
        [JsonProperty("hard")] public int Hard;
        [JsonProperty("bio")] public string Bio;
        [JsonProperty("say")] public string Say = "";
        [JsonProperty("fac")] public string Faction = "";
        [JsonProperty("real")] public int RealFlag;
        [JsonProperty("lord")] public int LordFlag;
        [JsonIgnore] public bool Real => RealFlag != 0;
        [JsonIgnore] public bool Lord => LordFlag != 0;
    }

    public sealed class Link
    {
        [JsonProperty("a")] public string A;
        [JsonProperty("b")] public string B;
        [JsonProperty("why")] public string Why;
    }

    public sealed class RelationsFile
    {
        [JsonProperty("bonds")] public List<Link> Bonds;
        [JsonProperty("rivals")] public List<Link> Rivals;
        [JsonProperty("leadSprites")] public Dictionary<string, string> LeadSprites;
    }

    public sealed class TraitDef
    {
        [JsonProperty("d")] public string Desc;
        [JsonProperty("f")] public string[] For = new string[0];
    }

    public sealed class RankDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("merit")] public int Merit;
    }

    public sealed class PostDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("merit")] public int Merit;
        [JsonProperty("pay")] public int Pay;
        [JsonProperty("units")] public int Units;
        [JsonProperty("d")] public string Desc;
    }

    public sealed class PeopleRulesFile
    {
        [JsonProperty("stats")] public string[] Stats;
        [JsonProperty("prefs")] public Dictionary<string, string> Prefs;
        [JsonProperty("traits")] public Dictionary<string, TraitDef> Traits;
        [JsonProperty("ranks")] public RankDef[] Ranks;
        [JsonProperty("posts")] public PostDef[] Posts;
    }

    // ── 임무와 자금 ──
    public sealed class TaskDef
    {
        [JsonProperty("cat")] public string Category;
        [JsonProperty("n")] public string Name;
        [JsonProperty("w")] public double[] Weights;
        [JsonProperty("diff")] public double Difficulty;
        [JsonProperty("day")] public int Days;
        [JsonProperty("cost")] public int Cost;
        [JsonProperty("heat")] public int Heat;
        [JsonProperty("risk")] public double Risk;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("at")] public string[] Regions;
        [JsonProperty("tgt")] public int NeedsRich;
        [JsonProperty("inv")] public int NeedsStake;
        [JsonProperty("arms")] public int ArmsDeal;
        [JsonProperty("jail")] public int NeedsJailed;
        [JsonProperty("fac")] public int NeedsFaction;
        /// <summary>1이면 어느 나라를 상대할지 고른다</summary>
        [JsonProperty("nat")] public int Nation;
        /// <summary>지지를 얻을 연합국. us 미국, su 러시아, cn 중국</summary>
        [JsonProperty("ally")] public string Ally = "";
    }

    public sealed class DutyDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("unit")] public string Unit;
        [JsonProperty("need")] public int Need;
        [JsonProperty("perRank")] public int PerRank;
        [JsonProperty("merit")] public int Merit;
    }

    public sealed class TasksFile
    {
        [JsonProperty("categories")] public Dictionary<string, string> Categories;
        [JsonProperty("tasks")] public Dictionary<string, TaskDef> Tasks;
        [JsonProperty("duties")] public Dictionary<string, DutyDef> Duties;
    }

    public sealed class BusinessDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("k")] public string Kind;
        [JsonProperty("cost")] public int Cost;
        [JsonProperty("in")] public double Income;
        [JsonProperty("sw")] public double Swing;
        [JsonProperty("risk")] public double Risk;
        [JsonProperty("st")] public int Stat;
        [JsonProperty("d")] public string Desc;
    }

    public sealed class RichDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("job")] public string Job;
        [JsonProperty("loc")] public string Location;
        [JsonProperty("wealth")] public int Wealth;
        [JsonProperty("guard")] public int Guard;
        [JsonProperty("d")] public string Desc;
    }

    public sealed class EconomyFile
    {
        [JsonProperty("business")] public Dictionary<string, BusinessDef> Business;
        [JsonProperty("rich")] public Dictionary<string, RichDef> Rich;
    }

    // ── 사건 ──
    public sealed class ChoiceDef
    {
        [JsonProperty("t")] public string Text;
        /// <summary>단체에 속하지 않은 사람에게 보이는 글. 없으면 Text를 쓴다.</summary>
        [JsonProperty("alone")] public string Alone;
        [JsonProperty("e")] public Effects Effects;
        /// <summary>0이면 반드시 이루어지고, 아니면 성공 확률(%)이다.</summary>
        [JsonProperty("p")] public int Chance;
        [JsonProperty("ok")] public Effects Success;
        [JsonProperty("ng")] public Effects Failure;
    }

    public sealed class StoryEvent
    {
        [JsonProperty("t")] public string Title;
        [JsonProperty("art")] public string Art;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("mus")] public string Music;
        [JsonProperty("c")] public List<ChoiceDef> Choices = new List<ChoiceDef>();
        [JsonProperty("battle")] public string Battle;
        [JsonProperty("next")] public string Next;
        /// <summary>지도가 바뀌는 사건. 1 신한촌 함락, 2 연해주 철수, 3 만주사변</summary>
        [JsonProperty("fall")] public int Fall;
        /// <summary>history.json에서만 쓴다. 조직을 움직일 수 없는 개인의 선택지</summary>
        [JsonProperty("my")] public List<ChoiceDef> Mine;
        [JsonProperty("support")] public ChoiceDef Support;
        /// <summary>이벤트 미션(missions.json). 이때 Choices는 몸이 묶여 소식만 들을 때 쓴다</summary>
        [JsonProperty("mission")] public string Mission;
        public StoryEvent Clone() => (StoryEvent)MemberwiseClone();
    }

    /// <summary>세 단계로 치르는 이벤트 미션. 성공한 단계가 많을수록 미국의 지지가 크게 오른다.</summary>
    public sealed class EventMissionDef
    {
        [JsonProperty("n")] public string Name;
        /// <summary>이곳(지역이나 고을)에 있으면 성공률이 오른다</summary>
        [JsonProperty("reg")] public string Region;
        [JsonProperty("where")] public string Where;
        /// <summary>성공한 단계 수마다의 미국 지지도</summary>
        [JsonProperty("reward")] public int[] Reward;
        [JsonProperty("refuse")] public int Refuse;
        [JsonProperty("steps")] public List<MissionStep> Steps;
        [JsonProperty("ends")] public List<EndingDef> Ends;
    }

    public sealed class MissionStep
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("art")] public string Art;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("c")] public List<MissionWay> Ways;
        [JsonProperty("ok")] public string Success;
        [JsonProperty("ng")] public string Failure;
    }

    public sealed class MissionWay
    {
        [JsonProperty("t")] public string Text;
        [JsonProperty("st")] public int Stat;
        [JsonProperty("diff")] public int Difficulty;
    }

    public sealed class QuestDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("ask")] public string Ask;
        [JsonProperty("stat")] public int Stat;
        [JsonProperty("diff")] public int Difficulty;
        [JsonProperty("pay")] public int Pay;
        [JsonProperty("rep")] public int Rep;
        [JsonProperty("done")] public string Done;
    }

    public sealed class TaleDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("e")] public Effects Effects;
    }

    public sealed class EndingDef
    {
        [JsonProperty("t")] public string Title;
        [JsonProperty("d")] public string Desc;
    }

    public sealed class EventsFile
    {
        [JsonProperty("story")] public Dictionary<int, StoryEvent> Story;
        [JsonProperty("finale")] public StoryEvent Finale;
        [JsonProperty("after13")] public StoryEvent AfterDefeat;
        [JsonProperty("random")] public List<StoryEvent> Random;
        [JsonProperty("lives")] public List<StoryEvent> Lives;
        /// <summary>단체에 속하지 않은 사람이 겪는 작은 일</summary>
        [JsonProperty("loneLives")] public List<StoryEvent> LoneLives;
        [JsonProperty("memberStory")] public Dictionary<int, List<ChoiceDef>> MemberStory;
        [JsonProperty("memberRandom")] public List<List<ChoiceDef>> MemberRandom;
        [JsonProperty("quests")] public List<QuestDef> Quests;
        [JsonProperty("tales")] public Dictionary<string, TaleDef> Tales;
        [JsonProperty("endings")] public Dictionary<string, EndingDef> Endings;
        [JsonProperty("lifeEndings")] public Dictionary<string, EndingDef> LifeEndings;
    }

    // ── 결말 ──
    public sealed class AllyDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("start")] public int Start;
    }

    /// <summary>from 턴부터 연합국 지지도가 오를 수 있는 한계</summary>
    public sealed class SupportCap
    {
        [JsonProperty("from")] public int From;
        [JsonProperty("cap")] public int Cap;
        [JsonProperty("d")] public string Desc = "";
    }

    public sealed class TargetDef
    {
        [JsonProperty("n")] public string Name;
        /// <summary>kill 요인 암살, blast 기관 폭파</summary>
        [JsonProperty("k")] public string Kind;
        [JsonProperty("loc")] public string Location;
        [JsonProperty("guard")] public int Guard;
        [JsonProperty("from")] public int From = 1;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("ok")] public string Success;
    }

    public sealed class PrisonScene
    {
        /// <summary>이 턴의 시기에 겪는다. 0이면 붙잡힌 직후</summary>
        [JsonProperty("turn")] public int Turn;
        [JsonProperty("t")] public string Title;
        [JsonProperty("art")] public string Art;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("c")] public List<ChoiceDef> Choices;
    }

    public sealed class FinalDef
    {
        /// <summary>비어 있으면 등급에 따른 제목을 쓴다.</summary>
        [JsonProperty("t")] public string Title;
        [JsonProperty("art")] public string Art;
        [JsonProperty("d")] public string Desc;
    }

    public sealed class EndingsFile
    {
        [JsonProperty("allies")] public Dictionary<string, AllyDef> Allies;
        /// <summary>지지도가 이 값을 넘어야 한다.</summary>
        [JsonProperty("supportOver")] public int SupportOver;
        [JsonProperty("supportCaps")] public List<SupportCap> SupportCaps;
        [JsonProperty("city")] public string City;
        /// <summary>특수작전에 실패하고 붙잡혔을 때 형무소에서 보내는 턴</summary>
        [JsonProperty("jailTurns")] public int JailTurns;
        [JsonProperty("targets")] public Dictionary<string, TargetDef> Targets;
        /// <summary>군무에서 얻는 정보. 목표의 갈래(kill, blast)마다 네 가지</summary>
        [JsonProperty("clues")] public Dictionary<string, List<string>> Clues;
        [JsonProperty("prison")] public List<PrisonScene> Prison;
        [JsonProperty("endings")] public Dictionary<string, FinalDef> Endings;
    }

    // ── 전투 ──
    public sealed class FoeSpawn
    {
        [JsonProperty("kind")] public string Kind;
        [JsonProperty("c")] public int C;
        [JsonProperty("r")] public int R;
        [JsonProperty("name")] public string Name;
        public FoeSpawn() { }
        public FoeSpawn(string kind, int c, int r) { Kind = kind; C = c; R = r; }
    }

    public sealed class Wave
    {
        [JsonProperty("turn")] public int Turn;
        [JsonProperty("foes")] public List<FoeSpawn> Foes;
        [JsonIgnore] public bool Done;
    }

    /// <summary>한 번의 전투를 정하는 값. 모든 전투는 섬멸전이다. 역사 전투는 battles.json에서 읽고, 나머지는 규칙이 그때그때 만든다.</summary>
    public sealed class BattleDef
    {
        [JsonIgnore] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("date")] public string Date;
        [JsonProperty("desc")] public string Desc;
        [JsonProperty("season")] public string Season;
        [JsonProperty("time")] public string Time = "day";
        [JsonProperty("mus")] public string Music;
        [JsonProperty("ambush")] public int Ambush;
        [JsonProperty("turns")] public int Turns;
        [JsonProperty("map")] public string[] Map;
        [JsonProperty("spawn")] public int[][] Spawn;
        [JsonProperty("ally")] public int Allies;
        [JsonProperty("foes")] public List<FoeSpawn> Foes;
        [JsonProperty("waves")] public List<Wave> Waves = new List<Wave>();
        [JsonProperty("reward")] public Effects Reward;
        [JsonProperty("after")] public string After;
        [JsonIgnore] public int Seed;
        [JsonIgnore] public bool Guard;
        [JsonIgnore] public bool Story;
        [JsonIgnore] public bool Optional;
        [JsonIgnore] public bool Wide;
        /// <summary>적의 수를 온전히 채우는 우리 병력(1이 열 명). 이보다 적게 나서면 적도 줄고, 많아도 더 늘지 않는다.</summary>
        [JsonIgnore] public int Limit;
        [JsonIgnore] public double Scale = 1;
        /// <summary>적의 수에 곱하는 값. 우리 병력과 상관없이 적이 버티는 싸움에 쓴다</summary>
        [JsonIgnore] public double Might = 1;
        /// <summary>연합 부대 하나의 병력(1이 열 명). 0이면 보통 크기</summary>
        [JsonIgnore] public int AllyMen;
        public BattleDef Clone() => (BattleDef)MemberwiseClone();
    }

    public sealed class MissionDef
    {
        [JsonProperty("name")] public string Name;
        [JsonProperty("foes")] public string[] Foes;
        [JsonProperty("d")] public string Desc;
        [JsonProperty("bonus")] public Effects Bonus;
    }

    public sealed class BattlesFile
    {
        [JsonProperty("battles")] public Dictionary<string, BattleDef> Battles;
        [JsonProperty("missions")] public Dictionary<string, List<MissionDef>> Missions;
        [JsonProperty("missionReward")] public Dictionary<string, Effects> MissionReward;
    }

    public sealed class ArmDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("w")] public double Power;
        [JsonProperty("rng")] public int Range;
        [JsonProperty("mov")] public int Move;
        [JsonProperty("light")] public int Light;
        [JsonProperty("horse")] public int Horse;
        [JsonProperty("shots")] public int Shots;
        [JsonProperty("gun")] public string Gun;
        [JsonProperty("d")] public string Desc;
    }

    public sealed class FoeDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("men")] public int Men;
        [JsonProperty("w")] public double Power;
        [JsonProperty("st")] public int[] Stats;
        [JsonProperty("rng")] public int Range;
        [JsonProperty("rmin")] public int MinRange;
        [JsonProperty("mov")] public int Move;
        [JsonProperty("gun")] public string Gun;
        [JsonProperty("rk")] public string Rank;
        [JsonProperty("ops")] public string[] Ops = new string[0];
        [JsonProperty("horse")] public int Horse;
        [JsonProperty("shots")] public int Shots;
        [JsonProperty("boss")] public int Boss;
        /// <summary>방어력의 배수. 1보다 작으면 쉽게 무너진다.</summary>
        [JsonProperty("grd")] public double Guard = 1;
        [JsonProperty("d")] public string Desc = "";
    }

    public sealed class OpDef
    {
        [JsonProperty("n")] public string Name;
        [JsonProperty("cd")] public int Cooldown;
        /// <summary>foe 적, ally 아군, self 자신</summary>
        [JsonProperty("on")] public string On;
        [JsonProperty("rng")] public int Range;
        [JsonProperty("d")] public string Desc;
        /// <summary>[능력 번호, 필요한 값]</summary>
        [JsonProperty("st")] public int[] Stat;
        [JsonProperty("tr")] public string[] Traits = new string[0];
        [JsonProperty("arm")] public string Arm;
    }

    public sealed class ArmyFile
    {
        [JsonProperty("arms")] public Dictionary<string, ArmDef> Arms;
        [JsonProperty("foes")] public Dictionary<string, FoeDef> Foes;
        [JsonProperty("foeNames")] public string[] FoeNames;
        [JsonProperty("ops")] public Dictionary<string, OpDef> Ops;
    }

    // ── 대사 ──
    public sealed class VoiceDef
    {
        /// <summary>말투. e 하게체, s 하오체, p 합니다체, y 해요체</summary>
        [JsonProperty("reg")] public string Register;
        [JsonProperty("intro")] public string Intro;
    }

    public sealed class DutyWords
    {
        [JsonProperty("elder")] public string[] Elder;
        [JsonProperty("formal")] public string[] Formal;
    }

    public sealed class DialogueFile
    {
        [JsonProperty("voices")] public Dictionary<string, VoiceDef> Voices;
        [JsonProperty("factionIntro")] public Dictionary<string, string> FactionIntro;
        [JsonProperty("lines")] public Dictionary<string, string[]> Lines;
        [JsonProperty("duty")] public Dictionary<string, DutyWords> Duty;
        [JsonProperty("taskWords")] public Dictionary<string, string[]> TaskWords;
        [JsonProperty("taskReports")] public Dictionary<string, string[]> TaskReports;
    }
}
