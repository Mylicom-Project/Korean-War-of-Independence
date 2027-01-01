using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>천하의 움직임: 토벌대, 다른 세력, 일본군의 공세</summary>
    public sealed partial class GameSession
    {
        /// <summary>추격대는 조계로 들어가지 못한다.</summary>
        string Step(string from, string to)
        {
            var q = new Queue<List<string>>(); q.Enqueue(new List<string> { from }); var seen = new HashSet<string> { from };
            while (q.Count > 0)
            {
                var p = q.Dequeue(); var l = p[p.Count - 1];
                if (l == to) return p.Count > 1 ? p[1] : from;
                foreach (var n in Pl(l).Adjacent) if (!seen.Contains(n) && !Safe(n)) { seen.Add(n); q.Enqueue(new List<string>(p) { n }); }
            }
            return from;
        }

        void Hunt()
        {
            if (G.Heat < 20 && G.Hunters.Count > 0) { G.Hunters.RemoveAt(G.Hunters.Count - 1); Note("추격대가 자취를 놓치고 물러갔다.", "good"); }
            if (Safe(G.Location) || Shielded(G.Location)) { if (G.Hunters.Count > 0) { G.Hunters.RemoveAt(0); Note($"추격대가 {G.Location}에는 들어오지 못하고 돌아갔다.", "good"); } return; }
            G.Hunters = G.Hunters.Select(h => Step(h, G.Location)).ToList();
            if (Covered || G.Hunters.Count >= ChaseMax) return; // 자취를 감춘 동안에는 새 추격대가 나서지 않는다
            CallHunters();
            Note($"경계도가 {ChaseAt}을 넘어 토벌대가 추격을 시작했다.", "bad"); View.Toast("토벌대가 추격을 시작했다"); Fx("whistle");
        }

        async Task Intercept()
        {
            int k = G.Hunters.IndexOf(G.Location); if (k < 0) return;
            var cost = Lord ? new Effects { ["members"] = -3, ["morale"] = -6 } : new Effects { ["purse"] = -15, ["tired"] = 1 };
            var bribe = new Effects { ["purse"] = -(int)Math.Ceiling(G.Purse * .4), ["heat"] = -6 };
            int p = Clamp(Round(40 + G.Intel * 4 + G.Base[G.Location] * .2 + (G.Chiefs.ContainsKey(G.Location) ? 10 : 0) - G.Heat * .2) + Aid(G.Location) * 2 - FameLevel * 2, 10, 90);
            bool lead = Lord || Me.Rank > 1, fight = Lord || (HasFaction && G.Members > 3 && (Me.Rank > 1 || MineAt(G.Location)));
            View.Music("battle");
            var req = new ModalRequest { Title = "토벌대가 들이닥쳤다", Date = G.Location, Art = Season == "winter" ? "march" : "forest", Text = "개 짖는 소리가 골짜기를 타고 올라온다. 발자국을 들켰다. 결정할 시간이 많지 않다." };
            if (fight) req.Choices.Add(new Choice(lead ? "부대를 이끌고 맞선다" : "동료들과 함께 막아선다", $"이기면: {Describe(new Effects { ["heat"] = -20, ["rep"] = 5, ["funds"] = 20 })}{Up("한동안 추격이 끊김")}", G.Members < 4));
            req.Choices.Add(new Choice($"어둠을 타고 빠져나간다 ({p}%)", $"실패하면: {Describe(cost)} 정보가 많을수록 유리하다"));
            if (!Lord) req.Choices.Add(new Choice("돈주머니를 던져 주의를 돌린다", G.Purse < 10 ? "소지금 10이 필요하다" : Describe(bribe), G.Purse < 10));
            int act = await View.Ask(req) + (fight ? 0 : 1);
            var s = Take();
            if (act == 2) { Apply(bribe); G.Hunters.RemoveAt(k); Done(s, "돈주머니를 던져 주의를 돌리고 숨었다.", "", "돈으로 주의를 돌렸다"); }
            else if (act == 0)
            {
                int seed = R.Int(1000000);
                var r = await Fight(new BattleDef
                {
                    Id = "h", Name = "추격대와의 교전", Date = $"{Today}, {G.Location}", Desc = "토벌대의 선두를 꺾어야 추격을 떨칠 수 있다.", Story = true, Seed = seed, Season = Season, Time = "dusk", Music = "battle", Turns = 12,
                    Foes = PlaceFoes(new[] { "inf", "inf", "cav" }.Concat(new[] { "inf", "jmg", "off", "cav" }.Take(Pace / 7)), seed), Reward = new Effects { ["heat"] = -20, ["rep"] = 5, ["funds"] = 20, ["morale"] = 5 },
                });
                s = Take(); G.Hunters.RemoveAt(k); if (r.Win) TakeCover(WinCover); else Apply(new Effects { ["heat"] = -10 }, true); // 선두를 꺾으면 한동안 뒤를 밟지 못한다
                Done(s, r.Win ? "추격대를 꺾었다." : "추격대에게 밀려 흩어져 숨었다.", r.Win ? "good" : "bad", r.Win ? "추격대를 꺾었다" : "흩어져 숨었다");
            }
            else
            {
                bool away = R.Next() * 100 < p; G.Hunters.RemoveAt(k);
                if (away) { Apply(new Effects { ["heat"] = -8, ["intel"] = -1 }); Done(s, "토벌대를 따돌렸다.", "good", "무사히 빠져나왔다"); }
                else { var t = Lord ? "빠져나오다 대원을 잃었다" : "빠져나오다 다치고 돈을 잃었다"; Apply(cost); Done(s, t + ".", "bad", t); Fx("bad"); }
            }
            View.Music("camp");
        }

        // ── 고을을 지키는 일 ──
        /// <param name="f">그곳에 머무는 단체. 우리 세력권의 고을이면 빈 글자</param>
        double Guard(string l, string f)
        {
            var who = f != "" ? f : G.FactionId;
            double heads = G.Men.Values.Where(m => (m.Status == Status.In || m.Status == Status.Npc) && m.Location == l && m.Faction == who && m.Jail == 0 && m.Hurt == 0).Select(m => m.Stats[0]).OrderByDescending(x => x).Take(3).Sum() / 26.0;
            return (f != "" ? GuardsOf(f) : GuardAt(l)) + G.Base[l] / 9.0 + heads + (who == G.FactionId ? G.Drill : 1);
        }

        /// <summary>일본군 한 부대가 단체가 머무는 곳이나 우리 세력권의 고을을 친다. 보고할 한 줄을 돌려준다.</summary>
        async Task<string> Assault(string l, string f)
        {
            using var here = At(f == "" || f == G.FactionId ? l : "");
            double pw = (G.Turn < 7 ? 9 : 12) + Pace * .55 + (Punitive ? 5 : 0) + (G.Difficulty == "hard" ? 5 : G.Difficulty == "easy" ? -5 : 0);
            bool ours = f == "" || f == G.FactionId, at = G.Location == l && ours, boss = May("gov"); bool? win = null;
            if (at && G.Members >= 4)
            {
                View.Music("battle"); var gain = new Effects { ["rep"] = 9, ["morale"] = 7, ["funds"] = 20 };
                var req = new ModalRequest { Title = $"{l}에 적이 온다", Date = Today, Art = "march", Text = $"일본군이 {l}의 우리 단체를 노리고 들어온다. 대원들이 참호에 들어갔다." };
                if (!boss) req.Blocks.Add(Ord($"{Name(Leader)} {Fac(G.FactionId).Title}의 명이다. 모두 제자리를 지킨다."));
                req.Choices.Add(new Choice(boss ? "앞에서 막는다" : "명을 따라 참호에 들어간다", Describe(gain), style: "go"));
                req.Choices.Add(new Choice(boss ? "부하들에게 맡긴다" : "탄약과 부상자를 나른다", $"막아 낼 가망 {Round(Guard(l, f) / (Guard(l, f) + pw) * 100)}%"));
                if (await View.Ask(req) == 0)
                {
                    int seed = R.Int(1000000);
                    var r = await Fight(new BattleDef
                    {
                        Id = "d", Limit = 34, Name = $"{l} 방어", Desc = $"{l}의 어귀에서 적을 꺾는다.", Story = true, Seed = seed, Season = Season, Time = "dawn", Music = "battle", Turns = 12, Allies = 2,
                        Foes = PlaceFoes(new[] { "inf", "inf", "cav", "inf" }.Concat(Reserve.Skip(1).Take(Pace / 6)), seed), Reward = gain, Date = $"{Today}, {l}", After = $"적이 물러났다. {l} 사람들이 밥을 지어 참호로 날랐다.",
                    });
                    win = r.Win;
                }
            }
            var s = Take(); bool fought = win != null; // 직접 싸웠으면 병력 손실은 전투에서 이미 셈했다
            if (win == null) { win = R.Next() < Guard(l, f) / (Guard(l, f) + pw); if (at && !boss) Merit(G_Hero, 5); }
            if (win.Value)
            {
                if (!ours) G.Guards[f] = Math.Min(GuardsOf(f), Math.Max(3, GuardsOf(f) - 1 - R.Int(3))); else if (!fought) G.Members = Math.Min(G.Members, Math.Max(4, G.Members - 1 - R.Int(2)));
                if (!ours) return ""; AddBase(l, -4);
                var held = $"<b>{l}</b>에 들어온 일본군을 물리쳤다."; Done(s, held, "good"); return $"{held} {Sum(s)}";
            }
            var name = f != "" ? Fac(f).Short : "";
            if (!ours) // 다른 독립군 단체는 피해를 입어도 자리를 잃지 않는다. 유저가 끝까지 만날 수 있어야 한다
            {
                G.Guards[f] = Math.Max(3, GuardsOf(f) - 3); AddBase(l, -6); var hurt = $"일본군이 {l}에 머무는 {Josa(name, "을", "를")} 습격했다. {Josa(name, "은", "는")} 피해를 입고도 자리를 지켰다."; Note(hurt, "bad"); return hurt;
            }
            bool land = SideOf(l) != "C" && OrgsAt(l).Count == 0; // 군벌이 다스리거나 다른 단체가 머무는 고을은 넘어가지 않고 우리만 쫓겨난다
            if (land) Overrun(l, "joseon", 12); else { Lose(l); if (f != "") Evict(f); else G.Base[l] = Round(G.Base[l] * .55); }
            var t = (land ? $"<b>{Josa(l, "이", "가")} 일본군에게 넘어갔다.</b>" : f == "" ? $"<b>일본군이 {l}에서 우리를 몰아냈다.</b>" : $"<b>일본군이 {l}에서 {Josa(name, "을", "를")} 몰아냈다.</b>") + (f != "" ? $" {Josa(name, "은", "는")} {Ro(SeatOf(f))} 물러났다." : "");
            Apply(new Effects { ["morale"] = -9, ["rep"] = fought ? -3 : -BattleFail(9, false) }, true); Done(s, t, "bad"); return $"{t} {Sum(s)}";
        }

        async Task<List<string>> World()
        {
            var lines = new List<string>();
            foreach (var f in Data.KoreanFactions)
            {
                if ((f == G.FactionId && Lord) || !Alive(f)) continue;
                var r = Res(f);
                if (r.Members < 90 && R.Int(2) != 0) r.Members += 1 + (G.Turn > 7 && G.Turn < 14 ? 1 : 0);
                r.Funds = Math.Min(r.Funds + 6 + R.Int(8), Math.Max(r.Funds, 320));
                if (r.Drill < 5 && R.Int(9) == 0) r.Drill++;
                if (r.Arms < 4 && R.Int(11) == 0) r.Arms++;
                if (f == G.FactionId) r.Morale = Clamp(r.Morale + (r.Morale < 60 ? 2 : r.Morale > 70 ? -4 : -1), 5, 100);
                if (f != G.FactionId && GuardsOf(f) < Pl(HomeOf(f)).Garrison + 12 && R.Int(3) == 0) G.Guards[f] = GuardsOf(f) + 1; if (SeatOf(f) != "") AddBase(SeatOf(f), R.Int(2));
            }
            foreach (var l in G.Taken.Keys.Where(Risky).ToList()) Lose(l);

            bool Exposed(string l) => l != "" && !Safe(l) && Pl(l).Adjacent.Any(Risky);
            var front = Data.KoreanFactions.Append("me").Where(f => !(Lord && f == G.FactionId) && (f == G.FactionId || Alive(f)) && Exposed(SeatOf(f))).Select(f => (l: SeatOf(f), f)).ToList();
            front.AddRange(G.Taken.Keys.Where(l => Exposed(l) && front.All(z => z.l != l)).Select(l => (l, ""))); var hit = new HashSet<string>();
            int n = G.Turn < 4 ? 0 : Punitive && G.Turn < 19 ? 1 + R.Int(3) / 2 : R.Next() < (G.Turn <= FirstYearEnd ? .14 + G.Turn * .009 : G.Turn < TurnOf(1931, 9, true) ? .05 : .09) ? 1 : 0;
            while (n-- > 0 && front.Count > 0)
            {
                var w = front.Select(z => z.l).Select(l => hit.Contains(l) ? 0 : (1 + (Lord && l == OurSeat ? G.Heat / 60.0 : 0) + (G.Taken.ContainsKey(l) && Pl(l).Owner != "" && Data.Factions[Pl(l).Owner].Side == "J" ? 1.6 : 0) + (Punitive && Region(l) == "간도" ? 1.2 : 0)) * (Allied("gil") && Region(l) == "간도" ? .5 : 1) * (Allied("bong") && l == "관전" ? .5 : 1) * (SideOf(l) == "C" ? .5 : 1)).ToList();
                double r = R.Next() * w.Aggregate(0.0, (a, b) => a + b); int k = w.FindIndex(v => (r -= v) < 0); if (k < 0) break;
                var (t, whose) = front[k]; hit.Add(t); if (Risky(t) || (whose != "" && SeatOf(whose) != t)) continue;
                int safeUntil = MineAt(t) && Lord ? (t == "밀산" ? 14 : 0) : Data.Groups.HoldTo.TryGetValue(t, out var h) ? h : 0; // 역사에서 버틴 때까지는 지지 않는다
                if (G.Turn < safeUntil) continue;
                var s = await Assault(t, whose); if (s != "") lines.Add(s);
                if (G.Over) break;
            }
            if (LongWar && G.Turn < TurnOf(1931, 9, true))
            {
                foreach (var l in Where.Where(l => SideOf(l) == "J" && Pl(l).Owner == "" && !Fallen(l) && R.Int(8) == 0).ToList()) { G.Owner[l] = ""; G.Garrison[l] = 4; var t = $"일본군이 {l}에서 물러갔다."; Note(t, "good"); lines.Add(t); }
                foreach (var f in Data.KoreanFactions) // 쫓겨났던 단체가 처음의 고을로 돌아간다
                {
                    if ((f == G.FactionId && Lord) || f == "imsi" || !Alive(f) || SeatOf(f) == HomeOf(f) || Risky(HomeOf(f)) || R.Int(6) != 0) continue;
                    GoHome(f); var t = $"{Josa(Fac(f).Short, "이", "가")} {Ro(HomeOf(f))} 자리를 옮겼다."; Note(t, "event"); lines.Add(t);
                }
            }
            CoolDown();
            if (R.Int(3) == 0) foreach (var l in Where) if (SideOf(l) == "J" && G.Garrison[l] < Pl(l).Garrison + 6) G.Garrison[l]++;
            foreach (var f in new[] { "bong", "gil" }) if (Rel(f) != null && G.Turn % 3 == 0 && G.Turn < TurnOf(1920, 10)) RelUp(f, -1);
            return lines;
        }
    }
}
