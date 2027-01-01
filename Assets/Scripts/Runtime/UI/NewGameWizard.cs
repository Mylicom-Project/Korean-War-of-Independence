using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>새 이야기: 난이도, 인물 만들기, 소속. 언제나 개인으로 시작한다.</summary>
    static class NewGameWizard
    {
        static readonly string[] StatHelp = { "이끄는 병력과 버티는 힘", "총과 칼의 위력", "작전과 정보, 매복", "고을과 사업, 교섭", "사람을 얻고 돈을 모으는 힘" };
        static readonly Dictionary<string, int[]> Presets = new Dictionary<string, int[]> { ["고르게"] = new[] { 22, 22, 22, 22, 22 }, ["지휘관"] = new[] { 40, 34, 16, 6, 14 }, ["참모"] = new[] { 22, 6, 44, 26, 12 }, ["교섭가"] = new[] { 10, 4, 20, 34, 42 }, ["비우기"] = new int[5] };

        /// <summary>돌아가면 null</summary>
        public static async Task<NewGameOptions> Run(GameApp app)
        {
            var D = app.Data; var add = new int[5]; string name = ""; var o = new NewGameOptions { Mode = "man", FactionId = "gunjeong", Hero = new HeroSetup() };
            int Left() => GameSession.StatPool - add.Sum();
            const string On = " on";

            void War(VisualElement b)
            {
                b.Clear(); b.Add(Text("누구나 한 사람으로 시작한다. 대원으로 들어가 임무를 해내고 승진하거나, 무소속으로 홀로 길을 찾는다. 참모장이 되어 신임을 얻으면 단체를 물려받고, 동지를 모으면 내 단체를 세울 수도 있다.", "p"));
                b.Add(Text("난이도", "h3")); foreach (var k in D.Balance.Difficulty) b.Add(Btn2(k.Value.Name, k.Value.Desc, () => { o.Difficulty = k.Key; War(b); }, "btn line" + (o.Difficulty == k.Key ? On : ""), true, "select").Also(x => { x.style.flexDirection = FlexDirection.Column; x.style.alignItems = Align.FlexStart; }));
            }

            void Hero(VisualElement b, Button next)
            {
                b.Clear(); var col = El(""); col.style.width = 312; col.style.marginRight = 28;
                var big = El("ph", Image(GameAssets.Texture("Art/Portraits/" + o.Hero.Face))); big.style.width = 236; big.style.height = 289; col.Add(big); var faces = El("faces");
                foreach (var f in GameSession.Faces.Keys) faces.Add(Tile("pick" + (o.Hero.Face == f ? On : ""), () => { o.Hero.Face = f; Hero(b, next); }, "select", El("ph", Image(GameAssets.Texture("Art/Portraits/" + f)))));
                col.Add(faces); var r = El("grow"); b.Add(El("two", col, r));

                var field = new TextField("이름") { value = name, maxLength = 8 }; r.Add(field);
                var left = Text("", "gold"); r.Add(El("spread", Text("능력", "h3"), left)); var nums = new Label[5]; var bars = new SliderInt[5]; var ops = Text("", "tip");
                void Sync()
                {
                    left.text = $"남은 포인트 <b>{Left()}</b>/{GameSession.StatPool}";
                    for (int i = 0; i < 5; i++) { bars[i].SetValueWithoutNotify(GameSession.StatBase + add[i]); nums[i].text = $"{GameSession.StatBase + add[i]}{Limit(GameSession.StatTop)}"; }
                    ops.text = $"쓸 수 있는 특수작전: <color={Ko.Gold}>{string.Join(", ", D.OpsOf(add.Select(v => v + GameSession.StatBase).ToArray(), new[] { GameSession.Talents[o.Hero.Talent].Trait }).Select(k => D.Army.Ops[k].Name))}</color>";
                    bool named = GameApp.CleanName(name, "") != ""; next.SetEnabled(named && Left() == 0);
                    next.Q<Label>(className: "t").text = !named ? "이름을 적어 주세요" : Left() > 0 ? $"포인트 {Left()}을 더 나눠 주세요" : "다음";
                }
                for (int i = 0; i < 5; i++)
                {
                    int n = i; nums[i] = Text("", "n"); bars[i] = new SliderInt(GameSession.StatBase, GameSession.StatTop); bars[i].style.flexGrow = 1;
                    bars[i].RegisterValueChangedCallback(e => { add[n] = Math.Min(e.newValue - GameSession.StatBase, Left() + add[n]); Sync(); });
                    r.Add(El("statrow", Text(D.Rules.Stats[i], "k st" + i), Text(StatHelp[i], "d"), bars[i], nums[i]));
                }
                field.RegisterValueChangedCallback(e => { name = e.newValue; Sync(); });
                var pre = El("chips"); foreach (var k in Presets) pre.Add(Btn(k.Key, () => { add = k.Value.ToArray(); Sync(); }, "btn sm", true, "select")); r.Add(pre);
                r.Add(ops); r.Add(Text("재능", "h3")); var tal = El("chips");
                foreach (var t in GameSession.Talents) tal.Add(Btn2(t.Value.Name, t.Value.Desc, () => { o.Hero.Talent = t.Key; Hero(b, next); }, "btn sm" + (o.Hero.Talent == t.Key ? On : ""), true, "select").Also(x => { x.style.width = Length.Percent(31.5f); x.style.flexShrink = 1; }));
                r.Add(tal); Sync();
            }

            void Side(VisualElement b)
            {
                b.Clear();
                var list = El(""); list.style.width = 500; list.style.marginRight = 28; list.AddToClassList("sides");
                foreach (var k in D.KoreanFactions.Append("")) { if (k == "" || k == D.KoreanFactions[0]) list.Add(Text(k == "" ? "개인 활동으로 시작" : "단체 소속으로 시작", "side-h" + (k == "" ? "" : " team"))); list.Add(Tile("btn line" + (o.FactionId == k ? On : ""), () => { o.FactionId = k; Side(b); }, "select", Flag(k), Text(k != "" ? D.Factions[k].Name : "무소속", "t"))); }
                var r = El("grow");
                if (o.FactionId != "")
                {
                    var z = D.Factions[o.FactionId]; r.Add(El("mug", Face(z.Leader), El("grow", Text(z.Name, "nm"), Text($"{D.People[z.Leader].Name} {z.Title}", "muted"), Text($"“{D.Dialogue.FactionIntro[o.FactionId]}”", "quote"))));
                    r.Add(Ledger("머무는 고을", z.Home)); r.Add(Ledger("병력", $"{z.Members * 10}명")); r.Add(Text(z.Desc, "tip")); r.Add(Ledger("하는 일", "회의에서 임무를 받고, 모금과 훈련, 작전과 교섭을 맡는다. 품팔이와 의뢰, 의거 같은 개인의 일도 할 수 있다."));
                    if (z.Far) r.Add(Text("만주까지는 태평양을 건너야 한다. 상하이까지 두 턴에서 세 턴이 걸린다.", "tip"));
                }
                else { r.Add(Text("무소속", "tt")); r.Add(Text("어디에도 속하지 않고 용정에서 홀로 시작한다. 의뢰와 품팔이로 먹고살며 들어갈 단체를 찾거나, 동지를 모아 새 단체를 세운다.", "p")); r.Add(Ledger("하는 일", "품팔이, 의뢰, 탐문, 수련, 의거. 회의와 임무, 공적과 급료는 없다.")); }
                b.Add(El("two", list, r));
            }

            for (int step = 0; step < 3;)
            {
                var b = El(""); var title = step == 0 ? "얼마나 험한 길을 갈 것인가" : step == 1 ? "당신은 누구인가" : "어디에 몸을 담을 것인가";
                if (step == 0) War(b); else if (step == 2) Side(b);
                var cs = new List<Choice> { new Choice(step == 2 ? "길을 떠난다" : "다음", style: Choice.Do) }; if (step > 0) cs.Add(new Choice("이전", style: Choice.Prev)); cs.Add(Choice.Close("돌아간다"));
                var wait = app.Dialogs.Show(title, $"1920년 3월. {step + 1}/3", null, new[] { b }, cs, "mid");
                if (step == 1) Hero(b, app.Dialogs.Buttons[0]);
                int c = await wait; if (c == 0) step++; else if (c == cs.Count - 1) return null; else step--;
            }
            o.Hero.Name = GameApp.CleanName(name, "무명"); o.Hero.Stats = add.Select(v => v + GameSession.StatBase).ToArray();
            return o;
        }
    }
}
