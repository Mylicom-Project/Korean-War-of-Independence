using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>거사를 치르기까지 밟아야 하는 절차 하나</summary>
    public sealed class OpStep
    {
        /// <summary>Command가 비어 있으면 Location으로 가는 것이 할 일이다.</summary>
        public string Name, Hint, Location, Spot, Command; public int Got, Need;
        public bool Done => Got >= Need;
    }

    /// <summary>특수작전의 준비 절차: 정보 입수, 자금 마련, 무기 마련, 장소 이동, 현지 잠행, 현장 답사</summary>
    public sealed partial class GameSession
    {
        const int GateFee = 12;
        TargetDef OpTarget => Finale.Targets[G.Op];
        static int ClueNeed(TargetDef t) => t.Guard < 70 ? 2 : t.Guard < 85 ? 3 : 4;
        static int FundNeed(TargetDef t) => (t.Kind == "kill" ? 24 : 36) + Math.Max(0, t.Guard - 58) / 2;
        static string WeaponName(TargetDef t) => t.Kind == "kill" ? "권총" : "폭탄";
        bool AtTarget => InOp && G.Location == OpTarget.Location;

        /// <summary>거사까지의 절차. 앞의 것부터 차례로 끝내야 결행할 수 있다.</summary>
        public List<OpStep> OpSteps()
        {
            var a = new List<OpStep>(); if (!InOp) return a;
            var t = OpTarget; var p = G.Plot; string L = G.Location; bool armed = p.Arm > 0, there = L == t.Location, hid = there && p.Hide == L;
            var shop = !Risky(L) ? L : Where.Where(l => !Risky(l)).OrderBy(l => Hops(l, L)).FirstOrDefault() ?? L;
            void Add(string name, int got, int need, string loc, string spot, string cmd, string hint) => a.Add(new OpStep { Name = name, Got = Math.Min(got, need), Need = need, Location = loc, Spot = spot, Command = cmd, Hint = hint });
            Add("정보 입수", p.Clue, ClueNeed(t), L, "state", "clue", $"군무에서 {Josa(t.Name, "을", "를")} 아는 사람을 찾자. {t.Location}에 가까울수록 잘 들린다.");
            Add("자금 마련", armed ? FundNeed(t) : p.Fund, FundNeed(t), L, "money", "fund", "재무에서 거사 자금을 모으자.");
            Add("무기 마련", armed ? 1 : 0, 1, shop, "state", "arm", $"군무에서 {Josa(WeaponName(t), "을", "를")} 구하자. 적의 땅에서는 구할 수 없다.");
            Add("거사 장소 이동", armed && there ? 1 : 0, 1, t.Location, "state", "", $"{Ro(t.Location)} 숨어들자. 적의 고을마다 검문이 있다.");
            Add("현지 잠행", armed && hid ? 1 : 0, 1, t.Location, "state", "rest", "군무에서 잠행해 은신처부터 마련하자.");
            Add("현장 답사", armed && hid ? Math.Min(1, PrepOf(G.Op)) : 0, 1, t.Location, "state", "ready", "은신처를 나서 경비와 골목을 살피자.");
            return a;
        }

        /// <summary>다음에 할 일. 절차를 모두 마쳤으면 결행이거나, 경계도를 낮추는 잠행이다.</summary>
        public OpStep OpNext()
        {
            if (!InOp) return null;
            return OpSteps().FirstOrDefault(s => !s.Done) ?? (G.Heat >= 45
                ? new OpStep { Name = "잠행", Need = 1, Location = G.Location, Spot = "state", Command = "rest", Hint = "경계가 삼엄하다. 잠행으로 경계도를 45 아래로 낮추자." }
                : new OpStep { Name = "의열 거사", Need = 1, Location = G.Location, Spot = "state", Command = "strike", Hint = $"준비는 끝났다. 성공 {StrikeChance(G.Op)}%. " + (PrepOf(G.Op) < PrepTop ? "더 답사하면 가망이 커진다." : "행동력 3을 모아 결행하자.") });
        }

        /// <summary>앞 절차가 남아 있으면 그 이름을 까닭으로 돌려준다.</summary>
        string OpWait(string before)
        {
            if (!InOp) return "특수작전에 착수해야 한다";
            var s = OpSteps().TakeWhile(x => x.Command != before).FirstOrDefault(x => !x.Done);
            return s == null ? "" : $"먼저 할 일: {s.Name}";
        }

        public int ClueChance() => Round(Clamp(52 + (Me.Stats[2] - 55) * .8 + (Has(G_Hero, "정탐") ? 10 : 0) + (InOp && Hops(G.Location, OpTarget.Location) <= 1 ? 15 : 0) - G.Heat * .15, 20.0, 95.0));

        bool ArmsTown(string l) => Pl(l).Arms > 0 || Safe(l);
        bool OurStock() => MineAt(G.Location) && G.Arms >= 2;
        public int ArmChance() => ArmsTown(G.Location) ? 90 : MineAt(G.Location) ? 85 : Round(Clamp(50 + (Me.Stats[2] - 55) * .6 - G.Heat * .15, 25.0, 80.0));
        public int GateChance() => Round(Clamp(64 + (Me.Stats[2] - 60) * .6 + (Has(G_Hero, "잠입") ? 10 : 0) - G.Heat * .3 - FameLevel * 2 + Aid(G.Location), 20.0, 92.0));

        async Task<bool> SeekClue()
        {
            var t = OpTarget; int need = ClueNeed(t); bool ok = R.Next() * 100 < ClueChance(); var s = Take();
            if (!ok) { Apply(new Effects { ["heat"] = 5, ["rep"] = -ScoutFail }); Done(s, $"{t.Name}에 대해 캐묻다가 눈총을 받았다.", "bad", "정보를 얻지 못하고 눈총을 받았다"); Fx("whistle"); return true; }
            var lines = Finale.Clues[t.Kind]; var line = lines[G.Plot.Clue % lines.Count]; G.Plot.Clue++;
            Done(s, $"{t.Name}: {line}", "good"); Fx("paper");
            await Tell("귀에 담은 이야기", $"{G.Location}, {OpName}", "머릿속에 새긴다", "market", line + (G.Plot.Clue >= need ? "\n흩어진 이야기가 하나의 그림으로 맞추어졌다." : ""), "", SumBlock(s));
            return true;
        }

        async Task<bool> RaiseOpFund()
        {
            var t = OpTarget; var p = G.Plot; int left = FundNeed(t) - p.Fund, own = Math.Min(G.Purse, left), aid = 10 + Me.Rank * 5; bool ours = MineAt(G.Location), poor = G.Funds < aid * 2;
            var req = new ModalRequest { Title = "거사 자금", Date = $"{G.Location}, {OpName}", Art = "market", Text = $"{WeaponName(t)} 값과 노자, 은신처 삯으로 {FundNeed(t)}이 든다. 지금 {p.Fund}이 모였다.", Choices =
            {
                new Choice("내 주머니를 턴다", own > 0 ? Up($"거사 자금 +{own}") + Dn($"소지금 -{own}") : "소지금이 없다", own < 1),
                new Choice("동포들에게 뜻을 전한다", "친화력이 높을수록 많이 모인다" + Up($"거사 자금 +{8 + Aid(G.Location) / 2}~{16 + Aid(G.Location) / 2}") + Dn($"경계도 +{(Risky(G.Location) ? 7 : 3)}")),
                new Choice("부두와 장터에서 품을 판다", "눈에 띄지 않는다" + Up("거사 자금 +5~8")),
            } };
            if (TeamOp) req.Choices.Add(new Choice("단체에 다시 청한다", !ours ? "단체 대표가 머무는 고을에서만 청할 수 있다" : p.Asked ? "이번 작전에서는 이미 받았다" : poor ? "단체의 군자금이 모자란다" : Up($"거사 자금 +{aid}") + Dn($"단체 군자금 -{aid}"), !ours || p.Asked || poor));
            req.Choices.Add(Choice.Close("그만둔다"));
            int c = await View.Ask(req), got; if (c == req.Choices.Count - 1) return false;
            var s = Take();
            if (c == 0) { got = own; Apply(new Effects { ["purse"] = -own }); }
            else if (c == 1) { got = 8 + R.Int(5) + Clamp((Me.Stats[4] - 50) / 10, 0, 4) + Aid(G.Location) / 2; Apply(new Effects { ["heat"] = Risky(G.Location) ? 7 : 3 }); }
            else if (c == 2) got = 5 + R.Int(4);
            else { got = aid; p.Asked = true; Apply(new Effects { ["funds"] = -aid }); }
            p.Fund = Math.Min(FundNeed(t), p.Fund + got);
            Done(s, new[] { "주머니를 털어 거사 자금에 넣었다.", "동포들이 거사 자금을 모아 주었다.", "품을 팔아 거사 자금을 벌었다.", "단체가 거사 자금을 내주었다." }[c], "good", "거사 자금을 모았다"); Fx("coin"); return true;
        }

        async Task<bool> GetWeapon()
        {
            var t = OpTarget; var w = WeaponName(t); bool stock = OurStock(), fine = stock || ArmsTown(G.Location); var s = Take();
            if (R.Next() * 100 >= ArmChance()) { Apply(new Effects { ["heat"] = 6 }); Done(s, $"{Josa(w, "을", "를")} 구하려다 밀정의 눈에 띄어 물러났다.", "bad", "거래가 깨졌다"); Fx("whistle"); return true; }
            G.Plot.Arm = fine ? 2 : 1; G.Plot.Fund = 0; Done(s, $"거사에 쓸 {Josa(w, "을", "를")} 손에 넣었다.", "good"); Fx("stamp");
            await Tell("보자기 속의 무게", $"{G.Location}, {OpName}", "품에 넣는다", "night", stock ? $"무기고를 맡은 이가 기름 먹인 천을 풀었다. 잘 손질된 {w}이었다. “살아서 돌려주시오.”" : fine ? $"뱃사람이 궤짝 바닥을 들어 올렸다. 새것이나 다름없는 {w}이었다. 값을 치르자 그는 얼굴을 보지 않고 돌아섰다." : $"산막의 늙은 포수가 헝겊 뭉치를 내밀었다. 낡았지만 쓸 만한 {w}이었다.", "", SumBlock(s), fine ? Block.Rich(Up("좋은 무기라 거사 성공률 +6%")) : null);
            return true;
        }

        /// <summary>무기를 지니고 적의 고을에 들어설 때의 검문. 들키면 무기를 버리고 달아난다. 이 자리에서 붙잡히지는 않는다.</summary>
        async Task Gate()
        {
            var t = OpTarget; int p = GateChance(); View.Render();
            var req = new ModalRequest { Title = "검문", Date = $"{Today}, {G.Location} 어귀", Art = Season == "winter" ? "villagesnow" : "train", Text = $"순사들이 길을 막고 보따리를 하나하나 풀어 보고 있다. 짐 속에는 {Josa(WeaponName(t), "이", "가")} 있다.", Choices =
            {
                new Choice("태연히 줄을 선다", $"무사히 지날 가망 {p}%. 들키면: {Dn($"{WeaponName(t)} 잃음")}"),
                new Choice("돈을 쥐여 준다", G.Purse < GateFee ? $"소지금 {GateFee}이 필요하다" : "짐을 보지 않는다" + Dn($"소지금 -{GateFee}"), G.Purse < GateFee),
                new Choice("밤을 기다려 산길로 돌아간다", G.Ap < 1 ? "행동력 1이 필요하다" : "검문을 피한다" + Dn("행동력 -1"), G.Ap < 1),
            } };
            int c = await View.Ask(req); var s = Take();
            if (c == 1) { Apply(new Effects { ["purse"] = -GateFee }); Done(s, "순사에게 돈을 쥐여 주고 검문을 넘겼다.", "", "검문을 넘겼다"); Fx("coin"); }
            else if (c == 2) { G.Ap--; Note($"산길로 돌아 검문을 피했다. {Dn("행동력 -1").TrimEnd()}"); View.Toast($"검문을 피했다\n{Dn("손실: 행동력 -1").TrimEnd()}"); Fx("step"); }
            else if (R.Next() * 100 < p) { Note($"검문을 무사히 지났다. {Josa(WeaponName(t), "을", "를")} 지켰다.", "good"); View.Toast($"검문을 지났다\n{Up($"{Josa(WeaponName(t), "을", "를")} 지켰다").TrimEnd()}"); Fx("good"); }
            else
            {
                G.Plot.Arm = 0; G.Plot.Fund = FundNeed(t) / 2; G.Destination = G.DestinationSpot = ""; Apply(new Effects { ["heat"] = 12 }); Done(s, $"검문에 걸려 {Josa(WeaponName(t), "을", "를")} 버리고 달아났다. 무기를 다시 마련해야 한다.", "bad"); Fx("whistle");
                await Tell("버려진 보따리", $"{Today}, {G.Location}", "숨을 고른다", "river", "보따리의 매듭에 손이 닿는 순간 짐을 강물에 던지고 뛰었다. 총소리가 몇 번 뒤따르다 멎었다. 목숨은 건졌으나 빈손이다.", "lose", SumBlock(s));
            }
        }
    }
}
