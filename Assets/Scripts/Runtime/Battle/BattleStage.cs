using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine;

namespace IndependenceWar
{
    /// <summary>부대 하나의 움직임 상태. 규칙은 모르는, 화면만의 값이다.</summary>
    public sealed class UnitPose
    {
        public Hex From, To; public float Slide = -1; public Vector2 Lunge;
        public bool Walking, Aiming; public bool? Back; public float? Aim; public float HitAt = -9, DiedAt = -1, ShotAt = -9; public int Shooter;
    }

    /// <summary>전장의 땅과 부대, 연기와 총탄을 그린다. 판단은 하지 않고 BattleView가 시키는 대로 그린다.</summary>
    public sealed class BattleStage
    {
        const int GroundOrder = -10000, PropOrder = -9000, MarkOrder = -5000, UnitOrder = 0, OverOrder = 20000;
        const float K = FieldBaker.Tilt;
        static readonly float R3 = Mathf.Sqrt(3);
        /// <summary>칸에 견준 부대의 크기. 작을수록 부대 사이로 땅이 넓게 보인다.</summary>
        const float Body = .64f;

        readonly GameObject root; readonly SpriteBatch sprites, effects; readonly ShapeLayer marks, over; readonly BattleSim sim; readonly string season, time;
        readonly Dictionary<BattleUnit, UnitPose> poses = new Dictionary<BattleUnit, UnitPose>();
        Texture2D ground; readonly Material glowMaterial; Sprite groundSprite; readonly Sprite soft, disc, ring, ringBold;

        /// <summary>불꽃과 연기</summary>
        public readonly BattleFx Fx; readonly SpriteBatch glow; Color light = Color.white;
        public float Shake, Flash; public (Vector2 a, Vector2 b, float q, bool big)? Shell;

        // 칸 표시
        public List<Hex> SpawnCells, MoveCells, AreaCells, ThreatCells; public List<BattleUnit> TargetUnits; public bool Friendly; public Hex? Hover; public BattleUnit Selected;

        public BattleStage(BattleSim sim, string season, string time)
        {
            this.sim = sim; this.season = season; this.time = time; root = new GameObject("전장");
            Transform Group(string n) { var g = new GameObject(n).transform; g.SetParent(root.transform, false); return g; }
            var probe = root.AddComponent<SpriteRenderer>(); var mat = probe.sharedMaterial; Object.Destroy(probe);
            Fx = new BattleFx(root.transform, OverOrder + 10, MarkOrder - 1, season == "winter"); var add = Resources.Load<Shader>("Shaders/Glow"); if (add && add.isSupported) glowMaterial = new Material(add) { hideFlags = HideFlags.DontSave }; glow = new SpriteBatch(Group("빛"), glowMaterial);
            sprites = new SpriteBatch(Group("부대")); effects = new SpriteBatch(Group("연기")); marks = new ShapeLayer(root.transform, mat, MarkOrder); over = new ShapeLayer(root.transform, mat, OverOrder);
            soft = GameAssets.Shape("soft"); disc = GameAssets.Shape("disc"); ring = GameAssets.Shape("ring"); ringBold = GameAssets.Shape("ring_bold");
        }

        public async Task Build()
        {
            var f = await FieldBaker.Bake(sim.Map, season, time); if (!root) return;
            ground = new Texture2D(f.Width, f.Height, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "전장" }; ground.SetPixels32(f.Pixels); ground.Apply(true, true);
            groundSprite = Sprite.Create(ground, new Rect(0, 0, f.Width, f.Height), new Vector2(0, 1), FieldBaker.PixelsPerUnit, 0, SpriteMeshType.FullRect);
            void Put(Sprite s, Vector3 p, Vector3 scale, Color c, int order) { var g = new GameObject(s.name); g.transform.SetParent(root.transform, false); g.transform.localPosition = p; g.transform.localScale = scale; var r = g.AddComponent<SpriteRenderer>(); r.sprite = s; r.color = c; r.sortingOrder = order; }
            Put(groundSprite, f.Origin, Vector3.one, Color.white, GroundOrder); int n = PropOrder; light = Color.Lerp(Color.white, f.Light, .7f);
            foreach (var p in f.Props)
            {
                Put(GameAssets.Prop(p.Kind, true), p.Pos, new Vector3(p.Flip ? -p.Size : p.Size, p.Size, 1), f.Light, n++);
            }
        }

        public void Destroy() { Fx.Destroy(); if (glowMaterial) Object.Destroy(glowMaterial); marks.Destroy(); over.Destroy(); Object.Destroy(root); if (groundSprite) Object.Destroy(groundSprite); if (ground) Object.Destroy(ground); }

