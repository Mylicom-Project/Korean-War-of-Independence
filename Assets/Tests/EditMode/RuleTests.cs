using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using IndependenceWar.Core;
using NUnit.Framework;
using UnityEngine;

namespace IndependenceWar.Tests
{
    /// <summary>화면 없이 규칙만 돌려 본다.</summary>
    public sealed class RuleTests
    {
        static NewGameOptions Options(string mode, string faction, string city, string difficulty) => new NewGameOptions
        {
            Mode = mode, FactionId = faction, City = city, Difficulty = difficulty, FactionName = "의군단",
            Hero = new HeroSetup { Name = "시험", Stats = new[] { 67, 67, 67, 67, 67 } }
        };

        static GameSession Start(NewGameOptions o, int seed)
        {
            var data = GameAssets.LoadData(); var pick = new Rng(seed + 1); var view = new HeadlessView { Data = data };
            view.Decide = r => { var L = Enumerable.Range(0, r.Choices.Count).Where(i => !r.Choices[i].Off).ToList(); return pick.Any(L); };
            var s = new GameSession(data, view, seed); s.Create(o); s.Begin().GetAwaiter().GetResult(); return s;
        }

        /// <summary>직접 나선 뒤, 턴의 다른 일은 빼고 맡은 일만 끝까지 마친다.</summary>
        static List<TaskReport> Self(GameSession s, string k)
        {
            (s.IsAction(k) ? s.Act(k) : s.DoSelf(k)).GetAwaiter().GetResult(); var r = new List<TaskReport>();
            while (s.OnHand().Count > 0) typeof(GameSession).GetMethod("Work", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(s, new object[] { r });
            return r;
        }

        static void Play(GameSession s, Rng pick)
        {
            for (int turn = 0; turn < 700 && !s.G.Over; turn++)
            {
                for (int n = 0; n < 6 && !s.G.Over; n++)
                {
                    var acts = GameSession.SpotKeys.SelectMany(k => s.CommandsAt(k, s.G.Location)).Distinct().Where(k => k != "quit" && k != "orders" && k != "chief" && k != "duty" && (s.IsAction(k) ? s.CanAct(k) : s.SelfWhyNot(k) == "")).ToList();
                    if (acts.Count == 0) break;
                    var a = pick.Any(acts); (s.IsAction(a) ? s.Act(a) : s.DoSelf(a)).GetAwaiter().GetResult(); Assert.IsFalse(s.Busy, $"{a} 뒤에 명령이 끝나지 않았다");
                }
                if (!s.G.Over) s.EndTurn().GetAwaiter().GetResult();
            }
        }

        [TestCase("man", "gunjeong", "", "normal")]
        [TestCase("man", "imsi", "", "hard")]
        [TestCase("man", "", "", "easy")]
        [TestCase("lord", "", "안도", "normal")]
        [TestCase("lord", "", "훈춘", "hard")]
        public void 처음부터_끝까지_이어진다(string mode, string faction, string city, string difficulty)
        {
            for (int seed = 1; seed <= 3; seed++) { var s = Start(Options(mode, faction, city, difficulty), seed); Play(s, new Rng(seed + 9)); Assert.IsTrue(s.G.Over, $"씨앗 {seed}: {s.G.Turn}턴에 멈췄다"); }
        }

        /// <summary>결과 창에는 실제로 얻고 잃은 것이 적힌다.</summary>
        [Test]
        public void 의뢰의_결과에_소득과_손실이_적힌다()
        {
            bool won = false, lost = false;
            for (int seed = 1; seed < 60 && !(won && lost); seed++)
            {
                var s = Start(Options("man", "", "", "normal"), seed); s.G.Ap = 3; if (s.G.Over || !s.CanAct("quest")) continue;
                ((HeadlessView)s.View).Decide = r => 0; int purse = s.G.Purse, rep = s.G.Rep;
                var end = Self(s, "quest").Single(); bool ok = end.Ok;
                if (ok) { StringAssert.Contains($"소지금 +{s.G.Purse - purse}", end.Result); StringAssert.Contains($"명성 +{s.G.Rep - rep}", end.Result); won = true; } else { Assert.AreEqual(purse, s.G.Purse); lost = true; }
            }
            Assert.IsTrue(won && lost, "성공과 실패를 모두 보지 못했다");
        }

        [Test]
        public void 임무_보고의_수치가_실제_변화와_같다()
        {
            int seen = 0;
            for (int seed = 1; seed <= 30; seed++)
            {
                var s = Start(Options("man", "gunjeong", "", "normal"), seed); s.G.Ap = 3; if (s.SelfWhyNot("donate") != "") continue;
                int funds = s.G.Funds, heat = s.G.Heat, merit = s.Me.Merit; Self(s, "donate");
                var log = s.G.Log.First(l => l.Text.Contains(s.Data.Tasks["donate"].Name)).Text; seen++;
                void Same(string name, int v) { if (v != 0) StringAssert.Contains($"{name} {(v > 0 ? "+" : "")}{v}", log); }
                Same("군자금", s.G.Funds - funds); Same("경계도", s.G.Heat - heat); Same("공적", s.Me.Merit - merit);
            }
            Assert.Greater(seen, 5);
        }

        [Test]
        public void 성패를_알리는_창에는_언제나_소득과_손실이_있다()
        {
            int n = 0;
            for (int seed = 1; seed <= 4; seed++)
            {
                var s = Start(seed % 2 == 0 ? Options("man", "gunjeong", "", "normal") : Options("lord", "", "안도", "normal"), seed); var view = (HeadlessView)s.View; var old = view.Decide;
                view.Decide = r => { if (r.Title == "성공" || r.Title == "실패" || r.Title == "승리" || r.Title == "패배") { n++; Assert.IsTrue(r.Blocks.Any(b => b.Kind == Block.Type.Ledger && b.Pairs[0].label == "소득"), r.Date); } return old(r); };
                Play(s, new Rng(seed + 30)); Assert.IsFalse(s.G.Log.Any(l => l.Text.Contains("뜻대로 되")));
            }
            Assert.Greater(n, 10);
        }

        [Test]
        public void 저장한_판을_그대로_이어한다()
        {
            var s = Start(Options("lord", "", "안도", "normal"), 5); s.EndTurn().GetAwaiter().GetResult(); if (s.G.Over) Assert.Inconclusive();
            var json = s.Serialize(); var data = GameAssets.LoadData(); var t = new GameSession(data, new HeadlessView { Data = data }, 1);
            Assert.IsTrue(t.Restore(json)); Assert.AreEqual(json, t.Serialize()); Assert.AreEqual("시험", t.Name(GameSession.G_Hero)); Assert.IsFalse(t.Restore("망가진 글"));
        }

        [Test]
        public void 한_턴은_언제나_보름이다()
        {
            int last = GameAssets.LoadData().Balance.Turns; Assert.AreEqual("3월 전반", GameSession.WhenOf(1)); Assert.AreEqual("12월 후반", GameSession.WhenOf(GameSession.FirstYearEnd)); Assert.AreEqual("1921년 1월 전반", GameSession.WhenOf(GameSession.FirstYearEnd + 1)); Assert.AreEqual("1945년 8월 전반", GameSession.WhenOf(last));
            for (int t = 1; t <= last; t++) { int half = (GameSession.Year(t) - 1920) * 24 + (GameSession.Month(t) - 3) * 2 + (GameSession.DateOf(t).EndsWith("후반") ? 2 : 1); Assert.AreEqual(t, half); Assert.AreEqual(t, GameSession.TurnOf(GameSession.Year(t), GameSession.Month(t), t % 2 == 0)); }
        }

        [Test]
        public void 사건은_글에_적힌_해와_달에_온다()
        {
            var d = GameAssets.LoadData(); var date = new Regex("(19\\d\\d)년(?: (\\d+)월)?");
            foreach (var e in d.Events.Story.Where(e => e.Key > GameSession.FirstYearEnd)) { var m = date.Match(e.Value.Desc); if (!m.Success) continue; Assert.AreEqual(int.Parse(m.Groups[1].Value), GameSession.Year(e.Key), e.Value.Title); if (m.Groups[2].Success) Assert.AreEqual(int.Parse(m.Groups[2].Value), GameSession.Month(e.Key), e.Value.Title); }
        }

        [Test]
        public void 옛_달력의_저장을_이어_한다()
        {
            for (int t = 2; t <= 86; t++) Assert.GreaterOrEqual(GameSession.FromOldTurn(t), GameSession.FromOldTurn(t - 1)); Assert.AreEqual(611, GameSession.FromOldTurn(86));
            var s = Start(Options("man", "gunjeong", "", "normal"), 3); s.G.Version = 6; s.G.Turn = 41; s.G.LateReforms.Add(40); s.G.Renamed["gunjeong"] = "40.0.0"; s.G.Men["jwajin"].Gift = 41;
            var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.AreEqual("1926년 6월 후반", GameSession.WhenOf(u.G.Turn)); Assert.AreEqual("신민부", u.Fac("gunjeong").Name); Assert.AreEqual(GameSession.TurnOf(1925, 10), u.G.LateReforms[0]); Assert.AreEqual(u.G.Turn, u.G.Men["jwajin"].Gift);
            u.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(u.Busy);
        }

        [TestCase(71, "allies")]
        [TestCase(70, "none")]
        public void 세_나라의_지지가_모두_70을_넘어야_승인받는다(int lowest, string ending)
        {
            var s = Start(Options("man", "imsi", "", "normal"), 4); s.G.Turn = s.Data.Balance.Turns; s.G.Support["us"] = 90; s.G.Support["su"] = lowest; s.G.Support["cn"] = 90;
            s.EndTurn().GetAwaiter().GetResult(); Assert.IsTrue(s.G.Over); Assert.AreEqual(ending, s.G.Ending);
        }

        [TestCase(80)]
        [TestCase(0)]
        public void 관계와_상관없이_경성을_되찾으면_광복이다(int rel)
        {
            var s = Start(Options("lord", "", "안도", "normal"), 4); s.G.Owner["경성"] = ""; s.G.Taken["경성"] = 1; foreach (var f in s.G.Relations.Keys.ToList()) s.G.Relations[f] = rel;
            s.EndTurn().GetAwaiter().GetResult(); Assert.IsTrue(s.G.Over); Assert.AreEqual("seoul", s.G.Ending);
        }

        [Test]
        public void 손잡은_세력이_많을수록_경성의_일본군이_약해진다()
        {
            var s = Start(Options("lord", "", "안도", "normal"), 4); var all = s.Data.KoreanFactions.Where(f => !s.Data.Factions[f].Far).Concat(new[] { "bong", "gil" }).ToList(); int near = s.Pl("경성").Adjacent.Length;
            foreach (var f in s.G.Relations.Keys.ToList()) s.G.Relations[f] = 0; Assert.AreEqual(0, s.Joined); Assert.AreEqual(all.Count, s.JoinedTop); Assert.AreEqual(0, s.Rally("경성")); Assert.AreEqual(6 + near, s.Relief("경성")); int foes = s.Defenders("경성"), inland = s.Defenders("수원");
            foreach (var f in all) { int was = s.Defenders("경성"); s.G.Relations[f] = 50; Assert.Less(s.Defenders("경성"), was, f); }
            Assert.AreEqual(all.Count, s.Joined); Assert.AreEqual(8, s.Rally("경성")); Assert.AreEqual(near, s.Relief("경성")); Assert.Less(s.Defenders("경성") * 2, foes); Assert.Less(s.Defenders("수원"), inland); Assert.AreEqual(3, s.Rally("수원")); Assert.AreEqual(0, s.Relief("수원")); Assert.AreEqual(0, s.Rally("용정"));
            s.G.Owner["수원"] = ""; s.G.Taken["수원"] = 1; Assert.AreEqual(near - 1, s.Relief("경성"));
            var d = s.SiegeDef("경성", 7); Assert.AreEqual(near - 1, d.Waves.Sum(w => w.Foes.Count)); Assert.AreEqual(d.Might, new MusterPlan(s, d).Def.Scale, .001); Assert.AreEqual(8, new MusterPlan(s, d).Allies); StringAssert.Contains($"{all.Count}/{all.Count}", s.Paths()[1].Steps[0].Item4);
        }

        /// <summary>용정에서 특수작전에 착수한 판. 거사 자리에서는 언제나 몸을 피한다.</summary>
        static GameSession OnMission(string faction, int seed)
        {
            var data = GameAssets.LoadData(); var view = new HeadlessView { Data = data }; var s = new GameSession(data, view, seed); s.Create(Options("man", faction, "", "normal")); s.Begin().GetAwaiter().GetResult();
            s.G.Location = s.Me.Location = "연길"; s.G.Purse = 100; s.G.Ap = 3; Assert.IsTrue(s.CanAct("covert")); s.Act("covert").GetAwaiter().GetResult(); Assert.IsTrue(s.InOp); Assert.AreEqual("yong_kill", s.G.Op); return s;
        }

        /// <summary>절차가 이끄는 대로 결행 직전까지 간다. 밟은 명령을 차례로 돌려준다.</summary>
        static List<string> Prepare(GameSession s)
        {
            var did = new List<string>();
            for (int n = 0; n < 60; n++)
            {
                var x = s.OpNext(); if (x.Command == "strike") return did;
                s.G.Ap = 3; Assert.IsFalse(s.CanAct("strike"), x.Name); if (did.Count == 0 || did.Last() != x.Command) did.Add(x.Command);
                if (x.Location != s.G.Location) s.Travel(x.Location).GetAwaiter().GetResult(); else { Assert.IsTrue(s.CommandsAt(x.Spot, s.G.Location).Contains(x.Command), x.Name); Assert.IsTrue(s.CanAct(x.Command), x.Name + s.Why(x.Command)); s.Act(x.Command).GetAwaiter().GetResult(); }
            }
            Assert.Fail("절차가 끝나지 않는다"); return did;
        }

        [Test]
        public void 거사는_절차를_모두_밟아야_치를_수_있다()
        {
            foreach (var id in GameAssets.LoadData().Finale.Targets.Keys)
            {
                var s = OnMission("", 11); s.G.Op = id; ((HeadlessView)s.View).Decide = r => r.Title == "검문" ? r.Choices.FindIndex(c => c.Text.StartsWith("밤을")) : 0;
                CollectionAssert.AreEqual(new[] { "clue", "fund", "arm", "", "rest", "ready" }, Prepare(s), id); Assert.AreEqual(s.Data.Finale.Targets[id].Location, s.G.Location);
                s.G.Ap = 3; s.G.Heat = 45; Assert.IsFalse(s.CanAct("strike")); s.G.Heat = 0; Assert.IsTrue(s.CanAct("strike"));
                var t = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(t.Restore(s.Serialize())); Assert.IsTrue(t.CanAct("strike"));
                s.Travel(s.Pl(s.G.Location).Adjacent[0]).GetAwaiter().GetResult(); s.G.Ap = 3; Assert.IsFalse(s.CanAct("strike"));
            }
        }

        [Test]
        public void 검문에_걸리면_무기를_다시_구한다()
        {
            for (int seed = 1; seed < 80; seed++)
            {
                var s = OnMission("", seed); s.G.Plot.Clue = 2; s.G.Plot.Arm = 1; s.G.Heat = 90; s.G.Ap = 3; s.Travel("용정").GetAwaiter().GetResult(); if (s.G.Plot.Arm > 0) continue;
                Assert.IsTrue(s.InOp); Assert.IsFalse(s.InJail); Assert.IsFalse(s.Busy); Assert.AreEqual("fund", s.OpNext().Command); s.G.Plot.Fund = 99; Assert.AreEqual("arm", s.OpNext().Command); Assert.AreNotEqual("용정", s.OpNext().Location); s.G.Ap = 3; Assert.IsFalse(s.CanAct("arm")); return;
            }
            Assert.Fail("한 번도 걸리지 않았다");
        }

        [Test]
        public void 특수작전_중에는_작전과_상관없는_일이_막힌다()
        {
            var s = OnMission("gunjeong", 7); s.G.Ap = 3; s.G.Funds = 900; s.G.Heat = 10; s.Me.Rank = 5; var open = new HashSet<string>();
            foreach (var k in GameSession.SpotKeys) foreach (var c in s.CommandsAt(k, "연길")) if (s.IsAction(c) ? s.CanAct(c) : s.SelfWhyNot(c) == "") open.Add(c);
            CollectionAssert.AreEquivalent(new[] { "clue", "fund", "rest" }, open); Assert.IsEmpty(s.Crew()); foreach (var i in s.G.Men.Keys) Assert.IsFalse(s.Here(i));
            Assert.IsFalse(s.OpenBusiness("연길")); s.Travel("명월구").GetAwaiter().GetResult(); Assert.AreEqual("명월구", s.G.Location);
        }

        static bool IsCouncil(ModalRequest r) => r.Title == "회의" || (r.Date ?? "").StartsWith("회의,");

        [Test]
        public void 회의는_여섯_턴마다_열린다()
        {
            foreach (var (mode, faction, city) in new[] { ("man", "gunjeong", ""), ("lord", "", "안도") })
            {
                var data = GameAssets.LoadData(); var view = new HeadlessView { Data = data }; var s = new GameSession(data, view, 4); s.Create(Options(mode, faction, city, "easy")); s.Begin().GetAwaiter().GetResult(); var met = new HashSet<int>();
                view.Decide = r => { if (IsCouncil(r)) met.Add(s.G.Turn); return r.Choices.FindIndex(c => !c.Off); };
                while (s.G.Turn < 31) { s.G.Morale = 70; s.G.Members = Math.Max(s.G.Members, 30); s.G.Funds = Math.Max(s.G.Funds, 60); s.G.Heat = 0; s.EndTurn().GetAwaiter().GetResult(); Assert.AreEqual(s.G.Turn % 6 == 1 ? 6 : 6 - (s.G.Turn - 1) % 6, s.TurnsToCouncil); }
                foreach (var t in met) Assert.AreEqual(1, t % 6, $"{mode} {t}턴"); if (mode == "man") CollectionAssert.AreEquivalent(new[] { 7, 13, 19, 25, 31 }, met); else Assert.GreaterOrEqual(met.Count, 2, mode); // 대표의 회의는 뜻을 낼 동지가 둘은 있어야 열린다
            }
        }

        [Test]
        public void 특수작전_중에는_회의가_열리지_않고_사건을_고르지_않는다()
        {
            var s = OnMission("gunjeong", 7); var asked = new List<ModalRequest>(); ((HeadlessView)s.View).Decide = r => { asked.Add(r); return 0; }; s.G.Duty = new Duty { Kind = "funds", Need = 999, Merit = 10 };
            while (s.G.Turn < GameSession.TurnOf(1926, 1)) { s.EndTurn().GetAwaiter().GetResult(); Assert.IsTrue(s.InOp); Assert.IsFalse(s.G.Over); }
            foreach (var r in asked) { Assert.AreEqual(1, r.Choices.Count, r.Title); Assert.IsFalse(IsCouncil(r), r.Title); }
            CollectionAssert.AreEqual(new[] { GameSession.TurnOf(1924, 10, true), GameSession.TurnOf(1925, 10) }, s.G.LateReforms);
        }

        [Test]
        public void 성공과_실패_탈출과_체포가_네_갈래로_이어진다()
        {
            var seen = new HashSet<string>();
            for (int seed = 1; seed < 200 && seen.Count < 4; seed++)
            {
                var s = OnMission("gunjeong", seed); Prepare(s); s.G.Ap = 3; s.Act("strike").GetAwaiter().GetResult(); bool ok = s.G.Strikes.Count > 0; Assert.IsFalse(s.InOp);
                if (s.G.Over) { Assert.IsTrue(ok); Assert.AreEqual("prison", s.G.Ending); seen.Add("성공 체포"); continue; }
                Assert.AreEqual("gunjeong", s.G.FactionId);
                if (!s.InJail) { Assert.IsTrue(s.MineAt(s.G.Location)); s.G.Ap = 3; Assert.IsTrue(s.CanAct("self")); seen.Add(ok ? "성공 탈출" : "실패 탈출"); continue; }
                Assert.IsFalse(ok); if (!seen.Add("실패 체포")) continue;
                int turns = s.Data.Finale.JailTurns; Assert.AreEqual(turns, s.G.Jail);
                for (int n = 0; n < turns; n++) { Assert.IsTrue(s.InJail); foreach (var k in GameSession.SpotKeys) foreach (var c in s.CommandsAt(k, s.G.Location)) Assert.IsFalse(s.IsAction(c) ? s.CanAct(c) : s.SelfWhyNot(c) == "", c); s.EndTurn().GetAwaiter().GetResult(); }
                Assert.IsFalse(s.InJail); Assert.IsFalse(s.G.Over); Assert.AreEqual("gunjeong", s.G.FactionId); Assert.IsTrue(s.CanAct("self"));
            }
            Assert.AreEqual(4, seen.Count, string.Join(", ", seen));
        }

        [Test]
        public void 거사에_성공하면_명성과_그_고을의_지지가_크게_오른다()
        {
            for (int seed = 1; seed < 60; seed++)
            {
                var s = OnMission("gunjeong", seed); Prepare(s); s.G.Ap = 3; var id = s.G.Op; var l = s.Data.Finale.Targets[id].Location; int rep = s.G.Rep, favor = s.FavorOf(l), gain = s.StrikeRep(id);
                s.Act("strike").GetAwaiter().GetResult(); if (s.G.Strikes.Count == 0) { Assert.AreEqual(favor, s.FavorOf(l)); continue; }
                Assert.GreaterOrEqual(gain, 20); Assert.AreEqual(rep + gain, s.G.Rep); Assert.AreEqual(favor + 40, s.FavorOf(l)); foreach (var n in s.Pl(l).Adjacent) Assert.AreEqual(30, s.FavorOf(n));
                Assert.IsTrue(s.G.Log.Any(x => x.Text.Contains($"{l} 동포 지지 +40"))); return;
            }
            Assert.Fail("한 번도 성공하지 못했다");
        }

        [Test]
        public void 명성이_높을수록_추적이_커진다()
        {
            var s = Start(Options("man", "gunjeong", "", "normal"), 3); s.G.Rep = 0; s.G.Heat = 40; s.G.Cover = 0; Assert.AreEqual(0, s.FameLevel); Assert.AreEqual(0, s.SpyChance()); Assert.AreEqual(45, s.ChaseAt);
            int level = 0, chase = 46, spy = -1;
            foreach (int rep in new[] { 30, 90, 200, 400, 800 }) { s.G.Rep = rep; Assert.AreEqual(++level, s.FameLevel); Assert.Less(s.ChaseAt, chase); Assert.Greater(s.SpyChance(), spy); chase = s.ChaseAt; spy = s.SpyChance(); }
            s.G.Heat = 0; Assert.Less(s.SpyChance(), spy); s.G.Heat = 40; s.G.Favor[s.G.Location] = 100; Assert.Less(s.SpyChance(), spy);
        }

        [Test]
        public void 잠행하면_두_턴_동안_자취를_감춘다()
        {
            var s = Start(Options("man", "gunjeong", "", "normal"), 5); var l = s.G.Location; s.G.Rep = 500; s.G.Wanted = 9; s.G.Hunters.Clear(); s.G.Heat = 90; s.G.Ap = 3; s.G.Favor[l] = 100;
            s.Act("rest").GetAwaiter().GetResult(); Assert.AreEqual(70, s.G.Heat); Assert.IsTrue(s.Covered); Assert.AreEqual(0, s.SpyChance());
            for (int n = 0; n < 2; n++) { s.EndTurn().GetAwaiter().GetResult(); Assert.AreEqual(0, s.G.Hunters.Count); Assert.IsTrue(s.Covered); }
            s.G.Heat = 60; s.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(s.Covered); Assert.Greater(s.SpyChance(), 0); Assert.Greater(s.G.Hunters.Count, 0);
            s.G.Ap = 3; s.Act("rest").GetAwaiter().GetResult(); s.Move(s.Pl(s.G.Location).Adjacent[0]).GetAwaiter().GetResult(); Assert.IsFalse(s.Covered);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void 밀정을_만나면_고른_대로_된다(int choice)
        {
            int met = 0; HashSet<bool> ends = new HashSet<bool>();
            for (int seed = 1; seed < 60; seed++)
            {
                var s = Start(Options("man", "gunjeong", "", "normal"), seed); s.G.Rep = 900; s.G.Wanted = 9; s.G.Heat = 30; s.G.Purse = 200; bool seen = false;
                ((HeadlessView)s.View).Decide = r => { if (r.Title != "낯익은 눈길") return Enumerable.Range(0, r.Choices.Count).First(i => !r.Choices[i].Off); seen = true; Assert.IsFalse(r.Choices[choice].Off); return choice; };
                s.EndTurn().GetAwaiter().GetResult(); if (!seen) continue; met++; var log = string.Join("\n", s.G.Log.Take(12).Select(x => x.Text));
                if (choice == 0) { Assert.IsTrue(s.Covered); StringAssert.Contains("몸을 숨겼다", log); } else if (choice == 1) StringAssert.Contains("소지금 -38", log); else { StringAssert.Contains("소득", log + "손실"); ends.Add(log.Contains("밀정: 성공")); }
            }
            Assert.Greater(met, 3); if (choice == 2) Assert.AreEqual(2, ends.Count);
        }

        [Test]
        public void 명성_단계가_없던_때의_저장을_이어_한다()
        {
            var s = Start(Options("man", "gunjeong", "", "normal"), 6); s.G.Rep = 250; var j = Newtonsoft.Json.Linq.JObject.Parse(s.Serialize());
            foreach (var p in j.Descendants().OfType<Newtonsoft.Json.Linq.JProperty>().Where(p => p.Name == "favor" || p.Name == "wanted" || p.Name == "cover").ToList()) p.Remove();
            var t = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(t.Restore(j.ToString())); Assert.AreEqual(3, t.FameLevel); Assert.AreEqual(20, t.FavorOf("경성")); t.EndTurn().GetAwaiter().GetResult(); Assert.AreEqual(3, t.G.Wanted);
        }

        [Test]
        public void 특수작전과_옥살이는_저장된다()
        {
            var s = OnMission("", 7); var t = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(t.Restore(s.Serialize())); Assert.AreEqual(s.G.Op, t.G.Op); Assert.IsTrue(t.InOp);
            s.G.Op = ""; s.G.Jail = 3; Assert.IsTrue(t.Restore(s.Serialize())); Assert.IsTrue(t.InJail);
        }

        [Test]
        public void 세력이_무너져도_이야기는_이어진다()
        {
            var s = Start(Options("lord", "", "안도", "hard"), 4); s.G.Morale = 0; s.G.Members = 1;
            s.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(s.G.Over); Assert.IsFalse(s.Lord); Assert.IsFalse(s.HasFaction); Assert.IsFalse(s.Busy);
        }

        /// <summary>개편 사건이 오는 턴으로 가서 n번째 선택지를 고른다.</summary>
        static GameSession Reformed(string faction, int turn, int choice, Action<GameSession> before = null)
        {
            var data = GameAssets.LoadData(); var view = new HeadlessView { Data = data }; var s = new GameSession(data, view, 7); s.Create(Options("man", faction, "", "easy")); s.Begin().GetAwaiter().GetResult();
            before?.Invoke(s); s.G.Turn = turn - 1; s.G.Heat = 0; view.Decide = r => r.Title == data.Reforms[turn].Title ? choice : r.Choices.FindIndex(c => !c.Off);
            s.EndTurn().GetAwaiter().GetResult(); Assert.AreEqual(turn, s.G.Turn); return s;
        }

        [Test]
        public void 남의_단체가_합치면_한_단체로_움직인다()
        {
            var s = Reformed("imsi", GameSession.TurnOf(1925, 10), 0, x => { foreach (var f in new[] { "gunjeong", "hong", "gukmin", "dodok" }) x.G.Relations[f] = f == "hong" ? 80 : 60; });
            Assert.AreEqual("신민부", s.Fac("gunjeong").Name); Assert.IsTrue(s.Alive("gunjeong"));
            foreach (var f in new[] { "hong", "gukmin", "dodok" }) { Assert.IsFalse(s.Alive(f)); Assert.IsFalse(s.Merged(f)); Assert.AreEqual("gunjeong", s.Root(f)); Assert.IsTrue(s.Allied(f)); Assert.IsEmpty(s.Cities(f)); Assert.IsFalse(s.G.Men.Values.Any(m => m.Faction == f)); }
            s.G.Relations["gunjeong"] = 20; Assert.IsFalse(s.Allied("hong"));
            var t = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(t.Restore(s.Serialize())); Assert.AreEqual("신민부", t.Fac("gunjeong").Name); Assert.AreEqual("gunjeong", t.Root("dodok"));
        }

        [Test]
        public void 우리가_합치면_협력하는_단체만_들어온다()
        {
            var s = Reformed("hong", GameSession.TurnOf(1925, 10), 0, x => { x.G.Relations["gukmin"] = 90; x.G.Relations["gunjeong"] = 10; x.G.Relations["dodok"] = 10; });
            Assert.AreEqual("hong", s.G.FactionId); Assert.AreEqual("신민부", s.Fac("hong").Name); Assert.IsTrue(s.Merged("gukmin")); Assert.IsTrue(s.Alive("gunjeong")); Assert.IsTrue(s.Alive("dodok"));
            Assert.AreEqual(Status.In, s.G.Men["chunseon"].Status); Assert.AreEqual("북로군정서", s.Fac("gunjeong").Name);
        }

        [Test]
        public void 개편을_거절하면_이름과_단체가_그대로다()
        {
            foreach (var turn in GameAssets.LoadData().Reforms.Keys)
            {
                var s = Reformed("imsi", turn, GameAssets.LoadData().Reforms[turn].Choices.Count - 1);
                Assert.IsEmpty(s.G.Renamed); foreach (var f in s.Data.KoreanFactions) { Assert.AreEqual(f, s.Root(f)); Assert.IsTrue(s.Alive(f)); }
            }
        }

        [Test]
        public void 개편_자료가_올바르다()
        {
            var d = GameAssets.LoadData();
            foreach (var r in d.Reforms.Values)
            {
                Assert.IsNotNull(Resources.Load<Texture2D>("Art/Scenes/" + r.Art), r.Title); Assert.IsEmpty(r.Choices.Last().Make, r.Title);
                foreach (var m in r.Choices.SelectMany(c => c.Make)) { Assert.AreEqual(1, m.Mark.Length); foreach (var f in m.From) Assert.Contains(f, d.KoreanFactions); }
            }
            Assert.AreEqual("북로군정서", d.Factions["gunjeong"].Name);
        }

        [Test]
        public void 사건마다_그림과_선택지가_있다()
        {
            var d = GameAssets.LoadData();
            foreach (var e in d.Events.Story.Where(e => e.Key > GameSession.FirstYearEnd)) { Assert.IsNotNull(Resources.Load<Texture2D>("Art/Scenes/" + e.Value.Art), e.Value.Title); Assert.GreaterOrEqual(e.Value.Choices.Count, 2, e.Value.Title); if (string.IsNullOrEmpty(e.Value.Mission)) Assert.GreaterOrEqual(d.Events.MemberStory[e.Key].Count, 2, e.Value.Title); else Assert.IsTrue(d.Missions.ContainsKey(e.Value.Mission)); }
            foreach (var e in d.Finale.Endings) Assert.IsNotNull(Resources.Load<Texture2D>("Art/Scenes/" + e.Value.Art), e.Key);
            foreach (var t in d.Finale.Targets.Values) Assert.IsTrue(d.Places.ContainsKey(t.Location), t.Name);
        }

        [Test]
        public void 낮은_신분에는_윗자리_명령이_보이지_않는다()
        {
            var s = Start(Options("man", "gunjeong", "", "normal"), 3); s.Me.Rank = 0; s.G.Duty = null;
            foreach (var l in s.Data.PlaceNames) foreach (var k in GameSession.SpotKeys) foreach (var c in s.CommandsAt(k, l)) Assert.LessOrEqual(GameSession.CommandRank.TryGetValue(c, out var r) ? r : 0, 0, c);
        }

        [Test]
        public void 개인의_일과_단체의_일이_나뉜다()
        {
            var lone = Start(Options("man", "", "", "normal"), 3); lone.G.Heat = 10; Assert.AreEqual("개인 활동", lone.Standing); var open = new HashSet<string>();
            foreach (var l in lone.Data.PlaceNames) foreach (var k in GameSession.SpotKeys) foreach (var c in lone.CommandsAt(k, l)) { Assert.IsFalse(GameSession.IsGroupWork(c), c); open.Add(c); }
            CollectionAssert.IsSupersetOf(open, new[] { "work", "quest", "rumor", "self", "rest", "feast", "join", "raise", "covert" });
            var group = GameSession.GroupWork.Values.SelectMany(x => x).ToList(); Assert.AreEqual(group.Count, group.Distinct().Count());
            CollectionAssert.AreEquivalent(GameSession.CommandRank.Keys.Where(k => k != "hide" && GameSession.IsGroupWork(k)), group);
            var man = Start(Options("man", "gunjeong", "", "normal"), 3); Assert.AreEqual("단체 소속", man.Standing); man.Me.Rank = 5;
            foreach (var l in man.Data.PlaceNames) foreach (var g in GameSession.GroupWork) foreach (var o in GameSession.Ministries.Where(o => o != g.Key)) Assert.IsFalse(man.CommandsAt(o, l).Intersect(g.Value).Any(), o);
            Assert.AreEqual("단체 대표", Start(Options("lord", "", "안도", "normal"), 3).Standing);
        }

        [Test]
        public void 개인_활동에는_단체의_공적과_목표가_없다()
        {
            var s = Start(Options("man", "", "", "normal"), 3); Assert.IsFalse(s.Goals().Any(g => g.name == "공적" || g.name == "임무 완수"));
            int merit = s.Me.Merit, rep = s.G.Rep; s.Apply(new Effects { ["merit"] = 10, ["rep"] = 1 }, true); Assert.AreEqual(merit, s.Me.Merit); Assert.AreEqual(rep + 3, s.G.Rep);
            StringAssert.DoesNotContain("공적", s.Describe(new Effects { ["merit"] = 10 })); StringAssert.Contains("명성 +2", s.Describe(new Effects { ["merit"] = 10 }));
            foreach (var e in s.Data.Events.LoneLives) { Assert.IsFalse(Regex.IsMatch(e.Title + e.Desc + string.Join("", e.Choices.Select(c => c.Text)), "조직|부대|보초|동료|단체|교관"), e.Title); Assert.IsFalse(e.Choices.Any(c => (c.Effects?.Get("merit") ?? 0) != 0), e.Title); }
            for (int n = 0; n < 60; n++) s.EndTurn().GetAwaiter().GetResult(); Assert.Greater(s.G.SeenLone.Count, 0); Assert.AreEqual(0, s.G.SeenLives.Count);
        }

        // ── 지도 ──
        static double Km(Place a, Place b)
        {
            double r = Math.PI / 180, x = Math.Sin((b.Latitude - a.Latitude) * r / 2), y = Math.Sin((b.Longitude - a.Longitude) * r / 2);
            return 2 * 6371 * Math.Asin(Math.Sqrt(x * x + Math.Cos(a.Latitude * r) * Math.Cos(b.Latitude * r) * y * y));
        }

        [Test]
        public void 지도의_축척은_어디서나_고르다()
        {
            var L = GameAssets.LoadData().Places.ToList();
            foreach (var a in L) foreach (var b in L) if (string.CompareOrdinal(a.Key, b.Key) < 0 && a.Value.Zone == b.Value.Zone)
            {
                var z = Place.Zones[a.Value.Zone]; double dx = (a.Value.X - b.Value.X) / 100 * z.Width, dy = (a.Value.Y - b.Value.Y) / 100 * z.Height; Assert.AreEqual(1, Math.Sqrt(dx * dx + dy * dy) / Km(a.Value, b.Value), .02, $"{a.Key} {b.Key}");
            }
        }

        [Test]
        public void 길은_서로_이어지고_모든_곳에_닿는다()
        {
            var s = Start(Options("man", "", "", "normal"), 2); var scenes = new HashSet<string>(); var regions = "간도 서간도 만주 연해주 상하이 국내 중국 미주".Split(' ');
            foreach (var p in s.Data.Places)
            {
                foreach (var n in p.Value.Adjacent) CollectionAssert.Contains(s.Data.Places[n].Adjacent, p.Key, n); foreach (var n in p.Value.Sea) { CollectionAssert.Contains(p.Value.Adjacent, n); CollectionAssert.Contains(s.Data.Places[n].Sea, p.Key); }
                Assert.Less(s.Hops("용정", p.Key), p.Value.Region == "미주" ? 14 : 9, p.Key); foreach (var n in p.Value.Adjacent) Assert.AreEqual(s.Fare(p.Key, n), s.Fare(n, p.Key)); foreach (var n in p.Value.Long) { CollectionAssert.Contains(p.Value.Adjacent, n.Key); Assert.LessOrEqual(n.Value, s.Data.Balance.ActionPoints); } Assert.IsNotNull(Resources.Load<Texture2D>("Art/Scenes/" + p.Value.Scene), p.Key); Assert.Contains(p.Value.Region, regions); Assert.AreEqual(p.Value.Safe, p.Value.Realm != "", p.Key);
            }
            foreach (var z in Place.Zones.Values) for (int y = 0; y < z.Rows; y++) for (int x = 0; x < z.Cols; x++) foreach (var w in new[] { "", "_w" }) Assert.IsNotNull(Resources.Load<Texture2D>($"Art/Map/{z.File}{w}_{y}{x}"));
        }

        [Test]
        public void 나라_안의_주요_도시가_모두_있고_거사_목표가_있다()
        {
            var d = GameAssets.LoadData(); CollectionAssert.AreEquivalent("경기도 충청북도 충청남도 전라북도 전라남도 경상북도 경상남도 강원도 황해도 평안남도 평안북도 함경남도 함경북도".Split(' '), d.Places.Values.Select(p => p.Province).Where(p => p != ""));
            foreach (var p in d.Places.Where(p => p.Value.Region == "국내")) { Assert.IsTrue(d.Finale.Targets.Values.Any(t => t.Location == p.Key && t.From == 1), p.Key); if (p.Value.Province != "") Assert.AreEqual(2, d.Finale.Targets.Values.Where(t => t.Location == p.Key).Select(t => t.Kind).Distinct().Count(), p.Key); }
            foreach (var t in d.Finale.Targets.Values) { var p = d.Places[t.Location]; Assert.IsTrue(p.Owner == "joseon" || p.Owner == "gwandong" || p.Safe, t.Name); if (p.Fall > 0 && t.Location != "상하이") Assert.GreaterOrEqual(t.From, p.Fall, t.Name); }
            Assert.GreaterOrEqual(d.Places.Values.Count(p => p.Thrust != ""), 8);
        }

        static GameSession Skip(GameSession s, int turn) { s.G.Turn = turn - 1; s.G.Heat = 0; s.EndTurn().GetAwaiter().GetResult(); return s; }

        [Test]
        public void 임시정부는_역사대로_자리를_옮긴다()
        {
            var s = Start(Options("man", "imsi", "", "easy"), 4); ((HeadlessView)s.View).Decide = r => r.Choices.FindIndex(c => !c.Off); Assert.AreEqual("상하이", s.G.Location); CollectionAssert.AreEqual("상하이 항저우 전장 창사 광저우 류저우 치장 충칭".Split(' '), s.Seats());
            foreach (var l in s.Seats().Skip(1))
            {
                Skip(s, s.Pl(l).Gov.At); Assert.AreEqual(l, s.G.Seat); Assert.IsTrue(s.MineAt(l)); Assert.AreEqual(l, s.G.Location); Assert.AreEqual(1, s.Cities("imsi").Count); Assert.IsFalse(s.Busy); foreach (var i in new[] { "donghwi", "changho" }) if (s.G.Men[i].Status == Status.In && s.G.Men[i].Jail == 0) Assert.AreEqual(l, s.G.Men[i].Location);
            }
            Assert.AreEqual("충칭", s.SeatOf("imsi"));
        }

        [Test]
        public void 중국의_도시는_때가_되면_넘어간다()
        {
            var s = Start(Options("man", "gunjeong", "", "easy"), 4); ((HeadlessView)s.View).Decide = r => r.Choices.FindIndex(c => !c.Off); Assert.IsTrue(s.Safe("난징")); Assert.AreEqual("직예군벌", s.SideName("난징")); Assert.IsEmpty(s.TargetsAt("난징"));
            Skip(s, s.Pl("난징").Fall); Assert.IsFalse(s.Safe("난징")); Assert.IsTrue(s.Risky("난징")); Assert.IsNotEmpty(s.TargetsAt("난징")); Assert.IsTrue(s.Safe("충칭"));
        }

        [Test]
        public void 거점이_적던_때의_저장을_이어_한다()
        {
            var old = "왕청 하마탕 명월구 봉오동 연길 용정 훈춘 안도 삼원포 관전 봉천 길림 하얼빈 밀산 신한촌 니콜리스크 상하이 경성 신의주 회령 대련".Split(' ');
            foreach (var turn in new[] { 5, GameSession.TurnOf(1936, 1), GameSession.TurnOf(1943, 1) })
            {
                var s = Start(Options("man", "imsi", "", "normal"), 3); s.G.Version = 7; s.G.Turn = turn; s.G.Factions.Remove("jina"); foreach (var l in s.Data.PlaceNames.Except(old)) { s.G.Owner.Remove(l); s.G.Garrison.Remove(l); s.G.Base.Remove(l); }
                var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.AreEqual(s.Data.Places.Count, u.G.Owner.Count); Assert.AreEqual(turn < 21 ? "상하이" : turn < 500 ? "전장" : "충칭", u.G.Seat); Assert.IsTrue(u.MineAt(u.G.Seat)); Assert.AreEqual(u.G.Seat, u.G.Location); Assert.AreEqual(turn > 500, u.Risky("난징"));
                u.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(u.Busy);
            }
        }

        /// <summary>플레이어는 앞날을 모른다. 도움말과 목표, 소개 글이 결말과 앞으로 올 사건을 미리 말하지 않는다.
        /// 찾아온 사건은 그날의 일만 말하고 뒷일을 말하지 않는다.</summary>
        [Test]
        public void 앞날을_미리_알리지_않는다()
        {
            var ahead = new Regex("광복|해방|옥중의|19(2[1-9]|[34]\\d)|611|만주사변|중일전쟁|태평양전쟁|넵코|독수리|국민부|정의부|신민부|참의부|항복");
            void Clean(string where, string t) => Assert.IsFalse(ahead.IsMatch(t ?? ""), $"{where}: {ahead.Match(t ?? "").Value} / {t}");
            foreach (var f in System.IO.Directory.GetFiles("Assets/Resources/Data", "*.json").Concat(System.IO.Directory.GetFiles("Assets/Scripts", "*.cs", System.IO.SearchOption.AllDirectories))) StringAssert.DoesNotContain("현상금", System.IO.File.ReadAllText(f), f);
            Clean("도움말", System.IO.File.ReadAllText("Assets/Scripts/Runtime/UI/HelpText.cs"));
            var s = Start(Options("man", "gunjeong", "", "normal"), 4); foreach (int t in new[] { 1, 21 }) { s.G.Turn = t; foreach (var p in s.Paths()) { Clean(p.Name, p.Name + p.Hint + p.Closed); foreach (var x in p.Steps) Clean(p.Name, x.name + x.text); } Clean("길잡이", s.Advice().text); }
            foreach (var f in s.Data.Factions) Clean(f.Key, f.Value.Desc + f.Value.Perk);
            var later = new Regex("훗날|뒷날|나중에|머지않아|15일 정오|역사가 간 길"); foreach (var e in s.Data.Events.Story.Values) Assert.IsFalse(later.IsMatch(e.Desc), e.Title);
        }

        static GameSession Ready(string diff, out List<string> pals)
        {
            var s = Start(Options("man", "", "", diff), 6); s.G.Purse = 60; Assert.IsFalse(s.CanAct("raise")); s.G.Location = s.Me.Location = "연길"; pals = s.Pals(); Assert.IsEmpty(pals);
            var lone = s.G.Men.Where(m => m.Value.Status == Status.Hidden && m.Value.Faction == "" && m.Value.Location != s.G.Location).Select(m => m.Key).Take(2).ToList();
            var member = s.G.Men.First(m => m.Value.Status == Status.Npc && m.Value.Faction == "hong" && s.Fac("hong").Leader != m.Key && m.Value.Location != s.G.Location).Key;
            foreach (var i in lone) s.Man(i).Status = Status.Found; pals = lone.Append(member).ToList(); foreach (var i in pals.Append(s.Fac("hong").Leader)) s.Man(i).Trust = 70; return s;
        }

        [Test]
        public void 무소속이면_단체_설립_조건을_알려_준다()
        {
            var s = Ready("normal", out var pals); var n = s.FoundNeeds(); Assert.AreEqual(4, n.Count); Assert.IsTrue(n.All(x => x.ok)); Assert.IsTrue(s.CanAct("raise")); StringAssert.Contains("세울 수 있겠", s.Advice().text);
            s.G.Purse = GameSession.FoundPurse - 1; Assert.IsFalse(s.FoundNeeds()[0].ok); Assert.IsFalse(s.CanAct("raise")); s.G.Purse = 60;
            foreach (var i in pals.Skip(1)) s.Man(i).Trust = GameSession.FoundTrust - 1; Assert.IsFalse(s.FoundNeeds()[1].ok); Assert.IsFalse(s.CanAct("raise")); foreach (var i in pals) s.Man(i).Trust = 70;
            s.G.Location = s.Me.Location = "용정"; Assert.IsFalse(s.FoundNeeds()[2].ok); Assert.IsFalse(s.CanAct("raise")); s.G.Location = s.Me.Location = "연길";
            s.G.Ap--; Assert.AreEqual(s.CanAct("raise"), s.FoundNeeds().All(x => x.ok)); Assert.IsEmpty(Start(Options("man", "hong", "", "normal"), 3).FoundNeeds());
        }

        [Test]
        public void 멀리_있는_사람을_골라_단체를_세운다()
        {
            foreach (var diff in new[] { "easy", "normal", "hard" })
            {
                var s = Ready(diff, out var pals); var view = (HeadlessView)s.View; CollectionAssert.AreEquivalent(pals, s.Pals(), "대표는 빠진다");
                int ap = s.G.Ap; Assert.IsTrue(s.CanAct("raise")); view.Founders = p => null; s.Act("raise").GetAwaiter().GetResult(); Assert.IsFalse(s.HasFaction); Assert.AreEqual(ap, s.G.Ap, "그만두면 행동력을 쓰지 않는다"); Assert.AreEqual(60, s.G.Purse);
                var owner = new Dictionary<string, string>(s.G.Owner); var guard = new Dictionary<string, int>(s.G.Garrison); int bond = s.StartRelations("me")["hong"];
                view.Founders = p => new List<string> { pals[0], pals[2] }; s.Act("raise").GetAwaiter().GetResult();
                Assert.IsTrue(s.Lord); Assert.AreEqual(0, s.G.Members); CollectionAssert.AreEquivalent(owner, s.G.Owner); CollectionAssert.AreEquivalent(guard, s.G.Garrison); Assert.IsEmpty(s.Cities("me"));
                foreach (var i in new[] { pals[0], pals[2] }) { Assert.AreEqual("me", s.Man(i).Faction); Assert.AreEqual(s.G.Location, s.Man(i).Location); }
                Assert.AreEqual(Status.Found, s.Man(pals[1]).Status); Assert.Less(s.Rel("hong"), bond); StringAssert.Contains("모집", s.Advice().text);
                foreach (var k in new[] { "op", "sweep", "siege" }) Assert.IsFalse(s.CommandsAt("state", s.G.Location).Concat(s.CommandsAt("money", s.G.Location)).Concat(s.CommandsAt("admin", s.G.Location)).Contains(k) && (s.IsAction(k) ? s.CanAct(k) : s.SelfWhyNot(k) == ""), k + ": 병력 없이 할 수 없다");
                var t = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(t.Restore(s.Serialize())); Assert.IsTrue(t.G.Budding);
                for (int n = 0; n < 4; n++) s.EndTurn().GetAwaiter().GetResult(); Assert.IsTrue(s.Lord, diff + ": 병력이 없다고 무너지지 않는다");
                s.G.Members = 8; s.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(s.G.Budding);
                for (int seed = 0; seed < 2; seed++) { var u = Ready(diff, out _); u.Act("raise").GetAwaiter().GetResult(); Assert.IsTrue(u.Lord); Play(u, new Rng(seed)); Assert.IsTrue(u.G.Over); }
            }
        }

        [Test]
        public void 옛_장수_놀이의_말을_쓰지_않는다()
        {
            var old = new Regex("거병|하야(?!세)|재야|등용|출병|순시|연회|담화|통솔|(?<![가-힣])(무력|지력|매력)(?![가-힣]{2})|인재|(?<![가-힣])가담|세력 대표");
            foreach (var t in Resources.LoadAll<TextAsset>("Data")) Assert.IsFalse(old.IsMatch(t.text), t.name + ": " + old.Match(t.text).Value);
            foreach (var f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)) { var m = old.Match(File.ReadAllText(f)); Assert.IsFalse(m.Success, f + ": " + m.Value); }
        }

        /// <summary>도시의 글은 1920년 3월에 서 있는 사람이 알 수 있는 것만 적는다.</summary>
        [Test]
        public void 도시의_글에_앞날의_일이_없다()
        {
            var year = new Regex("(1[89]\\d\\d)년(?: (\\d+)월)?"); var ahead = new Regex("훗날|나중에|뒷날|머지않아|해방|광복군|만주국|중일전쟁|태평양전쟁|청산리 대첩|봉오동 전투|참변");
            foreach (var p in GameAssets.LoadData().Places)
            {
                var t = p.Value.Desc + " " + p.Value.History + " " + p.Value.Thrust; Assert.IsFalse(ahead.IsMatch(t), $"{p.Key}: {t}"); if (p.Value.Gov?.At == 1) t += " " + p.Value.Gov.Text;
                foreach (Match m in year.Matches(t)) Assert.LessOrEqual(int.Parse(m.Groups[1].Value) * 12 + (m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 1), 1920 * 12 + 3, $"{p.Key}: {t}");
            }
        }

        // ── 세력권과 고을, 교육, 사업, 여론 ──
        static GameSession Chief(int seed) { var s = Start(Options("lord", "", "안도", "normal"), seed); ((HeadlessView)s.View).Decide = r => Math.Max(0, r.Choices.FindIndex(c => !c.Off)); s.G.Funds = 900; s.G.Members = 40; s.G.Ap = 3; s.G.Heat = 0; return s; }
        static void Put(GameSession s, string l) { s.G.Location = s.Me.Location = s.Selected = l; s.G.Ap = 3; }

        [Test]
        public void 조계와_일본군_세력권에서는_병력을_모집할_수_없다()
        {
            var s = Chief(4); Assert.IsTrue(s.Concession("상하이"));
            foreach (var l in new[] { "상하이", "용정", "경성", "안도" })
            {
                Put(s, l); bool ok = l == "안도"; Assert.AreEqual(ok, s.NoRecruit(l) == "", l); Assert.AreEqual(ok, s.SelfWhyNot("enlist") == "", l);
                Assert.AreEqual(!ok, s.Features(l).Any(f => f.text == "대원 모집 불가" && !f.good), l);
            }
            foreach (var l in s.Data.PlaceNames) Assert.AreEqual(!s.Concession(l) && !s.Risky(l), s.NoRecruit(l) == "", l);
        }

        [Test]
        public void 조계에서는_추격을_받지_않는다()
        {
            var s = Chief(4); Put(s, "상하이"); s.G.Rep = 900;
            for (int n = 0; n < 12; n++) { s.G.Heat = 90; s.G.Morale = 70; Put(s, "상하이"); s.EndTurn().GetAwaiter().GetResult(); Assert.IsEmpty(s.G.Hunters, $"{s.G.Turn}턴"); }
        }

        [Test]
        public void 본부_없이_세력권의_고을이_모두_같은_자격을_가진다()
        {
            var s = TwoTowns(4); Assert.IsFalse(s.IsAction("claim")); Assert.IsFalse(s.G.Hq.ContainsKey("me")); Assert.IsFalse(s.Data.PlaceNames.Any(l => s.Own(l) != "" && s.Fac(s.Own(l)).Side == "K"), "단체는 땅의 주인이 아니다");
            foreach (var l in new[] { "안도", "훈춘" })
            {
                Put(s, l); s.G.Ap = 3; Assert.AreEqual(l, s.OurSeat); Assert.IsTrue(s.MineAt(l)); int was = s.G.Base[l]; Self(s, "patrol"); Assert.Greater(s.G.Base[l], was); var c = s.Heads()[0]; s.AssignChief(c, l); Assert.AreEqual(c, s.G.Chiefs[l]);
            }
            Assert.AreEqual(2, s.G.Chiefs.Count); CollectionAssert.AreEquivalent(new[] { "안도", "훈춘" }, s.Cities("me"));
            Put(s, "상하이"); Assert.IsFalse(s.MineAt("상하이")); CollectionAssert.Contains(s.Lands(), s.OurSeat);
        }

        [Test]
        public void 첫_고을을_얻기_전에는_대표가_지니고_다닌다()
        {
            var s = Chief(3); s.G.Taken.Clear(); s.G.Stores.Clear(); s.G.Funds = 120; s.G.Members = 30; s.G.Turn = 5; CollectionAssert.AreEqual(new[] { "" }, s.StoreKeys()); Assert.AreEqual("", s.OurSeat); StringAssert.Contains("세력권 편입", s.Advice().text);
            string l = s.Data.PlaceNames.First(z => s.Vacant(z) && !s.Safe(z)); Put(s, l); Assert.AreEqual(120, s.G.Funds); s.G.Ap = 3; Do(s, "annex"); Assert.AreEqual(l, s.OurSeat); Assert.AreEqual(120, s.FundsAt(l)); Assert.AreEqual(30, s.G.Members); Assert.AreEqual(120, s.AllFunds);
            s.EndTurn().GetAwaiter().GetResult(); Assert.IsTrue(s.Lord);
        }

        [Test]
        public void 책임자가_없는_고을에서_임명_임무가_생긴다()
        {
            GameSession Called(int pick, out int b, out int f)
            {
                var g = Chief(3); var v = (HeadlessView)g.View; g.G.Turn = 4; int was = g.G.Base["안도"], fav = g.FavorOf("안도"); v.Decide = r => pick < 0 ? r.Choices.Count - 1 : pick;
                ((System.Threading.Tasks.Task)typeof(GameSession).GetMethod("ErrandEvent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(g, new object[] { "안도" })).GetAwaiter().GetResult(); b = was; f = fav; return g;
            }
            var s = Called(0, out int home, out int favor); Assert.IsTrue(s.G.Chiefs.ContainsKey("안도")); Assert.AreEqual("", s.Wanting); Assert.AreEqual(home + 10, s.G.Base["안도"]); Assert.AreEqual(favor + 4, s.FavorOf("안도"));
            s = Called(-1, out home, out favor); Assert.AreEqual("안도", s.Wanting); Assert.AreEqual(4, s.ErrandLeft); Assert.IsFalse(s.G.Chiefs.ContainsKey("안도")); Assert.AreEqual(home, s.G.Base["안도"]); var u = s.Serialize(); Assert.IsTrue(s.Restore(u)); Assert.AreEqual("안도", s.Wanting);
            s.AssignChief(s.Heads()[0], "안도"); Assert.AreEqual("", s.Wanting); Assert.AreEqual(home + 10, s.G.Base["안도"]); Assert.AreEqual(favor + 4, s.FavorOf("안도")); s.Dismiss(s.G.Chiefs["안도"]); home = s.G.Base["안도"]; s.AssignChief(s.Heads()[0], "안도"); Assert.AreEqual(home, s.G.Base["안도"], "임무가 아니면 보상이 없다");
            s = Called(-1, out home, out favor); s.G.Turn += 4; typeof(GameSession).GetMethod("CloseErrand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(s, null); Assert.IsNull(s.G.Errand); Assert.AreEqual(favor, s.FavorOf("안도"));
            s = Called(-1, out home, out favor); s.G.Rep = 50; s.G.Turn += 4; typeof(GameSession).GetMethod("CloseErrand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(s, null); Assert.AreEqual(47, s.G.Rep, "기한을 넘기면 명성을 잃는다");
        }

        [Test]
        public void 실패하면_명성이_깎이고_0_아래로는_내려가지_않는다()
        {
            bool failed = false, won = false;
            for (int seed = 1; seed < 60 && !(failed && won); seed++)
            {
                var s = Chief(seed); s.G.Rep = 50; Self(s, "donate"); bool ok = s.G.Log.Any(x => x.Text.Contains("의연금 모금 성공")); Assert.AreEqual(ok ? 50 : 49, s.G.Rep); if (ok) won = true; else failed = true;
                if (!ok) { var z = Chief(seed); z.G.Rep = 0; Self(z, "donate"); Assert.AreEqual(0, z.G.Rep); }
            }
            Assert.IsTrue(failed && won);
            int Loss(int hope, bool back) => (int)typeof(GameSession).GetMethod("BattleFail", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { hope, back });
            Assert.AreEqual(5, Loss(6, false)); Assert.AreEqual(12, Loss(24, false)); Assert.AreEqual(6, Loss(24, true)); Assert.Less(Loss(6, true), 5);
        }

        [Test]
        public void 전투에서_지면_명성이_깎인다()
        {
            var m = typeof(GameSession).GetMethod("Fight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); bool lost = false;
            for (int seed = 1; seed < 12 && !lost; seed++)
            {
                var s = Chief(seed); s.G.Members = 8; s.G.Rep = 100; BattleResult seen = null; ((HeadlessView)s.View).OnBattle = (d, r) => seen = r; var def = s.SiegeDef("경성", seed); int hope = def.Reward["rep"];
                ((System.Threading.Tasks.Task)m.Invoke(s, new object[] { def })).GetAwaiter().GetResult(); if (seen == null || seen.Win) continue;
                lost = true; int full = Math.Max(5, (int)Math.Floor(hope / 2.0 + .5)); Assert.AreEqual(100 - (seen.Retreat ? (int)Math.Floor(full / 2.0 + .5) : full), s.G.Rep);
            }
            Assert.IsTrue(lost);
        }

        [Test]
        public void 임명_임무는_빈_자리와_앉힐_사람이_있을_때만_온다()
        {
            int Calls(Action<GameSession> set)
            {
                int n = 0; var m = typeof(GameSession).GetMethod("Calling", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var s = Chief(3); s.G.Turn = 8; set(s);
                for (int i = 0; i < 60; i++) if ((string)m.Invoke(s, null) != "") n++; return n;
            }
            Assert.That(Calls(s => { }), Is.InRange(8, 36)); Assert.AreEqual(0, Calls(s => s.AssignChief(s.Heads()[0], "안도")), "모두 책임자가 있다"); Assert.AreEqual(0, Calls(s => { foreach (var i in s.Mine()) s.Man(i).Hurt = 3; }), "앉힐 사람이 없다"); Assert.AreEqual(0, Calls(s => s.G.ErrandRest = 20)); Assert.AreEqual(0, Calls(s => s.G.Taken.Clear()));
        }

        [Test]
        public void 고을을_잃으면_대표가_있는_곳만_창고를_챙긴다()
        {
            void Fall(GameSession g, string l) => typeof(GameSession).GetMethod("Overrun", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(g, new object[] { l, "joseon", 12 });
            var s = TwoTowns(3); var x = s.StoreOf("훈춘"); x.Members = 40; x.Funds = 500; x.Horses = 5; Fall(s, "훈춘");
            Assert.IsFalse(s.Freed("훈춘")); Assert.AreEqual("안도", s.OurSeat); Assert.AreEqual(900, s.AllFunds); Assert.AreEqual(64, s.Troops); Assert.AreEqual(0, s.StoreOf("안도").Horses);
            var t = Chief(3); t.G.Horses = 5; Fall(t, "안도"); Assert.IsTrue(t.Lord); Assert.AreEqual("", t.OurSeat); Assert.AreNotEqual("안도", t.G.Location); Assert.IsFalse(t.Risky(t.G.Location)); Assert.AreEqual(40, t.Troops); Assert.AreEqual(900, t.G.Funds); Assert.AreEqual(5, t.G.Horses); t.EndTurn().GetAwaiter().GetResult(); Assert.IsTrue(t.Lord);
        }

        [Test]
        public void 본부가_있던_옛_저장은_세력권으로_바뀐다()
        {
            var s = Chief(3); var g = Newtonsoft.Json.Linq.JObject.Parse(s.Serialize()); g["v"] = 16; var hq = (Newtonsoft.Json.Linq.JObject)g["hq"]; hq["me"] = "안도"; g["taken"] = new Newtonsoft.Json.Linq.JObject();
            Assert.IsTrue(s.Restore(g.ToString())); Assert.IsTrue(s.Freed("안도")); Assert.IsFalse(s.G.Hq.ContainsKey("me")); Assert.AreEqual(900, s.FundsAt("안도")); Assert.AreEqual(40, s.Troops); var again = s.Serialize(); Assert.IsTrue(s.Restore(again)); Assert.AreEqual(again, s.Serialize());
        }

        [Test]
        public void 화면의_글에_본부라는_말을_쓰지_않는다()
        {
            foreach (var f in System.IO.Directory.GetFiles("Assets/Scripts", "*.cs", System.IO.SearchOption.AllDirectories).Concat(System.IO.Directory.GetFiles("Assets/Resources/Data", "*.json")))
                foreach (var line in System.IO.File.ReadAllLines(f)) if (!line.TrimStart().StartsWith("//")) Assert.IsFalse(line.Replace("대대 본부", "").Contains("본부"), $"{f}: {line.Trim()}");
        }

        [Test]
        public void 고을마다_정해진_사업_하나만_연다()
        {
            var s = Chief(4); var kinds = s.Data.Economy.Business; CollectionAssert.AreEquivalent(new[] { "farm", "clinic", "mill", "trade" }, kinds.Keys);
            foreach (var p in s.Data.Places) Assert.IsTrue(kinds.ContainsKey(p.Value.Trade), p.Key); foreach (var k in kinds.Keys) Assert.GreaterOrEqual(s.Data.Places.Values.Count(p => p.Trade == k), 5, k);
            Assert.IsTrue(s.OpenBusiness("안도")); Assert.AreEqual(s.Pl("안도").Trade, s.BusinessAt("안도").Kind); Assert.IsFalse(s.OpenBusiness("안도"));
        }

        static GameSession TwoTowns(int seed)
        {
            var s = Chief(seed); s.G.Taken["훈춘"] = s.G.Turn; Assert.IsTrue(s.Held("훈춘")); CollectionAssert.AreEqual(new[] { s.G.Location, "훈춘" }, s.StoreKeys()); return s;
        }

        [Test]
        public void 자원은_고을마다_따로_쌓이고_명성과_경계도만_따라다닌다()
        {
            var s = TwoTowns(3); string home = s.OurSeat; int rep = s.G.Rep; s.G.Heat = 7; s.G.Intel = 4;
            Put(s, "훈춘"); Assert.AreEqual(0, s.G.Funds); Assert.AreEqual(0, s.G.Members); Assert.AreEqual(0, s.G.Intel); Assert.AreEqual(rep, s.G.Rep); Assert.AreEqual(7, s.G.Heat);
            Assert.AreNotEqual("", s.WhyNot("rifle", "훈춘")); Assert.AreEqual("", s.WhyNot("rifle", home)); Assert.AreEqual(900, s.FundsAt(home)); Assert.AreEqual(900, s.AllFunds); Assert.AreEqual(40, s.Troops);
            s.G.Funds = 200; Self(s, "enlist"); Assert.Greater(s.G.Members, 0); Assert.Less(s.G.Funds, 200); Assert.AreEqual(900, s.FundsAt(home)); Assert.AreEqual(40, s.StoreOf(home).Members);
            Put(s, "상하이"); Assert.AreEqual(900, s.G.Funds, "세력권 밖에서는 가장 가까운 세력권 고을의 창고를 쓴다"); Put(s, home); Assert.AreEqual(4, s.G.Intel);
        }

        [Test]
        public void 수송하면_짐이_길을_거쳐_옮겨진다()
        {
            var s = TwoTowns(3); string home = s.OurSeat; s.G.Arms = 3; s.G.Morale = 80; s.G.Horses = 2; Assert.IsTrue(s.CommandsAt("admin", home).Contains("haul"));
            ((HeadlessView)s.View).Hauler = p => { Assert.AreEqual(home, p.From); p.To = "훈춘"; p.Funds = 300; p.Members = 15; p.Horses = 2; return true; }; Do(s, "haul");
            Assert.AreEqual(600, s.FundsAt(home)); Assert.AreEqual(25, s.G.Members); Assert.AreEqual(0, s.StoreOf("훈춘").Members); Assert.AreEqual(900, s.AllFunds); Assert.AreEqual(40, s.Troops);
            for (int n = s.HaulDays(home, "훈춘"); n > 0; n--) s.EndTurn().GetAwaiter().GetResult();
            Assert.IsEmpty(s.G.Convoys); var x = s.StoreOf("훈춘"); Assert.Greater(x.Members, 10); Assert.Greater(x.Funds, 250); Assert.AreEqual(3, x.Arms); Assert.AreEqual(2, x.Horses);
            Assert.IsFalse(s.Ship(new HaulPlan { From = home, To = home, Funds = 5 })); Assert.IsFalse(s.Ship(new HaulPlan { From = home, To = "상하이", Funds = 5 }));
            var one = Chief(3); Assert.IsFalse(one.CommandsAt("admin", one.G.Location).Contains("haul") && one.Usable("haul", one.G.Location), "창고가 하나면 숨는다");
        }

        [Test]
        public void 유지비와_굶주림은_고을마다_따로_셈한다()
        {
            var s = TwoTowns(3); string home = s.OurSeat; var x = s.StoreOf("훈춘"); x.Members = 40; x.Funds = 0; Assert.Greater(s.Upkeep("훈춘"), 20); Assert.AreEqual(s.Upkeep(), s.Upkeep(home) + s.Upkeep("훈춘")); int was = s.GuardAt("훈춘"); Assert.Greater(was, 0);
            s.EndTurn().GetAwaiter().GetResult(); Assert.Less(x.Morale, 62); Assert.Greater(s.FundsAt(home), 800);
            x.Morale = 0; s.EndTurn().GetAwaiter().GetResult(); Assert.IsTrue(s.Lord); Assert.AreEqual(0, x.Members, "그 고을의 부대만 흩어진다"); Assert.Greater(s.StoreOf(home).Members, 20); Assert.IsFalse(s.G.SecondChance);
        }

        [Test]
        public void 단체를_떠나면_창고도_비운다()
        {
            var s = TwoTowns(3); ((HeadlessView)s.View).Decide = r => 0; Do(s, "quit"); Assert.IsFalse(s.HasFaction); Assert.AreEqual(0, s.Troops); Assert.AreEqual(0, s.AllFunds);
        }

        [Test]
        public void 자원을_하나로_모아_두던_옛_저장은_있던_고을의_창고로_옮긴다()
        {
            var s = TwoTowns(3); var g = Newtonsoft.Json.Linq.JObject.Parse(s.Serialize()); g.Remove("stores"); g.Remove("convoys"); g["v"] = 15;
            foreach (var (k, v) in new[] { ("funds", 321), ("members", 55), ("morale", 71), ("arms", 4), ("drill", 3), ("horses", 6), ("mg", 2), ("intel", 9), ("pupils", 5) }) g[k] = v;
            Assert.IsNotNull(GameSession.Summarize(s.Data, g.ToString())); Assert.IsTrue(s.Restore(g.ToString())); var x = s.StoreOf(s.OurSeat);
            CollectionAssert.AreEqual(new[] { 321, 55, 71, 4, 3, 6, 2 }, new[] { x.Funds, x.Members, x.Morale, x.Arms, x.Drill, x.Horses, x.Mg }); Assert.AreEqual(9, s.IntelAt(s.G.Location)); Assert.AreEqual(5, s.G.Pupils); Assert.AreEqual(0, s.StoreOf("훈춘").Members);
            var again = s.Serialize(); Assert.IsTrue(s.Restore(again)); Assert.AreEqual(321, s.G.Funds); Assert.AreEqual(again, s.Serialize());
        }

        [Test]
        public void 이미_자리를_맡은_사람은_책임자_후보에서_빠진다()
        {
            var s = Chief(4); Assert.IsTrue(s.OpenBusiness("안도")); var b = s.BusinessAt("안도");
            foreach (var i in s.Mine().Take(2)) { s.Man(i).Trust = 90; }
            var who = s.Heads(); Assert.GreaterOrEqual(who.Count, 2); string x = who[0], y = who[1];
            s.AssignManager(x, b); Assert.AreEqual(x, b.Manager); CollectionAssert.DoesNotContain(s.Heads(), x); CollectionAssert.Contains(s.Heads(), y);
            s.AssignChief(y, "안도"); Assert.AreEqual(y, s.G.Chiefs["안도"]); CollectionAssert.DoesNotContain(s.Heads(), y); CollectionAssert.DoesNotContain(s.Heads(), x);
            s.Dismiss(x); Assert.AreEqual("", b.Manager); CollectionAssert.Contains(s.Heads(), x);
        }

        /// <summary>성공할 때까지 되풀이한 뒤, 하기 전과 견줄 값을 돌려준다.</summary>
        static GameSession Did(string kind, string place, Action<GameSession> set, Func<GameSession, bool> gained)
        {
            for (int seed = 1; seed < 60; seed++)
            {
                var s = Chief(seed); set?.Invoke(s); Put(s, place); Assert.AreEqual("", s.SelfWhyNot(kind), kind); Self(s, kind); if (gained(s)) return s;
            }
            Assert.Fail(kind + ": 얻은 것이 없다"); return null;
        }

        [Test]
        public void 교육과_외무의_새_일은_저마다_얻는_것이_있다()
        {
            int rep = Chief(1).G.Rep; Did("lecture", "안도", null, s => s.G.Pupils > 0 && s.G.Rep > rep);
            foreach (var c in new[] { "us", "su", "cn" }) { int pick = new[] { "us", "su", "cn" }.ToList().IndexOf(c), was = Chief(1).SupportOf(c); Did("abroad", "안도", s => ((HeadlessView)s.View).Decide = r => r.Choices.Count >= 3 ? pick : 0, s => s.G.Pupils > 0 && s.G.Rep > rep && s.SupportOf(c) > was); }
            int fav = Chief(1).FavorOf("안도"); Did("rally", "안도", null, s => s.FavorOf("안도") > fav); int home = Chief(1).FavorOf("평양"); Did("spread", "안도", null, s => s.G.Rep > rep);
            var x = Did("lobby", "상하이", null, s => s.G.Patrons.Values.Sum() == 1); Assert.AreNotEqual("", x.SelfWhyNot("lobby"), "쉬는 동안에는 할 수 없다");
            Did("conf", "상하이", null, s => new[] { "us", "su", "cn" }.All(c => s.SupportOf(c) > Chief(1).SupportOf(c)));
            var air = x.Data.Places.Where(p => p.Value.Radio > 0 && !x.Risky(p.Key)).OrderBy(p => p.Value.Radio).First(); Assert.IsFalse(x.OnAir(air.Key), "아직 방송국이 없다");
            Did("radio", air.Key, s => s.G.Turn = GameSession.TurnOf(air.Value.Radio, 6), s => s.FavorOf("평양") > home);
        }

        [Test]
        public void 단체가_머무는_고을에서도_군벌과_교섭한다()
        {
            var s = Chief(4); s.G.Owner["왕청"] = "gil"; Assert.IsNotEmpty(s.OrgsAt("왕청")); foreach (var f in s.OrgsAt("왕청")) s.G.Relations[f] = 60;
            s.G.Relations["gil"] = 20; Assert.AreEqual("gil", s.TalkTo("왕청")); s.G.Relations["gil"] = 80; Assert.AreEqual(s.OrgsAt("왕청")[0], s.TalkTo("왕청"));
        }

        [Test]
        public void 일본군을_몰아낸_고을은_세력권이_된다()
        {
            var s = Chief(3); const string l = "신의주"; Assert.IsFalse(s.Held(l)); Assert.AreNotEqual(s.G.FactionId, s.FlagAt(l)); CollectionAssert.DoesNotContain(s.Reach(), l);
            s.G.Owner[l] = ""; s.G.Garrison[l] = 0; s.G.Taken[l] = s.G.Turn;
            Assert.AreEqual(s.G.FactionId, s.FlagAt(l)); StringAssert.Contains(s.Fac(s.G.FactionId).Name, s.LandName(l)); CollectionAssert.Contains(s.Reach(), l); CollectionAssert.AreEquivalent(new[] { "안도", l }, s.Lands()); Assert.AreEqual("", s.NoRecruit(l));
            s.G.Owner[l] = "joseon"; Assert.IsFalse(s.Held(l)); Assert.AreEqual("joseon", s.FlagAt(l)); CollectionAssert.AreEqual(new[] { "안도" }, s.Lands());
        }

        [Test]
        public void 빈_고을은_찾아가_편입하고_통합한_단체의_고을은_저절로_들어온다()
        {
            var s = Chief(3); string l = s.Data.PlaceNames.First(z => s.Vacant(z) && !s.Safe(z)); Put(s, l); int income = s.PlaceIncome(); Assert.IsTrue(s.CommandsAt("admin", l).Contains("annex")); Do(s, "annex");
            Assert.IsTrue(s.Freed(l)); Assert.AreEqual(2, s.G.Ap); Assert.AreEqual(income + s.Yield(l), s.PlaceIncome()); Assert.GreaterOrEqual(s.Yield(l), 3); Assert.IsFalse(s.CommandsAt("admin", l).Contains("annex"));
            foreach (var no in new[] { "용정", s.SeatOf("hong"), s.OurSeat }) { Put(s, no); Assert.IsFalse(s.CommandsAt("admin", no).Contains("annex"), no); Assert.IsFalse(s.CanAct("annex"), no); }
            string seat = s.SeatOf("hong"); s.G.Rep = 900; s.G.Relations["hong"] = 100; Put(s, seat); for (int i = 0; i < 40 && !s.Merged("hong"); i++) { s.G.Ap = 3; s.G.Relations["hong"] = 100; Do(s, "unify"); }
            Assert.IsTrue(s.Merged("hong")); Assert.IsTrue(s.Freed(seat)); Assert.AreEqual(s.G.FactionId, s.FlagAt(seat));
            s.G.Owner[seat] = "gil"; s.G.Turn = 5; for (int i = 0; i < 3; i++) s.EndTurn().GetAwaiter().GetResult(); Assert.IsTrue(s.G.Owner[seat] == "gil" || s.Risky(seat)); // 군벌의 땅에서도 탈 없이 흘러간다
        }

        [Test]
        public void 중국과_일본의_세력권은_역사를_따르고_빈_고을과_독립군은_남는다()
        {
            var s = Start(Options("man", "", "", "normal"), 7); ((HeadlessView)s.View).Decide = r => r.Choices.FindLastIndex(c => !c.Off);
            var empty = s.Data.Places.Where(p => p.Value.Owner == "" && p.Value.Fall == 0).Select(p => p.Key).ToList(); CollectionAssert.IsSubsetOf(new[] { "훈춘", "안도", "청산리", "밀산", "나자구", "무송", "통화", "반석", "돈화", "주하", "목릉", "의란", "신한촌" }, empty); CollectionAssert.DoesNotContain(empty, "하바롭스크"); CollectionAssert.DoesNotContain(empty, "자유시");
            foreach (var p in s.Data.Places) { Assert.IsFalse(p.Value.Region == "중국" && p.Value.Owner == "", p.Key); foreach (var z in p.Value.Reign) Assert.IsTrue(s.Data.Factions.ContainsKey(z.Who)); CollectionAssert.AreEqual(p.Value.Reign.Select(z => z.At).OrderBy(z => z), p.Value.Reign.Select(z => z.At)); if (p.Value.Reign.Length > 0) CollectionAssert.DoesNotContain(empty, p.Key); }
            var seats = s.Data.KoreanFactions.Where(f => f != "imsi").ToDictionary(f => f, s.SeatOf);
            var want = new Dictionary<int, string[]>
            {
                [1] = new[] { "베이징:anhwi", "난징:jik", "광저우:seonam", "길림:gil", "하바롭스크:rus", "자유시:rus", "니콜리스크:pojo" }, [GameSession.TurnOf(1923, 6)] = new[] { "베이징:jik", "광저우:gmd", "충칭:seonam", "하바롭스크:rus", "니콜리스크:rus" }, [GameSession.TurnOf(1925, 6)] = new[] { "베이징:bong", "난징:bong", "항저우:jik" },
                [GameSession.TurnOf(1929, 1)] = new[] { "베이징:gmd", "난징:gmd", "봉천:bong", "하얼빈:gil" }, [GameSession.TurnOf(1932, 6)] = new[] { "봉천:gwandong", "하얼빈:gwandong", "집안:gwandong", "베이징:bong" }, [GameSession.TurnOf(1939, 1)] = new[] { "베이징:jina", "난징:jina", "우한:jina", "충칭:gmd", "시안:gmd" }, [GameSession.TurnOf(1945, 7, true)] = new[] { "류저우:gmd", "상하이:jina" },
            };
            int seen = 0;
            for (int n = 0; n < 620 && !s.G.Over; n++)
            {
                if (want.TryGetValue(s.G.Turn, out var w)) { seen++; foreach (var x in w) { var p = x.Split(':'); Assert.AreEqual(p[1], s.Own(p[0]), $"{s.G.Turn} {p[0]}"); } }
                foreach (var l in empty) Assert.AreEqual("", s.Own(l), $"{s.G.Turn} {l}"); foreach (var f in seats) { Assert.IsTrue(s.Alive(f.Key), $"{s.G.Turn} {f.Key}"); Assert.AreEqual(f.Value, s.SeatOf(f.Key), $"{s.G.Turn} {f.Key}"); }
                s.G.Ap = 0; s.EndTurn().GetAwaiter().GetResult();
            }
            Assert.AreEqual(want.Count, seen, $"{s.G.Turn} {s.G.Ending}");
        }

        [Test]
        public void 비어_있던_러시아_도시의_저장을_이어_한다()
        {
            foreach (var turn in new[] { 5, GameSession.TurnOf(1925, 1) })
            {
                var s = Chief(3); s.G.Version = 12; s.G.Turn = turn; foreach (var l in new[] { "하바롭스크", "자유시" }) { s.G.Owner[l] = ""; s.G.Garrison[l] = 0; } s.G.Taken["자유시"] = 2; if (turn > 60) s.G.Owner["니콜리스크"] = ""; s.G.Factions.Remove("rus"); s.G.Relations.Remove("rus");
                var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.AreEqual("rus", u.Own("하바롭스크")); Assert.IsTrue(u.Freed("자유시")); Assert.AreEqual("", u.Own("자유시")); Assert.AreEqual(turn > 60 ? "rus" : "pojo", u.Own("니콜리스크"));
                Assert.AreEqual(turn > 60 ? "소련" : "러시아 혁명정부", u.Fac("rus").Name); Assert.IsTrue(u.Rel("rus").HasValue); Assert.IsFalse(u.Vacant("하바롭스크")); Assert.IsTrue(u.Vacant("밀산")); Assert.AreEqual("중국 땅", u.LandName("밀산")); CollectionAssert.Contains(u.Partners(), "rus"); u.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(u.Busy);
            }
        }

        [Test]
        public void 만주를_잃은_군벌의_자리는_국민당이_잇는다()
        {
            var s = Chief(4); s.G.Relations["bong"] = 70; s.G.Relations["gmd"] = 20; Assert.AreEqual("봉천군벌, 길림군벌", string.Join(", ", new[] { "bong", "gil" }.Select(f => s.Fac(f).Name))); StringAssert.Contains("봉천군벌, 길림군벌", s.Paths()[1].Hint);
            ((HeadlessView)s.View).Decide = q => q.Choices.FindLastIndex(c => !c.Off); s.G.Turn = GameSession.TurnOf(1931, 9); s.G.Morale = 90; s.G.Members = 60; s.EndTurn().GetAwaiter().GetResult();
            Assert.AreEqual("gwandong", s.Own("봉천")); Assert.GreaterOrEqual(s.G.Relations["gmd"], 60); StringAssert.Contains("국민당", s.Paths()[1].Hint); StringAssert.DoesNotContain("봉천군벌", s.Paths()[1].Hint);
        }

        [Test]
        public void 주인이_없던_중국_도시의_저장을_이어_한다()
        {
            foreach (var turn in new[] { 5, GameSession.TurnOf(1929, 1), GameSession.TurnOf(1934, 1), GameSession.TurnOf(1943, 1) })
            {
                var s = Chief(3); s.G.Version = 11; s.G.Turn = turn; foreach (var p in s.Data.Places) if (p.Value.Region == "중국") { s.G.Owner[p.Key] = p.Value.Fall != 0 && p.Value.Fall <= turn ? "jina" : ""; s.G.Garrison[p.Key] = 0; } foreach (var f in new[] { "jik", "anhwi", "seonam", "gmd" }) { s.G.Factions.Remove(f); s.G.Relations.Remove(f); }
                s.G.Taken["시안"] = 2; s.G.Hq["gukhoe"] = "밀산"; s.G.Owner["신한촌"] = "pojo";
                var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.IsTrue(u.Freed("시안")); Assert.IsFalse(u.Data.Places.Any(p => p.Value.Region == "중국" && u.Own(p.Key) == "")); Assert.AreEqual("신한촌", u.SeatOf("gukhoe")); Assert.AreEqual("", u.Own("신한촌"));
                Assert.AreEqual(turn < 278 ? "bong" : "gwandong", u.Own("봉천")); Assert.AreEqual(turn > 500, u.Risky("난징")); Assert.IsTrue(u.Rel("gmd").HasValue); u.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(u.Busy);
            }
        }

        [Test]
        public void 땅을_다스리던_옛_저장은_세력권으로_바뀐다()
        {
            var s = Chief(3); s.G.Version = 9; foreach (var h in s.G.Hq.ToList()) { s.G.Owner[h.Value] = h.Key; s.G.Garrison[h.Value] = 9; } s.G.Owner["안도"] = s.G.Owner["신의주"] = "me"; s.G.Taken.Clear(); s.G.Hq.Clear(); s.G.Guards.Clear();
            var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.IsTrue(u.Freed("안도")); Assert.IsFalse(u.G.Hq.ContainsKey("me")); Assert.IsTrue(u.Freed("신의주"));
            Assert.IsFalse(u.G.Owner.Values.Any(f => f == "me" || (f != "" && u.Fac(f).Side == "K"))); foreach (var f in u.Data.KoreanFactions.Where(u.Alive)) Assert.AreNotEqual("", u.SeatOf(f), f); u.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(u.Busy);
        }

        // ── 단체의 특수작전과 외교 ──
        static void Do(GameSession s, string k) { Assert.AreEqual("", s.Why(k), k); s.Act(k).GetAwaiter().GetResult(); Assert.IsFalse(s.Busy, k); }

        [Test]
        public void 단체의_특수작전은_단체가_돕는다()
        {
            var s = Start(Options("man", "gunjeong", "", "normal"), 5); var v = (HeadlessView)s.View; Assert.AreEqual(s.OurSeat, s.G.Location); s.G.Ap = 3; s.G.Funds = 300; s.Me.Rank = 0;
            Assert.IsTrue(GameSession.IsGroupWork("mandate")); Assert.IsFalse(GameSession.IsGroupWork("covert")); Assert.IsTrue(s.CommandsAt("state", s.G.Location).Contains("mandate"));
            v.Decide = r => 0; Do(s, "mandate"); Assert.IsTrue(s.TeamOp); Assert.Less(s.G.Funds, 300); Assert.AreEqual(1, s.G.Plot.Clue); Assert.AreNotEqual("", s.Mate); var mate = s.Mate; Assert.IsFalse(s.Idle(mate));
            var id = s.G.Op; int with = s.StrikeChance(id); s.G.Plot.Mate = ""; Assert.Less(s.StrikeChance(id), with); s.G.Plot.Mate = mate;
            var t = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(t.Restore(s.Serialize())); Assert.AreEqual(mate, t.Mate);
            v.Decide = r => r.Title == "검문" ? r.Choices.FindIndex(c => c.Text.StartsWith("밤을")) : 0; CollectionAssert.DoesNotContain(Prepare(s), "fund");
            s.G.Ap = 3; s.G.Heat = 0; Do(s, "strike"); Assert.IsFalse(s.InOp); if (!s.G.Over) Assert.GreaterOrEqual(s.Man(mate).Task, 0);
            var away = Start(Options("man", "gunjeong", "", "normal"), 5); Put(away, "연길"); Assert.IsTrue(away.CommandsAt("state", "연길").Contains("mandate")); Assert.AreNotEqual("", away.Why("mandate")); Assert.AreEqual("", away.Why("covert"));
        }

        [Test]
        public void 단체의_명으로_붙잡혀도_이야기는_이어진다()
        {
            var seen = new HashSet<string>();
            for (int seed = 1; seed < 60 && seen.Count < 4; seed++)
            {
                var s = Start(Options("man", "gunjeong", "", "normal"), seed); var v = (HeadlessView)s.View; s.G.Funds = 300; s.G.Ap = 3; v.Decide = r => 0; Do(s, "mandate"); v.Decide = r => r.Title == "검문" ? r.Choices.FindIndex(c => c.Text.StartsWith("밤을")) : 0; Prepare(s);
                var id = s.G.Op; s.G.Ap = 3; s.G.Heat = 0; Do(s, "strike"); Assert.IsFalse(s.G.Over); bool ok = s.G.Strikes.Contains(id); if (s.InJail) Assert.AreEqual(ok ? s.Data.Finale.JailTurns + 2 : s.Data.Finale.JailTurns - 1, s.G.Jail); seen.Add($"{ok} {s.InJail}");
            }
            Assert.AreEqual(4, seen.Count, string.Join(",", seen));
        }

        [Test]
        public void 대표는_특수임무를_맡기고_결과를_듣는다()
        {
            var seen = new HashSet<string>();
            for (int seed = 1; seed < 40; seed++)
            {
                var s = Chief(seed); var v = (HeadlessView)s.View; s.G.Funds = 500; s.G.Heat = 0; s.G.Ap = 3; Assert.IsFalse(s.CommandsAt("state", s.G.Location).Contains("covert")); v.Decide = r => r.Choices.FindIndex(c => !c.Off);
                Do(s, "squad"); var x = s.G.Tasks.Single(z => z.Kind == "strike"); Assert.IsFalse(s.InOp); foreach (var i in x.Who) StringAssert.Contains("특수임무", s.Doing(i)); Assert.AreNotEqual("", s.Why("squad")); int fav = s.FavorOf(x.Location), rep = s.G.Rep;
                var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.AreEqual(1, u.G.Tasks.Count(z => z.Kind == "strike"));
                for (int n = 0; n < 12 && s.G.Tasks.Contains(x) && !s.G.Over; n++) { s.G.Morale = 70; s.EndTurn().GetAwaiter().GetResult(); } Assert.IsFalse(s.G.Tasks.Contains(x));
                bool ok = s.G.Strikes.Contains(x.Arg); seen.Add((ok ? "성공" : "실패") + (x.Who.Any(i => s.Man(i).Jail > 0) ? "체포" : "탈출")); if (ok) Assert.Greater(s.FavorOf(x.Location), fav); Assert.IsFalse(s.G.Captive); foreach (var i in x.Who) Assert.AreNotEqual(x.Id, s.Man(i).Task);
            }
            Assert.GreaterOrEqual(seen.Count, 3, string.Join(",", seen));
        }

        [Test]
        public void 어디서든_모든_단체와_군벌이_외교_상대로_보인다()
        {
            var s = Chief(3); foreach (var l in s.Data.PlaceNames) { Put(s, l); Assert.IsTrue(s.CommandsAt("foreign", l).Contains("talk"), l); }
            var L = s.Partners(); CollectionAssert.AreEquivalent(s.Data.KoreanFactions.Where(f => f != s.G.FactionId && s.Alive(f)).Concat(new[] { "jik", "anhwi", "seonam", "bong", "gil", "rus" }), L); foreach (var f in L) Assert.AreNotEqual("", s.MeetAt(f), f);
            Assert.IsEmpty(Start(Options("man", "", "", "normal"), 3).Partners());
        }

        /// <summary>그 상대와 이름이 word로 시작하는 일을 한다. 할 수 없으면 false</summary>
        static bool Deal(GameSession s, string f, string word)
        {
            bool did = false; ((HeadlessView)s.View).Decide = r => { int i = r.Title == s.Fac(f).Name ? r.Choices.FindIndex(c => c.Text.StartsWith(word)) : 0; if (r.Title != s.Fac(f).Name) return 0; Assert.GreaterOrEqual(i, 0, word); if (r.Choices[i].Off) return r.Choices.Count - 1; did = true; return i; };
            s.G.Ap = 3; s.Parley(f).GetAwaiter().GetResult(); Assert.IsFalse(s.Busy); return did;
        }

        [Test]
        public void 외교는_관계와_거리에_따라_열린다()
        {
            var s = Chief(3); Put(s, "안도"); s.G.Funds = 500; s.G.Horses = 5; var r = s.G.Relations; r["hong"] = 10; r["gil"] = 10;
            Assert.IsFalse(Deal(s, "hong", "정보를")); r["hong"] = 35; int intel = s.G.Intel; Assert.IsTrue(Deal(s, "hong", "정보를")); Assert.AreEqual(intel + 2, s.G.Intel); Assert.AreEqual(37, r["hong"]); Assert.IsFalse(Deal(s, "hong", "정보를"), "쉬는 동안");
            Assert.IsTrue(Deal(s, "hong", "군자금을 보탠다")); Assert.AreEqual(44, r["hong"]); Assert.IsTrue(Deal(s, "hong", "군마를")); Assert.IsTrue(s.Allied("hong"));
            Assert.IsFalse(Deal(s, "hong", "공동 작전"), "찾아가야 한다"); Put(s, s.SeatOf("hong")); Assert.IsTrue(Deal(s, "hong", "공동 작전")); Assert.Greater(s.PactLeft("hong"), 0); Assert.AreEqual(1, s.BattlePacts);
            int funds = s.G.Funds, was = r["hong"]; Assert.IsTrue(Deal(s, "hong", "군자금을 청한다")); Assert.Greater(s.G.Funds, funds); Assert.AreEqual(was - 8, r["hong"]);
            r["gil"] = 55; Put(s, s.MeetAt("gil")); int arms = s.G.Arms; Assert.IsTrue(Deal(s, "gil", "무기를")); Assert.AreEqual(arms + 1, s.G.Arms); Assert.IsTrue(Deal(s, "gil", "통행")); Assert.IsTrue(s.Shielded(s.G.Location));
            var man = Start(Options("man", "gunjeong", "", "normal"), 3); man.Me.Rank = 0; man.G.Funds = 500; Assert.IsFalse(Deal(man, "hong", "서신")); man.Me.Rank = 1; Assert.IsTrue(Deal(man, "hong", "서신")); Assert.IsFalse(Deal(man, "hong", "군자금을 청한다"));
            for (int n = 0; n < GameSession.PactTurns && !s.G.Over; n++) { s.G.Morale = 70; ((HeadlessView)s.View).Decide = q => q.Choices.FindIndex(c => !c.Off); s.EndTurn().GetAwaiter().GetResult(); }
            var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize()));
        }

        [Test]
        public void 무소속은_단체의_편지를_나른다()
        {
            var s = Start(Options("man", "", "", "normal"), 3); ((HeadlessView)s.View).Decide = r => 0; Put(s, s.SeatOf("hong")); Do(s, "courier"); Assert.AreNotEqual("", s.LetterTo); Assert.AreNotEqual("", s.Why("courier"));
            int purse = s.G.Purse, rep = s.G.Rep; Put(s, s.SeatOf(s.LetterTo)); Do(s, "courier"); Assert.AreEqual("", s.LetterTo); Assert.Greater(s.G.Purse, purse); Assert.Greater(s.G.Rep, rep);
        }

        [Test]
        public void 커서는_단추와_빈_곳에서_모양이_다르다()
        {
            foreach (var k in Pointer.Tips) { var t = Pointer.Art(k.Key); Assert.IsNotNull(t, k.Key); Assert.AreEqual(32, t.width); Assert.AreEqual(32, t.height); Assert.IsTrue(t.isReadable, k.Key); Assert.Greater(t.GetPixel((int)k.Value.x, 31 - (int)k.Value.y).a, .5f, k.Key + ": 가리키는 점이 그림 밖이다"); }
            Assert.IsFalse(Pointer.Pressable(null, UnityEngine.Vector2.zero));
        }

        [Test]
        public void 직접_하는_임무도_턴이_지나야_끝난다()
        {
            void End(GameSession z) => z.EndTurn().GetAwaiter().GetResult();
            foreach (var k in new[] { "donate", "patrol" }) // 한 턴짜리: 턴을 마치면 끝나고, 그사이 떠나도 된다
            {
                var s = Chief(3); s.G.Duty = null; s.G.Morale = 40; int funds = s.G.Funds, heat = s.G.Heat, bas = s.G.Base["안도"];
                (s.IsAction(k) ? s.Act(k) : s.DoSelf(k)).GetAwaiter().GetResult();
                Assert.AreEqual(1, s.OnHand().Count, k); Assert.AreEqual(funds, s.G.Funds); Assert.AreEqual(heat, s.G.Heat); Assert.AreEqual(bas, s.G.Base["안도"]); Assert.Less(s.G.Ap, 3); Assert.IsFalse(s.Tied); Assert.AreNotEqual("", s.Working());
                Assert.IsFalse(GameSession.Ministries.Any(m => s.CommandsAt(m, "안도").Contains(k)), "하는 동안에는 숨는다"); Assert.IsEmpty(s.Away()); Assert.AreNotEqual("", s.Why("covert"));
                var far = s.Pl("안도").Adjacent.First(s.CanGo); s.G.Hunters.Clear(); s.Travel(far).GetAwaiter().GetResult(); var at = s.G.Location; typeof(GameSession).GetMethod("Work", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(s, new object[] { new List<TaskReport>() });
                Assert.IsEmpty(s.OnHand()); Assert.AreEqual(at, s.G.Location, "일이 끝나도 떠난 고을로 되돌아가지 않는다");
            }
            foreach (var (k, place) in new[] { ("overseas", ""), ("mgun", ""), ("conf", "상하이") }) // 여러 턴짜리: 고을에 머물러야 한다
            {
                string town = place; var s = Chief(3); if (town == "") town = s.Data.PlaceNames.FirstOrDefault(l => { Put(s, l); return s.SelfWhyNot(k) == ""; }); Assert.IsNotNull(town, k); Put(s, town); s.G.Ap = 3; Assert.AreEqual("", s.SelfWhyNot(k), k); int days = s.SelfDays(k); Assert.Greater(days, 1, k);
                s.DoSelf(k).GetAwaiter().GetResult(); Assert.IsTrue(s.Tied); s.G.Ap = 3; Assert.IsEmpty(s.Roads(town)); Assert.IsFalse(s.Data.PlaceNames.Any(s.CanGo)); Assert.IsFalse(s.Travel(s.Pl(town).Adjacent.First()).GetAwaiter().GetResult()); Assert.AreEqual(town, s.G.Location);
                var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.IsTrue(u.Tied);
                End(s); if (s.G.Over) continue; if (s.G.Location == town && !s.InJail) { Assert.AreEqual(days - 1, s.OnHand().Single().Left, k); Assert.LessOrEqual(s.G.Ap, 2); }
                u.Recall(u.OnHand().Single().Id); Assert.IsFalse(u.Tied); Assert.IsNotEmpty(u.Roads(town)); // 그만두면 다시 떠날 수 있다
                s = Chief(3); Put(s, town); s.G.Ap = 3; s.DoSelf(k).GetAwaiter().GetResult(); Put(s, s.Pl(town).Adjacent.First()); End(s); Assert.IsEmpty(s.OnHand(), "쫓겨나면 일을 접는다");
            }
            var b = Chief(3); Assert.IsTrue(b.OpenBusiness("안도")); Assert.AreEqual(0, b.BusinessIncome(b.BusinessAt("안도"), true)); Assert.AreNotEqual("", b.Why("biz")); End(b); Assert.Greater(b.BusinessIncome(b.BusinessAt("안도"), true), 0, "다음 턴에 문을 연다");
        }

        [Test]
        public void 보낸_임무는_돌아올_때까지_숨는다()
        {
            var s = Chief(3); s.G.Funds = 900; s.G.Ap = 3; s.G.Duty = null; string L = s.G.Location, far = s.Pl(L).Adjacent.First(); bool Seen(string k) => GameSession.Ministries.Any(m => s.CommandsAt(m, L).Contains(k));
            Assert.IsTrue(Seen("donate")); Assert.IsTrue(s.Order("donate", new[] { s.Crew().First(s.Idle) }, L));
            Assert.IsTrue(s.Sent("donate")); Assert.IsFalse(Seen("donate")); Assert.IsNull(s.DutyPlace("funds")); Assert.IsNotNull(s.DutyPlace("members")); Assert.AreNotEqual("", s.SelfWhyNot("donate")); Assert.AreEqual(1, s.Away().Count);
            foreach (var l in new[] { L, far }) Assert.IsFalse(s.Order("donate", new[] { s.Crew().First(s.Idle) }, l)); // 다른 고을로도 겹쳐 보낼 수 없다
            Assert.IsTrue(Seen("enlist")); s.Recall(s.G.Tasks.Single().Id); Assert.IsTrue(Seen("donate")); Assert.AreEqual("", s.SelfWhyNot("donate"));
            Assert.IsTrue(Seen("squad")); ((HeadlessView)s.View).Decide = r => r.Choices.FindIndex(c => !c.Off); Do(s, "squad"); var x = s.G.Tasks.Single(); Assert.IsFalse(Seen("squad")); Assert.IsFalse(s.TargetsAt(x.Location).Contains(x.Arg));
            var f = s.Partners().First(z => s.MeetAt(z) != "" && s.TalksAt(s.MeetAt(z)).Contains(z)); Assert.IsTrue(s.Order("dip", new[] { s.Crew().First(s.Idle) }, s.MeetAt(f), f)); Assert.IsFalse(s.TalksAt(s.MeetAt(f)).Contains(f)); Assert.IsFalse(s.Sent("dip"));
        }

        [Test]
        public void 파견은_부서로_나뉘고_세력_범위로만_보낸다()
        {
            var s = Chief(3); s.G.Funds = 900; s.G.Duty = null; var keys = GameSession.Errands.SelectMany(e => e.keys).ToList();
            CollectionAssert.AreEquivalent(s.Data.Tasks.Keys, keys); CollectionAssert.AreEquivalent(GameSession.Ministries, GameSession.Errands.Select(e => e.spot).Distinct());
            foreach (var l in s.Data.PlaceNames) foreach (var m in GameSession.Ministries) foreach (var (head, ks) in s.Menu(m, l)) foreach (var k in ks.Where(k => !s.IsAction(k))) Assert.IsTrue(GameSession.Errands.Any(e => e.spot == m && e.head == head && e.keys.Contains(k)), k + ": 메뉴와 파견의 갈래가 다르다");
            var R = s.Reach(); Assert.AreEqual(s.OurSeat, R[0]); Assert.IsFalse(R.Any(s.Risky)); var who = new[] { s.Crew().First(s.Idle) };
            foreach (var k in keys.Where(k => GameSession.DeskOf(k) != "foreign")) CollectionAssert.IsSubsetOf(s.PostsFor(k), R, k);
            var far = s.Data.PlaceNames.First(l => !R.Contains(l) && s.WhyNot("donate", l) == ""); Assert.IsFalse(s.Order("donate", who, far));
            s.G.Businesses.Add(new Business { Id = 999, Kind = s.Pl(far).Trade, Location = far }); Assert.Contains(far, s.Reach()); Assert.IsTrue(s.Order("donate", who, far)); s.Recall(s.G.Tasks.Single().Id);
            CollectionAssert.AreEquivalent(s.Partners().Where(f => s.Rel(f) < 100), s.Envoys()); Assert.IsTrue(s.Envoys().Any(f => !R.Contains(s.MeetAt(f))));
            foreach (var f in s.Envoys()) { Assert.IsTrue(s.Order("dip", who, s.MeetAt(f), f), f); s.Recall(s.G.Tasks.Single().Id); }
        }

        [Test]
        public void 고를_수_없는_일은_보이지_않는다()
        {
            var s = Chief(3); s.G.Duty = null; string L = s.G.Location; IEnumerable<string> Seen() => GameSession.Ministries.SelectMany(m => s.OpenMenu(m, L)).SelectMany(g => g.keys);
            Assert.IsTrue(Seen().Contains("orders")); Assert.IsTrue(Seen().Contains("enlist")); Assert.IsNotEmpty(s.Roads(L)); foreach (var k in Seen()) Assert.IsTrue(s.Usable(k, L), k);
            s.G.Ap = 0; Assert.IsFalse(Seen().Contains("enlist")); Assert.IsTrue(Seen().Contains("orders")); Assert.IsEmpty(s.Roads(L)); // 파견은 행동력을 쓰지 않는다
            foreach (var k in Seen()) Assert.IsTrue(s.IsAction(k) && s.Actions[k].Ap == 0, k);
            foreach (var i in s.Crew()) s.Man(i).Hurt = 3; Assert.IsFalse(Seen().Contains("orders")); Assert.IsFalse(Seen().Contains("squad")); // 보낼 동지가 없으면 파견도 없다
            s.G.Funds = 0; s.G.Businesses.Clear(); Assert.IsFalse(s.SpotOpen("money", L)); Assert.IsFalse(s.SpotOpen("state", L)); string far = s.Pl(L).Adjacent.First(); foreach (var m in GameSession.Ministries.Where(m => m != "admin")) Assert.IsFalse(s.SpotOpen(m, far) && m != "money", m);
            var man = Start(Options("man", "gunjeong", "", "normal"), 3); man.G.Ap = 3; Assert.IsFalse(man.OpenMenu("admin", man.G.Location).Any(g => g.keys.Contains("orders")));
        }

        [Test]
        public void 고을에_수비대를_따로_두지_않는다()
        {
            var s = Chief(3); Assert.IsFalse(s.IsAction("gar")); Assert.IsTrue(s.CommandsAt("state", s.G.Location).Contains("enlist")); Assert.IsFalse(s.CommandsAt("admin", s.G.Location).Contains("enlist"));
            s.G.Members = 12; int few = s.GuardAt(s.OurSeat); s.G.Members = 60; Assert.Greater(s.GuardAt(s.OurSeat), few); // 대원이 많을수록 고을을 잘 지킨다
            s.G.Owner["신의주"] = ""; s.G.Taken["신의주"] = s.G.Turn; s.G.Garrison["신의주"] = 14; s.G.Guards["me"] = 15; s.G.Version = 10; s.G.Taken.Remove("안도"); s.G.Hq["me"] = "안도";
            var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.AreEqual(80, u.G.Members); Assert.AreEqual(0, u.G.Garrison["신의주"]); // 옛 저장의 경비는 본대로 돌아온다
            var again = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(again.Restore(u.Serialize())); Assert.AreEqual(80, again.G.Members);
        }

        [Test]
        public void 장소_때문에_숨은_일은_갈_곳을_알린다()
        {
            var s = Chief(3); s.G.Duty = null; Assert.IsFalse(s.Elsewhere("state", s.G.Location).Any(x => x.name == "대원 모집")); Put(s, "혜산"); Assert.IsTrue(s.Risky("혜산"));
            Assert.IsFalse(s.OpenMenu("state", "혜산").Any(g => g.keys.Contains("enlist"))); var far = s.Elsewhere("state", "혜산");
            foreach (var n in new[] { "대원 모집", "부대 훈련" }) { var x = far.Single(z => z.name == n); Assert.IsFalse(s.Risky(x.near), x.near); }
            Assert.AreEqual("", s.WhyNot("enlist", far.Single(z => z.name == "대원 모집").near, true));
        }

        [Test]
        public void 처지마다_네_부서에_할_일이_있다()
        {
            void Look(GameSession s, string who) { foreach (var m in GameSession.Ministries) Assert.IsNotEmpty(s.Data.PlaceNames.SelectMany(l => s.CommandsAt(m, l)), $"{who} {m}"); }
            Look(Start(Options("man", "", "", "normal"), 3), "무소속"); for (int r = 0; r < 6; r++) { var s = Start(Options("man", "gunjeong", "", "normal"), 3); s.Me.Rank = r; Look(s, $"신분 {r}"); Assert.IsTrue(s.CommandsAt("state", "왕청").Contains("mandate")); } var c = Chief(3); Look(c, "대표"); Assert.IsTrue(c.CommandsAt("admin", "안도").Contains("squad"));
            foreach (var d in c.Data.Work.Duties.Keys) Assert.IsTrue(c.Data.Dialogue.Duty.ContainsKey(d), d);
        }

        // ── 부서, 미주, 이벤트 미션, 저장 ──
        [Test]
        public void 모든_명령이_한_부서에만_있다()
        {
            var seen = new Dictionary<string, HashSet<string>>(); var home = new Dictionary<string, string> { ["duty"] = "admin", ["enlist"] = "state", ["annex"] = "admin", ["op"] = "state", ["drill"] = "state", ["rifle"] = "state", ["scout"] = "state", ["covert"] = "state", ["donate"] = "money", ["smuggle"] = "money", ["biz"] = "money", ["rob"] = "money", ["work"] = "money", ["self"] = "admin", ["lecture"] = "admin", ["abroad"] = "admin", ["rally"] = "foreign", ["radio"] = "foreign", ["conf"] = "foreign", ["lobby"] = "foreign", ["rescue"] = "state", ["us"] = "foreign", ["su"] = "foreign", ["cn"] = "foreign", ["dip"] = "foreign", ["unify"] = "foreign", ["spread"] = "foreign" };
            void Look(GameSession s) { foreach (var l in s.Data.PlaceNames) foreach (var spot in GameSession.SpotKeys) { var a = s.CommandsAt(spot, l); Assert.AreEqual(a.Count, a.Distinct().Count()); foreach (var c in a) { if (!seen.ContainsKey(c)) seen[c] = new HashSet<string>(); seen[c].Add(spot); } } }
            var x = Start(Options("man", "gunjeong", "", "normal"), 3); x.G.Heat = 10; x.Me.Rank = 1; Look(x); x.Me.Rank = 5; Look(x); var held = x.Crew()[0]; x.Man(held).Jail = 3; Look(x); x.Man(held).Jail = 0; Look(Start(Options("man", "", "", "normal"), 3)); Look(Start(Options("lord", "", "안도", "normal"), 3)); Look(OnMission("", 7));
            foreach (var c in seen) Assert.AreEqual(1, c.Value.Count, c.Key); foreach (var h in home) Assert.AreEqual(h.Value, seen[h.Key].Single(), h.Key);
            CollectionAssert.IsSubsetOf(x.Data.Tasks.Keys.Where(k => k != "hire" && k != "hide"), seen.Keys); CollectionAssert.IsSubsetOf(x.Actions.Keys.Where(k => k != "raid"), seen.Keys);
        }

        [Test]
        public void 미주의_단체에서_시작해_태평양을_건넌다()
        {
            foreach (var (f, l) in new[] { ("gumi", "워싱턴"), ("willow", "캘리포니아"), ("hawaii", "하와이") })
            {
                var s = Start(Options("man", f, "", "easy"), 4); Assert.AreEqual(l, s.G.Location); Assert.IsTrue(s.MineAt(l)); Assert.IsTrue(s.Safe(l)); Assert.GreaterOrEqual(s.Mine().Count, 2);
                s.G.Location = s.Me.Location = "하와이"; s.G.Ap = 2; Assert.IsFalse(s.CanGo("상하이")); Assert.IsFalse(s.Travel("상하이").GetAwaiter().GetResult()); Assert.AreEqual("하와이", s.G.Location); Assert.AreEqual(2, s.G.Ap); Assert.AreEqual("상하이", s.G.Destination);
                s.G.Ap = 3; Assert.IsTrue(s.Travel("상하이").GetAwaiter().GetResult()); Assert.AreEqual(0, s.G.Ap); Assert.IsFalse(s.Busy);
            }
            var w = Start(Options("man", "gumi", "", "easy"), 4); int Gain(string at) => w.Plan("us", new[] { GameSession.G_Hero }, at).Effects.Get("sup:us"); Assert.Greater(Gain("워싱턴"), Gain("상하이"));
        }

        [Test]
        public void 미주_단체가_없어도_경성_연합은_이루어진다()
        {
            var s = Start(Options("lord", "", "안도", "normal"), 4); foreach (var f in s.Data.FactionIds) if (s.G.Relations.ContainsKey(f)) s.G.Relations[f] = s.Data.Factions[f].Far ? 0 : 80;
            Assert.IsTrue(s.United); s.G.Relations["hong"] = 10; Assert.IsFalse(s.United);
        }

        [TestCase("napko")]
        [TestCase("eagle")]
        public void 이벤트_미션이_미국의_지지를_크게_움직인다(string id)
        {
            var d = GameAssets.LoadData(); int turn = d.Events.Story.Single(e => e.Value.Mission == id).Key; var m = d.Missions[id]; Assert.AreEqual(m.Steps.Count + 1, m.Reward.Length); Assert.AreEqual(m.Reward.Length, m.Ends.Count);
            foreach (var x in m.Steps) Assert.IsNotNull(Resources.Load<Texture2D>("Art/Scenes/" + x.Art), x.Name); var results = new HashSet<int>();
            foreach (var pick in new[] { 0, 1, 2 }) for (int seed = 1; seed <= 14; seed++)
            {
                var s = Start(Options("man", "imsi", "", "easy"), seed); s.G.Support["us"] = 40; s.G.Purse = 100; s.G.LateReforms.Clear(); int at = 0; string end = null;
                ((HeadlessView)s.View).Decide = r => { if (r.Date.StartsWith("이벤트 미션")) { at = s.SupportOf("us"); Assert.AreEqual(3, r.Choices.Count); Assert.IsFalse(r.Choices[pick].Off); return pick; } var e = m.Ends.FindIndex(z => z.Title == r.Title); if (e >= 0) { end = r.Title; Assert.AreEqual(m.Reward[e], s.SupportOf("us") - at); Assert.IsTrue(r.Blocks.Any(b => b.Kind == Block.Type.Ledger)); results.Add(e); } return r.Choices.FindIndex(c => !c.Off); };
                Skip(s, turn); Assert.IsFalse(s.Busy); Assert.Greater(at, 0); if (pick == 2) { Assert.IsNull(end); Assert.AreEqual(m.Refuse, s.SupportOf("us") - at); } else Assert.IsNotNull(end);
            }
            Assert.GreaterOrEqual(results.Count, 3); Assert.GreaterOrEqual(m.Reward.Last(), 30);
        }

        [Test]
        public void 미주가_없던_때의_저장을_이어_한다()
        {
            var s = Start(Options("man", "gunjeong", "", "normal"), 3); s.G.Version = 8; s.G.DestinationSpot = "tavern"; string[] far = { "gumi", "willow", "hawaii" }; s.G.Factions["hong"].Relations = new Dictionary<string, int> { ["imsi"] = 33 };
            foreach (var f in far) { s.G.Factions.Remove(f); s.G.Relations.Remove(f); foreach (var i in new[] { f, f + "2" }) s.G.Men.Remove(i); } foreach (var l in new[] { "워싱턴", "캘리포니아", "하와이" }) { s.G.Owner.Remove(l); s.G.Garrison.Remove(l); s.G.Base.Remove(l); }
            var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.AreEqual(GameState.CurrentVersion, u.G.Version); Assert.AreEqual("state", u.G.DestinationSpot); Assert.AreEqual(33, u.G.Factions["hong"].Relations["imsi"]);
            foreach (var f in far) { Assert.IsTrue(u.Alive(f)); Assert.IsNotNull(u.Rel(f)); Assert.AreEqual(Status.Npc, u.G.Men[f].Status); Assert.IsTrue(u.G.Factions["hong"].Relations.ContainsKey(f)); } u.EndTurn().GetAwaiter().GetResult(); Assert.IsFalse(u.Busy);
        }

        [Test]
        public void 임시정부가_남기로_한_저장은_옮겨지지_않는다()
        {
            var s = Start(Options("man", "imsi", "", "normal"), 3); s.G.Version = 8; s.G.Turn = GameSession.TurnOf(1936, 1); var u = new GameSession(s.Data, new HeadlessView { Data = s.Data }, 1); Assert.IsTrue(u.Restore(s.Serialize())); Assert.AreEqual("상하이", u.G.Seat);
        }

        [Test]
        public void 저장은_아홉_자리에_따로_남는다()
        {
            var old = SaveStore.Folder; var dir = Path.Combine(Path.GetTempPath(), "iw_save_" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(dir);
            try
            {
                SaveStore.Folder = dir; Assert.IsFalse(SaveStore.Noticed); SaveStore.Noticed = true; Assert.IsTrue(SaveStore.Noticed); Assert.AreEqual(8, SaveStore.Slots); File.WriteAllText(Path.Combine(dir, "save.json"), "옛 기록"); SaveStore.Adopt(); Assert.AreEqual("옛 기록", SaveStore.Read(1)); Assert.IsFalse(File.Exists(Path.Combine(dir, "save.json")));
                for (int n = 0; n <= 8; n++) Assert.IsTrue(SaveStore.Write(n, "기록 " + n)); for (int n = 0; n <= 8; n++) Assert.AreEqual("기록 " + n, SaveStore.Read(n));
                File.WriteAllText(Path.Combine(dir, "save.json"), "자리가 없다"); SaveStore.Adopt(); Assert.IsTrue(File.Exists(Path.Combine(dir, "save.json"))); Assert.AreEqual("기록 1", SaveStore.Read(1));
                SaveStore.Delete(4); Assert.IsFalse(SaveStore.Exists(4)); Assert.IsNull(SaveStore.Read(4)); Assert.IsTrue(SaveStore.Exists(5));
                // 자동 저장은 직접 저장한 자리와 섞이지 않고, 옛 9번 기록은 빈 자리로 옮겨 온다
                Assert.IsTrue(SaveStore.AutoIsOnlyCopy()); SaveStore.Write(2, "기록 0"); Assert.IsFalse(SaveStore.AutoIsOnlyCopy()); SaveStore.Delete(SaveStore.Auto); Assert.IsFalse(SaveStore.AutoIsOnlyCopy()); Assert.AreEqual("기록 0", SaveStore.Read(2));
                File.Delete(Path.Combine(dir, "save.json")); SaveStore.Write(9, "옛 아홉째"); Assert.AreEqual(9, SaveStore.Slots); SaveStore.Adopt(); Assert.AreEqual("옛 아홉째", SaveStore.Read(4)); Assert.AreEqual(8, SaveStore.Slots); Assert.IsFalse(SaveStore.Exists(SaveStore.Auto));
            }
            finally { SaveStore.Folder = old; Directory.Delete(dir, true); }
        }

        [Test]
        public void 저장_요약은_판을_바꾸지_않고_읽는다()
        {
            var s = Start(Options("man", "hong", "", "hard"), 3); var x = GameSession.Summarize(s.Data, s.Serialize()); Assert.AreEqual("시험", x.Name); Assert.AreEqual("대한독립군", x.Side); Assert.AreEqual(s.Posts[s.Me.Rank].Name, x.Post); Assert.AreEqual("1920년 3월 전반", x.Date);
            s.G.Custom.Name = "다른 이"; GameSession.Summarize(s.Data, s.Serialize()); Assert.AreEqual("시험", s.Name(GameSession.G_Hero));
            s.G.Version = 6; Assert.IsNotNull(GameSession.Summarize(s.Data, s.Serialize())); s.G.Version = 5; Assert.IsNull(GameSession.Summarize(s.Data, s.Serialize())); Assert.IsNull(GameSession.Summarize(s.Data, "망가진 글")); Assert.IsNull(GameSession.Summarize(s.Data, "{}")); Assert.IsNull(GameSession.Summarize(s.Data, ""));
        }

        [Test]
        public void 화면에_나오는_글에_한자가_없다()
        {
            var han = new Regex("[\u3400-\u9fff\uf900-\ufaff]");
            foreach (var t in Resources.LoadAll<TextAsset>("Data")) Assert.IsFalse(han.IsMatch(t.text), t.name);
            foreach (var f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)) Assert.IsFalse(han.IsMatch(File.ReadAllText(f)), f);
        }

        /// <summary>유족과 후손의 명예를 지키려고 실존 인물의 이름은 쓰지 않는다.</summary>
        [Test]
        public void 실존_인물의_이름을_쓰지_않는다()
        {
            var names = "서일 김좌진 이범석 현천묵 이장녕 나중소 홍범도 구춘선 안무 최진동 최운산 이상룡 지청천 김동삼 여준 신팔균 남자현 조맹선 오동진 이탁 안경신 이동휘 안창호 이동녕 김구 노백린 이시영 문창범 최재형 김원봉 여운형 김경천 장작림 포귀경 사이토 오이 다치바나 안중근 박재혁 최수봉 미쓰야 순종 윤봉길 손기정 이봉창 김상옥 나석주 강우규 이승만 신채호 이회영 장학량 장개석".Split(' ');
            var real = new Regex("(?<![가-힣])(" + string.Join("|", names) + ")");
            foreach (var t in Resources.LoadAll<TextAsset>("Data")) Assert.IsFalse(real.IsMatch(t.text), t.name + ": " + real.Match(t.text).Value);
            foreach (var f in Directory.GetFiles("Assets/Scripts", "*.cs", SearchOption.AllDirectories)) { var m = real.Match(File.ReadAllText(f)); Assert.IsFalse(m.Success, f + ": " + m.Value); }
            var people = GameAssets.LoadData().People.Values.Where(p => p.Id != "hero").Select(p => p.Name).ToList();
            Assert.AreEqual(people.Count, people.Distinct().Count(), "겹치는 이름");
            var deeds = new Regex("문지기|여섯 형제|윌로스|평남도청|노비의 아들|종을 풀어|종들을 풀어|흥사단|진위대장|총재|독판|국무총리|총판|독군(?!부)");
            foreach (var p in GameAssets.LoadData().People.Values) { var x = p.Role + " " + p.Bio + " " + p.Say; Assert.IsFalse(deeds.IsMatch(x), p.Name + ": " + x); }
            foreach (var t in new[] { "dialogue", "factions", "relations" }) { var x = Resources.Load<TextAsset>("Data/" + t).text; Assert.IsFalse(deeds.IsMatch(x), t + ": " + deeds.Match(x).Value); }
        }

        [Test]
        public void 인물마다_말투와_전장_모습과_머무는_고을이_있다()
        {
            var d = GameAssets.LoadData(); var people = d.People.Values.Where(p => p.Id != "hero").ToList(); Assert.AreEqual(153, people.Count);
            foreach (var p in people)
            {
                Assert.IsTrue(d.Places.ContainsKey(p.Location) || p.Lord, p.Name + " " + p.Location); Assert.IsTrue(string.IsNullOrEmpty(p.Faction) || d.Factions.ContainsKey(p.Faction), p.Name);
                Assert.IsTrue(d.Dialogue.Voices.ContainsKey(p.Id), p.Name); Assert.AreEqual(5, p.Stats.Length, p.Name);
                if (char.IsDigit(p.Id[1]) && p.Id[0] == 'n') { Assert.IsTrue(d.Relations.LeadSprites.ContainsKey(p.Id), p.Name); Assert.IsTrue(p.Real || p.Say != "", p.Name); }
            }
        }

        [Test]
        public void 인물마다_초상이_있다()
        {
            var d = GameAssets.LoadData();
            foreach (var p in d.People.Values.Where(p => p.Id != "hero")) Assert.IsNotNull(Resources.Load<Texture2D>("Art/Portraits/" + (string.IsNullOrEmpty(p.Face) ? p.Id : p.Face)), p.Name);
            foreach (var f in GameSession.Faces.Keys) Assert.IsNotNull(Resources.Load<Texture2D>("Art/Portraits/" + f), f);
            foreach (var l in d.Places.Values) Assert.IsNotNull(Resources.Load<Texture2D>("Art/Scenes/" + l.Scene), l.Scene);
        }

        [Test] public void 휠은_부드럽게_움직이고_지나치지_않는다()
        {
            float At(int fps) { float y = 0; for (int k = 0; k < fps / 10; k++) { float b = Ui.Glide(y, 90, 1f / fps); Assert.That(b, Is.GreaterThan(y).And.LessThanOrEqualTo(90)); y = b; } return y; }
            Assert.That(At(30), Is.EqualTo(At(120)).Within(1.5f)); Assert.That(At(60), Is.LessThan(80));
            float z = 90; for (int k = 0; k < 60; k++) z = Ui.Glide(z, 0, 1f / 60); Assert.AreEqual(0, z);
        }

        [Test] public void 얻는_것과_잃는_것을_갈라_적는다()
        {
            var (plain, deals) = Ko.Sort("판단력 60. 성공 50%: " + Ko.Up("명성 +3") + Ko.Dn("경계도 +2") + Ko.Dn("군자금 -10") + " 실패: " + Ko.Dn("사기 -4"));
            Assert.AreEqual("판단력 60.", plain); Assert.AreEqual(2, deals.Count); Assert.AreEqual("성공 50%", deals[0].Label); Assert.AreEqual("실패", deals[1].Label);
            CollectionAssert.AreEqual(new[] { "명성 +3" }, deals[0].Gains); CollectionAssert.AreEqual(new[] { "군자금 -10", "경계도 +2" }, deals[0].Losses); Assert.IsEmpty(deals[1].Gains);
            Assert.AreEqual(0, Ko.Sort("그냥 설명").deals.Count); Assert.AreEqual("", Ko.Sort(null).plain);
            // 고를 수 있는 단추에서는 돈이 설명 글에 섞이지 않는다
            var money = new Regex("(군자금|소지금|비용) ?[+-]?[0-9]"); int seen = 0;
            for (int seed = 1; seed < 5; seed++)
            {
                var s = OnMission(seed % 2 == 0 ? "" : "imsi", seed); s.G.Funds = 500; s.G.Purse = 90; s.Me.Rank = 5;
                foreach (var a in s.Actions.Values) { var d = Ko.Sort(s.ActDeal(a)); Assert.AreEqual("", d.plain, a.Name); if (a.Cost > 0) Assert.IsTrue(d.deals[0].Losses[0].EndsWith("-" + a.Cost), a.Name); if (s.Why(s.Actions.First(x => x.Value == a).Key) == "" && a.Name != "단체 설립") Assert.IsFalse(money.IsMatch(a.Detail()), a.Name + a.Detail()); }
                var v = (HeadlessView)s.View; var old = v.Decide;
                v.Decide = r => { foreach (var c in r.Choices.Where(c => !c.Off)) { seen++; var p = Ko.Sort(c.Sub).plain; Assert.IsFalse(money.IsMatch(p), $"{r.Title}: {c.Text}: {p}"); Assert.IsFalse(p.Contains("<color"), p); } return old != null ? old(r) : 0; };
                Play(s, new Rng(seed + 60));
            }
            Assert.Greater(seen, 100);
        }
        [Test]
        public void 해도_달라지지_않는_일은_숨는다()
        {
            var s = Chief(3); s.G.Duty = null; bool Seen(string k) => s.Data.PlaceNames.Any(l => GameSession.SpotKeys.Any(m => s.CommandsAt(m, l).Contains(k)));
            void Hidden(string k, Action full, Action room) { room(); Assert.IsTrue(Seen(k), k); full(); Assert.IsFalse(Seen(k), k); Assert.AreNotEqual("", s.IsAction(k) ? s.Why(k) : s.WhyNot(k, s.G.Location, true), k); room(); Assert.IsTrue(Seen(k), k); }
            Hidden("rest", () => s.G.Heat = 0, () => s.G.Heat = 1); Hidden("rifle", () => s.G.Arms = 5, () => s.G.Arms = 4); Hidden("mgun", () => s.G.Mg = 3, () => s.G.Mg = 2);
            Hidden("drill", () => { s.G.Drill = 6; s.G.Morale = 100; }, () => s.G.Morale = 99); Hidden("self", () => s.Me.Stats = new[] { 99, 99, 99, 99, 99 }, () => s.Me.Stats = new[] { 99, 99, 60, 99, 99 });
            var held = s.Crew()[0]; Hidden("rescue", () => s.Man(held).Jail = 0, () => s.Man(held).Jail = 3); s.Man(held).Jail = 0;
            foreach (var c in s.Data.Finale.Allies.Keys) Hidden(c, () => s.G.Support[c] = s.Cap.Cap, () => s.G.Support[c] = 0);
            Hidden("lobby", () => { foreach (var c in s.Data.Finale.Allies.Keys) s.G.Patrons[c] = 3; }, () => s.G.Patrons.Clear());
            s.G.Heat = 0; s.G.Intel = 0; Assert.IsTrue(Seen("sweep") && Seen("scout")); // 정보를 얻을 수 있으면 남는다
            string Deal() => s.TaskGain("sweep", s.Plan("sweep", new[] { GameSession.G_Hero }, s.G.Location)); // 획득에는 실제로 변할 만큼만 적는다
            StringAssert.DoesNotContain("경계도", Deal()); s.G.Heat = 4; StringAssert.Contains("경계도 -4", Deal());
            // 맡은 임무로 셈하는 일은 가득 차도 남는다
            var m = Start(Options("man", "gunjeong", "", "normal"), 3); m.Me.Rank = 2; m.G.Drill = 6; m.G.Morale = 100; m.G.Duty = null; Assert.IsTrue(m.Pointless("drill", "왕청"));
            m.G.Duty = new Duty { Kind = "drill", Need = 2 }; Assert.IsFalse(m.Pointless("drill", "왕청"));
            // 은신처가 필요한 잠행은 경계도가 0이어도 남는다
            var o = OnMission("gunjeong", 7); o.G.Heat = 0; var spot = o.Data.Finale.Targets[o.G.Op].Location; Assert.IsTrue(o.Pointless("rest", spot)); o.G.Plot.Arm = 1; Assert.IsFalse(o.Pointless("rest", spot));
        }
        [Test]
        public void 한계가_있는_수치는_한계와_함께_보인다()
        {
            var s = OnMission("imsi", 3);
            s.Apply(new[] { "morale", "heat", "intel", "arms", "drill", "pupil", "rel:hong" }.Aggregate(new Effects(), (e, k) => { e[k] = 999; return e; }), true); // 셈의 끝과 화면에 적는 끝이 같다
            Assert.AreEqual(GameSession.Top("morale"), s.G.Morale); Assert.AreEqual(GameSession.Top("heat"), s.G.Heat); Assert.AreEqual(GameSession.Top("intel"), s.G.Intel); Assert.AreEqual(GameSession.Top("arms"), s.G.Arms); Assert.AreEqual(GameSession.Top("drill"), s.G.Drill); Assert.AreEqual(GameSession.Top("pupil"), s.G.Pupils); Assert.AreEqual(GameSession.Top("rel"), s.G.Relations["hong"]);
            s.G.Morale = 58; s.G.Rep = 95; Assert.AreEqual("58/100", GameSession.Of("morale", 58)); Assert.AreEqual("40", GameSession.Of("funds", 40)); Assert.AreEqual("2/5", GameSession.Of("fame", s.FameLevel));
            Assert.AreEqual("지금 사기 58/100", s.Now(new Effects { ["morale"] = 3, ["funds"] = 10 })); Assert.AreEqual("", s.Now(new Effects { ["funds"] = 10 }));
            foreach (var c in s.Data.Finale.Allies.Keys) { Assert.GreaterOrEqual(s.SupportTop(c), s.Cap.Cap); Assert.IsTrue(s.Paths()[0].Steps.Any(p => p.Item4 == s.SupportText(c) && p.Item4.Contains("/"))); }
        }
        [Test]
        public void EveryEffectHasItsSoundAndPicture()
        {
            var names = new HashSet<string> { "volley", "ricochet", "horse", "snow", "click", "select", "close", "popup", "send" };
            foreach (var f in Directory.GetFiles(Application.dataPath + "/Scripts/Runtime", "*.cs", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), "\\bFx(?:At)?\\(\"([a-z_0-9]+)\"")) names.Add(m.Groups[1].Value);
            foreach (var t in new[] { "title", "camp1", "camp2", "camp3", "battle1", "battle2", "covert", "epic", "sorrow", "ending" }) Assert.IsNotNull(Resources.Load<AudioClip>("Audio/Music/" + t), t);
            foreach (var f in Directory.GetFiles(Application.dataPath + "/Scripts/Core", "*.cs", SearchOption.AllDirectories))
                foreach (Match m in Regex.Matches(File.ReadAllText(f), "\\bFx\\(\"([a-z_0-9]+)\"")) names.Add(m.Groups[1].Value);
            Assert.Greater(names.Count, 20); foreach (var n in names) Assert.IsTrue(Resources.Load<AudioClip>("Audio/Sfx/" + n) || Resources.Load<AudioClip>("Audio/Sfx/" + n + "1"), n);
            foreach (var n in new[] { "Glow", "BattlePost" }) Assert.IsNotNull(Resources.Load<Shader>("Shaders/" + n), n);
            foreach (var k in "band rifle scout bomber mg ally rider suit woman officer inf guard off cav horse jmg gun".Split(' '))
                for (int i = 0; i < 5; i++) { foreach (bool back in new[] { false, true }) { var front = GameAssets.Unit(k, i, false, back); Assert.IsNotNull(front, k + i); Assert.AreEqual(256, front.rect.width); Assert.IsNotNull(GameAssets.Unit(k, i, true, back), k + i); } }
            for (int i = 0; i < 16; i++) Assert.IsNotNull(GameAssets.Fx(i));
            var sheet = Resources.Load<Texture2D>("Art/Battle/units"); Assert.AreEqual(2560, sheet.width); Assert.AreEqual(4096, sheet.height); // 줄어들면 병사가 흐려진다
        }

        // ── 고지와 엄폐 ──
        static (BattleSim, BattleUnit, BattleUnit) Field(char ours, char theirs, int men, int foes, int seed, string arm = "rifle", int gap = 2)
        {
            var data = GameAssets.LoadData(); var a = data.Army.Arms[arm]; var row = new string('.', 13).ToCharArray(); row[3] = ours; row[3 + gap] = theirs; var flat = new string('.', 13);
            BattleUnit Make(int n) => new BattleUnit { Kind = arm, Name = arm, Stats = new[] { 66, 66, 62, 50, 55 }, Power = a.Power, Range = a.Range, Move = a.Move, Gun = a.Gun, Men = n, MaxMen = n, Morale = 75, Drill = 2 };
            var u = Make(men); var t = Make(foes); t.Side = 'E'; t.Id = 99; t.Pos = new Hex(3 + gap, 1);
            var def = new BattleDef { Name = "시험", Map = new[] { flat, new string(row), flat }, Foes = new List<FoeSpawn>(), Spawn = new[] { new[] { 3, 1 } } };
            var s = new BattleSim(data, def, new List<BattleUnit> { u }, new BattleOptions(), new Rng(seed), null); s.Units.Add(t); return (s, u, t);
        }

        static double WinRate(char ours, char theirs, int men, int foes)
        {
            int wins = 0; const int n = 60;
            for (int i = 0; i < n; i++)
            {
                var (s, u, t) = Field(ours, theirs, men, foes, i * 31 + 7);
                for (int k = 0; k < 60 && u.Alive && t.Alive; k++) { var x = (k + i) % 2 == 0 ? u : t; var y = x == u ? t : u; if (s.CanHit(x, y)) s.Fire(x, y).GetAwaiter().GetResult(); }
                if (u.Alive) wins++;
            }
            return (double)wins / n;
        }

        [Test]
        public void GroundBeatsNumbers()
        {
            Assert.Less(WinRate('.', '.', 60, 84), .1, "들판끼리는 1.4배가 이긴다");
            foreach (var g in "fvh") Assert.Greater(WinRate(g, '.', 60, 84), .6, $"{IndependenceWar.Core.Terrain.All[g].Name}에서는 1.4배를 막는다");
            Assert.Greater(WinRate('k', '.', 60, 120), .7, "숲 고지에서는 두 배를 막는다");
            Assert.AreEqual(WinRate('.', '.', 60, 60), .5, .2);
        }

        [Test]
        public void OnlySoldiersOnTheField()
        {
            var d = GameAssets.LoadData(); CollectionAssert.AreEquivalent(new[] { "guard", "inf", "cav", "jmg", "gun", "off" }, d.Army.Foes.Keys);
            foreach (var f in d.Army.Foes.Values) { StringAssert.DoesNotContain("순사", f.Name); StringAssert.DoesNotContain("주재소", f.Name); }
            foreach (var m in d.War.Missions.Values.SelectMany(x => x)) foreach (var k in m.Foes) Assert.IsTrue(d.Army.Foes.ContainsKey(k), m.Name);
            foreach (var b in d.War.Battles.Values) foreach (var k in b.Foes.Concat(b.Waves.SelectMany(w => w.Foes))) Assert.IsTrue(d.Army.Foes.ContainsKey(k.Kind), b.Name);
        }

        [Test]
        public void NoEscortOrRefugees()
        {
            var d = GameAssets.LoadData(); Assert.IsFalse(d.War.Battles.ContainsKey("escort")); Assert.IsTrue(string.IsNullOrEmpty(d.Events.Story[18].Battle)); Assert.GreaterOrEqual(d.Events.Story[18].Choices.Count, 2); Assert.GreaterOrEqual(d.Events.MemberStory[18].Count(), 2);
            foreach (var b in d.War.Battles.Values) { foreach (var row in b.Map) foreach (var c in row) Assert.IsTrue(IndependenceWar.Core.Terrain.All.ContainsKey(c), b.Name); }
            foreach (var f in Directory.GetFiles("Assets/Resources/Data", "*.json")) StringAssert.DoesNotContain("피란", File.ReadAllText(f), f);
        }

        [Test]
        public void 모든_전투는_섬멸전이다()
        {
            foreach (var f in new[] { "battles", "army" }) { var t = File.ReadAllText($"Assets/Resources/Data/{f}.json"); foreach (var w in new[] { "\"obj\"", "\"building", "\"build\"", "destroy", "폭파한다", "무너뜨린다", "건물" }) StringAssert.DoesNotContain(w, t, f); }
            var d = GameAssets.LoadData(); foreach (var ml in d.War.Missions.Where(x => x.Value.Count > 0)) Assert.GreaterOrEqual(ml.Value.Count, 2, ml.Key);
        }

        [Test]
        public void 전군의_사기가_꺾이면_병력이_남아도_끝난다()
        {
            foreach (var side in "EP")
            {
                var (s, u, t) = Field('.', '.', 60, 60, 1); var loser = side == 'E' ? t : u;
                Assert.IsFalse(s.Judge()); Assert.Greater(s.MoraleOf(side), 50);
                loser.Men = 30; loser.Morale = 40; Assert.AreEqual(10, s.MoraleOf(side), .001); Assert.IsFalse(s.Judge());
                loser.Morale = 30; Assert.IsTrue(s.Judge()); Assert.AreEqual(side == 'E' ? "win" : "lose", s.Outcome); Assert.AreEqual(30, s.Remaining(side));
            }
        }

        [Test]
        public void 부대장은_전투에서_죽지_않는다()
        {
            var fall = typeof(GameSession).GetMethod("Aftermath", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic); int hurt = 0, held = 0;
            foreach (var diff in new[] { "easy", "normal", "hard" }) for (int n = 0; n < 6; n++)
            {
                var s = Start(Options("lord", "imsi", "", diff), n * 7 + 3); var folk = s.G.Men.Keys.Where(i => i != GameSession.G_Hero).ToList();
                foreach (var i in folk) { var m = s.Man(i); m.Status = Status.In; m.Faction = s.G.FactionId; m.Hurt = m.Jail = 0; }
                foreach (var i in folk)
                {
                    var r = new BattleResult { Win = n % 2 == 0 }; r.Down.Add(i); fall.Invoke(s, new object[] { i, r, false, new List<string>() });
                    Assert.AreNotEqual(Status.Dead, s.Man(i).Status, i); if (s.Man(i).Hurt > 0) hurt++; else held++;
                }
                CollectionAssert.IsEmpty(s.G.Fallen);
            }
            Assert.Greater(hurt, held);
        }

        [Test]
        public void 총은_어느_쪽이든_겨눈다()
        {
            Assert.AreEqual(-1, GameAssets.AimRow("mg")); foreach (var k in new[] { "rifle", "band", "scout", "ally", "suit", "woman", "officer", "inf", "guard" }) Assert.GreaterOrEqual(GameAssets.AimRow(k), 0, k);
            Assert.AreEqual(-1, GameAssets.AimRow("cav")); Assert.IsTrue(GameAssets.Aim(GameAssets.HorseRow, 11)); for (int row = 0; row <= GameAssets.HorseRow; row++) for (int a = -90; a <= 90; a += 3) Assert.Less(UnityEngine.Mathf.Abs(BattleStage.Nearest(row, a > 0, a).turn), 29, $"{row}줄 {a}도");
        }

        [Test]
        public void 창은_화면보다_크지_않다()
        {
            Assert.AreEqual(new UnityEngine.Vector2Int(1600, 900), Window.Fit(1920, 1040)); foreach (var (w, h) in new[] { (1366, 728), (1280, 680), (1600, 860) }) { var s = Window.Fit(w, h); Assert.Less(s.x, w); Assert.Less(s.y, h); Assert.That(s.x / (float)s.y, Is.EqualTo(16 / 9f).Within(.01f)); }
        }

        [Test]
        public void 유지비는_병력에_비례한다()
        {
            var s = Start(Options("lord", "imsi", "", "normal"), 3); s.G.Members = 0; int none = s.Upkeep(); s.G.Members = 100; Assert.That(s.Upkeep() - none, Is.EqualTo(62.5).Within(1)); s.G.Members = 200; Assert.That(s.Upkeep() - none, Is.EqualTo(125).Within(1));
        }

        [Test]
        public void 거점_공격은_육로로만_한다()
        {
            var s = Start(Options("lord", "imsi", "", "normal"), 3); var all = s.Data.Places.Keys.ToList(); List<string> At(string l) { s.G.Location = l; return s.Raidable(); }
            Assert.IsEmpty(At("상하이"), "배로는 치지 못한다"); Assert.IsEmpty(At("인천"), "숨어들어 칠 수도 없다"); Assert.IsEmpty(At("수원").Where(l => l == "경성"));
            CollectionAssert.Contains(At("관전"), "신의주"); CollectionAssert.DoesNotContain(At("신의주"), "평양");
            foreach (var l in new[] { "신의주", "평양" }) { CollectionAssert.Contains(At(l), l, "길이 이어지면 칠 수 있다"); s.G.Owner[l] = ""; s.G.Taken[l] = 1; }
            CollectionAssert.Contains(At("평양"), "경성"); CollectionAssert.Contains(At("평양"), "해주"); Assert.IsEmpty(At("상하이"));
            // 어느 해의 판도에서든 국경에서 시작해 땅길로 국내의 모든 거점에 이를 수 있다
            for (int turn = 1; turn <= 611; turn += 61)
            {
                var g = Start(Options("lord", "imsi", "", "normal"), 3); g.G.Turn = turn; var left = all.Where(l => g.Pl(l).Region == "국내").ToHashSet(); int before;
                do { before = left.Count; foreach (var l in left.Where(x => g.Front(x).Count > 0).ToList()) { g.G.Owner[l] = ""; g.G.Taken[l] = turn; left.Remove(l); } } while (left.Count < before);
                Assert.IsEmpty(left, turn + "턴");
            }
        }

        [Test]
        public void 군마가_있어야_기마_부대를_꾸린다()
        {
            var s = Start(Options("lord", "imsi", "", "normal"), 3); s.G.Members = 60; s.G.Horses = 0; s.Me.Arm = "horse"; var def = new BattleDef { Id = "t", Name = "시험", Seed = 7, Foes = new List<FoeSpawn> { new FoeSpawn("inf", 9, 3) } };
            var p = new MusterPlan(s, def); Assert.AreNotEqual("horse", p.Slot(GameSession.G_Hero).Arm); Assert.IsTrue(p.ArmLocked(GameSession.G_Hero, "horse"));
            s.G.Horses = 4; p = new MusterPlan(s, def); var z = p.Slot(GameSession.G_Hero); Assert.AreEqual("horse", z.Arm); Assert.AreEqual(4, z.Troops, "말의 수만큼만 탄다"); Assert.AreEqual(4, p.MaxTroops(z.Who));
            p.Share(true); Assert.LessOrEqual(p.Slots.Where(q => q.Arm == "horse").Sum(q => q.Troops), 4); foreach (var q in p.Slots) if (q != z) Assert.IsTrue(p.ArmLocked(q.Who, "horse"));
            Assert.IsTrue(s.Data.Tasks.ContainsKey("horse")); Assert.IsFalse(s.Data.Tasks.ContainsKey("bomb"));
        }

        [Test]
        public void 옛_저장의_폭탄은_군마가_된다()
        {
            var s = Start(Options("lord", "imsi", "", "normal"), 3); var g = Newtonsoft.Json.Linq.JObject.Parse(s.Serialize()); g["v"] = 14; g["bomb"] = 3; g.Remove("horses");
            Assert.IsTrue(s.Restore(g.ToString())); Assert.AreEqual(3, s.G.Horses); Assert.AreEqual(0, s.G.OldBomb);
        }

        [Test]
        public void 기관총은_가까이에서_소총을_압도한다()
        {
            var (s, u, t) = Field('.', '.', 60, 60, 1, "mg", 1); double mg = s.Calc(u, t).Damage; Assert.IsTrue(s.CanHit(u, t)); var (r, v, w) = Field('.', '.', 60, 60, 1, "rifle", 1); Assert.Greater(mg, r.Calc(v, w).Damage * 2.3);
            (s, u, t) = Field('h', '.', 60, 60, 1, "mg", 2); Assert.IsFalse(s.CanHit(u, t), "바로 앞만 쏜다"); var arms = s.Data.Army.Arms; Assert.Less(arms["mg"].Move, arms["rifle"].Move); Assert.Less(arms["mg"].Range, arms["rifle"].Range);
        }

        [Test]
        public void 포병대는_엄폐와_고지를_무시하지만_쉽게_무너진다()
        {
            var foes = GameAssets.LoadData().Army.Foes; var g = foes["gun"]; Assert.Less(g.Move, foes["jmg"].Move); Assert.Greater(g.Range, foes["inf"].Range + 1); Assert.Less(g.Guard, .7);
            double Hit(char tile) { var (s, u, t) = Field('.', tile, 60, 60, 3, "rifle", 5); u.Gun = "cannon"; return s.Calc(u, t).Damage; }
            foreach (var z in "fvhk") Assert.AreEqual(Hit('.'), Hit(z), 1e-6, z + " 칸도 들판처럼 맞는다");
            var (q, a, b) = Field('.', '.', 60, 60, 1, "rifle", 2); double plain = q.Calc(a, b).Damage; b.Toughness = g.Guard; Assert.Greater(q.Calc(a, b).Damage, plain * 1.5);
        }

        [Test]
        public void 엄폐물은_칸_안에_선다()
        {
            foreach (var d in GameAssets.LoadData().War.Battles.Values)
            {
                var map = new HexMap(d.Map); var f = FieldBaker.Bake(map, d.Season, d.Time).Result; float R3 = UnityEngine.Mathf.Sqrt(3);
                foreach (var p in map.Cells().Where(p => "fkv".IndexOf(map.At(p)) >= 0))
                {
                    var c = new UnityEngine.Vector2(R3 * (p.C + .5f * (p.R & 1)), -1.5f * FieldBaker.Tilt * p.R + (float)map.Ter(p).Height * FieldBaker.Lift); bool hut = map.At(p) == 'v';
                    var near = f.Props.Where(q => q.Kind.Contains("hut") == hut && UnityEngine.Mathf.Abs(q.Pos.x - c.x) < .7f && UnityEngine.Mathf.Abs(q.Pos.y - c.y) < .62f).ToList(); Assert.GreaterOrEqual(near.Count, hut ? 1 : 3, $"{d.Name} {p.C},{p.R}");
                    Assert.Less(UnityEngine.Mathf.Abs(near.Average(q => q.Pos.x) - c.x), .2f, $"{d.Name} {p.C},{p.R}");
                }
            }
        }

        [Test]
        public void HighGroundReachesFarther()
        {
            var (s, u, t) = Field('h', '.', 60, 60, 1, "rifle", 3); Assert.IsTrue(s.CanHit(u, t)); Assert.IsFalse(s.CanHit(t, u));
            (s, u, t) = Field('h', 'h', 60, 60, 1, "rifle", 3); Assert.IsFalse(s.CanHit(u, t), "같은 높이에서는 더 멀리 쏘지 못한다");
            (s, u, t) = Field('.', 'k', 60, 60, 1); double plain = s.Calc(u, t).Damage, rush = s.Calc(u, t, 1, 0, new Hex(4, 1), null, true).Damage; Assert.Greater(rush, plain * 1.2);
            t.Defending = t.Dug = true; var least = s.Calc(u, t).Damage; Assert.Greater(least, plain * .4, "아무리 숨어도 피해를 다 막지는 못한다");
        }

        [Test]
        public void 출전하는_병력과_부대에_상한이_없다()
        {
            var s = Start(Options("lord", "imsi", "", "normal"), 3); var folk = s.G.Men.Where(m => m.Key != GameSession.G_Hero && m.Value.Status == Status.Npc).Select(m => m.Key).Take(22).ToList();
            foreach (var i in folk) { var m = s.Man(i); m.Status = Status.In; m.Faction = s.G.FactionId; m.Location = s.G.Location; m.Post = ""; m.Hurt = m.Task = 0; }
            s.Me.Stats[0] = 50; Assert.AreEqual(10, s.TroopCap(GameSession.G_Hero)); s.Me.Stats[0] = 67; Assert.AreEqual(13, s.TroopCap(GameSession.G_Hero));
            BattleDef Def() => new BattleDef { Id = "t", Name = "시험", Seed = 7, Foes = new List<FoeSpawn> { new FoeSpawn("inf", 9, 3), new FoeSpawn("inf", 10, 5) } };
            s.G.Members = 100; var p = new MusterPlan(s, Def()); Assert.AreEqual(100, p.Total); Assert.AreEqual(100, p.Used, "천 명이 모두 나간다"); Assert.IsTrue(p.Slots.All(z => z.Troops <= s.TroopCap(z.Who))); Assert.Greater(p.Slots.Count, 5);
            s.G.Members = 22; Assert.AreEqual(p.Def.Scale, new MusterPlan(s, Def()).Def.Scale, "우리가 늘어도 적은 늘지 않는다"); s.G.Members = 300; p = new MusterPlan(s, Def());
            foreach (var i in p.People) if (p.Slot(i) == null) Assert.IsTrue(p.Toggle(i)); Assert.AreEqual(p.People.Count + 1, p.Slots.Count); Assert.Greater(p.Slots.Count, 20);
            foreach (var map in new BattleDef[] { Def() }.Concat(s.Data.War.Battles.Values))
            {
                var units = p.Slots.Select(z => new BattleUnit { Kind = "rifle", Name = "부대", Stats = new[] { 60, 60, 60, 60, 60 }, Power = 1, Range = 2, Move = 3, Men = 100, Morale = 80 }).ToList();
                var sim = new BattleSim(s.Data, map, units, new BattleOptions(), new Rng(1), null); Assert.AreEqual(sim.Units.Count, sim.Units.Select(u => u.Pos).Distinct().Count(), map.Name); Assert.IsTrue(sim.Units.All(u => sim.Map.Ter(u.Pos).Cost < 50), map.Name);
            }
        }
    }
}
