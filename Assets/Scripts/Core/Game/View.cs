using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace IndependenceWar.Core
{
    /// <summary>창 안에 들어가는 한 덩어리. 화면은 종류(Kind)에 맞춰 그린다.</summary>
    public sealed class Block
    {
        public enum Type { Mug, Order, Rich, Heading, Stats, Seal, Report, Ledger, Gallery }
        public Type Kind;
        public string Who, Name, Title, Text;
        public List<string> Quotes;
        public string Effects;
        public List<(string label, string value)> Pairs;
        public List<TaskReport> Reports;
        public List<(string who, string caption, bool dim)> Faces;

        /// <summary>초상과 그 인물의 말</summary>
        public static Block Mug(string who, string name, string title, IEnumerable<string> quotes, string text = null, string effects = null) =>
            new Block { Kind = Type.Mug, Who = who, Name = name, Title = title, Quotes = new List<string>(quotes), Text = text, Effects = effects };
        /// <summary>대표가 내리는 명이나 묻는 말</summary>
        public static Block Order(string who, string name, string title, string text, string effects = null) =>
            new Block { Kind = Type.Order, Who = who, Name = name, Title = title, Text = text, Effects = effects };
        public static Block Rich(string text) => new Block { Kind = Type.Rich, Text = text };
        public static Block Heading(string text) => new Block { Kind = Type.Heading, Text = text };
        public static Block Stats(List<(string, string)> pairs) => new Block { Kind = Type.Stats, Pairs = pairs };
        public static Block Ledger(List<(string, string)> pairs) => new Block { Kind = Type.Ledger, Pairs = pairs };
    }

    public sealed class Choice
    {
        public string Text, Sub = "", Who, Style = "";
        public bool Off;
        /// <summary>아무 일 없이 창을 닫는 선택. 화면에서는 오른쪽 위의 닫기가 된다.</summary>
        public bool Back;
        public static Choice Close(string text) => new Choice(text) { Back = true };
        /// <summary>창의 아래쪽에 놓는 단추: 확인(Do), 곁의 다른 일(Side), 앞 단계로(Prev)</summary>
        public const string Do = "go bar", Side = "bar", Prev = "bar prev";
        /// <summary>고를 수 없어도 자리를 보여야 하는 것. 저장의 빈자리에 쓴다.</summary>
        public const string Keep = "keep";
        /// <summary>읽고 직접 눌러야 하는 확인. Esc로는 닫히지 않는다.</summary>
        public const string Must = "must";
        public Choice(string text, string sub = "", bool off = false, string who = null, string style = "") { Text = text; Sub = sub; Off = off; Who = who; Style = style; }
    }

    public sealed class ModalRequest
    {
        public string Title = "", Date = "", Art, Text = "", Style = "";
        public List<Block> Blocks = new List<Block>();
        public List<Choice> Choices = new List<Choice>();
    }

    /// <summary>임무 하나의 결과</summary>
    public sealed class TaskReport
    {
        public List<string> Who;
        public string Title, Text, Voice, VoiceBad, BadText, FaceExtra, StatUp;
        public bool Ok, Great, Mole;
        public string Lost;
        /// <summary>실제로 얻고 잃은 것</summary>
        public string Result = "";
        public Effects Effects = new Effects();
    }

    /// <summary>규칙이 화면에 부탁하는 일. 화면 없이 돌릴 때는 HeadlessView를 쓴다.</summary>
    public interface IGameView
    {
        bool Headless { get; }
        Task<int> Ask(ModalRequest request);
        Task<bool> Muster(MusterPlan plan);
        /// <summary>수송할 것과 갈 곳을 정한다. 그만두면 false</summary>
        Task<bool> Haul(HaulPlan plan);
        Task<string> AskFactionName(string suggested);
        /// <summary>새 단체에 함께할 사람을 고른다. 그만두면 null</summary>
        Task<List<string>> PickFounders(List<string> people, int min);
        Task<BattleResult> Fight(BattleDef def, List<BattleUnit> squad, BattleOptions options, Rng rng);
        Task TurnCard();
        void Render();
        void Toast(string text);
        void Fx(string sound);
        void Music(string track);
        void Pop(string key, int value);
        void Save();
        void ClearSave();
        void ToTitle();
    }

    /// <summary>화면 없이 판을 돌린다. 시험과 난이도 조정에 쓴다.</summary>
    public sealed class HeadlessView : IGameView
    {
        public GameData Data;
        public Func<ModalRequest, int> Decide = r => r.Choices.FindIndex(c => !c.Off);
        public Action<BattleDef, BattleResult> OnBattle;
        public bool Headless => true;
        public Task<int> Ask(ModalRequest r) => Task.FromResult(Decide(r));
        public Task<bool> Muster(MusterPlan p)
        {
            var r = new ModalRequest { Title = p.Def.Name, Date = "출전 준비" };
            r.Choices.Add(new Choice("출전한다"));
            if (p.CanWithdraw) r.Choices.Add(new Choice("물러난다"));
            return Task.FromResult(Decide(r) == 0);
        }
        public Task<string> AskFactionName(string s) => Task.FromResult(s);
        public Func<HaulPlan, bool> Hauler = p => false;
        public Task<bool> Haul(HaulPlan p) => Task.FromResult(Hauler(p));
        public Func<List<string>, List<string>> Founders = p => p;
        public Task<List<string>> PickFounders(List<string> people, int min) => Task.FromResult(Founders(people));
        public async Task<BattleResult> Fight(BattleDef def, List<BattleUnit> squad, BattleOptions o, Rng rng)
        {
            var r = await new BattleSim(Data, def, squad, o, rng, null).Run();
            OnBattle?.Invoke(def, r);
            return r;
        }
        public Task TurnCard() => Task.CompletedTask;
        public void Render() { }
        public void Toast(string t) { }
        public void Fx(string s) { }
        public void Music(string t) { }
        public void Pop(string k, int v) { }
        public void Save() { }
        public void ClearSave() { }
        public void ToTitle() { }
    }
}
