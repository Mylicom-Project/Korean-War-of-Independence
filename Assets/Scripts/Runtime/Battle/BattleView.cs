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
    /// <summary>전투 화면: 명령을 받아 규칙(BattleSim)에 넘기고, 규칙이 알려 주는 일을 연출한다. 글자와 단추는 BattleHud.cs에 있다.</summary>
    public sealed partial class BattleView : MonoBehaviour, IBattleView
    {
        GameApp app; Camera cam; BattleSim sim; BattleStage stage; BattleDef def;
        BattleUnit selected, info; string mode; bool askRetreat; int speed = 1;
        (BattleUnit unit, Hex pos, int face)? undo;
        Vector2 home; float zoom = Whole, zoomTo = Whole; Vector2 look; Vector2? lookTo; const float Whole = 1, Close = 1.7f; // 전장 전체를 볼 때와 싸울 때의 크기
        BattlePost post; float punch, opened;

        public bool Active => sim != null;
        /// <summary>시험에서 들여다본다.</summary>
        public BattleSim Sim => sim;

        public void Init(GameApp owner)
        {
            app = owner; cam = Camera.main;
            if (!cam) { cam = new GameObject("카메라").AddComponent<Camera>(); cam.tag = "MainCamera"; }
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color32(18, 18, 15, 255); cam.nearClipPlane = .1f; cam.farClipPlane = 50;
            post = cam.GetComponent<BattlePost>(); if (!post) post = cam.gameObject.AddComponent<BattlePost>(); post.enabled = false;
            BuildHud();
        }

        public async Task<BattleResult> Fight(BattleDef battle, List<BattleUnit> squad, BattleOptions options, Rng rng)
        {
            def = battle; sim = new BattleSim(app.Data, battle, squad, options, rng, this);
            selected = info = null; mode = null; undo = null; askRetreat = false; zoom = zoomTo = Whole; look = Vector2.zero; lookTo = null;
            var time = string.IsNullOrEmpty(battle.Time) ? "day" : battle.Time;
            stage = new BattleStage(sim, battle.Season ?? app.Game.Season, time); ShowHud(time);
            app.Audio.Play(string.IsNullOrEmpty(battle.Music) ? "battle" : battle.Music); post.Set(time); post.enabled = true; opened = float.MaxValue; punch = 0;
            try
            {
                await stage.Build(); if (!this) return null;
                Say("우리 부대 둘을 차례로 누르면 자리를 바꾼다."); Refresh();
                for (int i = 0; i < 3; i++) await app.Clock.Wait(0); // 땅과 부대가 모두 그려진 화면이 나온 다음에 막을 걷는다
                if (!this) return null; opened = Time.time; await app.Reveal(); if (!this) return null;
                var result = await sim.Run(); if (this) await app.Cover(); return result;
            }
            finally { if (this) { stage.Destroy(); stage = null; sim = null; HideHud(); post.enabled = false; } }
        }

        // ── 카메라 ──
        float PanelW => hud.resolvedStyle.width; float PanelH => hud.resolvedStyle.height;
        void Aim()
        {
            float w = PanelW, h = PanelH; if (float.IsNaN(w) || w < 10) return;
            float ease = 1 - Mathf.Exp(-6 * Mathf.Sqrt(speed) * Time.deltaTime);
            if (zoomTo > 0) { zoom = Mathf.Lerp(zoom, zoomTo, ease); if (Mathf.Abs(zoom - zoomTo) < .004f) { zoom = zoomTo; zoomTo = 0; } }
            if (lookTo.HasValue) { look = Vector2.Lerp(look, lookTo.Value, ease); if ((look - lookTo.Value).sqrMagnitude < .0004f) lookTo = null; }
            float px = Scale(zoom);
            float open = Mathf.Clamp01((Time.time - opened) / 1.6f); px *= 1 + punch + .22f * Mathf.Pow(1 - open, 3); punch *= Mathf.Exp(-8 * Time.deltaTime); // 싸움이 열릴 때 물러나고, 터질 때 다가선다
            cam.orthographicSize = h / 2 / px; home = BattleStage.Center(sim.Map.Height) - new Vector2(0, (190 - 90) / 2f / px);
            look = Within(look, px);
            var p = home + look; if (stage.Shake > .005f) { p += UnityEngine.Random.insideUnitCircle * stage.Shake; stage.Shake *= Mathf.Exp(-9 * Time.deltaTime); }
            cam.transform.position = new Vector3(p.x, p.y, -10);
        }
        /// <summary>한 단위의 화면 크기. 확대가 1이면 전장이 한 화면에 든다.</summary>
        float Scale(float z) => Mathf.Max(24, Mathf.Min((PanelW - 40) / 23.6f, (PanelH - 90 - 190) / (1.5f * FieldBaker.Tilt * (sim.Map.Height - 1) + 2.3f))) * z;
        /// <summary>전장 밖으로 너무 벗어나지 않게 한다.</summary>
        Vector2 Within(Vector2 v, float px)
        {
            float mx = Mathf.Max(0, 12.6f - PanelW / 2 / px), my = Mathf.Max(0, .75f * FieldBaker.Tilt * (sim.Map.Height - 1) + 1.9f - (PanelH - 280) / 2 / px);
            return new Vector2(Mathf.Clamp(v.x, -mx, mx), Mathf.Clamp(v.y, -my, my));
        }
        /// <summary>그 자리가 화면 가장자리에 있으면 안쪽으로 들어올 만큼만 카메라를 옮긴다.</summary>
        bool Show(Vector2 at)
        {
            if (down || stage == null || float.IsNaN(PanelW) || PanelW < 10) return false;
            float px = Scale(zoomTo > 0 ? zoomTo : zoom); var now = lookTo ?? look; var d = at - (BattleStage.Center(sim.Map.Height) - new Vector2(0, 50 / px)) - now;
            float x = PanelW * .32f / px, up = (PanelH / 2 - 190) / px, low = (PanelH / 2 - 270) / px;
            var to = Within(now + new Vector2(d.x - Mathf.Clamp(d.x, -x, x), d.y - Mathf.Clamp(d.y, -low, up)), px);
            if ((to - now).sqrMagnitude < .01f) return false; lookTo = to; return true;
        }
        /// <summary>쏘기 전에 두 부대가 모두 보이게 하고 카메라가 닿기를 기다린다.</summary>
        async Task Show(Vector2 a, Vector2 b) { bool moved = Show(a); moved |= Show(b); if (moved) await Wait(260); }
        void ToggleWhole() { bool whole = (zoomTo > 0 ? zoomTo : zoom) < 1.2f; zoomTo = whole ? Close : Whole; lookTo = null; if (whole && selected != null) Show(stage.At(selected)); Refresh(); }
        Vector2 ToPanel(Vector2 w) { var v = cam.WorldToViewportPoint(w); return new Vector2(v.x * PanelW, (1 - v.y) * PanelH); }
        Vector2 ToWorld(Vector2 p) => cam.ViewportToWorldPoint(new Vector3(p.x / PanelW, 1 - p.y / PanelH, 10));
        float UnitPx => PanelH / 2 / cam.orthographicSize;

        void LateUpdate()
        {
            if (sim == null || stage == null) return;
            Aim(); stage.Draw(cam); DrawHud();
        }

        // ── 고르기와 명령 ──
        bool Mine => !sim.Busy && sim.Phase == 'P' && sim.Outcome == null;

        void Highlight()
        {
            var s = stage; s.Selected = selected; s.SpawnCells = sim.Phase == 'D' ? sim.Spawn : null; s.MoveCells = s.AreaCells = s.ThreatCells = null; s.TargetUnits = null; s.Friendly = false;
            bool Land(Hex p) => sim.Map.Ter(p).Cost < 90;
            if (info != null && info.Side == 'E' && info.Alive && Mine) { var from = sim.Reach(info).Entries.Select(e => e.Pos).ToList(); s.ThreatCells = sim.Map.Cells().Where(p => Land(p) && from.Any(q => Hex.Distance(p, q) <= sim.RangeAt(info, q, p))).ToList(); }
            var u = selected; if (u == null || !Mine) return;
            if (mode != null)
            {
                int r = sim.OpRange(u, mode); s.Friendly = app.Data.Army.Ops[mode].On == "ally"; s.AreaCells = sim.Map.Cells().Where(p => Land(p) && p != u.Pos && Hex.Distance(p, u.Pos) <= (mode == "focus" ? sim.RangeAt(u, u.Pos, p) : r)).ToList(); s.TargetUnits = sim.Targets(u, mode); return;
            }
            if (!u.Moved) s.MoveCells = sim.Reach(u).Entries.Where(e => e.Cost > 0).Select(e => e.Pos).ToList();
            s.TargetUnits = u.Acted ? new List<BattleUnit>() : sim.Live('E').Where(f => sim.CanHit(u, f)).ToList();
        }

        void SelectNext() { if (!sim.Auto && selected == null && sim.Phase == 'P') { selected = sim.Live('P').Find(u => !u.Acted && !u.Ai && u.Hidden == 0); if (selected != null) Show(stage.At(selected)); } }

        async Task Do(Func<Task> what)
        {
            sim.Busy = true; info = null; forecast = null; Refresh();
            await what();
            sim.Busy = false; mode = null;
            if (sim.Judge()) { Refresh(); await sim.Finish(); return; }
            if (selected != null && (!selected.Alive || selected.Acted)) selected = null;
            SelectNext(); Refresh();
            if (!sim.Auto && sim.Live('P').All(u => u.Ai || u.Acted || u.Hidden > 0)) Say("모든 부대가 행동했다. 차례를 마치자.");
        }

        public void Tap(Hex? at, bool touch)
        {
            if (!at.HasValue || sim.Busy || sim.Outcome != null) return;
            var p = at.Value; var o = sim.At(p);
            if (sim.Phase == 'D') { Deploy(p, o); return; }
            if (sim.Phase != 'P') return;
            var u = selected; info = null; var targets = stage.TargetUnits ?? new List<BattleUnit>();
            if (mode != null)
            {
                var t = targets.Find(f => f.Pos == p); if (t == null) { mode = null; forecast = null; Refresh(); return; }
                if (touch && forecast != t && !stage.Friendly) { forecast = t; Say("같은 적을 한 번 더 누르면 실행한다."); Refresh(); return; }
                var k = mode; undo = null; Run(Do(() => sim.UseOp(u, t, k))); return;
            }
            if (o != null && o.Side == 'P')
            {
                forecast = null; Fx("select");
                if (o.Ai) { info = o; selected = null; Say("동료 지휘관이 이끄는 부대다. 차례를 마치면 스스로 움직인다."); }
                else { selected = u == o ? null : o; Say(o.Acted ? "이미 행동한 부대다." : o.Moved ? "붉게 빛나는 적을 누르면 공격한다." : "밝은 곳을 누르면 이동하고, 붉은 적을 누르면 공격한다."); }
                Refresh(); return;
            }
            if (u != null && o != null)
            {
                if (targets.Contains(o))
                {
                    if (touch && forecast != o) { forecast = o; Say("같은 적을 한 번 더 누르면 공격한다."); Refresh(); return; }
                    undo = null; Run(Do(async () => { await sim.Fire(u, o); u.Acted = true; })); return;
                }
                info = o; Say(u.Acted ? "이미 행동한 부대다." : "사거리 밖이다. 붉은 땅은 이 부대가 다음에 칠 수 있는 곳이다."); Refresh(); return;
            }
            if (u != null && !u.Moved)
            {
                var reach = sim.Reach(u);
                if (reach.Has(p) && p != u.Pos)
                {
                    undo = (u, u.Pos, u.Facing); var path = reach.PathTo(p);
                    Run(Do(async () =>
                    {
                        u.Moved = true; await sim.MoveUnit(u, path);
                        if (!u.Alive || u.Pos != p || u.Pinned > 0) undo = null; // 매복에 걸린 걸음은 무를 수 없다
                    }));
                    return;
                }
            }
            selected = null; forecast = null; info = o; if (o != null) Say("붉은 땅은 이 부대가 다음에 칠 수 있는 곳이다."); Refresh();
        }

        void Deploy(Hex p, BattleUnit o)
        {
            info = null;
            if (o == null || o.Side != 'P') { if (selected != null && o == null && sim.Spawn.Contains(p)) { selected.Pos = p; selected = null; Fx("step"); } else info = o; }
            else if (selected != null && selected != o) { (selected.Pos, o.Pos) = (o.Pos, selected.Pos); selected = null; Fx("step"); }
            else { selected = selected == o ? null : o; Fx("select"); }
            Refresh();
        }

        public void StartFight()
        {
            if (sim.Phase != 'D') return;
            sim.Phase = 'P'; zoomTo = Close; selected = null; SelectNext(); Fx("turn"); Say("우리 부대를 눌러 명령을 내리자."); Refresh();
            if (sim.Surprise) Run(Banner("기습", "첫 차례, 적은 움직이지 못한다", "blue"));
            if (sim.Auto) Run(sim.AutoTurn());
        }
        public void EndTurn() { if (!Mine) return; selected = info = null; mode = null; undo = null; forecast = null; Run(sim.EndTurn()); }
        public void ToggleAuto() { sim.Auto = !sim.Auto; selected = null; mode = null; undo = null; Refresh(); if (sim.Auto && Mine) Run(sim.AutoTurn()); }
        public void NextSpeed() { speed = speed == 1 ? 2 : speed == 2 ? 4 : 1; Refresh(); }
        void Defend() { var u = selected; if (u == null || !Mine || u.Acted) return; u.Defending = u.Acted = u.Moved = true; undo = null; selected = null; SelectNext(); Fx("select"); Say("다음 차례까지 받는 피해가 25% 줄어든다."); Refresh(); }
        void Undo() { if (!undo.HasValue || !Mine) return; var (u, p, f) = undo.Value; u.Pos = p; u.Facing = f; u.Moved = u.Acted = false; selected = u; undo = null; mode = null; Refresh(); }
        void UseOp(string k)
        {
            var u = selected; if (u == null || !Mine || u.Acted || sim.OpBlocked(u, k) != "") return;
            var o = app.Data.Army.Ops[k]; if (o.On == "self") { undo = null; Run(Do(() => sim.UseOp(u, u, k))); return; }
            mode = mode == k ? null : k; forecast = null; Say(o.Desc); Refresh();
        }
        void Retreat()
        {
            if (sim.Busy) return;
            if (askRetreat) { Run(sim.Finish(true)); return; }
            askRetreat = true; Say("철수하면 작전은 실패한다. 한 번 더 누르면 철수한다."); Refresh();
            async Task Forget() { var s = sim; await app.Clock.Wait(3.5f); if (sim == s && sim != null) { askRetreat = false; Refresh(); } }
            Run(Forget());
        }

        public void Keys()
        {
            if (stage == null) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { if (mode != null) mode = null; else { selected = null; info = null; } forecast = null; Refresh(); }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) { if (sim.Phase == 'D') StartFight(); else EndTurn(); return; }
            var pan = new Vector2((Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0), (Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) ? 1 : 0)); if (pan != Vector2.zero) { lookTo = null; look += pan * 900 / UnitPx * Time.deltaTime; }
            if (!Mine) return;
            if (Input.GetKeyDown(KeyCode.Tab)) { var L = sim.Live('P').Where(u => !u.Acted && !u.Ai && u.Hidden == 0).ToList(); if (L.Count > 0) { selected = L[(L.IndexOf(selected) + 1) % L.Count]; mode = null; info = null; Show(stage.At(selected)); Refresh(); } }
            if (Input.GetKeyDown(KeyCode.Space)) ToggleWhole();
            if (Input.GetKeyDown(KeyCode.D)) Defend();
            if (Input.GetKeyDown(KeyCode.Z)) Undo();
            for (int i = 0; i < 9 && selected != null && i < selected.Ops.Count; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) { UseOp(selected.Ops[i]); break; }
        }

        // ── 규칙이 알려 주는 일 ──
        float Sec(int ms) => ms / 1000f / speed;
        void Face(BattleUnit a, Hex to) { var d = stage.At(to) - stage.At(a.Pos); if (Mathf.Abs(d.x) > .05f) a.Facing = d.x > 0 ? 1 : -1; stage.Turn(a, d.y); }
        /// <summary>몸을 돌리고 총을 겨눈다.</summary>
        UnitPose TakeAim(BattleUnit a, BattleUnit t) { var p = stage.Pose(a); stage.Aim(a, stage.At(t)); p.Aiming = true; return p; }
        void Jolt(float v) => stage.Shake = Mathf.Max(stage.Shake, v);
        /// <summary>소리가 난 자리에 맞춰 왼쪽과 오른쪽을 가른다.</summary>
        void FxAt(string s, Vector2 at, float volume = 1) => app.Audio.Fx(s, volume, Mathf.Clamp((at.x - cam.transform.position.x) / (cam.orthographicSize * cam.aspect) * .7f, -.8f, .8f));
        void Blast(Vector2 at, float k) { FxAt("boom", at); app.Audio.Duck(.45f); stage.Fx.Explosion(at, k); Jolt(.26f * k); punch = Mathf.Max(punch, .045f * k); post.Burst = Mathf.Max(post.Burst, .9f * k); }

        public void Fx(string s) => app.Audio.Fx(s);
        public void Changed() { if (sim.Busy) { selected = info = null; forecast = null; } else SelectNext(); Refresh(); }
        public Task Wait(int ms) => app.Clock.Wait(Sec(ms));

        public async Task Step(BattleUnit u, Hex from, Hex to)
        {
            Face(u, to); Show(stage.At(to)); FxAt(u.Horse ? "horse" : (def.Season ?? app.Game.Season) == "winter" ? "snow" : "step", stage.At(u)); var p = stage.Pose(u); p.From = from; p.To = to; p.Walking = true;
            await app.Clock.Tween(Sec(u.Horse ? 105 : 150), q => p.Slide = q); p.Walking = false; stage.Fx.Dust(stage.At(to), u.Horse ? 1.8f : 1);
        }

        public async Task Shoot(BattleUnit a, BattleUnit t, bool melee, bool quick)
        {
            Face(a, t.Pos); await Show(stage.At(a), stage.At(t)); if (stage == null) return; var p = TakeAim(a, t); if (melee && a.Horse) p.Aim = null; await Wait(quick ? 40 : 150);
            Vector2 A = stage.At(a), T = stage.At(t);
            if (melee)
            {
                if (a.Horse || a.Gun == "") FxAt("sabre", A, .7f); FxAt("melee", T); await app.Clock.Tween(Sec(130), q => p.Lunge = (T - A) * .45f * q); stage.Fx.Clash((A + T) / 2 + new Vector2(0, .35f)); Jolt(.1f); punch = Mathf.Max(punch, .02f); return;
            }
            if (a.Gun == "cannon")
            {
                FxAt("cannon", A); app.Audio.Duck(.5f); var from = stage.Fire(a, 0, 1); Jolt(.16f); await Wait(150); FxAt("shell", T);
                await app.Clock.Tween(Sec(430), q => { if (stage != null) stage.Shell = (from, T, q, true); }); stage.Shell = null; Blast(T + new Vector2(0, .1f), .8f); return;
            }
            bool gun = a.Shots > 0; if (gun) FxAt("mg", A); else FxAt(quick || a.Men < 40 ? "rifle" : "volley", A);
            int n = gun ? 10 : Mathf.Clamp(Mathf.RoundToInt(a.Men / 14f), 2, 9); FxAt("whiz", T, .7f);
            for (int i = 0; i < n; i++)
            {
                var from = stage.Fire(a, gun ? 0 : i, gun ? .68f : .56f); bool hit = UnityEngine.Random.value < .5f;
                stage.Fx.Shot(from, stage.Along(a, from, T, hit ? .6f : 1), hit);
                if (i % 3 == 1) FxAt(UnityEngine.Random.value < .18f ? "ricochet" : "dirt", T, .6f); await Wait(quick ? 14 : gun ? 62 : 34);
            }
        }

        public async Task ShootEnd(BattleUnit a, BattleUnit t, bool melee, bool quick)
        {
            var p = stage.Pose(a); if (melee) { var from = p.Lunge; await app.Clock.Tween(Sec(110), q => p.Lunge = from * (1 - q)); }
            p.Lunge = Vector2.zero; p.Aiming = false;
        }

        public void Hit(BattleUnit t, int damage, bool critical)
        {
            stage.Pose(t).HitAt = Time.time; Float(t, "-" + damage, critical ? "#f0c878" : "#ffffff", critical); Jolt(critical ? .16f : .07f); stage.Fx.Wound(stage.At(t) + new Vector2(0, .35f)); if (critical) { punch = Mathf.Max(punch, .035f); stage.Fx.Clash(stage.At(t) + new Vector2(0, .3f)); } Refresh();
        }

        public async Task Fall(BattleUnit t)
        {
            var at = stage.At(t); stage.Fx.Dust(at, 1.7f);
            stage.Pose(t).DiedAt = Time.time; FxAt("dirt", at); await Wait(320);
        }

        public async Task Snipe(BattleUnit u, BattleUnit t)
        {
            Face(u, t.Pos); await Show(stage.At(u), stage.At(t)); if (stage == null) return; var p = TakeAim(u, t); FxAt("rifle", stage.At(u)); var from = stage.Fire(u, 0, .75f); stage.Fx.Shot(from, stage.Along(u, from, stage.At(t), 0), true); punch = Mathf.Max(punch, .03f); await Wait(260); p.Aiming = false;
        }

        public async Task Throw(BattleUnit u, BattleUnit t)
        {
            Face(u, t.Pos); await Show(stage.At(u), stage.At(t)); if (stage == null) return; var p = TakeAim(u, t); Vector2 A = stage.At(u), T = stage.At(t);
            FxAt("sweep", A); await app.Clock.Tween(Sec(480), q => { if (stage != null) stage.Shell = (A, T, q, false); }); stage.Shell = null; Blast(T + new Vector2(0, .1f), 1); p.Aiming = false;
        }

        public async Task Finish(bool win, bool retreat)
        {
            foreach (var u in sim.Live(win ? 'E' : 'P')) { stage.Pose(u).DiedAt = Time.time; stage.Fx.Dust(stage.At(u), 1.4f); } Refresh(); // 진 쪽에 남은 병력은 전장에서 물러난다
            app.Audio.Play(""); Fx(win ? "win" : "lose"); if (win) foreach (var u in sim.Live('P')) stage.Fx.Aura(stage.At(u), new Color(1, .82f, .44f), 1.1f);
            await Banner(win ? "승리" : retreat ? "철수" : "패배", win ? sim.Remaining('E') > 0 ? "적의 사기가 무너져 남은 병력이 철수했다" : "적을 모두 물리쳤다" : !retreat && sim.MoraleOf('P') <= 0 && sim.Remaining('P') > 0 ? "사기가 무너져 남은 병력이 철수한다" : "살아남은 이들을 이끌고 물러난다", win ? "win" : "red"); if (win) Fx("cheer");
            await app.Clock.Wait(win ? 1.5f : .9f);
        }
    }
}
