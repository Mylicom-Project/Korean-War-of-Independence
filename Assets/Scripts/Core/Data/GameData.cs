using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace IndependenceWar.Core
{
    /// <summary>Resources/Data의 JSON을 모두 읽어 한곳에 모은다. 수치와 글은 여기서만 가져온다.</summary>
    public sealed class GameData
    {
        public BalanceFile Balance;
        public Dictionary<string, Place> Places;
        public Dictionary<string, Faction> Factions;
        public GroupsFile Groups;
        public Dictionary<string, PersonDef> People;
        public RelationsFile Relations;
        public PeopleRulesFile Rules;
        public TasksFile Work;
        public EconomyFile Economy;
        public EventsFile Events;
        public BattlesFile War;
        public ArmyFile Army;
        public DialogueFile Dialogue;
        public EndingsFile Finale;
        /// <summary>턴마다의 단체 개편</summary>
        public Dictionary<int, ReformEvent> Reforms;
        /// <summary>넵코 프로젝트와 독수리 작전</summary>
        public Dictionary<string, EventMissionDef> Missions;

        public string[] PlaceNames;
        public string[] FactionIds;
        public string[] KoreanFactions;
        public Dictionary<string, TaskDef> Tasks => Work.Tasks;

        /// <param name="read">파일 이름(확장자 없음)을 받아 JSON 글을 돌려주는 함수</param>
        public static GameData Load(Func<string, string> read)
        {
            T Get<T>(string name) => JsonConvert.DeserializeObject<T>(read(name))
                ?? throw new InvalidOperationException($"데이터 파일을 읽지 못했습니다: {name}");
            var d = new GameData
            {
                Balance = Get<BalanceFile>("balance"),
                Places = Get<Dictionary<string, Place>>("places"),
                Factions = Get<Dictionary<string, Faction>>("factions"),
                Groups = Get<GroupsFile>("groups"),
                People = Get<Dictionary<string, PersonDef>>("characters"),
                Relations = Get<RelationsFile>("relations"),
                Rules = Get<PeopleRulesFile>("people_rules"),
                Work = Get<TasksFile>("tasks"),
                Economy = Get<EconomyFile>("economy"),
                Events = Get<EventsFile>("events"),
                War = Get<BattlesFile>("battles"),
                Army = Get<ArmyFile>("army"),
                Dialogue = Get<DialogueFile>("dialogue"),
                Finale = Get<EndingsFile>("endings"),
                Reforms = Get<Dictionary<int, ReformEvent>>("reforms"),
                Missions = Get<Dictionary<string, EventMissionDef>>("missions"),
            };
            foreach (var kv in Get<Dictionary<int, StoryEvent>>("history")) { d.Events.Story[kv.Key] = kv.Value; d.Events.MemberStory[kv.Key] = kv.Value.Mine; } // 1921년 뒤의 사건
            d.PlaceNames = d.Places.Keys.ToArray();
            d.FactionIds = d.Factions.Keys.ToArray();
            d.KoreanFactions = d.FactionIds.Where(f => d.Factions[f].Side == "K").ToArray();
            foreach (var kv in d.War.Battles) kv.Value.Id = kv.Key;
            return d;
        }

        /// <summary>능력과 특기로 쓸 수 있는 특수작전. 잘하는 것부터 나온다.</summary>
        public List<string> OpsOf(int[] stats, IEnumerable<string> traits)
        {
            var tr = new HashSet<string>(traits);
            double Fit(string k)
            {
                var o = Army.Ops[k];
                return k == "focus" ? -50 : o.Traits.Count(tr.Contains) * 14 + (o.Stat != null ? stats[o.Stat[0]] - o.Stat[1] : 0);
            }
            return Army.Ops.Keys
                .Where(k => k == "focus" || Army.Ops[k].Traits.Any(tr.Contains) || (Army.Ops[k].Stat != null && stats[Army.Ops[k].Stat[0]] >= Army.Ops[k].Stat[1]))
                .OrderByDescending(Fit).ToList();
        }

        public int DutyNeed(string key, int rank)
        {
            var d = Work.Duties[key];
            return d.Need + d.PerRank * rank + (key == "drill" && rank > 2 ? 1 : 0);
        }

        // ── 말투 ──
        int Register(string who) => Dialogue.Voices.TryGetValue(who, out var v) ? "espy".IndexOf(v.Register, StringComparison.Ordinal) : 2;

        /// <summary>그 인물의 말투로 된 대사. 대표의 대사는 하게체와 하오체 두 가지뿐이다.</summary>
        public string Line(string who, string key, int n = 0, string x = "")
        {
            var list = Dialogue.Lines[key];
            int reg = Register(who);
            var s = list.Length > 2 ? list[reg] : list[reg > 0 ? 1 : 0];
            return s.Replace("{n}", n.ToString()).Replace("{x}", x);
        }

        public string Intro(string who) => who != "hero" && Dialogue.Voices.TryGetValue(who, out var v) ? v.Intro : People[who].Bio;

        /// <summary>[부탁하는 말, 하는 법]</summary>
        public string[] DutyWords(string who, string key) => Register(who) > 0 ? Dialogue.Duty[key].Formal : Dialogue.Duty[key].Elder;
    }
}