        // ── 자리 ──
        public static Vector2 Center(int rows) => new Vector2(R3 * 6.25f, -1.5f * K * (rows - 1) / 2);
        public Vector2 At(Hex p) => new Vector2(R3 * (p.C + .5f * (p.R & 1)), -1.5f * K * p.R + (float)sim.Map.Ter(p).Height * FieldBaker.Lift);
        public UnitPose Pose(BattleUnit u) { if (!poses.TryGetValue(u, out var p)) poses[u] = p = new UnitPose(); return p; }
        public Vector2 At(BattleUnit u)
        {
            var p = Pose(u); if (p.Slide >= 1 && u.Pos == p.To) p.Slide = -1;
            return (p.Slide >= 0 ? Vector2.Lerp(At(p.From), At(p.To), p.Slide) : At(u.Pos)) + p.Lunge;
        }
        public Hex? Pick(Vector2 w)
        {
            Hex? best = null; float bd = 1.05f;
            foreach (var h in sim.Map.Cells()) { var d = w - At(h); float q = d.x * d.x / (.87f * .87f) + d.y * d.y / (K * K); if (q < bd) { bd = q; best = h; } }
            return best;
        }

        // ── 방향 ── 화면 위쪽을 볼 때는 등이, 아래쪽을 볼 때는 얼굴이 보인다.
        public void Turn(BattleUnit u, float dy) { if (Mathf.Abs(dy) > .12f) Pose(u).Back = dy > 0; }
        bool Back(BattleUnit u)
        {
            var p = Pose(u); if (p.Back.HasValue) return p.Back.Value; var foes = sim.Units.Where(f => f.Alive && f.Side != u.Side).ToList(); if (foes.Count == 0) return false;
            var by = At(u.Pos); return At(foes.OrderBy(f => (At(f.Pos) - by).sqrMagnitude).First().Pos).y > by.y + .3f; // 아직 움직이지 않은 부대는 가까운 적을 본다
        }
        /// <summary>쏠 곳을 정한다. 총과 불꽃과 탄환이 모두 이 각도를 따른다.</summary>
        public void Aim(BattleUnit u, Vector2 at) { var d = at - At(u); Pose(u).Aim = Mathf.Atan2(d.y, Mathf.Max(.01f, d.x * u.Facing)) * Mathf.Rad2Deg; }
        /// <summary>총이 겨누는 각도. 바라보는 쪽이 0도, 화면 위쪽이 +. 대포는 받침이 무거워 조금만 돌린다.</summary>
        float Bearing(BattleUnit u)
        {
            bool back = Back(u); float rest = back ? 22 : -22; if (u.Gun == "cannon") rest = back ? GunBackAngle : GunFrontAngle; float want = Pose(u).Aim ?? rest;
            return u.Gun == "cannon" ? Mathf.Clamp(want, rest - 12, rest + 12) : want;
        }
        /// <summary>그 각도에 가장 가까운 사격 그림과, 모자란 만큼 더 돌릴 각도</summary>
        public static (int col, float turn) Nearest(int row, bool back, float want)
        {
            int best = back ? 6 : 0; for (int c = best, end = best + 6; c < end; c++) if (Mathf.Abs(AimTable.At[row, c, 0] - want) < Mathf.Abs(AimTable.At[row, best, 0] - want)) best = c;
            return (best, want - AimTable.At[row, best, 0]);
        }
        static Vector2 Rotate(Vector2 v, float deg) { float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), n = Mathf.Sin(r); return new Vector2(v.x * c - v.y * n, v.x * n + v.y * c); }
        static Vector2 Tip(int row, bool back, float want) { var (c, turn) = Nearest(row, back, want); return Rotate(new Vector2(AimTable.At[row, c, 1], AimTable.At[row, c, 2]), turn); }
        /// <summary>총구에서 총열을 따라 목표가 선 곳까지 곧게 나간 자리. 조금씩 흩어진다.</summary>
        public Vector2 Along(BattleUnit u, Vector2 from, Vector2 target, float spread)
        {
            float a = Bearing(u) * Mathf.Deg2Rad; var dir = new Vector2(Mathf.Cos(a) * u.Facing, Mathf.Sin(a)); float far = Mathf.Max(.5f, Vector2.Dot(target - from, dir) + .35f * dir.y);
            return from + dir * (far + Random.Range(-.3f, .3f) * spread) + new Vector2(-dir.y, dir.x) * Random.Range(-.05f, .05f) * far * spread;
        }
        /// <summary>몸을 기준으로 앞(x)과 왼쪽(y)으로 떨어진 자리를 화면으로 옮긴다.</summary>
        static Vector2 Spot(Vector2 q, float face, bool back) => new Vector2((q.x * .85f + q.y * (back ? -.53f : .53f)) * face, (q.x * (back ? .53f : -.53f) + q.y * .85f) * K) * Body;

