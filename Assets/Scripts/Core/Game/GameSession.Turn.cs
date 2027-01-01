using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>턴의 흐름, 끝맺음, 곁에서 짚어 주는 말</summary>
    public sealed partial class GameSession
    {
        public async Task EndTurn()
        {
            if (Busy || G.Over) return;
            Busy = true; var reports = new List<TaskReport>(); var news = new List<string>();
            Gather(); DropWork(news); Work(reports);
            var trade = RunBusinesses(); Haul(news); bool caught = G.Heat >= 100; int up = Upkeep(), income = PlaceIncome(); Settlement(news);
            foreach (var c in G.Chiefs) { AddBase(c.Key, 3 + Round(Man(c.Value).Stats[3] / 22.0)); Merit(c.Value, 3); }
            if (G.Turn % 3 == 0) foreach (var l in G.Worn.Keys.ToList()) if (G.Worn[l] > 0) G.Worn[l]--;
            foreach (var i in Mine()) TickPerson(i, news); FreeExiles();
            foreach (var m in G.Men.Values) if (m.Status == Status.Npc && m.Hurt > 0) m.Hurt--;
            news.AddRange(await World()); if (await Settled()) return;

            if (!Quiet && (reports.Count > 0 || trade.Count > 0 || caught || news.Count > (Lord ? 0 : 1)))
            {
                View.Render(); Fx(reports.Any(r => r.BadText != null) ? "bad" : "good"); var led = new List<(string, string)>();
                if (trade.Count > 0) led.Add(("사업", string.Join("\n", trade)));
                if (Lord) led.Add(("살림", $"고을 수입과 성금 {Up("+" + income)}유지비 {Dn("-" + up)}"));
                if (news.Count > 0) led.Add(("소식", string.Join("\n", news)));
                await Tell("보고", Today, "확인했다", null, "", "wide", reports.Count > 0 ? new Block { Kind = Block.Type.Report, Reports = reports } : null, led.Count > 0 ? Block.Ledger(led) : null);
            }
            if (reports.Any(r => r.Mole) && Bound == "") await MoleEvent();
            if (await Settled()) return;
            if (G.Turn >= Data.Balance.Turns) { await LastTurn(); return; }
            if (G.Turn == FirstYearEnd) { await FirstYearOver(); if (await Settled()) return; }

            G.Turn++; G.Ap = Data.Balance.ActionPoints - (G.Tired ? 1 : 0) - (Tied ? TieAp : 0); G.Tired = false; G.Used.Clear(); if (InJail && G.Jail > 1) G.Ap = 0;
            if (!Quiet) { View.Music("camp"); View.Render(); await View.TurnCard(); }
            await MapEvents(); if (await Settled()) return;
            if (InJail && --G.Jail == 0) await Release();
            if (Bound == "") { await Posters(); Hunt(); View.Render(); await Intercept(); if (await Settled()) return; await Informer(); } // 숨어 지내는 동안에는 추격대가 찾지 못한다
            CloseErrand();
            if (G.Regroup)
            {
                G.Regroup = false;
                await View.Ask(new ModalRequest { Title = "잿더미에서 다시", Date = Today, Art = "night", Text = "깃발은 찢어졌고 명부의 절반에 줄이 그어졌다. 새벽이 되자 흩어졌던 사람들이 하나둘 산막으로 돌아왔다.\n다음에 또 무너지면 그때는 정말 끝이다.", Choices = { new Choice("다시 시작한다", (G.Budding ? "" : "대원 70명 이상, ") + "사기 28 이상으로 추스른다. 추격이 끊긴다") } });
            }
            if (Data.Events.Story.TryGetValue(G.Turn, out var st)) await Story(st, G.Turn); else if (Bound == "" && !Data.Reforms.ContainsKey(G.Turn) && Calling() is string call && call != "") await ErrandEvent(call); else if (Bound == "" && !Data.Reforms.ContainsKey(G.Turn) && R.Next() < (G.Turn <= FirstYearEnd ? .62 : .25)) await SmallEvent();
            if (await Settled()) return;
            if (Data.Reforms.ContainsKey(G.Turn)) G.LateReforms.Add(G.Turn);
            while (Bound == "" && G.LateReforms.Count > 0) { int n = G.LateReforms[0]; G.LateReforms.RemoveAt(0); await Reform(Data.Reforms[n], n < G.Turn); }
            if (await Settled()) return;
            if (G.Turn % CouncilEvery == 1 && Bound == "") await Council();
            if (await Settled()) return;
            Busy = false; View.Music("camp"); View.Save(); View.Render();
        }

        /// <summary>맡은 일이 한 턴씩 나아가고, 끝난 일은 결과를 낸다.</summary>
        void Work(List<TaskReport> reports)
        {
            foreach (var x in G.Tasks) x.Left--;
            var done = G.Tasks.Where(x => x.Left <= 0).ToList(); G.Tasks.RemoveAll(x => x.Left <= 0);
            foreach (var x in done) { using var here = At(x.Location); var s = Take(); var r = Settle(x); if (r == null) continue; reports.Add(r); if (!Lord && r.Ok && !ByHero(x)) Merit(G_Hero, 4); Close(r, s, x.Cost); }
        }

        /// <summary>살림을 셈한다.</summary>
        void Settlement(List<string> news)
        {
            bool exposed = G.Heat >= 100; Snap s;
            void Tidings(string t) { news.Add($"{t} {Sum(s)}"); Done(s, t, "bad"); }
            if (Lord)
            {
                if (Perk("imsi")) Apply(new Effects { ["rep"] = 1 }, true); Note($"유지비 {Upkeep()} 지출, 고을 수입과 성금 {PlaceIncome()}."); bool hungry = false; var keys = StoreKeys();
                foreach (var key in keys) using (At(key)) Keep(key, keys.Count > 1 ? key + ": " : "", ref hungry, news);
                if (exposed) { s = Take(); Apply(new Effects { ["members"] = -4, ["heat"] = -35, ["morale"] = -6 }); Tidings("은신처가 드러나 대원들이 붙잡혔다."); }
            }
            else if (HasFaction)
            {
                int w = Posts[Me.Rank].Pay; if (!InJail) { Apply(new Effects { ["purse"] = w }, true); news.Add($"급료 {Up("+" + w)}"); }
                if (exposed) { s = Take(); Apply(new Effects { ["heat"] = -35, ["tired"] = 1 }); Tidings("은신처가 드러나 간신히 몸만 빠져나왔다."); }
            }
            else { Apply(new Effects { ["purse"] = -2 }, true); if (exposed) { s = Take(); Apply(new Effects { ["heat"] = -35, ["tired"] = 1 }); Tidings("은신처가 드러나 간신히 몸만 빠져나왔다."); } }
        }

        /// <summary>1921년부터의 긴 싸움. 턴이 많으므로 저절로 닳는 것은 천천히 닳는다.</summary>
        bool LongWar => G.Turn > FirstYearEnd;
        /// <summary>불만과 피로가 쌓이는 턴인가. 첫해에는 턴마다, 그 뒤로는 석 턴마다</summary>
        bool Weary => !LongWar || G.Turn % 3 == 0;

        /// <summary>먼 감옥으로 이송된 동지도 긴 세월에는 형기를 마치고 고향 가까이 돌아와 숨어 지낸다.</summary>
        void FreeExiles()
        {
            if (!LongWar) return;
            foreach (var x in G.Men.Where(x => x.Value.Status == Status.Gone && x.Key != "pi").ToList())
                if (R.Int(72) == 0) { var m = x.Value; m.Status = Status.Hidden; m.Faction = m.Post = ""; m.Task = m.Hurt = m.Jail = 0; m.Trust = Math.Max(m.Trust, 40); m.Location = Data.Places.ContainsKey(Def(x.Key).Location ?? "") ? Def(x.Key).Location : "길림"; }
        }

        /// <summary>동지 한 사람의 한 턴: 요양, 구금, 쉬는 동안의 불만, 이탈</summary>
        void TickPerson(string i, List<string> news)
        {
            var m = Man(i); var n = Josa(Name(i), "이", "가");
            if (m.Hurt > 0) m.Hurt = Math.Max(0, m.Hurt - (Clinic || Mine().Any(z => z != i && Has(z, "의술") && Man(z).Location == m.Location && Man(z).Jail == 0) ? 2 : 1));
            if (m.Jail > 0)
            {
                if (--m.Jail > 0) return;
                if (Def(i).Real) { if (OurSeat != "") m.Location = OurSeat; m.Hurt = 2; news.Add($"<b>{n} 감옥을 빠져나와 돌아왔다.</b>"); return; }
                m.Status = Status.Gone; news.Add($"<b>{n} 먼 감옥으로 이송되었다. 더는 손이 닿지 않는다.</b>"); foreach (var z in Mine()) Trust(z, -4);
                Note($"{Name(i)}, 이송되다.", "bad"); return;
            }
            if (!Lord) return;
            if (Idle(i)) { m.Idle++; if (m.Idle > 3 && Weary) Trust(i, -2); } else m.Idle = 0;
            if (CanRank(i) && Weary) Trust(i, -1);
            if (i == "pi" && m.Trust < 60) { Apply(new Effects { ["heat"] = 4 }, true); if (G.Turn % 2 != 0) news.Add("우리의 움직임을 적이 먼저 아는 듯하다."); }
            if (m.Trust < 25 && !m.Sworn && R.Next() < .3)
            {
                Vacate(i); m.Status = Status.Found; m.Faction = ""; m.Will = -15; m.Task = 0;
                news.Add($"<b>{n} 편지 한 장을 남기고 떠났다.</b>"); Note($"{n} 조직을 떠났다.", "bad");
            }
        }

        Task MoleEvent()
        {
            void Out() { Vacate("pi"); Man("pi").Status = Status.Gone; }
            void Keep() => Trust("pi", 25);
            var heat = new Effects { ["heat"] = 5 };
            return RunEvent(new EventRequest
            {
                Title = "드러난 두 얼굴", Art = "town", Text = "밀정 색출 끝에 피준범의 품에서 경무국으로 가는 암호문이 나왔다. 그는 변명하지 않는다.",
                Choices = Lord ? new List<EventChoice> { new EventChoice { Who = "pi", Text = "한 번 더 믿겠다고 말한다", Sub = Up("피준범 신뢰 +25") + "정보를 더는 흘리지 않을 수도 있다", Then = Keep }, new EventChoice { Text = "조직에서 내보낸다", E = new Effects { ["heat"] = -10, ["morale"] = 3 }, Then = Out } }
                    : new List<EventChoice> { new EventChoice { Text = "본 대로 지도부에 보고한다", E = new Effects { ["merit"] = 12 }, Then = Out }, new EventChoice { Who = "pi", Text = "못 본 척하고 따로 만난다", E = heat, Sub = Up("피준범 친밀도 +25") + Describe(heat), Then = Keep } },
            });
        }

        async Task SmallEvent()
        {
            if (R.Next() < .15 && EnvoyVisit() is EventRequest guest) { await RunEvent(guest); return; }
            var x = R.Next() < (Lord ? .55 : .75) ? Lord ? PeopleEvent() : LifeEvent() : null;
            if (x != null) { await RunEvent(x); return; }
            if (G.Turn > FirstYearEnd && G.SeenEvents.Count >= Data.Events.Random.Count) G.SeenEvents.Clear(); // 긴 세월에는 비슷한 일이 다시 온다
            var L = Enumerable.Range(0, Data.Events.Random.Count).Where(i => !G.SeenEvents.Contains(i)).ToList(); if (L.Count == 0 || !HasFaction) return;
            int n = R.Any(L); G.SeenEvents.Add(n); var ev = Data.Events.Random[n];
            await RunEvent(EventRequest.From(ev, Lord ? null : Data.Events.MemberRandom[n].Select(EventChoice.From)));
        }

        // ── 끝맺음 ──
        async Task LastTurn()
        {
            if (!Lord && G.Duty != null && G.Duty.Got >= G.Duty.Need) { Merit(G_Hero, G.Duty.Merit); G.DutiesDone++; }
            if (InJail) await Tell("열린 감옥 문", "1945년 8월 15일", "햇빛 속으로 걸어 나간다", "crowd", "간수들이 사라진 복도에 만세 소리가 밀려왔다. 끝내지 못한 일을 안고 있던 당신도 다른 이들과 함께 문을 나섰다.");
            await Conclude(Recognized ? "allies" : "none");
        }

        /// <summary>1920년을 마감하고 긴 싸움으로 넘어간다.</summary>
        async Task FirstYearOver()
        {
            if (HasFaction) await Story(Data.Events.Finale, FirstYearEnd);
            if (Quiet || G.Over) return;
            View.Music("camp");
            await Tell("긴 싸움의 시작", "1920년의 끝", "다음 해로 걸어간다", "river", "한 해가 저물었다. 나라는 아직 돌아오지 않았고, 이제부터는 긴 싸움이다. 언제 끝날지, 끝이 있기는 한지 아무도 모른다.\n그래도 걸을 수 있는 길은 셋이 있다. 어디까지 왔는지는 위의 ‘정세’에서 볼 수 있다.", "wide",
                Block.Ledger(Paths().Select(p => (p.Name, p.Closed != "" ? $"{p.Hint} <color={Muted}>{p.Closed}.</color>" : p.Hint)).ToList()));
        }

        /// <summary>한 창고의 한 턴: 들어오고 나가는 돈, 끼니, 사기</summary>
        void Keep(string key, string at, ref bool hungry, List<string> news)
        {
            Snap s; void Tidings(string t) { news.Add($"{at}{t} {Sum(s)}"); Done(s, at + t, "bad"); } int up = Upkeep(key); bool post = key != OurSeat && key != G.Location; // 대표가 없는 고을
            Apply(new Effects { ["funds"] = PlaceIncome(key) - up }); s = Take(); int faith = hungry ? 0 : 1; // 믿음은 여러 고을이 굶어도 한 번만 떨어진다
            if (G.Funds == 0 && up > 0 && !LongWar) { Apply(new Effects { ["morale"] = -7, ["trustAll"] = -5 * faith }); hungry = true; Tidings("군자금이 바닥나 끼니를 걸렀다. 동지들의 믿음이 흔들린다."); }
            else if (G.Funds == 0 && up > 0) { int was = G.Members; Apply(new Effects { ["morale"] = -2, ["trustAll"] = -faith, ["members"] = G.Members > 8 ? -Math.Max(1, G.Members / 20) : 0 }); hungry = true; Tidings(G.Members < was ? "군자금이 바닥나 대원 몇이 고향으로 돌아갔다." : "군자금이 바닥나 끼니를 걸렀다."); }
            if (post && (G.Members == 0 || G.Morale <= 40)) return; // 떨어져 지키는 부대의 사기는 세월만으로 40 아래로 내려가지 않는다
            Apply(new Effects { ["morale"] = LongWar ? (G.Heat >= 70 ? -2 : 0) - (Weary && G.Morale > 40 ? 1 : 0) - (G.Morale > 75 ? 3 : 0) : G.Heat >= 70 ? -5 : (G.Turn < 7 ? -2 : -3) - (G.Morale > 75 ? 3 : 0) }, true);
        }

        /// <summary>사기가 0이 된 고을의 부대는 흩어진다. 다른 고을에 버틸 병력이 있으면 단체는 무너지지 않는다.</summary>
        void Scatter()
        {
            foreach (var k in StoreKeys())
            {
                var x = G.StoreAt(k); if (x.Morale > 0 || StoreKeys().Where(z => z != k && G.StoreAt(z).Morale > 0).Sum(z => G.StoreAt(z).Members) <= 3) continue;
                if (x.Members > 0) { var t = $"{k}의 사기가 바닥나 대원 {x.Members * 10}명이 흩어졌다."; Note(t, "bad"); View.Toast(t); }
                x.Members = 0; x.Rest();
            }
        }

        /// <summary>단체가 무너졌는지 본다. 두 번째로 무너지면 무소속으로 돌아가 이야기를 이어 간다.</summary>
        void Check()
        {
            if (G.Budding && Troops >= 8) G.Budding = false; // 막 세운 단체는 병력이 없어도 무너지지 않는다
            if (G.Over || !Lord) return; Scatter(); var main = StoreOf(OurSeat);
            if (StoreKeys().All(k => G.StoreAt(k).Morale > 0) && (Troops > 3 || G.Budding)) return;
            if (!G.SecondChance && G.Difficulty != "hard")
            {
                G.SecondChance = true; if (!G.Budding && Troops < 7) main.Members += 7 - Troops; foreach (var k in StoreKeys()) G.StoreAt(k).Morale = Math.Max(G.StoreAt(k).Morale, 28); G.Heat = Math.Min(G.Heat, 25); G.Hunters.Clear();
                Note("<b>부대가 무너졌으나 살아남은 이들이 다시 모였다.</b> 두 번째 기회는 없다.", "bad"); G.Regroup = true; return;
            }
            Note($"<b>{Josa(Fac(G.FactionId).Name, "이", "가")} 무너졌다.</b> 무소속으로 돌아가 다시 길을 찾는다.", "bad");
            Disband(); G.Regroup = false; G.Scattered = true; G.Heat = Math.Min(G.Heat, 25); G.Hunters.Clear();
        }

        public int Loyal() => Mine().Count(i => Man(i).Trust >= 70);
        public int Friends() => G.Men.Values.Count(m => Around(m) && m.Trust >= 60);
        bool ByLeader => Lord && !G.Crowned; // 대원에서 총사령이 된 사람은 끝까지 자기 길의 기준으로 잰다

        public List<(string name, int now, int goal)> Goals() => ByLeader
            ? new List<(string, int, int)> { ("작전 승리", G.Victories, 80), ("통합한 단체", MergedCount, 3), ("명성", G.Rep, 1500), ("신뢰 70 동지", Loyal(), 12) }
            : !HasFaction ? new List<(string, int, int)> { ("거사 성공", G.Strikes.Count, 7), ("명성", G.Rep, 900), ("친한 동지", Friends(), 10) }
            : new List<(string, int, int)> { ("공적", Me.Merit, 9000), (G.Crowned ? "임무와 승리" : "임무 완수", G.DutiesDone + (G.Crowned ? G.Victories : 0), 20), ("명성", G.Rep, 900), ("친한 동지", Friends(), 10) };

        public string Grade()
        {
            int g = Goals().Count(x => x.now >= x.goal), r = Me.Rank;
            if (ByLeader) return g == 4 ? "S" : G.Victories >= 45 && AlliedCount >= 4 && G.Rep >= 750 && Loyal() >= 6 ? "A" : G.Victories >= 12 && G.Rep >= 200 ? "B" : "C";
            int n = G.Strikes.Count; // 단체의 신분이 없어도 의거로 이름을 남긴다
            return (r >= 5 && g >= 3) || n >= 7 ? "S" : (r >= 5 && g >= 1) || n >= 4 ? "A" : r >= 3 || n >= 1 ? "B" : "C";
        }

        public int Score() => Round(G.Victories * 18 + G.Rep + (Lord ? AlliedCount * 14 + Loyal() * 10 + Mine().Count * 5 + Troops + (OurSeat != "" ? 10 : 0) + G.Taken.Count * 10 : Me.Merit * .6 + G.DutiesDone * 15 + Friends() * 6) + G.Strikes.Count * 40);

        List<(string, string)> TallyStats()
        {
            var t = new List<(string, string)> { ("작전 승리", G.Victories.ToString()) };
            if (Lord) t.AddRange(new[] { ("동지", Mine().Count.ToString()), ("대원", (Troops * 10).ToString()), ("세력권에 넣은 고을", G.Taken.Count.ToString()), ("협력·통합", AlliedCount.ToString()) });
            else t.AddRange(new[] { ("신분", HasFaction ? Posts[Me.Rank].Name : "무소속"), ("공적", HasFaction ? Me.Merit.ToString() : ""), ("임무 완수", HasFaction || G.DutiesDone > 0 ? G.DutiesDone.ToString() : ""), ("친한 동지", Friends().ToString()) }.Where(x => x.Item2 != ""));
            if (G.Strikes.Count > 0) t.Add(("의거", G.Strikes.Count.ToString()));
            t.Add(("연합국 지지", string.Join(" · ", Finale.Allies.Keys.Select(c => $"{SupportOf(c)}%")))); t.Add(("명성", G.Rep.ToString())); t.Add(("점수", Score().ToString()));
            return t;
        }

        // ── 길잡이 ──
        /// <summary>곁에서 돕는 사람이 지금 할 일을 짚어 준다.</summary>
        public (string who, string text) Advice()
        {
            int nb = NextBig(), left = nb > 0 ? nb - G.Turn : 99; var who = G_Hero;
            if (Lord)
            {
                who = AtHand().OrderByDescending(i => Man(i).Stats[2]).FirstOrDefault() ?? G_Hero;
                var k = Data.KoreanFactions.FirstOrDefault(f => f != G.FactionId && Alive(f) && Rel(f) >= 75); var weak = Lands().FirstOrDefault(l => !Safe(l) && Pl(l).Adjacent.Any(Risky) && GuardAt(l) < 8);
                return (who, G.Morale < 30 ? "사기가 바닥에 가깝습니다. 0이 되면 모두 흩어집니다. 식사 모임과 고을 정비로 추슬러야 합니다."
                    : G.Budding ? NoRecruit(G.Location) != "" ? $"{NoRecruit(G.Location)}고 합니다. 다른 고을로 옮겨 모집하십시오." : "아직 병력이 없습니다. 군무에서 대원 모집부터 하십시오. 80명이 모이면 단체의 틀이 섭니다."
                    : Troops < 8 ? "대원이 너무 적습니다. 군무에서 대원 모집을 하십시오. 조계와 일본군 세력권에서는 모집할 수 없습니다."
                    : Jailed().Count > 0 ? $"{Josa(Name(Jailed()[0]), "이", "가")} 붙잡혀 있습니다. 구출이나 석방 공작을 서두르십시오."
                    : StoreKeys().FirstOrDefault(k => G.StoreAt(k).Funds + NetOf(k) < 0) is string poor ? poor == StoreKey(G.Location) ? "다음 턴 유지비도 모자랍니다. 재무에서 돈을 마련해야 합니다." : $"{poor}의 군자금이 다음 턴이면 바닥납니다. 내무의 수송으로 돈을 보내십시오."
                    : G.Turn < 3 ? "부서를 고르면 할 일이 보입니다. 직접 나서면 행동력을 쓰고, 내무에서 동지를 파견하면 쓰지 않습니다."
                    : OurSeat == "" ? NextSeat() is string open ? $"아직 세력권이 없습니다. {Ro(open)} 가서 내무의 세력권 편입을 고르는 것이 어떻겠습니까. 창고와 책임자를 둘 수 있습니다." : LongRoad()
                    : k != null ? $"{Josa(Fac(k).Short, "이", "가")} 우리를 깊이 믿습니다. {SeatOf(k)}에서 통합을 제의할 때입니다."
                    : G.Heat >= ChaseAt && !Covered ? "경계도가 높습니다. 군무에서 잠행하거나, 동지에게 흔적 지우기를 맡기십시오."
                    : left <= 2 && left > 0 ? $"일본군이 크게 움직인다는 소문이 돕니다. 지금 손이 빈 동지는 {Ready(G.Location, true).Count}명입니다. 임무를 줄이십시오."
                    : weak != null ? $"적과 맞닿은 {weak}에 지킬 병력이 모자랍니다. 그곳에서 대원을 모집하거나 내무의 수송으로 병력을 보내십시오."
                    : AlliedCount < 3 ? "외무에서 다른 단체에 서신을 보내거나 찾아가 교섭하십시오. 관계가 50이면 싸울 때 돕고, 75면 하나가 될 수 있습니다." : LongRoad());
            }
            if (InJail) return (who, $"벽을 두드리며 하루를 센다. {G.Jail}턴이 지나면 나갈 수 있다. 턴을 마치며 견디자.");
            if (InOp) return (who, OpNext().Hint);
            if (HasFaction)
            {
                who = G.Men.TryGetValue(Leader, out var lm) && lm.Status != Status.Dead ? Leader : G_Hero; var d = G.Duty;
                return (who, left <= 1 && left > 0 ? Data.Line(who, "soon") : d == null ? Data.Line(who, "stay", TurnsToCouncil) : d.Got < d.Need ? Data.DutyWords(who, d.Kind)[1] : Data.Line(who, "more", TurnsToCouncil));
            }
            return (who, HostAt(G.Location) != "" ? $"여기에 {Fac(HostAt(G.Location)).Name}의 대표가 머물고 있군. 내무에 들러 가입하겠다고 말해 볼까." : CanAct("raise") ? "함께할 사람도 돈도 모였다. 이제 내무에서 단체를 세울 수 있겠어." : "어느 단체의 대표를 찾아가 볼까. 아니면 아래의 조건을 갖추어 직접 단체를 세워도 좋겠지.");
        }

        /// <summary>세력권에 넣고 대원을 모집할 수 있는 가장 가까운 고을</summary>
        string NextSeat() => Where.Where(l => Vacant(l) && NoRecruit(l) == "").OrderBy(l => Hops(G.Location, l)).FirstOrDefault();

        /// <summary>단체가 자리를 잡은 뒤, 세 갈래 길 가운데 가까운 것을 짚는다.</summary>
        string LongRoad()
        {
            if (United) return $"모든 깃발이 한자리에 모였습니다. {Finale.City}으로 갈 때입니다. 양주나 수원, 인천으로 숨어들면 공격할 수 있습니다.";
            var low = Finale.Allies.Keys.OrderBy(SupportOf).First(); var lone = Comrades.Where(f => !Allied(f)).Select(f => Fac(Root(f)).Short).Distinct().ToList();
            if (Joined >= 5) return $"손잡은 세력이 {Joined}/{JoinedTop}입니다. {string.Join(", ", lone)}까지 함께하면 {Finale.City}으로 올 일본군의 증원이 더 줄어듭니다. 병력이 넉넉하면 {Josa(Finale.City, "을", "를")} 노려 볼 만합니다.";
            return SupportOf(low) < Cap.Cap ? $"{Finale.Allies[low].Name}의 지지가 아직 낮습니다. {(low == "us" ? "워싱턴이나 상하이" : "하얼빈이나 중국의 도시")}에 사람을 보내 교섭하십시오." : "사람이 넉넉합니다. 육로로 이어진 일본군 거점을 노려 볼 만합니다.";
        }

        static readonly Dictionary<string, string> DutySpot = new Dictionary<string, string> { ["funds"] = "money", ["members"] = "admin", ["hire"] = "admin", ["drill"] = "state", ["intel"] = "state", ["arms"] = "state", ["win"] = "state", ["sweep"] = "state", ["rep"] = "foreign", ["dip"] = "foreign", ["ally"] = "foreign", ["strike"] = "state", ["teach"] = "admin" };

        /// <summary>맡은 임무를 할 수 있는 가장 가까운 고을과 시설. 없으면 null</summary>
        public (string loc, string spot)? DutyPlace(string k)
        {
            if (DutyCommands.TryGetValue(k, out var ways) && ways.All(Sent)) return null; // 동지가 이미 나가 있으면 기다린다
            if (Bound != "") return null;
            if (k == "strike") return OurSeat != "" ? (OurSeat, "state") : ((string, string)?)null;
            bool Ok(string l) => k == "win" ? MissionAt(l)?.Wait == 0 : k == "hire" ? G.Men.Values.Any(m => (m.Status == Status.Found || m.Status == Status.Hidden) && m.Location == l) : k == "dip" ? TalksAt(l).Count > 0 : DutyCommands[k].Any(t => WhyNot(t, l, true) == "");
            var at = Where.Where(Ok).OrderBy(l => Hops(G.Location, l)).ThenBy(Risky).FirstOrDefault(); if (at == null) return null;
            return (at, k == "hire" && FoundAt(at).Count > 0 ? "home" : DutySpot[k]);
        }
    }
}
