using System;
using System.Collections.Generic;
using System.Linq;

namespace IndependenceWar.Core
{
    /// <summary>날짜. 1920년 3월부터 1945년 8월 15일까지 한 턴은 언제나 보름이다. 달마다 전반(1~15일)과 후반으로 나뉜다.</summary>
    public sealed partial class GameSession
    {
        /// <summary>그 달 전반이나 후반의 턴 번호. 사건 자료의 숫자도 이 번호다.</summary>
        public static int TurnOf(int year, int month, bool late = false) => (year - 1920) * 24 + (month - 3) * 2 + (late ? 2 : 1);

        public const int FirstYearEnd = 20;
        public static int Year(int t) => 1920 + (t + 3) / 24;
        public static int Month(int t) => (t + 3) % 24 / 2 + 1;
        /// <summary>해를 뺀 날짜</summary>
        public static string DateOf(int t) => $"{Month(t)}월 {(t % 2 == 1 ? "전반" : "후반")}";
        /// <summary>첫해가 아니면 해를 붙인 날짜</summary>
        public static string WhenOf(int t) => t <= FirstYearEnd ? DateOf(t) : $"{Year(t)}년 {DateOf(t)}";
        public static string SeasonOf(int t) { int m = Month(t); return m < 3 || m > 10 ? "winter" : m < 6 ? "spring" : m < 9 ? "summer" : "autumn"; }
        public string Season => SeasonOf(G.Turn);
        string Today => $"{Year(G.Turn)}년 {DateOf(G.Turn)}";
        /// <summary>회의가 열리는 간격. 여섯 턴은 석 달이다.</summary>
        public const int CouncilEvery = 6;
        public int TurnsToCouncil => CouncilEvery - (G.Turn - 1) % CouncilEvery;

        /// <summary>적의 힘을 재는 값. 첫해에 30까지 자라고, 그 뒤 1945년까지 7이 더 자란다.</summary>
        int Pace => G.Turn <= FirstYearEnd ? G.Turn * 3 / 2 : 30 + (G.Turn - FirstYearEnd) / 84;
        /// <summary>훈춘 사건 뒤 일본군이 간도로 밀려든 때</summary>
        bool Punitive => G.Turn >= TurnOf(1920, 10) && G.Turn <= FirstYearEnd;

        // ── 옛 저장 ──
        // 여섯째 판까지는 1920년이 열흘, 1921년부터 반년, 1945년에 한 달이 한 턴이었다.
        static readonly int[] OldFirstYear = { 1, 2, 2, 3, 4, 4, 5, 5, 6, 7, 8, 8, 9, 10, 10, 11, 12, 12, 13, 14, 14, 15, 15, 16, 17, 18, 18, 18, 19, 20 };
        static readonly Dictionary<int, int> OldReforms = new Dictionary<int, int> { [38] = TurnOf(1924, 10, true), [40] = TurnOf(1925, 10), [47] = TurnOf(1929, 4), [70] = TurnOf(1940, 9, true) };

        /// <summary>옛 턴의 시기가 끝나는 때. 그 시기의 사건은 이미 겪었으므로 다시 오지 않게 한다.</summary>
        public static int FromOldTurn(int t) => t <= 30 ? OldFirstYear[Math.Max(1, t) - 1] : t < 79 ? TurnOf(1921 + (t - 31) / 2, (t - 31) % 2 == 0 ? 6 : 12, true) : t < 86 ? TurnOf(1945, t - 78, true) : TurnOf(1945, 8);

        static void Upgrade(GameState g)
        {
            if (g.Version != 6) return;
            int was = g.Turn, now = FromOldTurn(was); g.Turn = now; g.Version = 7;
            foreach (var m in g.Missions.Values) if (m != null) m.From += now - was;
            foreach (var m in g.Men.Values) m.Gift = m.Gift == was ? now : 0;
            foreach (var l in g.Taken.Keys.ToList()) g.Taken[l] = FromOldTurn(g.Taken[l]);
            foreach (var f in g.LeftFactions.Keys.ToList()) g.LeftFactions[f] = FromOldTurn(g.LeftFactions[f]);
            g.LateReforms = g.LateReforms.Select(t => OldReforms[t]).ToList();
            foreach (var f in g.Renamed.Keys.ToList()) { var p = g.Renamed[f].Split('.'); g.Renamed[f] = $"{OldReforms[int.Parse(p[0])]}.{p[1]}.{p[2]}"; }
        }
    }
}