        // ── 연출 ──
        /// <summary>총을 든 사람마다 부대 안의 번호와 총구가 놓인 곳. 첫 자리가 지휘관이다.</summary>
        List<(int man, Vector2 at)> Muzzles(BattleUnit u)
        {
            var by = At(u) + new Vector2(0, -.08f); float f = u.Facing, want = Bearing(u); bool back = Back(u); var L = new List<(int, Vector2)>(); int n = Heads(u);
            void Add(int man, Vector2 foot, float size, Vector2 tip) => L.Add((man, by + Spot(foot, f, back) + new Vector2(tip.x * f, tip.y) * size * Body));
            if (u.Gun == "mg") Add(0, Weapon, MgSize, Tip(GameAssets.MgRow, back, want) / AimTable.MgScale - new Vector2(0, .16f));
            else if (u.Gun == "cannon") Add(0, Weapon, GunSize, Rotate(back ? GunBack : GunFront, want - (back ? GunBackAngle : GunFrontAngle)) - new Vector2(0, .16f));
            else if (u.Horse) for (int i = 0, m = Mathf.Clamp((n + 1) / 2, 1, 3); i < m; i++) Add(i, Place(Riders, i, m), 2.3f, back ? new Vector2(.2f, .72f) : new Vector2(.2f, .58f));
            else if (u.Boss) for (int i = 0; i < n; i++) Add(i, Guards[i], GuardSize, Tip(GameAssets.AimRow("inf"), back, want));
            else for (int i = 0; i < n; i++) { int row = GameAssets.AimRow(KindOf(u, i)); if (row >= 0) Add(i, Place(Foot, i, n), i > 0 ? 1.7f : 1.84f, Tip(row, back, want)); }
            if (L.Count == 0) Add(0, Vector2.zero, 1.84f, new Vector2(.2f, .5f)); // 총 없는 지휘관이 혼자 남았을 때
            return L;
        }
        static string KindOf(BattleUnit u, int i) { string k = SpriteOf(u); return i == 0 && !string.IsNullOrEmpty(u.LeadSprite) ? u.LeadSprite : k == "rifle" && i % 3 == 1 ? "band" : k; }
        static int Heads(BattleUnit u) => Mathf.Clamp(Mathf.CeilToInt(u.Men / 16f), 1, 5);
        /// <summary>한 사람이 방아쇠를 당긴다. 총구가 번쩍이고 어깨가 밀린다.</summary>
        public Vector2 Fire(BattleUnit u, int i, float k)
        {
            var L = Muzzles(u); var (man, at) = L[i % L.Count]; var p = Pose(u); p.ShotAt = Time.time; p.Shooter = man;
            if (u.Gun == "cannon") Fx.CannonBlast(at, u.Facing, u.Facing * Bearing(u)); else { Fx.Muzzle(at, u.Facing, k, u.Facing * Bearing(u)); Fx.Casing(at - new Vector2(u.Facing * .32f, 0), u.Facing); } return at;
        }

        static Color C(float r, float g, float b, float a) => new Color(r / 255, g / 255, b / 255, a);

        public void Draw(Camera cam)
        {
            float t = Time.time, dt = Mathf.Min(.05f, Time.deltaTime);
            marks.Begin(); over.Begin(); sprites.Begin(); effects.Begin(); glow.Begin();
            void Cells(List<Hex> L, Color c) { if (L != null) foreach (var p in L) marks.Hex(At(p), 1, c); }
            Cells(SpawnCells, C(132, 166, 190, .28f)); Cells(ThreatCells, C(190, 48, 34, .22f)); Cells(MoveCells, C(132, 166, 190, .32f)); Cells(AreaCells, Friendly ? C(150, 180, 130, .2f) : C(176, 52, 38, .2f));
            foreach (var p in MoveCells ?? SpawnCells ?? new List<Hex>()) { var g = sim.Map.Ter(p); if (g.High) marks.HexLine(At(p), .86f, .045f, C(230, 200, 120, .85f)); else if (g.Shelter) marks.HexLine(At(p), .86f, .04f, C(150, 200, 130, .75f)); }
            if (Hover.HasValue) marks.HexLine(At(Hover.Value), .93f, .035f, C(242, 236, 214, .8f));

            foreach (var u in sim.Units)
            {
                var p = Pose(u); if (p.DiedAt > 0 ? t - p.DiedAt >= .45f : !u.Alive) continue;
                Unit(u, p, t);
            }
            if (TargetUnits != null) foreach (var u in TargetUnits) over.HexLine(At(u), .88f * (1 + Mathf.Sin(t * 6) * .05f), .05f, Friendly ? C(185, 207, 180, 1) : C(224, 105, 79, 1));
            if (Shell.HasValue)
            {
                var (a, b, q, big) = Shell.Value; var at = Vector2.Lerp(a, b, q) + new Vector2(0, (big ? 0 : .8f * (1 - q)) + Mathf.Sin(q * Mathf.PI) * (big ? Mathf.Clamp((b - a).magnitude * .3f, 1, 2.8f) : 2.6f)); Fx.Trail(at, big);
                effects.Draw(soft, Vector2.Lerp(a, b, q), .7f, .3f, C(6, 8, 8, .4f), MarkOrder + 3); effects.Draw(disc, at, big ? .16f : .2f, big ? .16f : .2f, C(23, 25, 26, 1), OverOrder + 1);
            }
            Fx.Draw(dt); Fx.Air(effects, glow, cam, season, time, t);
            marks.End(); over.End(); sprites.End(); effects.End(); glow.End();
        }

