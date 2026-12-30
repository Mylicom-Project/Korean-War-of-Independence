using System.Collections.Generic;

namespace IndependenceWar.Core
{
    /// <summary>전장의 부대 하나. 부대장의 능력이 부대의 힘을 정한다.</summary>
    public sealed class BattleUnit
    {
        public int Id;
        /// <summary>P 우리 편, E 적</summary>
        public char Side;
        /// <summary>rifle, scout, horse, mg, ally 또는 적의 종류</summary>
        public string Kind;
        /// <summary>부대를 이끄는 인물. 없으면 빈 글자</summary>
        public string PersonId = "";
        public string Name;
        /// <summary>적 지휘관의 이름과 계급</summary>
        public string Captain = "";
        public int[] Stats;
        public double Power;
        /// <summary>방어력의 배수. 포병은 1보다 작아 쉽게 무너진다.</summary>
        public double Toughness = 1;
        /// <summary>포병. 엄폐와 고지를 무시하고 멀리 때린다.</summary>
        public bool Artillery => Gun == "cannon";
        public int Range, MinRange, Move, Shots;
        public string Gun;
        public string LeadSprite = "";
        public bool Hero, Guest, Ai, Light, Horse, Boss, Sniper, Sworn;
        public int Drill;
        public List<string> Ops = new List<string>();
        public Dictionary<string, int> Cooldowns = new Dictionary<string, int>();

        /// <summary>병력(명)</summary>
        public int Men, MaxMen;
        public double Morale;

        public Hex Pos;
        public int Facing = 1;
        public bool Moved, Acted, Defending, Dug, Confused, Routed;
        public double Buff;
        public int Pinned, Weakened, Hidden;
        /// <summary>적이 다가오기 전까지 자리를 지키는 차례 수</summary>
        public int Guard;
        /// <summary>사기가 꺾여 물러날 때 남아 있던 병력</summary>
        public int Left;

        public bool Alive => Men > 0;
        public int Cooldown(string op) => Cooldowns.TryGetValue(op, out var v) ? v : 0;
    }

    public sealed class BattleResult
    {
        public bool Win, Retreat;
        public int Kills, Lost;
        public List<string> Routed = new List<string>(), Down = new List<string>();
    }

    public sealed class BattleOptions
    {
        public double FoeMen = 1, FoeAttack = 1;
        public bool Ambush;
    }

    public sealed class Forecast
    {
        public double Damage, Morale;
        public int Distance;
        public List<string> Reasons = new List<string>();
    }

    /// <summary>전투를 화면에 보여 주는 쪽이 갖출 것. 규칙만 돌릴 때는 null이다.</summary>
    public interface IBattleView
    {
        void Fx(string sound);
        void Float(BattleUnit u, string text, string color, bool big = false);
        void Changed();
        System.Threading.Tasks.Task Wait(int ms);
        System.Threading.Tasks.Task Banner(string title, string sub, string tone);
        System.Threading.Tasks.Task Step(BattleUnit u, Hex from, Hex to);
        System.Threading.Tasks.Task Shoot(BattleUnit a, BattleUnit t, bool melee, bool quick);
        System.Threading.Tasks.Task ShootEnd(BattleUnit a, BattleUnit t, bool melee, bool quick);
        void Hit(BattleUnit t, int damage, bool critical);
        System.Threading.Tasks.Task Fall(BattleUnit t);
        System.Threading.Tasks.Task CutIn(BattleUnit u, string opName);
        System.Threading.Tasks.Task Snipe(BattleUnit u, BattleUnit t);
        System.Threading.Tasks.Task Throw(BattleUnit u, BattleUnit t);
        System.Threading.Tasks.Task Finish(bool win, bool retreat);
    }
}
