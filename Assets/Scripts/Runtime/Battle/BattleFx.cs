using System.Collections.Generic;
using UnityEngine;

namespace IndependenceWar
{
    /// <summary>전장의 불꽃, 연기, 파편, 예광탄, 그을음. 규칙은 모르고 시키는 자리에 그린다.</summary>
    public sealed class BattleFx
    {
        enum Look { Smoke0, Smoke1, Smoke2, Smoke3, Flame0, Flame1, Flame2, Flame3, Muzzle0, Muzzle1, Ring, Glow, Spark, Chunk, Scorch, Leaf }
        sealed class Bit
        {
            public Look Look; public bool Light, Along; public Vector2 P, V; public float Age, Life, Size, Grow, Gravity, Drag, Angle, Spin, Alpha, Rise, Squash = 1, Floor = float.MinValue; public Color C;
        }
        sealed class Tracer { public Vector2 A, B; public float Age, Life; public bool Hit, Done; }

        const int Most = 700; // 한꺼번에 그리는 조각의 한도
        readonly List<Bit> bits = new List<Bit>(); readonly List<Tracer> tracers = new List<Tracer>(); readonly List<(Vector2 p, float size, float angle)> scars = new List<(Vector2, float, float)>();
        readonly SpriteBatch solid, light, ground; readonly Material glow; readonly int over, floor; readonly bool snow;
        public System.Action<Vector2> Landed;

        public BattleFx(Transform parent, int overOrder, int floorOrder, bool snow)
        {
            Transform Group(string n) { var g = new GameObject(n).transform; g.SetParent(parent, false); return g; }
            var s = Resources.Load<Shader>("Shaders/Glow"); if (s && s.isSupported) glow = new Material(s) { hideFlags = HideFlags.DontSave };
            solid = new SpriteBatch(Group("연기")); light = new SpriteBatch(Group("불빛"), glow); ground = new SpriteBatch(Group("그을음")); over = overOrder; floor = floorOrder; this.snow = snow;
        }
        public void Destroy() { if (glow) Object.Destroy(glow); }

        static float R(float a, float b) => Random.Range(a, b);
        static Vector2 Dir(float a) => new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        static Color C(int r, int g, int b) => new Color(r / 255f, g / 255f, b / 255f);
        static Sprite S(Look l) => GameAssets.Fx((int)l);
        void Add(Bit b) { if (bits.Count < Most) bits.Add(b); }

        void Smoke(Vector2 p, Vector2 v, float size, float grow, float life, Color c, float alpha, float rise = .25f, float drag = 2.2f, float delay = 0) =>
            Add(new Bit { Look = (Look)Random.Range(0, 4), P = p, V = v, Size = size, Grow = grow, Life = life * R(.75f, 1.3f), C = c, Alpha = alpha, Rise = rise, Drag = drag, Angle = R(0, 360), Spin = R(-22, 22), Age = -delay });
        void Flame(Vector2 p, Vector2 v, float size, float grow, float life, float alpha = 1, float delay = 0) =>
            Add(new Bit { Look = (Look)Random.Range(4, 8), Light = true, P = p, V = v, Size = size, Grow = grow, Life = life * R(.7f, 1.2f), C = Color.white, Alpha = alpha, Rise = .5f, Drag = 3.5f, Angle = R(0, 360), Spin = R(-60, 60), Age = -delay });
        public void Glow(Vector2 p, float size, float life, Color c, float alpha = 1, float squash = 1) => Add(new Bit { Look = Look.Glow, Light = true, P = p, Size = size, Life = life, C = c, Alpha = alpha, Squash = squash });
        public void Wave(Vector2 p, float size, float life, Color c, float alpha = .8f, float delay = 0) => Add(new Bit { Look = Look.Ring, Light = true, P = p, Size = .15f, Grow = size / life, Life = life, C = c, Alpha = alpha, Squash = FieldBaker.Tilt, Age = -delay });
        void Sparks(Vector2 p, int n, float speed, float size, Color c, float life = .5f, float gravity = 7)
        {
            for (int i = 0; i < n; i++) { var d = Dir(R(.15f, Mathf.PI - .15f)); Add(new Bit { Look = Look.Spark, Light = true, Along = true, P = p, V = d * speed * R(.35f, 1), Size = size * R(.6f, 1.3f), Life = life * R(.5f, 1.2f), C = c, Alpha = 1, Gravity = gravity, Drag = 1.2f, Squash = .45f }); }
        }
        void Debris(Vector2 p, int n, float speed, float size, Color c)
        {
            for (int i = 0; i < n; i++) { var d = Dir(R(.35f, Mathf.PI - .35f)); Add(new Bit { Look = Look.Chunk, P = p + new Vector2(R(-.2f, .2f), 0), V = d * speed * R(.4f, 1), Size = size * R(.5f, 1.4f), Life = R(.8f, 1.5f), C = c * R(.75f, 1.15f), Alpha = 1, Gravity = 9.5f, Drag = .35f, Angle = R(0, 360), Spin = R(-700, 700), Floor = p.y - R(.05f, .45f) }); }
        }
        Color Dirt => snow ? C(214, 220, 226) : C(122, 102, 76);