        // 몸을 기준으로 (앞, 왼쪽). 앞사람은 지휘관이다.
        static readonly Vector2[] Foot = { new Vector2(.4f, 0), new Vector2(.02f, .46f), new Vector2(.02f, -.46f), new Vector2(-.42f, .24f), new Vector2(-.42f, -.24f) };
        static readonly Vector2[] Riders = { new Vector2(.32f, .3f), new Vector2(.05f, -.46f), new Vector2(-.5f, .22f) };
        static readonly Vector2[] Guards = { new Vector2(.42f, .42f), new Vector2(.42f, -.42f), new Vector2(-.3f, .5f), new Vector2(-.3f, -.5f), new Vector2(-.62f, 0) };
        static Vector2 Place(Vector2[] L, int i, int n) => n == 1 ? Vector2.zero : L[i]; // 혼자면 한가운데 선다
        static readonly Vector2 Weapon = new Vector2(.3f, 0);
        // 대포의 총구 자리(너비 1 기준)와 포신의 각도. 총과 기관총은 AimTable에 있다.
        const float GunFrontAngle = -18.5f, GunBackAngle = 31, MgSize = .95f, GunSize = 1.5f, GuardSize = 1.62f;
        static readonly Vector2 GunFront = new Vector2(.47f, .13f), GunBack = new Vector2(.48f, .54f);

        public static string SpriteOf(BattleUnit u) => u.Horse ? (u.Side == 'P' ? "horse" : "cav") : u.Kind;

        const float Rim = 1.04f; // 부대 발밑의 둥근 테

