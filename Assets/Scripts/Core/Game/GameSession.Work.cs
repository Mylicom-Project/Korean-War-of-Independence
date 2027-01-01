using System;
using System.Collections.Generic;
using System.Linq;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>주인공이 직접 맡아 턴이 지나야 끝나는 일. 부서의 임무는 파견과 같은 기간이 걸린다.</summary>
    public sealed partial class GameSession
    {
        /// <summary>부서의 임무는 아니지만 턴을 마쳐야 결과가 나오는 일</summary>
        static readonly string[] Chores = { "patrol", "quest" };
        /// <summary>이 일을 맡은 동안에는 시작할 수 없는 일. 소속이 바뀌거나 다른 일을 모두 멈추게 된다.</summary>
        static readonly string[] Parting = { "covert", "mandate", "join", "quit", "raise" };
        const int TieAp = 1;

        static bool ByHero(Assignment x) => x.Who.Contains(G_Hero);
        /// <summary>주인공이 지금 맡고 있는 일</summary>
        public List<Assignment> OnHand() => G.Tasks.Where(ByHero).ToList();
        /// <summary>여러 턴이 걸리는 일 때문에 고을을 떠날 수 없는가</summary>
        public bool Tied => G.Tasks.Any(x => x.Tie && ByHero(x));
        /// <summary>직접 나섰을 때 걸리는 턴</summary>
        public int SelfDays(string k) => Chores.Contains(k) ? 1 : Plan(k, new[] { G_Hero }, G.Location).Days;
        public static string Span(int days) => days > 1 ? $"{days}턴 걸림, 그동안 고을을 떠나지 못함" : "이번 턴을 마치면 결과";
        /// <summary>맡은 일 한 줄. 없으면 빈 글자</summary>
        public string Working()
        {
            var L = OnHand().OrderByDescending(x => x.Left).ToList();
            return L.Count == 0 ? "" : $"{TaskName(L[0].Kind)}\n{L[0].Left}턴 남음" + (L.Count > 1 ? $", 외 {L.Count - 1}건" : "");
        }

        /// <summary>일을 맡는다. 비용은 부른 쪽이 이미 치렀다.</summary>
        void TakeOn(string k, string arg, int stake, int cost, int days)
        {
            G.Tasks.Add(new Assignment { Id = G.NextId++, Kind = k, Who = new List<string> { G_Hero }, Location = G.Location, Arg = arg, Stake = stake, Left = days, Cost = cost, Tie = days > 1 });
            string n = TaskName(k), text = $"{G.Location}에서 {n}에 나섰다. {(days > 1 ? $"{days}턴 뒤에" : "이번 턴을 마치면")} 결과가 나온다.";
            Note(text + (cost > 0 ? " " + Dn($"{PurseName} -{cost}").TrimEnd() : "")); View.Toast($"{n}에 나섰다\n{(days > 1 ? $"{days}턴 뒤 결과" : "턴을 마치면 결과")}"); Fx("step");
        }

        /// <summary>그 자리를 떠났거나 갇혀서 더 이어 갈 수 없는 일을 접는다.</summary>
        void DropWork(List<string> news)
        {
            foreach (var x in OnHand().Where(x => Bound != "" || (x.Tie && x.Location != G.Location)))
            {
                G.Tasks.Remove(x); var t = $"{x.Location}에서 하던 {Josa(TaskName(x.Kind), "을", "를")} 이어 갈 수 없어 그만두었다."; news.Add(t); Note(t, "bad");
            }
        }

        /// <summary>고을 정비와 의뢰의 결과</summary>
        TaskReport SettleChore(Assignment x)
        {
            var r = new TaskReport { Who = new List<string> { G_Hero }, Title = $"{x.Location} · {TaskName(x.Kind)}", Ok = true }; string L = x.Location;
            if (x.Kind == "patrol")
            {
                Apply(new Effects { ["morale"] = 3 }); if (Lord) Apply(new Effects { ["members"] = 1 });
                AddBase(L, 10); Apply(new Effects { ["merit"] = 3 }); if (G.Chiefs.TryGetValue(L, out var c)) Trust(c, 4);
                r.Text = "고을을 돌보았다."; r.Voice = "고을을 돌며 사람들의 이야기를 듣고 살림을 살폈습니다."; return r;
            }
            var q = Data.Events.Quests[int.Parse(x.Arg)]; r.Title = $"{L} · {q.Name}"; r.Ok = R.Int(100) < QuestChance(q);
            if (r.Ok)
            {
                Apply(QuestGain(q)); Track("rep", q.Rep); if (R.Next() < .35) GrowStat(G_Hero, q.Stat);
                foreach (var i in Folk(L)) Trust(i, 2);
                if (MineAt(L)) AddBase(L, 3); AddFavor(L, 4); r.Text = q.Done;
            }
            else { Apply(new Effects { ["rep"] = -EventFail }); r.Text = "의뢰를 끝내지 못해 약속한 보수를 받지 못했다."; }
            return r;
        }
    }
}