        // ── 총과 포 ──
        /// <summary>총구 하나의 불꽃과 연기</summary>
        public void Muzzle(Vector2 p, float face, float k, float angle = 0)
        {
            Vector2 dir = Quaternion.Euler(0, 0, angle) * new Vector2(face, 0);
            Add(new Bit { Look = Random.value < .5f ? Look.Muzzle0 : Look.Muzzle1, Light = true, P = p + dir * .38f * k, Size = .84f * k, Life = .11f, C = Color.white, Alpha = 1, Angle = (face < 0 ? 180 : 0) + angle + R(-2, 2) });
            Glow(p + dir * .1f, 1.15f * k, .09f, C(255, 176, 84), .55f); Glow(p + dir * .2f - new Vector2(0, .62f), 1.5f * k, .1f, C(255, 158, 70), .28f, .4f);
            Smoke(p + dir * .16f, (dir * R(.5f, 1.2f) + new Vector2(0, R(0, .2f))) * k, .13f * k, .34f * k, .95f, C(205, 200, 188), .42f, .16f);
        }
        public void Casing(Vector2 p, float face) => Add(new Bit { Look = Look.Spark, Along = true, P = p, V = new Vector2(-face * R(.6f, 1.4f), R(1.2f, 2)), Size = .075f, Life = .7f, C = C(226, 178, 84), Alpha = 1, Gravity = 8, Floor = p.y - .36f });
        public void CannonBlast(Vector2 p, float face, float angle = 0)
        {
            Vector2 dir = Quaternion.Euler(0, 0, angle) * new Vector2(face, 0); Muzzle(p, face, 1.6f, angle); Glow(p, 3.4f, .2f, C(255, 170, 84), .5f); Wave(p + new Vector2(0, -.45f), 2.2f, .35f, C(255, 224, 176), .35f);
            for (int i = 0; i < 9; i++) Smoke(p + dir * R(0, .5f) + new Vector2(0, R(-.08f, .08f)), dir * R(.6f, 3.4f) + new Vector2(0, R(-.1f, .5f)), R(.25f, .42f), R(.45f, .8f), 1.9f, C(196, 190, 178), .55f, .22f);
            for (int i = 0; i < 7; i++) Smoke(p + new Vector2(R(-.7f, .5f), -.55f), new Vector2(R(-1.6f, 1.6f), R(0, .25f)), .25f, .5f, 1.1f, Dirt, .4f, .08f);
        }
        public void Shot(Vector2 a, Vector2 b, bool hit) => tracers.Add(new Tracer { A = a, B = b, Life = Mathf.Clamp((b - a).magnitude / 34, .05f, .2f), Hit = hit });
        /// <summary>날아가는 포탄이나 폭탄이 남기는 꼬리</summary>
        public void Trail(Vector2 p, bool shell) { Smoke(p, new Vector2(R(-.1f, .1f), R(-.1f, .1f)), shell ? .12f : .08f, .28f, .6f, C(190, 186, 176), .35f, .05f); if (!shell) Glow(p, .35f, .08f, C(255, 190, 90), .8f); }

