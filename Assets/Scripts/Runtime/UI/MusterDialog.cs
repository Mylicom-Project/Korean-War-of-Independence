using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>출전 편성: 부대장마다 병력과 무기, 특수작전을 정한다.</summary>
    static class MusterDialog
    {
        public static async Task<bool> Run(GameApp app, MusterPlan p)
        {
            var s = app.Game; var box = El(""); ScrollView left = null;
            void Draw()
            {
                float y = left?.scrollOffset.y ?? 0; box.Clear(); string cur = p.Current; var z = p.Slot(cur); bool edit = p.CanEdit(cur);
                box.Add(Text($"<color={Ko.Bad}>적</color>  {string.Join("   ", p.FoeCounts().Select(f => f.Key + (f.Value > 1 ? " " + f.Value : "")))}{(p.Def.Waves.Count > 0 ? $"   <color={Ko.Bad}>증원이 온다</color>" : "")}").Also(e => e.style.marginBottom = 8));

                // 왼쪽: 부대 목록
                var a = El(""); a.style.width = 430; a.style.marginRight = 30; var total = Text($"병력 <b>{p.Used * 10}</b>/{p.Total * 10}명", "gold");
                a.Add(El("spread", Text($"출전 부대 {p.Slots.Count}개", "h3"), total));
                if (!p.Fixed && (s.Lord || s.Me.Rank >= 5)) a.Add(El("chips", Btn("고르게 나누기", () => { p.Share(false); Draw(); }, "btn sm"), Btn("지휘력에 맞춰 나누기", () => { p.Share(true); Draw(); }, "btn sm")));
                left = Scroll(""); left.style.height = 330; Label curTroops = null;
                foreach (var i in new[] { GameSession.G_Hero }.Concat(p.People))
                {
                    var q = p.Slot(i); var n = Text(q != null ? $"{q.Troops * 10}명" : "대기", q != null ? "strong" : "muted"); if (i == cur) curTroops = n;
                    left.Add(Tile("btn line unitrow" + (i == cur ? " on" : "") + (q == null ? " out" : ""), () => { p.Current = i; Draw(); }, "select", Face(i), Text(s.Name(i), "t grow"), n));
                }
                a.Add(left); var keep = left; keep.schedule.Execute(() => keep.scrollOffset = new UnityEngine.Vector2(0, y)).ExecuteLater(20);
                a.Add(Text("한 사람이 지휘력의 두 배까지 이끈다.", "tip")); if (p.Allies > 0) a.Add(Text($"연합 부대 {p.Allies}개가 함께 싸운다.", "tip"));

                // 오른쪽: 고른 부대장
                var b = El("grow"); var m = s.Man(cur);
                b.Add(El("row", Face(cur).Also(e => { e.style.width = 88; e.style.height = 108; }), El("grow", Text(s.Name(cur), "strong").Also(e => e.style.fontSize = 24), Text(string.Join("   ", new[] { 0, 1, 2 }.Select(n => $"{app.Data.Rules.Stats[n]} <b>{Of("stat", m.Stats[n])}</b>")))).Also(e => e.style.marginLeft = 16),
                    cur == GameSession.G_Hero || !edit ? null : Btn(z != null ? "이번에는 쉰다" : "출전시킨다", () => { if (!p.Toggle(cur)) app.Toast("나누어 줄 병력이 없다"); Draw(); }, "btn sm")));
                if (z == null) b.Add(Text("이번 싸움에는 나가지 않는다.", "tip"));
                else
                {
                    string Men() => $"{z.Troops * 10}/{System.Math.Max(z.Troops, p.Cap(z)) * 10}명"; var count = Text(Men(), "gold strong"); int max = System.Math.Max(1, p.MaxTroops(cur));
                    b.Add(El("spread", Text("병력", "h3"), count));
                    var sl = new SliderInt(1, System.Math.Max(2, max)) { value = z.Troops }; sl.SetEnabled(!p.Fixed && edit && max > 1);
                    sl.RegisterValueChangedCallback(e => { z.Troops = System.Math.Min(e.newValue, max); count.text = Men(); if (curTroops != null) curTroops.text = $"{z.Troops * 10}명"; total.text = $"병력 <b>{p.Used * 10}</b>/{p.Total * 10}명"; });
                    b.Add(sl); b.Add(Text("무기", "h3")); var arms = El("chips");
                    foreach (var k in app.Data.Army.Arms.Where(k => (k.Key != "mg" || s.G.Mg > 0) && (k.Key != "horse" || p.HorsesFor(cur) > 0))) arms.Add(Btn(k.Value.Name, () => { p.SetArm(cur, k.Key); Draw(); }, "btn sm" + (z.Arm == k.Key ? " on" : ""), !p.ArmLocked(cur, k.Key), "select"));
                    b.Add(arms); b.Add(Text(app.Data.Army.Arms[z.Arm].Desc + (z.Arm == "horse" ? $" 이 부대가 탈 수 있는 군마 {p.HorsesFor(cur) * 10}필." : ""), "tip"));
                    var on = s.OpsChosen(cur, z.Arm); b.Add(Text($"특수작전 {on.Count}/{s.OpSlots(cur)}", "h3")); var ops = El("chips");
                    foreach (var k in s.OpsKnown(cur)) { var o = app.Data.Army.Ops[k]; ops.Add(Btn(o.Name, () => { p.ToggleOp(cur, k); Draw(); }, "btn sm" + (on.Contains(k) ? " on" : ""), edit && (o.Arm == null || o.Arm == z.Arm), "select")); }
                    b.Add(ops); foreach (var k in on) { var o = app.Data.Army.Ops[k]; b.Add(Text($"<b>{o.Name}</b>  {o.Desc}", "small")); }
                }
                box.Add(El("two", a, b));
                if (!s.Lord) box.Add(Text(p.Control > 20 ? "모든 부대를 직접 지휘한다." : p.Control > 1 ? $"내 부대와 휘하 부대를 {p.Control - 1}개까지 직접 지휘한다. 손윗사람의 부대는 스스로 움직인다." : "내 부대만 직접 지휘한다. 나머지는 동료가 이끈다.", "tip"));
                if (s.G.Intel >= 2 && !p.Fixed) box.Add(Fold($"정보를 써서 준비한다 (보유 {GameSession.Of("intel", p.IntelLeft)})", x => x.Add(El("chips",
                    Btn2("기습", Ko.Up("적이 첫 차례를 쉰다") + Ko.Dn("정보 -3"), () => { p.Ambush = !p.Ambush; Draw(); }, "btn fit" + (p.Ambush ? " on" : ""), p.Def.Ambush == 0 && (p.Ambush || p.IntelLeft >= 3), "select"),
                    Btn2("퇴로 확보", Ko.Up("손실과 부상을 줄인다") + Ko.Dn("정보 -2"), () => { p.SafeRoad = !p.SafeRoad; Draw(); }, "btn fit" + (p.SafeRoad ? " on" : ""), p.SafeRoad || p.IntelLeft >= 2, "select"))), "prep"));
            }
            Draw();
            var c = new List<Choice> { new Choice("출전한다", style: Choice.Do) }; if (p.CanWithdraw) c.Add(new Choice("물러난다", style: Choice.Prev));
            return await app.Dialogs.Show(p.Def.Name, "출전 준비", null, new VisualElement[] { string.IsNullOrEmpty(p.Def.Desc) ? null : Text(p.Def.Desc, "p"), box }, c, "wide", true) == 0;
        }
    }
}
