using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>전투 화면의 글자, 단추, 부대 깃발, 예측판, 입력</summary>
    public sealed partial class BattleView
    {
        static readonly Dictionary<string, Color> Shades = new Dictionary<string, Color> { ["day"] = new Color32(12, 12, 10, 165), ["dawn"] = new Color32(22, 14, 14, 165), ["dusk"] = new Color32(24, 12, 9, 165), ["night"] = new Color32(5, 8, 14, 165), ["fire"] = new Color32(26, 10, 6, 165) };

        sealed class Badge { public VisualElement Box, Gauge, Fill, Photo; public Label Name, Men, Tag; public bool Hot; }
        sealed class Floater { public Label L; public BattleUnit Unit; public float Start, Rise; }

        VisualElement hud, field, shade, marks, floats, unitCard, commands, tools, cutin, banner, flash, forecastBox, groundBox;
        Label title, objective, turnText, counts, hint;
        BattleUnit forecast;
        readonly Dictionary<BattleUnit, Badge> badges = new Dictionary<BattleUnit, Badge>(); readonly List<Floater> floaters = new List<Floater>();
        bool down, dragging; Vector2 downAt, lookAt;

        void BuildHud()
        {
            VisualElement Pass(VisualElement e) { e.pickingMode = PickingMode.Ignore; return e; }
            field = El("fill"); shade = Image(GameAssets.Texture("UI/vignette"), "fill"); marks = Pass(El("fill")); floats = Pass(El("fill")); flash = Pass(El("fill")); flash.style.backgroundColor = new Color(1, .94f, .8f);
            title = Text("", "nm"); objective = Text("", "ob"); turnText = Text("", "strong"); counts = Text("", ""); tools = El("row");
            var top = Pass(El("btop", Pass(El("grow", title, objective)), Pass(El("", turnText, counts)).Also(e => { e.style.marginRight = 24; e.style.alignItems = Align.FlexEnd; }), tools));
            unitCard = El("bunit frame"); commands = El("bcmd"); hint = Text("", "hint");
            var tip = Pass(El("row", hint)); tip.style.marginBottom = 8; tip.style.marginLeft = 4;
            forecastBox = Pass(El("forecast frame hidden")); groundBox = Pass(El("forecast ground frame hidden")); banner = Pass(El("banner")); cutin = Pass(El("cutin"));
            hud = El("fill hidden", field, shade, marks, floats, top, Pass(El("bbot", unitCard, Pass(El("grow", tip, commands)))), groundBox, forecastBox, flash, banner, cutin); app.Root.Add(hud);

            field.RegisterCallback<PointerDownEvent>(e => { down = true; dragging = false; downAt = e.localPosition; lookAt = look; field.CapturePointer(e.pointerId); });
            field.RegisterCallback<PointerMoveEvent>(e =>
            {
                if (sim == null || stage == null) return; Vector2 p = e.localPosition;
                if (down) { if ((p - downAt).magnitude > 9) dragging = true; if (dragging) { lookTo = null; look = lookAt + new Vector2(downAt.x - p.x, p.y - downAt.y) / UnitPx; } return; }
                if (e.pointerType != UnityEngine.UIElements.PointerType.mouse) return;
                var h = stage.Pick(ToWorld(p)); stage.Hover = sim.Busy ? null : h; var o = h.HasValue ? sim.At(h.Value) : null; var f = o != null && o.Side == 'E' ? o : null; if (f != forecast) { forecast = f; ShowForecast(); } ShowGround();
            });
            field.RegisterCallback<PointerUpEvent>(e => { field.ReleasePointer(e.pointerId); bool tap = down && !dragging; down = dragging = false; if (tap && sim != null && stage != null) Tap(stage.Pick(ToWorld(e.localPosition)), e.pointerType != UnityEngine.UIElements.PointerType.mouse); });
            field.RegisterCallback<WheelEvent>(e =>
            {
                if (sim == null) return; var before = ToWorld(e.localMousePosition); zoomTo = 0; lookTo = null; zoom = Mathf.Clamp(zoom * (e.delta.y < 0 ? 1.1f : .91f), .9f, 2.6f); Aim(); look += before - ToWorld(e.localMousePosition); Aim();
            });
        }

        /// <summary>전장을 끌고 있는가</summary>
        public bool Dragging => Active && down && dragging;
        /// <summary>마우스가 지금 칠 수 있는 적 위에 있는가</summary>
        public bool Targeting => Active && stage != null && sim != null && !sim.Busy && forecast != null && stage.TargetUnits != null && stage.TargetUnits.Contains(forecast);

        void ShowHud(string time)
        {
            hud.RemoveFromClassList("hidden"); title.text = def.Name + (string.IsNullOrEmpty(def.Date) ? "" : $"  <size=16><color={Ko.Muted}>{def.Date}</color></size>");
            shade.style.unityBackgroundImageTintColor = Shades.TryGetValue(time, out var c) ? c : Shades["day"]; hint.text = "전장을 살피는 중"; commands.Clear(); unitCard.Clear(); tools.Clear(); objective.text = turnText.text = counts.text = "";
        }

        void HideHud()
        {
            hud.AddToClassList("hidden"); marks.Clear(); badges.Clear(); floats.Clear(); floaters.Clear(); forecast = null; forecastBox.AddToClassList("hidden"); groundBox.AddToClassList("hidden"); banner.RemoveFromClassList("on"); cutin.RemoveFromClassList("on");
        }

        void Say(string t) => hint.text = t;

        /// <summary>전군의 사기. 아직 싸우는 동안에는 1 아래로 보이지 않는다.</summary>
        int Spirit(char side) => Mathf.CeilToInt((float)sim.MoraleOf(side));

        void Refresh()
        {
            if (sim == null || stage == null) return;
            Highlight(); objective.text = sim.ObjectiveText(); turnText.text = $"{Mathf.Min(sim.Turn, sim.MaxTurn)} / {sim.MaxTurn} 차례"; counts.text = $"<color=#9cc4de>아군 {sim.Live('P').Count}부대, 사기 {Spirit('P')}/100</color>   <color={Ko.Bad}>적 {sim.Live('E').Count}부대, 사기 {Spirit('E')}/100</color>";

            // 고른 부대
            var u = info ?? selected; unitCard.Clear();
            if (u != null && u.Alive)
            {
                if (u.PersonId != "") unitCard.Add(Ui.Face(u.PersonId));
                var b = El("grow", Text(u.Name, "nm"), Text((u.PersonId != "" ? app.Data.Army.Arms.TryGetValue(u.Kind, out var arm) ? arm.Name + " 부대" : "" : u.Captain) + "  " + GroundLine(u), "small muted"), Text($"병력 <b>{u.Men}</b>/{u.MaxMen}"));
                if (u.Side == 'E' && app.Data.Army.Foes.TryGetValue(u.Kind, out var foe) && foe.Desc != "") b.Add(Text(foe.Desc, "small warn"));
                { b.Add(El("row", Text("사기", "small"), Gauge((float)u.Morale, u.Morale < 30 ? "red" : "green"), Text($"{Mathf.RoundToInt((float)u.Morale)}/100", "small"))); b.Add(Text("<size=13>" + string.Join("  ", new[] { 0, 1, 2 }.Select(n => $"{app.Data.Rules.Stats[n]} <b>{Ui.Of("stat", u.Stats[n])}</b>")) + "</size>", "small")); }
                unitCard.Add(b);
            }
            else unitCard.Add(Text(sim.Phase == 'D' ? "부대 배치" : sim.Phase == 'A' ? "동료의 차례" : sim.Phase == 'E' ? "적의 차례" : "부대를 고르세요", "nm"));

            // 명령
            commands.Clear();
            if (sim.Phase == 'D') commands.Add(Btn2("전투 시작", "", StartFight, "btn go", true, ""));
            else
            {
                var s = selected; bool can = s != null && !s.Acted && Mine;
                if (s != null && !s.Ai)
                {
                    foreach (var k in s.Ops) { var o = app.Data.Army.Ops[k]; if (can && sim.OpBlocked(s, k) == "") commands.Add(Btn2(o.Name, o.Cooldown > 50 ? "전투에 한 번" : $"재사용 {o.Cooldown}차례", () => UseOp(k), "btn" + (mode == k ? " on" : "")).Also(b => b.tooltip = o.Desc)); }
                    if (can) commands.Add(Btn2("방어", "피해 -25%", Defend, "btn", true, ""));
                }
                if (undo.HasValue && Mine) commands.Add(Btn2("되돌리기", "", Undo, "btn"));
                int rest = sim.Live('P').Count(z => !z.Acted && !z.Ai && z.Hidden == 0); commands.Add(Btn2("차례 마침", rest > 0 ? $"남은 부대 {rest}" : "모두 행동함", EndTurn, "btn" + (rest == 0 ? " go" : ""), Mine));
            }
            hint.style.visibility = sim.Phase == 'D' || (Mine && !sim.Auto) ? Visibility.Visible : Visibility.Hidden;
            tools.Clear(); tools.Add(Btn((zoomTo > 0 ? zoomTo : zoom) < 1.2f ? "가까이" : "전체 보기", ToggleWhole, "btn sm")); tools.Add(Btn(sim.Auto ? "자동 끄기" : "자동", ToggleAuto, "btn sm" + (sim.Auto ? " on" : ""))); tools.Add(Btn($"{speed}배속", NextSpeed, "btn sm")); tools.Add(Btn(askRetreat ? "정말 철수?" : "철수", Retreat, "btn sm" + (askRetreat ? " on" : ""), !sim.Busy)); tools.Add(app.SoundButton());

            foreach (var z in sim.Units) Mark(z);
            ShowForecast();
        }

        // ── 부대 깃발 ──
        void Mark(BattleUnit u)
        {
            if (!u.Alive || stage.Pose(u).DiedAt > 0) { if (badges.TryGetValue(u, out var old)) { old.Box.RemoveFromHierarchy(); old.Tag.RemoveFromHierarchy(); badges.Remove(u); } return; }
            if (!badges.TryGetValue(u, out var b))
            {
                b = badges[u] = new Badge { Name = Text(u.Name.Replace("일본군 ", ""), "nm"), Men = Text("", "hp"), Tag = Text("", "tag"), Fill = El("v") }; b.Gauge = El("gauge", b.Fill);
                b.Box = El("badge" + (u.Side == 'E' ? " e" : u.Kind == "ally" || u.Guest ? " a" : ""));
                if (u.PersonId != "") { b.Photo = El("im"); var im = Image(GameAssets.Portrait(app.Data, u.PersonId), "cover"); im.style.position = Position.Absolute; im.style.left = -13; im.style.top = -14; im.style.width = 52; im.style.height = 64; b.Photo.Add(im); b.Box.Add(b.Photo); }
                b.Box.Add(El("in", b.Name, El("row", b.Men, b.Gauge))); b.Box.Query().ForEach(e => e.pickingMode = PickingMode.Ignore); marks.Add(b.Box); marks.Add(b.Tag); b.Name.style.display = DisplayStyle.None;
            }
            float r = (float)u.Men / u.MaxMen; b.Men.text = u.Men.ToString(); b.Men.style.color = (Color)(r > .5f ? new Color32(243, 236, 214, 255) : r > .25f ? new Color32(230, 195, 124, 255) : new Color32(234, 138, 108, 255));
            b.Fill.style.width = Length.Percent((float)u.Morale); b.Gauge.EnableInClassList("red", u.Morale < 30); b.Gauge.EnableInClassList("green", u.Morale >= 30);
            var (t, c) = u.Confused ? ("혼란", "#c9b4da") : u.Pinned > 0 ? ("제압", "#e59a7c") : u.Hidden > 0 ? ("매복", "#b4cbd9") : u.Dug ? ("참호", "#b4cbd9") : u.Defending && u.Side == 'P' ? ("방어", "#b4cbd9") : u.Weakened > 0 ? ("지휘 혼선", "#e59a7c") : u.Morale < 30 ? ("동요", "#e59a7c") : sim.Map.Ter(u.Pos).High ? ("고지", "#e6c878") : sim.Map.Ter(u.Pos).Shelter ? ("엄폐", "#a9c79a") : ("", "#ffffff");
            b.Tag.text = t; if (ColorUtility.TryParseHtmlString(c, out var col)) b.Tag.style.color = col;
        }

        static void Put(VisualElement e, float x, float y) => e.style.translate = new Translate(x, y);

        void DrawHud()
        {
            float k = UnitPx;
            foreach (var kv in badges)
            {
                var (u, b) = (kv.Key, kv.Value); var p = ToPanel(stage.At(u)); bool hot = selected == u || info == u || sim.Phase == 'D' || (stage.Hover == u.Pos && !sim.Busy);
                if (hot != b.Hot) { b.Hot = hot; b.Box.EnableInClassList("hot", hot); b.Name.style.display = hot ? DisplayStyle.Flex : DisplayStyle.None; }
                Put(b.Box, p.x - 42, p.y + k * .36f); Put(b.Tag, p.x - 50, p.y - k * (u.Horse ? 1.2f : .98f) - 12);
            }
            if (!groundBox.ClassListContains("hidden") && stage.Hover.HasValue) { var p = ToPanel(stage.At(stage.Hover.Value)); float x = p.x + k * 1.1f; if (x > PanelW - 270) x = p.x - k * 1.1f - 252; Put(groundBox, x, Mathf.Clamp(p.y - k, 90, Mathf.Max(90, PanelH - 380))); }
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i]; float q = Time.time - f.Start; if (q > 1) { f.L.RemoveFromHierarchy(); floaters.RemoveAt(i); continue; }
                var p = ToPanel(stage.At(f.Unit)); Put(f.L, p.x - 130, p.y - k * (1.3f + q * .45f + f.Rise * .36f)); float pop = 1 + .9f * Mathf.Exp(-q * 13); f.L.style.scale = new Vector2(pop, pop); f.L.style.opacity = q > .65f ? (1 - q) / .35f : 1;
            }
            if (stage.Flash > .01f) stage.Flash *= Mathf.Exp(-7 * Time.deltaTime); else stage.Flash = 0; flash.style.opacity = stage.Flash;
            if (!forecastBox.ClassListContains("hidden") && forecast != null) { var p = ToPanel(stage.At(forecast)); float x = p.x + k * 1.2f; if (x > PanelW - 270) x = p.x - k * 1.2f - 252; Put(forecastBox, x, Mathf.Clamp(p.y - k * 2.6f, 90, Mathf.Max(90, PanelH - 440))); }
        }

        public void Float(BattleUnit u, string text, string color, bool big = false)
        {
            if (stage != null && !big && u.Alive) { if (text.Contains("+")) stage.Fx.Aura(stage.At(u), new Color(.62f, .95f, .55f), .7f); else if (color == "#b4cbd9" || color == "#c4d8e4") stage.Fx.Aura(stage.At(u), new Color(.5f, .78f, 1), .7f); }
            var l = Text(text, "float"); l.style.fontSize = big ? 32 : 24; if (ColorUtility.TryParseHtmlString(color, out var c)) l.style.color = c;
            floaters.Add(new Floater { L = l, Unit = u, Start = Time.time, Rise = floaters.Count(f => f.Unit == u && Time.time - f.Start < .5f) }); floats.Add(l);
        }

        // ── 지형 ──
        string GroundLine(BattleUnit u) { var t = sim.Map.Ter(u.Pos); return (t.High ? $"<color=#e6c878>{t.Name}</color>" : t.Name) + (t.Cover > 0 ? $" <color=#a9c79a>엄폐 {t.Cover}%</color>" : t.Cover < 0 ? $" <color={Ko.Bad}>피해 +{-t.Cover}%</color>" : ""); }

        /// <summary>빈 칸을 가리키면 그 땅의 이점과 불리함을 보여 준다.</summary>
        void ShowGround()
        {
            bool on = stage.Hover.HasValue && forecast == null && !sim.Busy && (sim.Phase == 'D' || Mine); var notes = on ? sim.GroundNotes(stage.Hover.Value) : null; on = on && notes.Count > 0 && sim.At(stage.Hover.Value) == null;
            groundBox.EnableInClassList("hidden", !on); if (!on) return;
            groundBox.Clear(); groundBox.Add(Text(sim.Map.Ter(stage.Hover.Value).Name, "strong")); foreach (var n in notes) groundBox.Add(Text(n, "small"));
        }

        // ── 예측판 ──
        void ShowForecast()
        {
            var t = forecast; var a = selected; forecastBox.Clear();
            bool on = t != null && t.Alive && a != null && Mine && stage.TargetUnits != null && stage.TargetUnits.Contains(t) && !stage.Friendly; forecastBox.EnableInClassList("hidden", !on); if (!on) return;
            forecastBox.Add(Text(t.Name, "strong")); if (t.Captain != "") forecastBox.Add(Text(t.Captain, "small muted"));
            if (mode == "confuse") { forecastBox.Add(Text($"성공 가망 {BattleSim.ConfuseChance(a, t)}%", "dm")); return; }
            if (mode == "snipe") { forecastBox.Add(Text($"사기 -{Num.Round(BattleSim.SnipeMorale(a))}", "dm")); forecastBox.Add(Text("2차례 동안 공격력 -25%", "small")); return; }
            double mult = mode == "focus" ? 1.35 : mode == "charge" ? 1.8 : mode == "break" ? 1.6 : mode == "suppress" ? .85 : 1; bool rush = mode == "charge" || mode == "break";
            var spot = rush ? sim.ChargeFrom(a, t, mode) : null; var f = sim.Calc(a, t, mult, 0, spot, null, rush); double dm = mode == "bomb" ? BattleSim.BombDamage(a, t) : f.Damage;
            bool back = (mode == null || mode == "charge") && dm < t.Men && (mode != null ? t.Power > 0 && t.Range >= 1 && t.Pinned == 0 && !t.Confused : sim.CanCounter(t, a));
            forecastBox.Add(Text($"{Num.Round(dm * .9)}~{Num.Round(dm * 1.1)}명 피해", "dm")); forecastBox.Add(Text($"적 병력 {t.Men} → <b>{Math.Max(0, Num.Round(t.Men - dm))}</b>")); forecastBox.Add(Text(back ? $"반격 {Num.Round(sim.Calc(t, a, mode == "charge" ? .35 : .5, 0, null, spot).Damage)}명" : "반격 없음"));
            if (f.Reasons.Count > 0 && mode != "bomb") forecastBox.Add(Text(string.Join(", ", f.Reasons), "small muted"));
        }

        // ── 큰 글자 ──
        public async Task Banner(string main, string sub, string tone)
        {
            banner.Clear(); banner.Add(Text(main, "t")); if (!string.IsNullOrEmpty(sub)) banner.Add(Text(sub, "s")); banner.EnableInClassList("red", tone == "red"); banner.AddToClassList("on"); if (tone == "blue") Fx("turn");
            await Wait(string.IsNullOrEmpty(sub) ? 700 : 1150); banner.RemoveFromClassList("on");
        }

        async Task Cut(VisualElement picture, string who, string name, int ms)
        {
            Fx("skill"); cutin.Clear(); cutin.Add(new Rays()); cutin.Add(picture); cutin.Add(El("", Text(who, "s"), Text(name, "t"))); cutin.AddToClassList("on"); await Wait(ms); cutin.RemoveFromClassList("on"); await Wait(160);
        }

        public async Task CutIn(BattleUnit u, string op)
        {
            await Cut(Ui.Face(u.PersonId), u.Name, op, 900); if (stage == null) return;
            Fx("aura"); stage.Fx.Aura(stage.At(u), u.Side == 'P' ? new Color(1, .8f, .42f) : new Color(1, .36f, .24f), 1.2f); punch = Mathf.Max(punch, .04f);
        }
    }
}
