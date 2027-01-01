using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>파견 명령서: 어느 부서의 무엇을, 어디서, 누가. 내무의 파견 명령에서만 연다.</summary>
    static class DispatchDialog
    {
        public static async Task Run(GameApp app, string loc, Action done)
        {
            var s = app.Game; if (s.Busy || !s.May("orders")) return;
            var tasks = app.Data.Tasks; var box = El(""); var foot = El("grow row");
            var who = new List<string>();
            bool byHand = false, more = false, wide = false; string arg = "", k = ""; int stake = 60;
            bool Pay(string z, int v) => s.FundsAt(loc) >= s.CostOf(z, loc, v);
            Dictionary<string, List<string>> posts = null; // 지금 보낼 수 있는 임무와 그 고을

            List<string> Best(int n)
            {
                var W = new List<string>(); int inv = tasks[k].NeedsStake != 0 ? stake : 0;
                for (int j = 0; j < n; j++)
                {
                    var b = s.Crew().Where(i => s.Idle(i) && !W.Contains(i)).OrderByDescending(i => { var p = s.Plan(k, W.Append(i).ToList(), loc, arg, inv); return p.Chance - p.Risk * .4 - p.Days * 4; }).FirstOrDefault();
                    if (b != null) W.Add(b);
                }
                return W;
            }

            List<(string key, string name)> Args(TaskDef t) =>
                k == "hire" ? s.FoundAt(loc).Select(i => (i, s.Name(i))).ToList()
                : t.NeedsRich != 0 ? s.RichAt(loc).Select(i => (i, $"{app.Data.Economy.Rich[i].Name}, 재산 {app.Data.Economy.Rich[i].Wealth}")).ToList()
                : t.NeedsJailed != 0 ? s.Jailed().Select(i => (i, $"{s.Name(i)}, {s.Man(i).Jail}턴 남음")).ToList()
                : t.Nation != 0 ? s.NationsFor(k, loc).Select(c => (c, s.ArgName(k, c))).ToList()
                : t.NeedsFaction != 0 ? s.Envoys().Select(f => (f, $"{s.Fac(f).Name}, 관계 {GameSession.Of("rel", s.Rel(f) ?? 0)}")).ToList()
                : new List<(string, string)>();

            void Draw()
            {
                bool ready = s.Room() > 0 && s.Crew().Any(s.Idle); var away = s.Away(); box.Clear(); foot.Clear();
                posts = GameSession.Errands.SelectMany(e => e.keys).ToDictionary(z => z, z => ready ? s.PostsFor(z) : new List<string>());
                bool Shown(string z) => posts[z].Count > 0;
                void Out() { if (away.Count > 0) box.Add(Text($"<color={Ko.Gold}>나가 있는 임무</color>  {string.Join(", ", away)}", "tip")); }
                if (k == "" || !Shown(k)) k = GameSession.Errands.OrderByDescending(e => k != "" && e.spot == GameSession.DeskOf(k)).SelectMany(e => e.keys).FirstOrDefault(Shown) ?? "";
                if (k == "") { box.Add(Text(ready ? "지금은 맡길 임무가 없다." : "더 보낼 수 있는 동지가 없다. 돌아오면 다시 맡길 수 있다.", "tip")); Out(); return; }
                var t = tasks[k]; string desk = GameSession.DeskOf(k); bool envoy = t.NeedsFaction != 0;
                void Pick(string z) { k = z; wide = false; Draw(); }

                // 부서
                var desks = El("chips deps");
                foreach (var m in GameSession.Ministries) if (GameSession.Errands.Where(e => e.spot == m).SelectMany(e => e.keys).FirstOrDefault(Shown) is string first)
                    desks.Add(Tile("btn dep-" + m + (m == desk ? " on" : ""), () => Pick(first), "select", Image(GameAssets.Desk(m), "ico"), Text(GameSession.Spots[m].name, "t")));
                box.Add(desks); Out();

                // 갈래와 임무
                var sheet = El("errands");
                foreach (var e in GameSession.Errands.Where(e => e.spot == desk && e.keys.Any(Shown)))
                {
                    var row = El("chips"); foreach (var z in e.keys.Where(Shown)) row.Add(Btn(tasks[z].Name, () => Pick(z), "btn sm" + (z == k ? " on" : ""), true, "select"));
                    sheet.Add(El("errand", Text(e.head, "eh"), row));
                }
                sheet.Add(Text(t.Desc, "tip")); box.Add(sheet);

                // 상대와 고을. 단체와 군벌은 상대를 고르면 만날 곳이 정해진다.
                if (!envoy && !posts[k].Contains(loc)) loc = posts[k][0];
                var A = Args(t); if (!A.Any(a => a.key == arg)) arg = A.Count > 0 ? A[0].key : "";
                if (envoy) loc = s.MeetAt(arg);
                if (t.NeedsStake != 0) while (stake > 30 && !Pay(k, stake)) stake = stake > 60 ? 60 : 30;
                int inv = t.NeedsStake != 0 ? stake : 0; var want = El("errands"); VisualElement Line(string head, VisualElement body) { var e = El("errand", Text(head, "eh"), body); want.Add(e); return e; }
                if (!envoy)
                {
                    var row = El("chips"); var P = wide ? posts[k] : posts[k].Take(8).ToList(); if (!P.Contains(loc)) P = P.Append(loc).ToList();
                    foreach (var l in P) row.Add(Btn(l, () => { loc = l; Draw(); }, "btn sm" + (l == loc ? " on" : ""), true, "select"));
                    if (posts[k].Count > P.Count) row.Add(Btn($"나머지 {posts[k].Count - P.Count}곳", () => { wide = true; Draw(); }, "link"));
                    Line("고을", row);
                }
                if (A.Count > 0) { var row = El("chips"); foreach (var (key, name) in A) row.Add(Btn(name, () => { arg = key; Draw(); }, "btn sm" + (arg == key ? " on" : ""), true, "select")); Line(envoy ? "상대" : "대상", row); }
                if (envoy) Line("만날 곳", Text(loc, "tip"));
                if (t.NeedsStake != 0) { var row = El("chips"); foreach (var v in new[] { 30, 60, 100 }.Where(v => Pay(k, v))) row.Add(Btn($"투자 {v}", () => { stake = v; Draw(); }, "btn sm" + (stake == v ? " on" : ""), true, "select")); Line("밑천", row); }
                if (desk != "foreign") want.Add(Text("우리 고을과 그 이웃, 우리 사업이 있는 고을에만 보낼 수 있다.", "tip"));
                if (s.StoreKeys().Count > 1) want.Add(Text($"비용은 {s.StoreKey(loc)} 창고에서 나가고, 얻는 것도 그곳에 쌓인다. 지금 군자금 {s.FundsAt(loc)}.", "tip"));
                box.Add(want);
                who = who.Where(s.Idle).ToList(); if (!byHand) who = Best(1);

                var keys = string.Join("·", t.Weights.Select((v, i) => (v, i)).Where(v => v.v >= .3).Select(v => app.Data.Rules.Stats[v.i]));
                box.Add(El("spread", Text($"누가 가는가  <size=15><color={Ko.Muted}>셋까지. 중요한 능력은 {keys}</color></size>", "h3"), s.Crew().Count(s.Idle) < 2 ? null : Btn("셋 추천", () => { byHand = true; who = Best(3); Draw(); }, "btn sm")));
                if (!s.Lord && s.Me.Rank < 5) box.Add(Text("지도부 인물은 친밀도가 높아야 청을 들어준다.", "tip"));
                var all = s.Crew().Where(s.Idle).OrderByDescending(who.Contains).ThenByDescending(i => s.Fitness(i, k)).ToList(); var list = El("people");
                foreach (var i in all.Take(more ? 99 : 6))
                {
                    int fit = Num.Round(s.Fitness(i, k)), far = s.Hops(s.Man(i).Location, loc);
                    list.Add(Tile("btn line" + (who.Contains(i) ? " on" : ""), () => { byHand = true; if (!who.Remove(i)) { if (who.Count < 3) who.Add(i); else app.Toast("셋까지 보낼 수 있다"); } Draw(); }, "select",
                        Face(i), El("col", Text(s.Name(i), "t"), Text(s.Man(i).Location + (far > 2 ? $", +{(far > 5 ? 2 : 1)}턴" : ""), "s")), El("", Text("적합", "muted small"), Text(fit.ToString(), "n" + (fit >= 75 ? " good" : "")))));
                }
                box.Add(list);
                if (all.Count > 6 && !more) box.Add(Btn($"나머지 {all.Count - 6}명 보기", () => { more = true; Draw(); }, "link"));

                if (who.Count > 0 && s.Now(s.Plan(k, who, loc, arg, t.NeedsStake != 0 ? stake : 0).Effects) is var now && now != "") box.Add(Text(now, "tip"));
                int cost = s.CostOf(k, loc, inv);
                if (who.Count > 0)
                {
                    var p = s.Plan(k, who, loc, arg, inv);
                    foreach (var (v, n, bad) in new[] { ($"{p.Chance}%", "성공", false), ($"{p.Risk}%", "위험", p.Risk > 14), ($"{p.Days}턴", "기간", false) }) { foot.Add(Text(v, "num" + (bad ? " warn" : ""))); foot.Add(Text(n, "muted").Also(e => e.style.marginRight = 24)); }
                    foot.Add(Caption(s.TaskDeal(k, p, cost) + string.Concat(p.Bonds.Select(b => Ko.Up(b.Why))) + string.Concat(p.Rivals.Select(b => Ko.Dn(b.Why)))).Also(e => e.AddToClassList("grow")));
                }
                else foot.Add(Text("보낼 사람을 고르면 성공률이 나온다.", "tip grow"));
                if (who.Count > 0) foot.Add(Btn("보낸다", () => { if (!s.Order(k, who, loc, arg, inv)) return; app.Toast($"{string.Join(", ", who.Select(s.Name))} 출발"); who = new List<string>(); byHand = false; Draw(); }, "btn go", true, "send"));
            }

            Draw();
            await app.Dialogs.Show("파견", "", null, new[] { box }, new List<Choice> { Choice.Close("닫는다") }, "mid", foot: foot);
            done();
        }
    }
}