        /// <summary>땅이나 몸에 총알이 박히는 자리</summary>
        public void Impact(Vector2 p, bool hit)
        {
            Sparks(p, hit ? 3 : 2, 2.6f, .16f, C(255, 206, 120), .22f); for (int i = 0; i < 2; i++) Smoke(p, new Vector2(R(-.35f, .35f), R(.5f, 1.3f)), .09f, .34f, .5f, Dirt, .5f, .1f, 3.2f);
            if (Random.value < .5f) Debris(p, 1, 2.2f, .05f, Dirt);
        }
        public void Dust(Vector2 p, float k = 1) { for (int i = 0; i < 3; i++) Smoke(p + new Vector2(R(-.45f, .45f), R(-.3f, 0)), new Vector2(R(-.35f, .35f), R(.02f, .2f)), .14f * k, .36f * k, .75f, Dirt, .34f, .08f); }
        public void Wound(Vector2 p)
        {
            for (int i = 0; i < 6; i++) Add(new Bit { Look = Look.Chunk, P = p, V = new Vector2(R(-1.5f, 1.5f), R(.3f, 1.8f)), Size = R(.035f, .07f), Life = .42f, C = C(104, 26, 20), Alpha = .9f, Gravity = 7, Drag = 1 });
        }
        public void Clash(Vector2 p) { Sparks(p, 16, 4.6f, .26f, C(255, 226, 164), .34f); Glow(p, 1.7f, .14f, C(255, 214, 140), .8f); Dust(p - new Vector2(0, .5f), 1.6f); }

        // ── 폭발 ──
        public void Explosion(Vector2 p, float k)
        {
            Glow(p, 7.5f * k, .32f, C(255, 176, 92), .95f); Glow(p, 3.2f * k, .16f, C(255, 246, 220), 1); Wave(p, 4.2f * k, .42f, C(255, 226, 176), .75f); Wave(p, 2.6f * k, .3f, Color.white, .5f, .05f);
            for (int i = 0; i < 12 * k; i++) { var d = Dir(R(0, Mathf.PI * 2)); Flame(p + d * .15f * k, new Vector2(d.x * 2.6f, Mathf.Abs(d.y) * 2.4f + .3f) * k * R(.3f, 1), R(.5f, .95f) * k, 1.1f * k, .5f, 1, R(0, .07f)); }
            for (int i = 0; i < 11 * k; i++) Smoke(p + new Vector2(R(-.4f, .4f), R(0, .4f)) * k, new Vector2(R(-1.1f, 1.1f), R(.5f, 2.2f)) * k, R(.45f, .8f) * k, .62f * k, 2.5f, C(66, 60, 56), .72f, .5f, 1.9f, R(.04f, .24f));
            for (int i = 0; i < 12 * k; i++) { var d = Dir(R(0, Mathf.PI * 2)); Smoke(p + new Vector2(0, -.12f), new Vector2(d.x * 4.4f, d.y * 1.7f) * k, .34f * k, .62f * k, 1.3f, Dirt, .5f, .06f, 3.4f); }
            Sparks(p, (int)(26 * k), 7.5f * k, .34f * k, C(255, 196, 96), .75f); Debris(p, (int)(17 * k), 6 * k, .12f * k, snow ? C(150, 146, 140) : C(88, 70, 50)); Scar(p, 1.9f * k);
        }
        void Scar(Vector2 p, float size) { if (scars.Count > 40) scars.RemoveAt(0); scars.Add((p + new Vector2(0, -.12f), size, R(-25, 25))); }

