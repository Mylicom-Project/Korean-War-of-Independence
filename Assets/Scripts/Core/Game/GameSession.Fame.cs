using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 명성에 따르는 추적과 동포의 지지. 이름이 알려질수록 밀정과 일본 군경이 더 끈질기게 쫓는다.
    /// 명성은 숨어도 줄지 않는다. 잠행으로 자취를 감추고, 동포의 지지가 높은 고을에 머물러 피한다.
    /// </summary>
    public sealed partial class GameSession
    {
        /// <summary>단계가 오르는 명성</summary>
        static readonly int[] FameSteps = { 30, 90, 200, 400, 800 };
        const int FavorStart = 20, CoverTurns = 2, WinCover = 4;

        /// <summary>명성 단계. 0이면 아직 적이 얼굴을 모른다.</summary>
        public int FameLevel => FameSteps.Count(v => G.Rep >= v);
        /// <summary>토벌대가 쫓기 시작하는 경계도. 명성이 높을수록 낮다.</summary>
        public int ChaseAt => 45 - FameLevel * 3;
        /// <summary>한꺼번에 쫓아오는 추격대의 수</summary>
        int ChaseMax => G.Heat < ChaseAt ? 0 : (G.Heat >= 75 ? 2 : 1) + (FameLevel >= 4 ? 1 : 0);
        /// <summary>잠행으로 자취를 감춘 동안인가</summary>
        public bool Covered => G.Cover >= G.Turn;

        /// <summary>그 고을 동포의 지지(0~100)</summary>
        public int FavorOf(string l) => G.Favor.TryGetValue(l, out var v) ? v : FavorStart;
        void AddFavor(string l, int n) => G.Favor[l] = Clamp(FavorOf(l) + n, 0, Top("favor"));
        /// <summary>동포가 숨겨 주는 힘. 지지 20에서 0, 100에서 8</summary>
        int Aid(string l) => Math.Max(0, (FavorOf(l) - FavorStart) / 10);

        // ── 거사의 보람 ──
        const int StrikeFavor = 40, NearFavor = 10;
        /// <summary>거사에 성공했을 때의 명성. 경비가 두터운 목표일수록 크다.</summary>
        public int StrikeRep(string id) => 20 + Round(Math.Max(0, Finale.Targets[id].Guard - 50) * .5);
        string StrikeHope(string id) => Up($"명성 +{OpRep(id)}") + Up($"{Finale.Targets[id].Location} 동포 지지 +{StrikeFavor}");
        void Inspire(string l) { AddFavor(l, StrikeFavor); foreach (var n in Pl(l).Adjacent) AddFavor(n, NearFavor); }

        // ── 실패의 값 ──
        /// <summary>의뢰와 사건, 이벤트 미션, 회의 임무와 임명 임무, 답사와 정보 입수에 실패했을 때 잃는 명성</summary>
        const int EventFail = 2, MissionFail = 10, DutyFail = 3, ScoutFail = 1;
        /// <summary>부서의 임무에 실패했을 때 잃는 명성. 어려운 일은 그만큼 눈에 띈다.</summary>
        int TaskFail(string k) => Data.Tasks[k].Difficulty >= 56 ? 2 : 1;
        /// <summary>거사에 실패했을 때 잃는 명성. 해냈을 때 얻을 명성의 3분의 1, 적어도 5</summary>
        static int StrikeFail(int hope) => Math.Max(5, Round(hope / 3.0));
        /// <summary>전투에 졌을 때 잃는 명성. 이겼을 때 얻을 명성의 절반, 적어도 5이고 스스로 물러나면 그 절반이다.</summary>
        static int BattleFail(int hope, bool retreat) => Math.Max(5, Round(hope / 2.0)) is var v && retreat ? Round(v / 2.0) : v;
        /// <summary>실패했을 때 잃을 명성을 알리는 글. 잃을 명성이 없으면 적지 않는다.</summary>
        string Shame(int v, string when = "실패하면") => G.Rep > 0 && v > 0 ? Dn($"{when} 명성 -{Math.Min(v, G.Rep)}") : "";

        // ── 추적 ──
        int RestHeat => 12 + Aid(G.Location);
        void TakeCover(int turns = CoverTurns) => G.Cover = Math.Max(G.Cover, G.Turn + turns);

        /// <summary>이번 턴에 밀정이 알아볼 가망(%)</summary>
        public int SpyChance()
        {
            if (FameLevel == 0 || Covered || Bound != "") return 0;
            double v = FameLevel * 5 * (.5 + G.Heat / 60.0) * (Risky(G.Location) ? 1.5 : Safe(G.Location) ? .5 : 1) * (1 - Aid(G.Location) * .08) * (LongWar ? .5 : 1);
            return Round(Clamp(v, 1.0, 45.0));
        }

        /// <summary>단계가 오르면 새 전단이 붙는다.</summary>
        async Task Posters()
        {
            if (FameLevel <= G.Wanted) return;
            bool first = G.Wanted == 0; G.Wanted = FameLevel; Note($"<b>명성이 {FameLevel}단계에 이르렀다.</b> 적의 눈길이 더 매서워진다.", "bad"); Fx("whistle");
            await Tell(first ? "전단 속의 얼굴" : "새로 붙은 전단", $"{Today}, 명성 {FameLevel}단계", "모자를 깊이 눌러쓴다", "market",
                first ? "누군가 품에서 전단 한 장을 꺼내 보였다. 서툰 그림이지만 눈매는 틀림없다. 그 아래에 이름이 적혀 있다." : "비에 젖은 전단 위로 새 전단이 겹쳐 붙었다. 얼굴은 더 자세해졌고, 이름은 더 크게 적혔다.", "",
                Block.Rich(Dn($"경계도 {ChaseAt}부터 토벌대가 추격") + Dn("밀정이 알아볼 위험 증가") + Dn("적의 고을에 들어설 때 경계도 증가")), Block.Rich("<size=16>잠행하면 두 턴 동안 자취를 감춘다. 동포의 지지가 높은 고을일수록 숨기 쉽다.</size>"));
        }

        /// <summary>이름을 알아본 밀정이 따라붙는다.</summary>
        async Task Informer()
        {
            if (R.Next() * 100 >= SpyChance()) return;
            int fee = 8 + FameLevel * 6, p = Round(Clamp(45 + (Math.Max(Me.Stats[1], Me.Stats[2]) - 60) * .7 + (Has(G_Hero, "정탐") || Has(G_Hero, "잠입") ? 10 : 0) + Aid(G.Location) * 2 - FameLevel * 2, 15.0, 90.0));
            var hide = new Effects { ["heat"] = 3 }; var pay = new Effects { [Lord ? "funds" : "purse"] = -fee, ["heat"] = -3 }; var ok = new Effects { ["heat"] = -10, ["intel"] = 1 }; var ng = new Effects { ["heat"] = 14 };
            bool rich = Wallet >= fee;
            var req = new ModalRequest { Title = "낯익은 눈길", Date = $"{Today}, {G.Location}", Art = "town", Text = $"장터에서 본 사내를 나루에서도 보았다. 품에는 접힌 전단이 있다. 전단 속의 얼굴과 당신을 견주는 눈이다.", Choices =
            {
                new Choice("발길을 돌려 몸을 숨긴다", Dn("행동력 -1") + Describe(hide) + Up("두 턴 동안 자취를 감춘다")),
                new Choice("돈으로 입을 막는다", rich ? Describe(pay) : $"{(Lord ? "군자금" : "소지금")} {fee}이 필요하다", !rich),
                new Choice("뒤를 밟아 붙잡는다", $"성공 {p}%: {Describe(ok)} 실패: {Describe(ng)}{(Safe(G.Location) ? "" : Dn("토벌대가 추격"))}"),
            } };
            int c = await View.Ask(req); var s = Take();
            if (c == 0) { G.Ap = Math.Max(0, G.Ap - 1); Apply(hide); TakeCover(); Done(s, "밀정의 눈을 피해 몸을 숨겼다. 행동력 1을 썼다.", "", "밀정을 따돌렸다"); Fx("step"); }
            else if (c == 1) { Apply(pay); Done(s, "밀정에게 돈을 쥐여 주고 입을 막았다.", "", "밀정의 입을 막았다"); Fx("coin"); }
            else
            {
                bool won = R.Next() * 100 < p; Apply(won ? ok : ng); if (!won && G.Hunters.Count < 2) CallHunters();
                await Verdict(s, won, "밀정", won ? "골목 끝에서 사내를 붙잡았다. 품에서 나온 수첩에는 순사들의 길목이 적혀 있었다." : "사내가 호각을 불며 달아났다. " + (Safe(G.Location) ? "이곳에는 토벌대가 들어오지 못하지만, 얼굴은 알려졌다." : "곧 토벌대가 뒤를 쫓을 것이다."));
            }
            View.Render();
        }

        /// <summary>가장 가까운 적의 고을에서 추격대가 나선다. 조계와 남의 나라 땅에는 들어오지 못한다.</summary>
        void CallHunters() { if (!Safe(G.Location)) G.Hunters.Add(Where.Where(l => Risky(l) && l != G.Location).OrderBy(l => Hops(l, G.Location)).FirstOrDefault() ?? "경성"); }
    }
}
