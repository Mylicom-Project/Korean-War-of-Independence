using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>이벤트 미션: 넵코 프로젝트와 독수리 작전. 몸소 나서거나 동지를 추천해 세 단계를 치르며, 미국의 지지가 크게 움직인다.</summary>
    public sealed partial class GameSession
    {
        const int MissionBoost = 10;
        /// <summary>추천한 동지가 바다를 건너고 장비를 갖추는 값</summary>
        int MissionFee => Lord ? 40 : 20;

        int MissionHelp(EventMissionDef m) => (Region(G.Location) == m.Region || G.Location == m.Region ? MissionBoost : 0) + (Perk("willow") ? MissionBoost : 0);
        public int MissionChance(string who, MissionWay w, int help) => Round(Clamp(50 + (Man(who).Stats[w.Stat] - w.Difficulty) * 1.1 + help, 15.0, 95.0));
        /// <summary>미션에 추천할 동지. 손이 비고 능력이 가장 고른 사람이다. 없으면 null</summary>
        string Volunteer() => Mine().Where(i => i != Leader && Free(i)).OrderByDescending(i => Man(i).Stats.Sum()).FirstOrDefault();

        async Task EventMission(StoryEvent st)
        {
            var m = Data.Missions[st.Mission]; View.Music(st.Music ?? "epic");
            var pal = Volunteer(); int help = MissionHelp(m), fee = MissionFee; bool poor = Wallet < fee; var no = new Effects { ["sup:us"] = m.Refuse };
            var gain = Up($"미국 지지도 +{m.Reward[0]}~{m.Reward.Last()}");
            var ask = new ModalRequest { Title = st.Title, Art = st.Art, Text = st.Desc, Date = $"이벤트 미션, {Today}" };
            ask.Blocks.Add(Block.Rich($"세 단계를 치르며, 성공한 단계가 많을수록 미국의 지지가 크게 오른다. {m.Where} 성공률 +{MissionBoost}%, 비행병단과 협력하면 +{MissionBoost}%. 지금은 {(help > 0 ? Up($"+{help}%") : "도움이 없다")}"));
            ask.Choices.Add(new Choice("직접 지원한다", $"{gain}모두 실패하면 다친다{Shame(MissionFail, "모두 실패하면")}", style: "go"));
            ask.Choices.Add(new Choice(pal != null ? $"{Name(pal)} 동지를 추천한다" : "동지를 추천한다", pal == null ? "보낼 동지가 없다" : poor ? $"{(Lord ? "군자금" : "소지금")} {fee} 필요" : gain + Shame(MissionFail, "모두 실패하면") + Dn($"{(Lord ? "군자금" : "소지금")} -{fee}"), pal == null || poor, pal));
            ask.Choices.Add(new Choice("나서지 않는다", Describe(no)));
            int c = await View.Ask(ask); var s = Take();
            if (c == 2) { Apply(no); Done(s, $"{m.Name}에 나서지 않았다.", "event", "나서지 않았다"); return; }
            var who = c == 1 ? pal : G_Hero; if (c == 1) Pay(fee);

            int won = 0; var before = "";
            for (int n = 0; n < m.Steps.Count; n++)
            {
                var x = m.Steps[n]; var req = new ModalRequest { Title = x.Name, Art = x.Art, Date = $"{m.Name} {n + 1}/{m.Steps.Count}, 성공 {won}", Text = before + x.Desc };
                foreach (var w in x.Ways) req.Choices.Add(new Choice(w.Text, $"{Data.Rules.Stats[w.Stat]} {Man(who).Stats[w.Stat]}, 성공 {MissionChance(who, w, help)}%", false, c == 1 ? who : null));
                bool ok = R.Next() * 100 < MissionChance(who, x.Ways[await View.Ask(req)], help); if (ok) won++;
                Fx(ok ? "good" : "bad"); before = $"<b>{x.Name} {(ok ? "성공" : "실패")}.</b> {(ok ? x.Success : x.Failure)}\n";
            }

            Apply(new Effects { ["sup:us"] = m.Reward[won], ["merit"] = 10 + won * 12, ["rep"] = won > 0 ? 4 + won * 4 : -MissionFail });
            if (c == 1) { Trust(who, 6); if (won == 0) Man(who).Hurt = 2; } else if (won == 0) Apply(new Effects { ["tired"] = 1 });
            var e = m.Ends[won]; Done(s, $"<b>{m.Name}</b>: 세 단계 가운데 {won}단계를 해냈다. {e.Title}.", won > 1 ? "good" : "event"); View.Render();
            await Tell(e.Title, $"{m.Name}, {Today}", "다음 일을 준비한다", st.Art, before + e.Desc, "", SumBlock(s));
        }
    }
}