        void Unit(BattleUnit u, UnitPose p, float t)
        {
            var s = At(u); bool P = u.Side == 'P', dead = p.DiedAt > 0; float alpha = dead ? Mathf.Clamp01(1 - (t - p.DiedAt) / .45f) : u.Hidden > 0 ? .55f : 1; // 궤멸하거나 물러난 부대는 먼지 속으로 바로 사라진다
            int order = UnitOrder + Mathf.RoundToInt(-s.y * 1000); bool done = P && u.Acted && sim.Phase == 'P' && !dead;
            if (!dead)
            {
                var a = s + new Vector2(0, -.08f); effects.Draw(disc, a, Rim, Rim * K, P ? C(58, 84, 106, .42f) : C(120, 34, 24, .42f), MarkOrder + 1);
                effects.Draw(Selected == u ? ringBold : ring, a, Rim, Rim * K, Selected == u ? C(246, 237, 207, 1) : !P ? C(204, 90, 69, 1) : done ? C(94, 106, 108, 1) : u.Ai ? C(127, 143, 138, 1) : C(196, 224, 242, 1), MarkOrder + 2);
            }
            bool hit = t - p.HitAt < .09f; var tint = hit ? new Color(1, 1, 1, alpha) : Color.Lerp(light, Color.white, .8f) * (done ? .66f : 1); tint.a = alpha; int n = 0; var by = s + new Vector2(0, -.08f); bool back = Back(u);
            int step = 3 - ((int)(t * 7) & 1), pose = dead ? 0 : p.Walking ? step : p.Aiming ? 1 : 0, still = pose > 1 ? pose : 0; string k = SpriteOf(u); float face = u.Facing; bool moving = !dead && p.Walking;
            void Man(string kind, int ps, Vector2 spot, float size)
            {
                size *= Body;
                // 저마다 다른 숨과 걸음, 총을 쏜 사람의 반동
                int me = n; float beat = t * (moving ? 13 : 1.7f) + me * 2.1f + u.Pos.C * 1.3f, bob = moving ? Mathf.Abs(Mathf.Sin(beat)) * .035f : 0, breath = dead ? 0 : Mathf.Sin(beat) * .009f, kick = p.Shooter == me ? Mathf.Exp(-(t - p.ShotAt) * 13) : 0, vary = Mathf.Repeat(me * .377f + u.Pos.R * .21f, 1);
                var q = Spot(spot - new Vector2(kick * .07f, 0), face, back); var at = by + q; int o = order - Mathf.RoundToInt(q.y * 300) + n++; var c = tint * (hit ? 1 : .93f + vary * .12f); c.a = tint.a; float tall = size * (1 + breath + (vary - .5f) * .05f);
                sprites.Draw(soft, at + new Vector2(.13f, .02f) * Body, .38f * size, .17f * size, C(6, 8, 8, .66f * alpha), o - 350, -8); 
                int row = ps == 1 && !hit && p.Aim.HasValue ? GameAssets.AimRow(kind) : -1; float lean = dead || !moving ? kick * 2 * face : Mathf.Sin(beat) * 2.2f;
                if (row >= 0) { var (col, turn) = Nearest(row, back, p.Aim.Value); sprites.Draw(GameAssets.Aim(row, col), at, size * face, tall, c, o, turn * face + lean); } else sprites.Draw(GameAssets.Unit(kind, ps, hit, back), at + new Vector2(0, bob), size * face, tall, c, o, lean);
            }
            int N = Mathf.Clamp(Mathf.CeilToInt((u.Men > 0 ? u.Men : u.Left > 0 ? u.Left : 40) / 16f), 1, 5);
            if (u.Horse) for (int i = 0, m = Mathf.Clamp((N + 1) / 2, 1, 3); i < m; i++) Man(k, pose, Place(Riders, i, m), 2.3f);
            else if (u.Gun == "mg" || u.Gun == "cannon")
            {
                Man(k, still, new Vector2(-.36f, .2f), 1.7f); Man(k, still, new Vector2(-.24f, -.3f), 1.7f); float g = (u.Gun == "mg" ? MgSize : GunSize) * Body; var spot = Spot(Weapon, face, back);
                if (!dead) { sprites.Draw(soft, by + spot + new Vector2(.05f, .01f), g * .62f, g * .26f, C(6, 8, 8, .6f * alpha), order - 350); 
                    var on = by + spot - new Vector2(0, g * .16f); int o = order - Mathf.RoundToInt(spot.y * 300) + (back ? 0 : 60); bool aimed = p.Aiming && p.Aim.HasValue;
                    if (aimed && u.Gun == "mg") { var (col, turn) = Nearest(GameAssets.MgRow, back, p.Aim.Value); float z = g / AimTable.MgScale; sprites.Draw(GameAssets.Aim(GameAssets.MgRow, col), on, z * face, z, tint, o, turn * face); }
                    else sprites.Draw(GameAssets.Prop((u.Gun == "mg" ? "jmg" : "gun") + (back ? "b" : "")), on, g * face, g, tint, o, aimed ? (Bearing(u) - (back ? GunBackAngle : GunFrontAngle)) * face : 0); }
            }
            else if (u.Boss) { for (int i = 0; i < Mathf.Min(N, 5); i++) Man("inf", p.Aiming && !dead ? 1 : still, Guards[i], GuardSize); Man("off", pose, new Vector2(.1f, 0), 1.94f); }
            else for (int i = 0; i < N; i++) Man(KindOf(u, i), moving ? 2 + ((int)(t * 7 + i) & 1) : pose, Place(Foot, i, N), i > 0 ? 1.7f : 1.84f);

            char ch = sim.Map.At(u.Pos);
            if ((ch == 'f' || ch == 'k') && p.Slide < 0 && !dead) // 숲에 든 부대 앞에 나무를 세운다
            {
                string a = season == "winter" ? "spine1" : season == "autumn" ? "leaf1" : "pine0", b = season == "winter" ? "spine0" : "pine1";
                void Tree(string kind, Vector2 at, float size, int o) { sprites.Draw(soft, s + at + new Vector2(size * .2f, -.02f), size * .7f, size * .2f, C(6, 8, 8, .6f), o - 1, -10); sprites.Draw(GameAssets.Prop(kind, true), s + at, size, Mathf.Abs(size), light, o); }
                Tree(a, new Vector2(.5f, -.36f), .56f, order + 200); Tree(b, new Vector2(-.5f, -.34f), .52f, order + 202);
            }
        }
    }
}
