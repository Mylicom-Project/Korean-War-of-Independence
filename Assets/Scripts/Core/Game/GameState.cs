using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace IndependenceWar.Core
{
    /// <summary>단체가 가진 것. 내가 속한 단체의 몫은 GameState에 올려 두고, 떠날 때 되돌려 놓는다.</summary>
    public interface IResources
    {
        int Funds { get; set; }
        /// <summary>대원. 1이 열 명이다.</summary>
        int Members { get; set; }
        int Arms { get; set; }
        int Drill { get; set; }
        int Horses { get; set; }
        int Mg { get; set; }
        int Morale { get; set; }
    }

    /// <summary>한 고을에 쌓아 둔 것</summary>
    public sealed class Store : IResources
    {
        [JsonProperty("funds")] public int Funds { get; set; }
        [JsonProperty("members")] public int Members { get; set; }
        [JsonProperty("morale")] public int Morale { get; set; } = 65;
        [JsonProperty("arms")] public int Arms { get; set; } = 1;
        [JsonProperty("drill")] public int Drill { get; set; }
        [JsonProperty("horses")] public int Horses { get; set; }
        [JsonProperty("mg")] public int Mg { get; set; }
        /// <summary>그 고을에서 얻은 정보와 그곳에서 길러 낸 제자. 옮길 수 없고, 단체를 떠나도 남는다.</summary>
        [JsonProperty("intel")] public int Intel;
        [JsonProperty("pupils")] public int Pupils;
        /// <summary>단체의 것이 남아 있는가</summary>
        [JsonIgnore] public bool Stocked => Funds > 0 || Members > 0 || Horses > 0 || Mg > 0 || Arms > 1 || Drill > 0;
        public void Rest() { Morale = 65; Arms = 1; Drill = 0; }
        /// <summary>단체의 것을 비운다.</summary>
        public void Empty() { Funds = Members = Horses = Mg = 0; Rest(); }
        public int Get(string k) => k == "funds" ? Funds : k == "members" ? Members : k == "horse" ? Horses : Mg;
    }

    /// <summary>고을 사이를 오가는 짐</summary>
    public sealed class Convoy
    {
        [JsonProperty("from")] public string From;
        [JsonProperty("to")] public string To;
        [JsonProperty("left")] public int Left;
        [JsonProperty("load")] public Store Load = new Store();
    }

    public sealed class HeroSetup
    {
        [JsonProperty("name")] public string Name;
        [JsonProperty("face")] public string Face = "h1";
        [JsonProperty("st")] public int[] Stats;
        /// <summary>org 조직, arm 무장, dip 교섭</summary>
        [JsonProperty("talent")] public string Talent = "org";
    }

    public sealed class NewGameOptions
    {
        public HeroSetup Hero;
        /// <summary>easy, normal, hard</summary>
        public string Difficulty = "normal";
        /// <summary>man 개인, lord 독자 세력</summary>
        public string Mode = "man";
        public string FactionId = "";
        public string City = "";
        public string FactionName = "";
    }

    public static class Status
    {
        public const string Me = "me", In = "in", Npc = "npc", Found = "found", Hidden = "hid", Dead = "dead", Gone = "gone";
    }

    public sealed class Person
    {
        [JsonProperty("s")] public string Status;
        [JsonProperty("fac")] public string Faction = "";
        [JsonProperty("loc")] public string Location;
        [JsonProperty("trust")] public int Trust;
        [JsonProperty("merit")] public int Merit;
        [JsonProperty("rank")] public int Rank;
        [JsonProperty("hurt")] public int Hurt;
        [JsonProperty("jail")] public int Jail;
        [JsonProperty("task")] public int Task;
        /// <summary>chief 고을 책임자, biz 사업 책임자</summary>
        [JsonProperty("post")] public string Post = "";
        [JsonProperty("idle")] public int Idle;
        [JsonProperty("st")] public int[] Stats;
        [JsonProperty("will")] public int Will;
        [JsonProperty("know")] public bool Known;
        [JsonProperty("sworn")] public bool Sworn;
        [JsonProperty("told")] public bool Told;
        [JsonProperty("gift")] public int Gift;
        [JsonProperty("arm")] public string Arm;
        [JsonProperty("ops")] public List<string> Ops;
    }

    public sealed class FactionState : IResources
    {
        [JsonProperty("funds")] public int Funds { get; set; }
        [JsonProperty("members")] public int Members { get; set; }
        [JsonProperty("arms")] public int Arms { get; set; }
        [JsonProperty("drill")] public int Drill { get; set; }
        /// <summary>군마. 1이 열 필이다. 말 한 필에 한 사람이 탄다.</summary>
        [JsonProperty("horses")] public int Horses { get; set; }
        /// <summary>옛 저장의 폭탄. 불러올 때 군마로 바꾼다.</summary>
        [JsonProperty("bomb")] public int OldBomb;
        [JsonProperty("mg")] public int Mg { get; set; }
        [JsonProperty("morale")] public int Morale { get; set; }
        [JsonProperty("rel")] public Dictionary<string, int> Relations;
        [JsonProperty("merged")] public bool Merged;
        /// <summary>개편으로 들어간 단체. 따로 서 있으면 빈 글자</summary>
        [JsonProperty("into")] public string Into = "";
    }

    public sealed class Assignment
    {
        [JsonProperty("id")] public int Id;
        /// <summary>임무 종류. 고을 이동은 move</summary>
        [JsonProperty("k")] public string Kind;
        [JsonProperty("who")] public List<string> Who;
        [JsonProperty("loc")] public string Location;
        [JsonProperty("arg")] public string Arg = "";
        [JsonProperty("inv")] public int Stake;
        [JsonProperty("left")] public int Left;
        /// <summary>떠난 고을. 특수임무는 그곳에서 모은 정보를 쓴다.</summary>
        [JsonProperty("from")] public string From = "";
        /// <summary>파견하거나 직접 나설 때 미리 치른 비용</summary>
        [JsonProperty("cost")] public int Cost;
        /// <summary>주인공이 몇 턴 동안 그 고을에 머물러야 하는 일</summary>
        [JsonProperty("tie")] public bool Tie;
    }

    public sealed class Business
    {
        [JsonProperty("id")] public int Id;
        [JsonProperty("k")] public string Kind;
        [JsonProperty("loc")] public string Location;
        [JsonProperty("lv")] public int Level = 1;
        [JsonProperty("mgr")] public string Manager = "";
        [JsonProperty("shut")] public int Shut;
        [JsonProperty("age")] public int Age;
    }

    public sealed class Policy
    {
        [JsonProperty("cat")] public string Category;
        [JsonProperty("by")] public string By;
    }

    public sealed class Duty
    {
        [JsonProperty("k")] public string Kind;
        [JsonProperty("need")] public int Need;
        [JsonProperty("mer")] public int Merit;
        [JsonProperty("got")] public int Got;
        [JsonProperty("fid")] public string Faction;
    }

    /// <summary>책임자가 없는 고을에 사람을 앉히는 임무</summary>
    public sealed class Errand
    {
        [JsonProperty("at")] public string Location;
        [JsonProperty("until")] public int Until;
    }

    public sealed class MissionSlot
    {
        [JsonProperty("i")] public int Index;
        [JsonProperty("seed")] public int Seed;
        [JsonProperty("from")] public int From;
    }

    public sealed class LogEntry
    {
        [JsonProperty("d")] public string Date;
        [JsonProperty("t")] public string Text;
        /// <summary>good, bad, event 또는 빈 글자</summary>
        [JsonProperty("c")] public string Tone = "";
    }

    /// <summary>특수작전의 준비가 어디까지 되었는가</summary>
    public sealed class OpPlot
    {
        [JsonProperty("clue")] public int Clue;
        [JsonProperty("fund")] public int Fund;
        /// <summary>0 없음, 1 낡은 무기, 2 좋은 무기</summary>
        [JsonProperty("arm")] public int Arm;
        /// <summary>은신처를 마련한 고을. 그곳을 떠나면 빈 글자</summary>
        [JsonProperty("hide")] public string Hide = "";
        /// <summary>단체에서 자금을 받았다</summary>
        [JsonProperty("asked")] public bool Asked;
        /// <summary>단체의 이름으로 나섰다</summary>
        [JsonProperty("team")] public bool Team;
        /// <summary>함께 나선 동지</summary>
        [JsonProperty("mate")] public string Mate = "";
    }

    /// <summary>저장되는 모든 것</summary>
    public sealed class GameState
    {
        public const int CurrentVersion = 17;

        [JsonProperty("v")] public int Version = CurrentVersion;
        [JsonProperty("custom")] public HeroSetup Custom;
        [JsonProperty("talent")] public string Talent;
        [JsonProperty("mode")] public string Mode;
        [JsonProperty("fid")] public string FactionId = "";
        [JsonProperty("name")] public string Name;
        [JsonProperty("diff")] public string Difficulty;
        [JsonProperty("turn")] public int Turn = 1;
        [JsonProperty("ap")] public int Ap;
        /// <summary>고을마다 쌓아 둔 자원. 세력권이 생기기 전에 지니고 다니는 것은 빈 글자에 있다.</summary>
        [JsonProperty("stores")] public Dictionary<string, Store> Stores = new Dictionary<string, Store>();
        [JsonProperty("convoys")] public List<Convoy> Convoys = new List<Convoy>();
        /// <summary>지금 셈하는 고을. 비어 있으면 주인공이 있는 고을</summary>
        [JsonIgnore] public string At;
        /// <summary>지금 셈할 창고를 알려 준다. true면 단체의 것, false면 그 고을의 정보와 제자</summary>
        [JsonIgnore] public Func<bool, string> Route = org => "";
        public Store StoreAt(string key) { if (!Stores.TryGetValue(key, out var x)) Stores[key] = x = new Store(); return x; }
        Store Ours => StoreAt(Route(true));
        Store Local => StoreAt(Route(false));
        [JsonIgnore] public int Funds { get => Ours.Funds; set => Ours.Funds = value; }
        [JsonIgnore] public int Members { get => Ours.Members; set => Ours.Members = value; }
        [JsonIgnore] public int Morale { get => Ours.Morale; set => Ours.Morale = value; }
        [JsonIgnore] public int Arms { get => Ours.Arms; set => Ours.Arms = value; }
        [JsonIgnore] public int Drill { get => Ours.Drill; set => Ours.Drill = value; }
        [JsonIgnore] public int Horses { get => Ours.Horses; set => Ours.Horses = value; }
        [JsonIgnore] public int Mg { get => Ours.Mg; set => Ours.Mg = value; }
        [JsonIgnore] public int Intel { get => Local.Intel; set => Local.Intel = value; }
        [JsonIgnore] public int Pupils { get => Local.Pupils; set => Local.Pupils = value; }
        /// <summary>자원을 하나로 모아 두던 16판 이전의 저장. 불러올 때 창고로 옮긴다.</summary>
        [JsonProperty("funds", NullValueHandling = NullValueHandling.Ignore)] public int? OldFunds;
        [JsonProperty("members", NullValueHandling = NullValueHandling.Ignore)] public int? OldMembers;
        [JsonProperty("morale", NullValueHandling = NullValueHandling.Ignore)] public int? OldMorale;
        [JsonProperty("arms", NullValueHandling = NullValueHandling.Ignore)] public int? OldArms;
        [JsonProperty("drill", NullValueHandling = NullValueHandling.Ignore)] public int? OldDrill;
        [JsonProperty("horses", NullValueHandling = NullValueHandling.Ignore)] public int? OldHorses;
        [JsonProperty("mg", NullValueHandling = NullValueHandling.Ignore)] public int? OldMg;
        [JsonProperty("intel", NullValueHandling = NullValueHandling.Ignore)] public int? OldIntel;
        [JsonProperty("pupils", NullValueHandling = NullValueHandling.Ignore)] public int? OldPupils;
        [JsonProperty("bomb")] public int OldBomb;
        [JsonProperty("rep")] public int Rep;
        [JsonProperty("heat")] public int Heat = 8;
        [JsonProperty("purse")] public int Purse = 20;
        [JsonProperty("loc")] public string Location;
        [JsonProperty("rel")] public Dictionary<string, int> Relations = new Dictionary<string, int>();
        [JsonProperty("deep")] public List<string> Allies = new List<string>();
        [JsonProperty("men")] public Dictionary<string, Person> Men = new Dictionary<string, Person>();
        [JsonProperty("tasks")] public List<Assignment> Tasks = new List<Assignment>();
        [JsonProperty("uid")] public int NextId = 1;
        [JsonProperty("biz")] public List<Business> Businesses = new List<Business>();
        [JsonProperty("chief")] public Dictionary<string, string> Chiefs = new Dictionary<string, string>();
        /// <summary>친일 부호. 1 알아냄, 2 회수함</summary>
        [JsonProperty("rich")] public Dictionary<string, int> Rich = new Dictionary<string, int>();
        [JsonProperty("worn")] public Dictionary<string, int> Worn = new Dictionary<string, int>();
        [JsonProperty("bonds")] public int BondsSold;
        [JsonProperty("policy")] public Policy Policy;
        [JsonProperty("own")] public Dictionary<string, string> Owner = new Dictionary<string, string>();
        [JsonProperty("gar")] public Dictionary<string, int> Garrison = new Dictionary<string, int>();
        [JsonProperty("base")] public Dictionary<string, int> Base = new Dictionary<string, int>();
        /// <summary>단체마다 대표가 머무는 고을. 우리가 이끄는 단체는 여기에 없고 Taken의 고을을 쓴다. 군벌과 일본군은 Owner에 있다</summary>
        [JsonProperty("hq")] public Dictionary<string, string> Hq = new Dictionary<string, string>();
        /// <summary>단체마다 그곳을 지키는 병력</summary>
        [JsonProperty("guards")] public Dictionary<string, int> Guards = new Dictionary<string, int>();
        /// <summary>나라마다 우리를 돕는 유력자</summary>
        [JsonProperty("patrons")] public Dictionary<string, int> Patrons = new Dictionary<string, int>();
        /// <summary>한 번 하면 쉬어야 하는 일을 다시 할 수 있는 턴</summary>
        [JsonProperty("next")] public Dictionary<string, int> Next = new Dictionary<string, int>();
        [JsonProperty("fac")] public Dictionary<string, FactionState> Factions = new Dictionary<string, FactionState>();
        [JsonProperty("duty")] public Duty Duty;
        [JsonProperty("dutyN")] public int DutiesDone;
        [JsonProperty("lastDuty")] public string LastDuty;
        [JsonProperty("left")] public Dictionary<string, int> LeftFactions = new Dictionary<string, int>();
        [JsonProperty("hunters")] public List<string> Hunters = new List<string>();
        [JsonProperty("miss")] public Dictionary<string, MissionSlot> Missions = new Dictionary<string, MissionSlot>();
        [JsonProperty("used")] public HashSet<string> Used = new HashSet<string>();
        [JsonProperty("seen")] public List<int> SeenEvents = new List<int>();
        [JsonProperty("lives")] public List<int> SeenLives = new List<int>();
        [JsonProperty("success")] public int Victories;
        [JsonProperty("battles")] public int Battles;
        [JsonProperty("kills")] public int Kills;
        [JsonProperty("hist")] public Dictionary<string, string> History = new Dictionary<string, string>();
        [JsonProperty("log")] public List<LogEntry> Log = new List<LogEntry>();
        [JsonProperty("earned")] public Dictionary<string, int> Earned = new Dictionary<string, int>();
        [JsonProperty("over")] public bool Over;
        [JsonProperty("crowned")] public bool Crowned;
        [JsonProperty("asked")] public bool Asked;
        [JsonProperty("again")] public bool SecondChance;
        /// <summary>막 세워 아직 병력이 80명에 이르지 못한 단체인가</summary>
        [JsonProperty("budding")] public bool Budding;
        [JsonProperty("regroup")] public bool Regroup;
        [JsonProperty("tired")] public bool Tired;
        [JsonProperty("taught")] public bool Taught;
        [JsonProperty("fallen")] public List<string> Fallen = new List<string>();
        /// <summary>일본군을 몰아내고 지키는 고을과 되찾은 턴</summary>
        [JsonProperty("taken")] public Dictionary<string, int> Taken = new Dictionary<string, int>();
        /// <summary>책임자 임명 임무. 없으면 null</summary>
        [JsonProperty("errand")] public Errand Errand;
        /// <summary>책임자 임명 임무가 다시 생길 수 있는 턴</summary>
        [JsonProperty("errandRest")] public int ErrandRest;
        /// <summary>연합국 지지도(%). 아직 움직이지 않은 나라는 들어 있지 않다.</summary>
        [JsonProperty("support")] public Dictionary<string, int> Support = new Dictionary<string, int>();
        /// <summary>이룬 의거</summary>
        [JsonProperty("strikes")] public List<string> Strikes = new List<string>();
        /// <summary>목표마다 해 둔 거사 준비</summary>
        [JsonProperty("prep")] public Dictionary<string, int> Prep = new Dictionary<string, int>();
        /// <summary>수행 중인 특수작전의 목표. 없으면 빈 글자</summary>
        [JsonProperty("op")] public string Op = "";
        /// <summary>수행 중인 특수작전의 준비</summary>
        [JsonProperty("plot")] public OpPlot Plot = new OpPlot();
        /// <summary>형무소에서 나올 때까지 남은 턴</summary>
        [JsonProperty("prison")] public int Jail;
        /// <summary>특수작전 때문에 회의의 임무를 미루어 두었다</summary>
        [JsonProperty("dutyHeld")] public bool DutyHeld;
        /// <summary>자리를 비운 동안 찾아와 아직 고르지 못한 단체 개편의 턴</summary>
        [JsonProperty("lateReforms")] public List<int> LateReforms = new List<int>();
        /// <summary>특수작전에 성공한 자리에서 붙잡혔다</summary>
        [JsonProperty("captive")] public bool Captive;
        /// <summary>단체가 무너져 무소속으로 돌아왔고, 아직 알리지 않았다</summary>
        [JsonProperty("scattered")] public bool Scattered;
        /// <summary>맞이한 결말. allies, seoul, prison, none</summary>
        [JsonProperty("ending")] public string Ending = "";
        /// <summary>개편으로 이름을 바꾼 단체. 값은 reforms.json의 "턴.선택지.차례"</summary>
        [JsonProperty("renamed")] public Dictionary<string, string> Renamed = new Dictionary<string, string>();
        /// <summary>임시정부가 때에 따라 옮겨 가는 도시. 지금 머무는 곳은 Hq에 있다</summary>
        [JsonProperty("seat")] public string Seat = "상하이";
        /// <summary>개인으로 활동하며 겪은 작은 일</summary>
        [JsonProperty("seenLone")] public List<int> SeenLone = new List<int>();
        /// <summary>고을마다 동포의 지지. 들어 있지 않으면 처음 값이다.</summary>
        [JsonProperty("favor")] public Dictionary<string, int> Favor = new Dictionary<string, int>();
        /// <summary>이미 알린 명성 단계</summary>
        [JsonProperty("wanted")] public int Wanted;
        /// <summary>잠행으로 자취를 감춘 마지막 턴</summary>
        [JsonProperty("cover")] public int Cover;
        /// <summary>만주를 잃은 군벌과의 관계를 국민당이 이어받았는가</summary>
        [JsonProperty("heir")] public bool Heir;
        /// <summary>단체나 군벌과 맺은 협정이 끝나는 턴</summary>
        [JsonProperty("pacts")] public Dictionary<string, int> Pacts = new Dictionary<string, int>();
        /// <summary>연락원으로 맡은 편지를 받을 단체와 보낸 단체, 받을 삯</summary>
        [JsonProperty("letter")] public string Letter = "";
        [JsonProperty("letterFrom")] public string LetterFrom = "";
        [JsonProperty("letterPay")] public int LetterPay;
        [JsonProperty("dest")] public string Destination = "";
        [JsonProperty("then")] public string DestinationSpot = "";
    }
}