        // ── 기운 ──
        /// <summary>작전을 쓰거나 사기가 오를 때 발밑에서 솟는 빛</summary>
        public void Aura(Vector2 p, Color c, float k = 1)
        {
            Wave(p, 2.5f * k, .55f, c, .9f); Wave(p, 1.7f * k, .5f, c, .6f, .14f); Glow(p + new Vector2(0, .3f), 3 * k, .6f, c, .5f);
            for (int i = 0; i < 18 * k; i++) Add(new Bit { Look = Look.Spark, Light = true, Along = true, P = p + new Vector2(R(-.7f, .7f), R(-.3f, .2f)), V = new Vector2(0, R(1, 3)), Size = R(.14f, .3f), Life = R(.5f, 1.1f), C = c, Alpha = .9f, Drag = 1.3f, Squash = .4f, Age = -R(0, .3f) });
        }

        public void Draw(float dt)
        {
            solid.Begin(); light.Begin(); ground.Begin();
            foreach (var (p, size, angle) in scars) ground.Draw(S(Look.Scorch), p, size, size * .62f, new Color(1, 1, 1, .8f), floor, angle);
            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                var t = tracers[i]; t.Age += dt; float q = t.Age / t.Life; if (q >= 1) { tracers.RemoveAt(i); Impact(t.B, t.Hit); Landed?.Invoke(t.B); continue; }
                var d = t.B - t.A; float len = Mathf.Min(1.5f, d.magnitude * .6f), ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; var at = Vector2.Lerp(t.A, t.B, q);
                light.Draw(S(Look.Spark), at, len, .34f, new Color(1, .66f, .28f, .85f), over + 4, ang); light.Draw(S(Look.Spark), at, len * .7f, .15f, new Color(1, .96f, .82f, 1), over + 5, ang);
            }
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i]; b.Age += dt; if (b.Age < 0) continue; if (b.Age >= b.Life) { bits.RemoveAt(i); continue; }
                b.V *= Mathf.Exp(-b.Drag * dt); b.V.y += (b.Rise * 1.2f - b.Gravity) * dt; b.P += b.V * dt; b.Size += b.Grow * dt * (b.Look == Look.Ring ? 1 : 1 - b.Age / b.Life * .6f); b.Angle += b.Spin * dt;
                if (b.P.y < b.Floor) { b.P.y = b.Floor; b.V = new Vector2(b.V.x * .45f, -b.V.y * .3f); b.Spin *= .4f; }
                float q = b.Age / b.Life, a = b.Look <= Look.Smoke3 ? Mathf.Min(1, q * 9) * Mathf.Pow(1 - q, 1.35f) : b.Look == Look.Chunk ? Mathf.Clamp01((1 - q) * 4) : 1 - q * q; var c = b.C; c.a = b.Alpha * a;
                float ang = b.Along ? Mathf.Atan2(b.V.y, b.V.x) * Mathf.Rad2Deg : b.Angle; bool flame = b.Look >= Look.Flame0 && b.Look <= Look.Flame3; if (flame) c = Color.Lerp(new Color(1, 1, 1, c.a), new Color(.9f, .3f, .12f, c.a), q);
                (b.Light ? light : solid).Draw(S(b.Look), b.P, b.Size, b.Size * b.Squash, c, over + (b.Light ? 3 : b.Look == Look.Chunk ? 2 : 1), ang);
            }
            solid.End(); light.End(); ground.End();
        }

        // ── 날씨와 공기 ──
        static float Hash(int i, float k) { float v = Mathf.Sin(i * k) * 43758.55f; return v - Mathf.Floor(v); }
        /// <summary>계절과 시간대의 공기: 눈, 낙엽, 안개, 불티, 햇살 속 먼지</summary>
        public void Air(SpriteBatch near, SpriteBatch lit, Camera cam, string season, string time, float t)
        {
            float h = cam.orthographicSize * 2, w = h * cam.aspect, u = h / 900; Vector2 o = (Vector2)cam.transform.position - new Vector2(w, h) / 2; bool fire = time == "fire", winter = season == "winter";
            void Drift(int n, int seed, Look look, bool glowing, float size, float vary, float fall, float wind, float sway, Color c, float spin = 0, float squash = 1)
            {
                for (int i = 0; i < n; i++)
                {
                    float a = Hash(i + seed, 91.7f), b = Hash(i + seed, 47.3f), k = .55f + a * .9f, y = Mathf.Repeat(b - t * fall * k, 1), x = Mathf.Repeat(a * 7.3f + t * wind * k + Mathf.Sin(t * (.6f + b) + i) * sway, 1), s = u * (size + vary * a * b); var q = c; q.a *= .55f + .45f * Mathf.Sin(t * (1 + a * 2) + i * 2);
                    (glowing ? lit : near).Draw(S(look), o + new Vector2(x * 1.1f - .05f, y * 1.1f - .05f) * new Vector2(w, h), s, s * squash, q, over + 6, spin == 0 ? 0 : t * spin * (a - .5f) + i * 57);
                }
            }
            if (time == "dawn" || time == "night" || time == "dusk") for (int i = 0; i < 9; i++) // 낮게 깔린 안개
                { float x = Mathf.Repeat(Hash(i, 12.9f) + t * .006f * (1 + Hash(i, 3.7f)), 1), y = Hash(i, 78.2f), s = h * (.55f + .4f * Hash(i, 5.1f)); near.Draw(S((Look)(i % 4)), o + new Vector2(x * (w + s) - s / 2, y * h * .9f), s * 1.7f, s * .55f, time == "night" ? new Color(.45f, .55f, .7f, .11f) : time == "dawn" ? new Color(.95f, .8f, .72f, .13f) : new Color(.85f, .6f, .42f, .1f), over + 5); }
            if (winter) { Drift(110, 0, Look.Glow, false, 7, 11, .055f, .03f, .012f, new Color(.95f, .97f, 1, .85f)); Drift(16, 400, Look.Glow, false, 26, 34, .11f, .06f, .02f, new Color(.95f, .97f, 1, .3f)); }
            else if (season == "autumn") Drift(22, 100, Look.Leaf, false, 13, 12, .05f, .05f, .03f, new Color(.72f, .4f, .16f, .9f), 260, .7f);
            else if (!fire && time != "night") Drift(30, 200, Look.Glow, true, 6, 9, -.012f, .012f, .02f, new Color(1, .9f, .66f, .4f));
            if (fire) { Drift(56, 300, Look.Glow, true, 6, 10, -.09f, .035f, .02f, new Color(1, .5f, .16f, .95f)); float f = .65f + Mathf.PerlinNoise(t * 3, 0) * .5f; lit.Draw(S(Look.Glow), o + new Vector2(w * .12f, -h * .1f), w * .9f, h * .7f, new Color(1, .32f, .08f, .22f * f), over + 6); lit.Draw(S(Look.Glow), o + new Vector2(w * .9f, h * 1.05f), w * .8f, h * .7f, new Color(1, .32f, .08f, .2f * f), over + 6); }
            if (time == "night" || time == "dusk") // 산 너머에서 번쩍이는 먼 포화
                { float k = Mathf.Repeat(t, 6.7f), n = Mathf.Floor(t / 6.7f), f = Mathf.Exp(-k * 7) + .6f * Mathf.Exp(-Mathf.Abs(k - .32f) * 16); lit.Draw(S(Look.Glow), o + new Vector2(w * Hash((int)n + 9, 17.3f), h * 1.04f), w * .7f, h * .55f, new Color(1, .74f, .45f, .3f * f), over + 6); }
        }
    }
}
