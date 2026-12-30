using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 다른 단체와 이웃 세력을 상대하는 외교. 상대가 멀리 있어도 서신과 지원은 보낼 수 있고, 찾아가면 더 많은 일을 할 수 있다.
    /// 관계 30에서 정보를 나누고, 50에서 협정을 맺고, 75에서 통합을 제의한다.
    /// </summary>
    public sealed partial class GameSession
    {
        public const int PactTurns = 12;
        sealed class Deal { public string Key, Name, Info, No; public int Ap; }

        /// <summary>교섭할 수 있는 모든 상대. 이곳에 있는 쪽이 먼저고, 그다음은 관계가 깊은 차례다.</summary>
        public List<string> Partners() => !HasFaction ? new List<string>() : Data.KoreanFactions.Where(f => f != G.FactionId && Alive(f)).Concat(Chinese).Where(f => Rel(f).HasValue).OrderByDescending(With).ThenByDescending(f => Rel(f)).ToList();
        /// <summary>그 상대를 만날 수 있는 가장 가까운 고을</summary>
        public string MeetAt(string f) => Fac(f).Side == "K" ? SeatOf(f) : Cities(f).OrderBy(l => Hops(G.Location, l)).FirstOrDefault() ?? "";
        /// <summary>지금 상대가 있는 고을에 와 있는가</summary>
        public bool With(string f) => Fac(f).Side == "K" ? SeatOf(f) == G.Location : Own(G.Location) == f;
        /// <summary>맺어 둔 협정이 남은 턴. 없으면 0</summary>
        public int PactLeft(string f) => G.Pacts.TryGetValue(f, out var t) ? Math.Max(0, t - G.Turn) : 0;
        /// <summary>함께 싸우기로 한 단체의 수</summary>
        public int BattlePacts => Data.KoreanFactions.Count(f => PactLeft(f) > 0 && Alive(f));
        /// <summary>군벌이 우리를 눈감아 주는 고을인가</summary>
        public bool Shielded(string l) => SideOf(l) == "C" && PactLeft(Own(l)) > 0;
        public string Stance(string f) { int r = Rel(f) ?? 0; return (r < 30 ? "서먹한 사이" : r < 50 ? "왕래하는 사이" : r < 75 ? "협력하는 사이" : "깊이 믿는 사이") + (PactLeft(f) > 0 ? $", 협정 {PactLeft(f)}턴" : ""); }

        int WaitFor(string deal, string f) => G.Next.TryGetValue($"{deal}:{f}", out var t) ? Math.Max(0, t - G.Turn) : 0;
        int LetterChance => Round(Clamp(60 + ((Me.Stats[2] + Me.Stats[4]) / 2.0 - 55) * .6 + (G.Talent == "dip" ? 10 : 0), 25.0, 95.0));
        int AskFund(string f) => Clamp(Round((Res(f)?.Funds ?? 0) * .2), 10, 60);

        /// <summary>그 상대와 할 수 있는 일. 지금 할 수 없으면 No에 까닭이 있다.</summary>
        List<Deal> Deals(string f)
        {
            var a = new List<Deal>(); bool k = Fac(f).Side == "K", far = Data.Factions[f].Far; int rel = Rel(f) ?? 0; string to = $"rel:{f}";
            void Add(string key, string name, string info, int ap, int rank, int need, int funds, bool visit, int rest, Effects e, string more = "", string no = "")
            {
                int wait = WaitFor(key, f);
                var why = !Lord && Me.Rank < rank && !(key == "talk" && Can("dip")) ? $"{Posts[rank].Name}부터 할 수 있다" : visit && !With(f) ? $"{Ro(MeetAt(f))} 찾아가야 한다" : rel < need ? $"관계 {need}이 필요하다. 지금 {Of("rel", rel)}" : wait > 0 ? $"{wait}턴 뒤에 다시 할 수 있다" : G.Ap < ap ? $"행동력 {ap} 필요" : G.Funds < funds ? $"군자금 {funds} 필요" : no;
                a.Add(new Deal { Key = key, Name = name, Ap = ap, No = why, Info = info + ". " + (e != null ? Describe(e) : "") + more + (funds > 0 ? Dn($"{PurseName} -{funds}") : "") + (ap > 0 ? Dn($"행동력 -{ap}") : "") });
            }
            Add("talk", "직접 만나 교섭한다", "마주 앉아 뜻을 맞춘다. 가장 크게 가까워진다", 2, CommandRank["dip"], 0, 12, true, 0, null, Up("관계 상승"), rel >= 100 ? "더 가까워질 수 없다" : "");
            Add("letter", "서신을 보낸다", $"멀리서도 할 수 있다. 답장이 올 가망 {LetterChance}%", 1, 1, 0, 4, false, 3, new Effects { [to] = k ? 4 : 3 });
            Add("info", "정보를 나눈다", "서로 알아낸 것을 맞추어 본다", 1, 1, 30, 0, false, 6, new Effects { ["intel"] = 2, [to] = 2 });
            Add("aid", k ? "군자금을 보탠다" : "예물을 보낸다", k ? "어려운 살림을 돕는다" : "그쪽의 마음을 산다", 1, 3, 0, 30, false, 6, new Effects { [to] = 7 });
            if (k) Add("guns", "군마를 나누어 준다", "마구간을 열어 돕는다", 1, 3, 0, 0, false, 6, new Effects { ["horse"] = -2, [to] = 8 }, no: G.Horses < 2 ? "군마 20필이 필요하다" : "");
            if (k && !far) Add("train", "합동 훈련을 한다", "두 부대가 함께 산을 오른다", 2, 2, 50, 10, true, 8, new Effects { ["drill"] = 1, ["morale"] = 4, [to] = 3 }, no: G.Drill >= 6 ? "더 배울 것이 없다" : "");
            if (k && !far) Add("pact", "공동 작전 협정을 맺는다", "기한 동안 우리가 싸울 때마다 부대 하나를 보내 준다", 1, 4, 50, 15, true, 0, new Effects { [to] = 3 }, Up($"{PactTurns}턴 동안 전투마다 지원 부대 하나"), PactLeft(f) > 0 ? $"이미 맺었다. {PactLeft(f)}턴 남음" : "");
            if (!k) Add("pact", "통행 약속을 받아 낸다", "기한 동안 그 세력의 고을에서는 추격대가 우리를 쫓지 못한다", 1, 3, 40, 25, true, 0, null, Up($"{PactTurns}턴 동안 그 세력의 고을에서 추격 없음"), PactLeft(f) > 0 ? $"이미 받았다. {PactLeft(f)}턴 남음" : "");
            if (!k) Add("buy", G.Arms < 5 ? "무기를 사들인다" : "군마를 사들인다", G.Arms < 5 ? "그쪽 창고에서 흘러나온 무기를 산다" : "그쪽 기병대가 내놓은 말을 산다", 1, 3, 40, 40, true, 6, G.Arms < 5 ? new Effects { ["arms"] = 1, ["heat"] = 2 } : new Effects { ["horse"] = 3, ["heat"] = 2 });
            if (k) Add("ask", "군자금을 청한다", "신세를 지는 만큼 사이가 멀어진다", 1, 4, 50, 0, false, 12, new Effects { ["funds"] = AskFund(f), [to] = -8 });
            if (k && !far) Add("men", "대원을 청한다", "그 단체의 젊은이들이 우리 부대로 온다", 1, 4, 60, 0, true, 12, new Effects { ["members"] = 5, [to] = -10 }, no: (Res(f)?.Members ?? 0) < 20 ? "그쪽도 사람이 모자란다" : "");
            if (k) Add("unify", "통합을 제의한다", $"하나의 이름으로 합친다. 받아들일 가망 {UnifyChance(f)}%", 2, CommandRank["unify"], 75, 0, true, 0, new Effects { ["rep"] = 12, ["morale"] = 8 }, Up("대원과 사람"));
            a.RemoveAll(d => IdleDeal(d.Key, rel) || (d.Key == "talk" && SentTo("dip", f))); return a;
        }

        /// <summary>상대를 고르는 데서 시작하는 외교. 화면에서는 목록에서 바로 고르므로 Parley를 쓴다.</summary>
        async Task Address()
        {
            var L = Partners(); if (L.Count == 0) return;
            Busy = true; var ask = new ModalRequest { Title = "누구와 이야기할 것인가", Style = "picks", Date = $"{G.Location}, 외무", Text = "다른 단체와 이웃 세력의 이름을 살핀다." };
            foreach (var f in L) ask.Choices.Add(new Choice(Fac(f).Name, $"{MeetAt(f)}, 관계 {Of("rel", Rel(f) ?? 0)}. {Stance(f)}")); ask.Choices.Add(Choice.Close("그만둔다"));
            int n = await View.Ask(ask); Busy = false; if (n < L.Count) await Parley(L[n]);
        }

        /// <summary>한 상대와 할 일을 고른다. 한 일의 이름을 돌려주고, 그만두면 빈 글자다.</summary>
        public async Task<string> Parley(string f)
        {
            if (Busy || G.Over || Bound != "" || !Partners().Contains(f)) return "";
            Busy = true; var z = Fac(f); var L = Deals(f).OrderBy(d => d.No != "" ? 1 : 0).ToList();
            var ask = new ModalRequest { Title = z.Name, Style = "wide picks", Date = $"{(z.Side == "K" ? "본부 " : "")}{MeetAt(f)}{(With(f) ? "" : $", 여기서 {Hops(G.Location, MeetAt(f))}")}", Text = $"관계 {Of("rel", Rel(f) ?? 0)}, {Stance(f)}. {(z.Perk == "" ? "" : (Allied(f) ? "지금 얻는 것: " : "관계 50부터 얻는 것: ") + z.Perk + ".")}" };
            foreach (var d in L) ask.Choices.Add(new Choice(d.Name, d.No != "" ? d.No : d.Info, d.No != "")); ask.Choices.Add(Choice.Close("그만둔다"));
            int n = await View.Ask(ask); Busy = false; if (n >= L.Count) return "";
            var x = L[n];
            if (x.Key == "talk") { await DoSelf("dip", f); return x.Key; }
            Busy = true; G.Ap -= x.Ap;
            if (x.Key == "unify") await Unify(f); else await Settle(f, x.Key);
            Busy = false; if (await Settled()) return x.Key; View.Save(); View.Render(); return x.Key;
        }

        static readonly Dictionary<string, int> DealRests = new Dictionary<string, int> { ["letter"] = 3, ["info"] = 6, ["aid"] = 6, ["guns"] = 6, ["train"] = 8, ["buy"] = 6, ["ask"] = 12, ["men"] = 12 };

        /// <summary>고른 일을 치르고 결과를 알린다.</summary>
        async Task Settle(string f, string key)
        {
            var z = Fac(f); bool k = z.Side == "K", ok = true; string to = $"rel:{f}", who = Josa(z.Short, "이", "가"), t; int was = Rel(f) ?? 0; var s = Take(); var st = Res(f);
            if (DealRests.TryGetValue(key, out var rest)) G.Next[$"{key}:{f}"] = G.Turn + rest;
            switch (key)
            {
                case "letter":
                    ok = R.Next() * 100 < LetterChance; Apply(new Effects { ["funds"] = -4, [to] = ok ? k ? 4 : 3 : 0 }); t = ok ? "먹이 채 마르지 않은 답장이 왔다. 우리의 뜻을 잘 알겠다고 한다." : "보름이 지나도록 답장이 오지 않았다. 편지가 닿았는지도 알 수 없다."; break;
                case "info": Apply(new Effects { ["intel"] = 2, [to] = 2 }); Track("intel", 2); t = "지도 위에 두 단체의 점이 나란히 찍혔다. 비어 있던 골짜기가 메워졌다."; break;
                case "aid": Apply(new Effects { ["funds"] = -30, [to] = 7 }); if (st != null && k) st.Funds += 30; t = k ? $"{who} 고맙다는 말 대신 영수증을 써 보냈다. 글씨가 떨리고 있었다." : "비단 보자기가 관저의 문 안으로 들어갔다. 정문 보초의 말투가 달라졌다."; break;
                case "guns": Apply(new Effects { ["horse"] = -2, [to] = 8 }); if (st != null) st.Horses += 2; t = "발굽을 헝겊으로 싼 말들이 밤새 고개를 넘었다. 며칠 뒤 잘 받았다는 기별이 왔다."; break;
                case "train": Apply(new Effects { ["funds"] = -10, ["drill"] = 1, ["morale"] = 4, [to] = 3 }); Track("drill", 1); if (st != null && st.Drill < 5) st.Drill++; t = "군복은 달라도 구령은 같았다. 해가 질 무렵에는 누가 어느 부대인지 묻지 않았다."; break;
                case "pact": G.Pacts[f] = G.Turn + PactTurns; Apply(new Effects { ["funds"] = k ? -15 : -25, [to] = k ? 3 : 0 }); t = k ? "한쪽이 총을 들면 다른 쪽도 들기로 했다. 종이 한 장에 두 이름이 나란히 적혔다." : "장교는 창밖을 보며 말했다. “우리 병사들은 밤눈이 어둡소.”"; break;
                case "buy": Apply(new Effects(G.Arms < 5 ? new Effects { ["arms"] = 1 } : new Effects { ["horse"] = 3 }) { ["funds"] = -40, ["heat"] = 2 }); Track("arms", 1); t = "창고지기가 장부의 한 줄을 지웠다. 일행은 새벽에 떠났다."; break;
                case "ask": int fund = AskFund(f); Apply(new Effects { ["funds"] = fund, [to] = -8 }); Track("funds", fund); if (st != null) st.Funds = Math.Max(0, st.Funds - fund); t = $"{who} 제 살림을 덜어 보내왔다. 갚아야 할 마음이 하나 늘었다."; break;
                default: Apply(new Effects { ["members"] = 5, [to] = -10 }); Track("members", 5); if (st != null) st.Members = Math.Max(0, st.Members - 5); t = "낯선 군복의 젊은이들이 우리 마당에 줄을 섰다."; break;
            }
            Track("dip", (Rel(f) ?? 0) - was); if (ok) Apply(new Effects { ["merit"] = 5 }, true);
            Done(s, $"{z.Short}: {t}", ok ? "good" : "", null); Fx(ok ? "stamp" : "paper");
            if (!Quiet) await Tell(ok ? "오간 뜻" : "오지 않은 답장", $"{Today}, {z.Name}", "확인했다", key == "train" ? "march" : "meeting", t, "", SumBlock(s));
        }

        // ── 저쪽에서 먼저 찾아오는 일 ──
        /// <summary>다른 단체와 이웃 세력의 특사가 찾아온다. 단체의 일을 정할 수 있는 중대장부터 겪는다.</summary>
        EventRequest EnvoyVisit()
        {
            if (!HasFaction || !(Lord || Me.Rank >= 3)) return null;
            var L = Partners(); if (L.Count == 0) return null;
            var f = R.Any(L); var z = Fac(f); int rel = Rel(f) ?? 0; string to = $"rel:{f}", n = z.Name; var E = new List<EventRequest>();
            void Add(string title, string art, string text, params EventChoice[] c) => E.Add(new EventRequest { Title = title, Art = art, Text = text, Choices = c.ToList() });
            if (z.Side == "K")
            {
                Add("빈 자루를 든 손님", "village", $"{n}의 사람이 찾아왔다. 겨우내 모은 돈을 수색에 빼앗겼다고 한다. 자루를 내려놓지도 못하고 서 있다.", new EventChoice { Text = "우리 몫을 덜어 준다", E = new Effects { ["funds"] = -25, [to] = 6 } }, new EventChoice { Text = "하룻밤 재워 보낸다", E = new Effects { ["funds"] = -5, [to] = 2 } }, new EventChoice { Text = "우리도 어렵다고 말한다", E = new Effects { [to] = -5 } });
                Add("같은 산을 보는 사람들", "forest", $"{n}에서 정찰대가 왔다. 같은 일본군 부대를 뒤쫓고 있었다며, 알아낸 것을 함께 보자고 한다.", new EventChoice { Text = "지도를 펴고 마주 앉는다", E = new Effects { ["intel"] = 2, [to] = 3 } }, new EventChoice { Text = "듣기만 하고 보낸다", E = new Effects { ["intel"] = 1, [to] = -2 } });
                if (rel >= 40 && PactLeft(f) == 0 && !Data.Factions[f].Far)
                    Add("함께 싸우자는 편지", "meeting", $"{n}의 {z.Title}가 직접 쓴 편지가 왔다. 어느 한쪽이 싸우면 다른 쪽도 부대를 내자는 말이다.", new EventChoice { Text = "뜻을 받아들인다", Sub = Up($"{PactTurns}턴 동안 전투마다 지원 부대 하나") + Describe(new Effects { [to] = 5 }), E = new Effects { [to] = 5 }, Then = () => G.Pacts[f] = G.Turn + PactTurns }, new EventChoice { Text = "아직 이르다고 답한다", E = new Effects { [to] = -3 } });
                var o = L.Where(x => x != f && Fac(x).Side == "K").ToList();
                if (o.Count > 0)
                {
                    var g = R.Any(o); var two = $"rel:{g}"; int p = Round(Clamp(35 + Me.Stats[4] * .4, 40.0, 80.0));
                    Add("두 깃발 사이에서", "meeting", $"{Josa(n, "과", "와")} {Josa(Fac(g).Name, "이", "가")} 한 마을의 의연금을 두고 다투었다. 양쪽에서 사람이 와 우리의 말을 기다린다.", new EventChoice { Text = $"{z.Short}의 편을 든다", E = new Effects { [to] = 5, [two] = -7 } }, new EventChoice { Text = $"{Fac(g).Short}의 편을 든다", E = new Effects { [to] = -7, [two] = 5 } }, new EventChoice { Text = "둘을 한 상에 앉힌다", Chance = p, Ok = new Effects { [to] = 4, [two] = 4, ["rep"] = 3 }, Ng = new Effects { [to] = -3, [two] = -3 } });
                }
            }
            else
            {
                Add("모자를 쓴 밀사", "town", $"{n}에서 온 장교가 모자를 벗지 않고 말한다. 총과 말을 새로 들이는 중인데, 쓰던 것이 갈 곳을 찾는다고 한다.", new EventChoice { Text = "값을 치르고 받는다", E = G.Arms < 5 ? new Effects { ["funds"] = -30, ["arms"] = 1, [to] = 3 } : new Effects { ["funds"] = -30, ["horse"] = 2, [to] = 3 } }, new EventChoice { Text = "차만 대접해 보낸다", E = new Effects { [to] = -1 } });
                Add("영사관의 항의", "town", $"일본 영사관이 우리를 넘기라고 {Josa(n, "을", "를")} 다그쳤다고 한다. 장교는 이쪽의 성의를 보고 싶어 한다.", new EventChoice { Text = "예물로 성의를 보인다", E = new Effects { ["funds"] = -20, [to] = 5 } }, new EventChoice { Text = "한동안 조용히 지내겠다고 약속한다", E = new Effects { ["morale"] = -3, ["heat"] = -6, [to] = 3 } }, new EventChoice { Text = "우리 일에 간섭하지 말라고 한다", E = new Effects { ["morale"] = 3, [to] = -9 } });
            }
            return R.Any(E);
        }

        /// <summary>왕래가 끊기면 사이는 천천히 식는다. 한 번 맺은 협력은 저절로 깨지지 않는다.</summary>
        void CoolDown() { if (HasFaction && G.Turn % 12 == 0) foreach (var f in Data.KoreanFactions) if (f != G.FactionId && Alive(f) && Rel(f) > 50 && PactLeft(f) == 0) RelUp(f, -1); }

        // ── 무소속의 외무: 단체와 단체를 잇는 연락원 ──
        /// <summary>품에 지닌 편지를 받을 단체. 없거나 사라졌으면 빈 글자</summary>
        public string LetterTo { get { var f = G.Letter == "" ? "" : Root(G.Letter); return f != "" && Alive(f) && f != G.FactionId ? SeatOf(f) == "" ? "" : f : ""; } }
        int CourierPay(string l) => 6 + Hops(G.Location, l) * 3;
        List<string> CourierRoads() => Data.KoreanFactions.Where(f => f != G.FactionId && Alive(f) && !Data.Factions[f].Far && SeatOf(f) != "" && SeatOf(f) != G.Location).OrderBy(f => Hops(G.Location, SeatOf(f))).Take(4).ToList();

        async Task<bool> Courier()
        {
            var to = LetterTo; var s = Take();
            if (to != "")
            {
                int pay = G.LetterPay; var from = G.LetterFrom; G.Letter = G.LetterFrom = ""; G.LetterPay = 0;
                Apply(new Effects { ["purse"] = pay, ["rep"] = 3 + pay / 8 }); Trust(Fac(to).Leader, 8); if (Data.Factions.ContainsKey(from)) Trust(Fac(from).Leader, 5);
                Done(s, $"{Fac(to).Name}에 편지를 전했다.", "good"); Fx("paper");
                await Tell("봉한 편지", $"{Today}, {G.Location}", "고개를 숙인다", "meeting", $"{Name(Fac(to).Leader)} {Josa(Fac(to).Title, "이", "가")} 봉투의 실을 끊었다. 다 읽고 나서야 고개를 들고 먼 길에 고생했다고 말했다.", "", Block.Rich(Up($"{Name(Fac(to).Leader)} 친밀도 +8")), SumBlock(s)); return true;
            }
            var L = CourierRoads(); var host = HostAt(G.Location); var ask = new ModalRequest { Title = "편지를 맡는다", Date = $"{G.Location}, {Fac(host).Name}", Art = "meeting", Text = "단체와 단체 사이의 일은 우편에 맡길 수 없다. 얼굴이 알려지지 않은 사람이 품에 넣고 걸어야 한다." };
            foreach (var f in L) ask.Choices.Add(new Choice($"{SeatOf(f)}의 {Fac(f).Name}", $"이동에 행동력 {Hops(G.Location, SeatOf(f))}. 전하면: {Up($"소지금 +{CourierPay(SeatOf(f))}")}{Up($"명성 +{3 + CourierPay(SeatOf(f)) / 8}")}{Up("두 단체 대표와 친밀도")}")); ask.Choices.Add(Choice.Close("그만둔다"));
            int n = await View.Ask(ask); if (n >= L.Count) return false;
            G.Letter = L[n]; G.LetterFrom = host; G.LetterPay = CourierPay(SeatOf(L[n])); Note($"{Fac(L[n]).Name}에 전할 편지를 맡았다. {SeatOf(L[n])}까지 가야 한다.", "event"); View.Toast("편지를 품에 넣었다"); Fx("paper"); return true;
        }
    }
}
