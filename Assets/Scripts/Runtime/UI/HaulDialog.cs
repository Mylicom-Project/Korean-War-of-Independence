using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>수송: 어느 고을에서 어느 고을로 무엇을 얼마나 보낼지 정한다.</summary>
    static class HaulDialog
    {
        public static async Task<bool> Run(GameApp app, HaulPlan p)
        {
            var s = app.Game; var box = El("");
            void Draw()
            {
                box.Clear(); var keys = s.StoreKeys(); if (p.To == p.From) p.To = keys.First(k => k != p.From); var x = s.StoreOf(p.From); var y = s.StoreOf(p.To);
                var want = El("errands"); box.Add(want);
                void Line(string head, IEnumerable<string> L, string on, Action<string> pick)
                {
                    var row = El("chips"); foreach (var k in L) row.Add(Btn(k, () => { pick(k); Draw(); }, "btn sm" + (k == on ? " on" : ""), true, "select")); want.Add(El("errand", Text(head, "eh"), row));
                }
                Line("보내는 곳", s.HaulFrom(), p.From, k => { p.From = k; p.Funds = p.Members = p.Horses = p.Mg = 0; });
                Line("받는 곳", keys.Where(k => k != p.From), p.To, k => p.To = k);
                want.Add(Text($"{s.HaulDays(p.From, p.To)}턴 뒤에 닿는다. 그사이 고을을 잃으면 가까운 세력권 고을로 간다.", "tip"));

                void Load(string name, int have, int there, int unit, string tail, int now, Action<int> set)
                {
                    if (have < 1) { set(0); return; } now = Math.Min(now, have); set(now);
                    string Say(int v) => $"<b>{v * unit}</b>/{have * unit}{tail}  <size=15><color={Ko.Muted}>{p.To}에는 {there * unit}{tail}</color></size>"; var count = Text(Say(now), "gold");
                    var sl = new SliderInt(0, have) { value = now }; sl.style.flexGrow = 1; void Put(int v) { set(v); sl.SetValueWithoutNotify(v); count.text = Say(v); } sl.RegisterValueChangedCallback(e => Put(e.newValue));
                    box.Add(El("spread", Text(name, "h3"), count)); box.Add(El("row", sl, Btn("없음", () => Put(0), "btn sm"), Btn("절반", () => Put(have / 2), "btn sm"), Btn("모두", () => Put(have), "btn sm")));
                }
                Load("군자금", x.Funds, y.Funds, 1, "", p.Funds, v => p.Funds = v); Load("대원", x.Members, y.Members, 10, "명", p.Members, v => p.Members = v);
                Load("군마", x.Horses, y.Horses, 10, "필", p.Horses, v => p.Horses = v); Load("기관총", x.Mg, y.Mg, 1, "정", p.Mg, v => p.Mg = v);
                box.Add(Text("사기와 훈련도, 무장은 대원을 따라가며 그곳의 대원과 섞인다. 정보와 제자는 옮길 수 없다.", "tip"));
            }
            Draw();
            while (await app.Dialogs.Show("수송", "", null, new[] { box }, new List<Choice> { new Choice("보낸다", style: Choice.Do), Choice.Close("그만둔다") }, "mid") == 0) { if (!p.Empty) return true; app.Toast("보낼 것을 정해야 한다"); }
            return false;
        }
    }
}
