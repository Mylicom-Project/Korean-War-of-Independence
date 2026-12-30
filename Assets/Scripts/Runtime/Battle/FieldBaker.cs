using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine;

namespace IndependenceWar
{
    /// <summary>
    /// 육각 지도를 이어진 땅처럼 보이는 음영 지형으로 굽는다. 전투마다 한 번, 뒤쪽 스레드에서 계산한다.
    /// 높이와 재질을 성긴 격자에서 구해 잇고, 비스듬히 내려다본 모습으로 옮긴다.
    /// </summary>
    public sealed class FieldBaker
    {
        /// <summary>세로로 눌러 보이는 비율. 카메라가 40도 위에서 내려다본다. 병사와 물건의 그림(tools/art/units/quarter)도 같은 각도다.</summary>
        public const float Tilt = .64f;
        /// <summary>높이 1이 화면에서 솟는 만큼</summary>
        public const float Lift = .62f;
        /// <summary>한 칸(중심에서 꼭짓점)의 픽셀 수</summary>
        const int S = 88;
        const int N = 256, Step = 5;
        static readonly float R3 = Mathf.Sqrt(3);

        public struct Prop { public string Kind; public Vector2 Pos; public float Size; public bool Flip; }

        public Color32[] Pixels; public int Width, Height;
        /// <summary>그림 왼쪽 위 모서리의 전장 좌표</summary>
        public Vector2 Origin;
        public readonly List<Prop> Props = new List<Prop>();
        public Color Light;
        public const float PixelsPerUnit = S;

        sealed class Palette { public float[] A, B, Forest, Rock, Water, Road; }
        static float[] C(float r, float g, float b) => new[] { r, g, b };
        static readonly Dictionary<string, Palette> Palettes = new Dictionary<string, Palette>
        {
            ["spring"] = new Palette { A = C(116, 108, 74), B = C(96, 100, 62), Forest = C(72, 76, 48), Rock = C(118, 106, 86), Water = C(46, 60, 62), Road = C(150, 130, 96) },
            ["summer"] = new Palette { A = C(104, 108, 66), B = C(82, 94, 54), Forest = C(58, 68, 42), Rock = C(112, 104, 86), Water = C(42, 58, 60), Road = C(146, 128, 94) },
            ["autumn"] = new Palette { A = C(140, 112, 70), B = C(118, 90, 54), Forest = C(94, 68, 42), Rock = C(120, 102, 80), Water = C(48, 60, 62), Road = C(178, 156, 118) },
            ["winter"] = new Palette { A = C(196, 198, 196), B = C(178, 182, 182), Forest = C(150, 154, 152), Rock = C(122, 120, 114), Water = C(104, 120, 128), Road = C(156, 148, 134) },
        };
        static readonly Dictionary<string, Color> Lights = new Dictionary<string, Color> { ["day"] = new Color(1, .99f, .95f), ["dawn"] = new Color(.92f, .84f, .80f), ["dusk"] = new Color(.90f, .77f, .68f), ["night"] = new Color(.50f, .56f, .64f), ["fire"] = new Color(.84f, .73f, .66f) };

        readonly float[] table = new float[N * N];
        readonly HexMap map; readonly string season; readonly bool snow;
        struct Seg { public float Ax, Ay, Bx, By; }

        FieldBaker(HexMap map, string season, string time)
        {
            this.map = map; this.season = season != null && Palettes.ContainsKey(season) ? season : "autumn"; snow = this.season == "winter";
            Light = Lights.TryGetValue(time ?? "day", out var l) ? l : Lights["day"];
            var r = new Rng(77); for (int i = 0; i < table.Length; i++) table[i] = (float)r.Next();
        }

        public static Task<FieldBaker> Bake(HexMap map, string season, string time) => Task.Run(() => { var f = new FieldBaker(map, season, time); f.Run(); return f; });

        float Noise(float x, float y)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y); float fx = x - xi, fy = y - yi; fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
            int a = (yi & 255) * N, b = (yi + 1 & 255) * N, c = xi & 255, d = xi + 1 & 255;
            return (table[a + c] * (1 - fx) + table[a + d] * fx) * (1 - fy) + (table[b + c] * (1 - fx) + table[b + d] * fx) * fy;
        }
        float Fbm(float x, float y, int o) { float s = 0, a = .5f; while (o-- > 0) { s += Noise(x, y) * a; x = x * 2.03f + 17.1f; y = y * 2.03f + 9.7f; a *= .5f; } return s; }
        float Ridge(float x, float y) { float s = 0, a = .55f, w = 1; for (int i = 0; i < 4; i++) { float v = 1 - Math.Abs(Noise(x, y) * 2 - 1); v *= v; s += v * a * w; w = v; x = x * 2.1f + 5.3f; y = y * 2.1f + 3.1f; a *= .55f; } return s; }
        static float Smooth(float a, float b, float x) { x = Math.Max(0, Math.Min(1, (x - a) / (b - a))); return x * x * (3 - 2 * x); }

        char Known(int c, int r) => r >= 0 && r < map.Height && c >= 0 && c < HexMap.Width ? map.Rows[r][c] : '\0';
        char Cell(int c, int r) { var k = Known(c, r); if (k != '\0') return k; double n = new Rng(c * 733 + r * 9176 + 5).Next(); return n > .62 ? 'f' : n > .5 ? 'h' : n > .46 ? 'k' : '.'; }
        static float Cx(int c, int r) => S * R3 * (c + .5f * (r & 1));
        static float Cy(int r) => S * 1.5f * r;

        List<Seg> Lines(string set, bool river)
        {
            var L = new List<Seg>();
            for (int r = 0; r < map.Height; r++) for (int c = 0; c < HexMap.Width; c++)
                {
                    char t = Known(c, r); if (set.IndexOf(t) < 0) continue; int n = 0;
                    foreach (var (a, b) in (r & 1) != 0 ? new[] { (1, 0), (0, 1), (1, 1), (-1, 0), (0, -1), (1, -1) } : new[] { (1, 0), (-1, 1), (0, 1), (-1, 0), (-1, -1), (0, -1) })
                    {
                        char z = Known(c + a, r + b);
                        if (z != '\0' && set.IndexOf(z) >= 0) { n++; if (b > 0 || (b == 0 && a > 0)) L.Add(new Seg { Ax = Cx(c, r), Ay = Cy(r), Bx = Cx(c + a, r + b), By = Cy(r + b) }); }
                        else if (z == '\0' && river && t == 'r' && (b != 0 || c == 0 || c == HexMap.Width - 1) && n < 2) { L.Add(new Seg { Ax = Cx(c, r), Ay = Cy(r), Bx = Cx(c + a * 3, r + b * 3), By = Cy(r + b * 3) }); n++; } // 강은 지도 밖으로 흐른다
                    }
                    if (n == 0) L.Add(new Seg { Ax = Cx(c, r), Ay = Cy(r), Bx = Cx(c, r) + 1, By = Cy(r) });
                }
            return L;
        }

        static float Distance(List<Seg> L, float x, float y)
        {
            if (L.Count == 0) return 9 * S;
            float best = 1e9f;
            foreach (var s in L) { float dx = s.Bx - s.Ax, dy = s.By - s.Ay, t = Math.Max(0, Math.Min(1, ((x - s.Ax) * dx + (y - s.Ay) * dy) / (dx * dx + dy * dy))), ex = x - s.Ax - dx * t, ey = y - s.Ay - dy * t, e = ex * ex + ey * ey; if (e < best) best = e; }
            return (float)Math.Sqrt(best);
        }

        void Run()
        {
            int h = map.Height, w = HexMap.Width; float x0 = -R3 * S * 4.5f, y0 = -S * 1.5f * 4.6f, up = S * 2.6f;
            int W = Width = Mathf.CeilToInt(R3 * S * (w + 8.5f)), GH = Mathf.CeilToInt(S * 1.5f * (h + 9.6f)), H = Height = Mathf.CeilToInt(GH * Tilt + up);
            Origin = new Vector2(x0 / S, -(y0 * Tilt - up) / S);
            var roads = Lines("dbe", false); var rivers = Lines("rb", true);

            // 성긴 격자: 높이, 바위, 숲, 길과 강까지의 거리
            int gw = W / Step + 3, gh = GH / Step + 3; float[] gH = new float[gw * gh], gM = new float[gw * gh], gF = new float[gw * gh], gD = new float[gw * gh], gR = new float[gw * gh];
            Parallel.For(0, gh, j =>
            {
                for (int i = 0; i < gw; i++)
                {
                    float px = x0 + i * Step, py = y0 + j * Step, wx = px + (Fbm(px / S * 1.3f, py / S * 1.3f, 3) - .44f) * S * .45f, wy = py + (Fbm(px / S * 1.3f + 40, py / S * 1.3f, 3) - .44f) * S * .45f;
                    int r0 = (int)Math.Round(wy / (1.5f * S)); float sw = 0, sh = 0, sm = 0, sf = 0;
                    for (int r = r0 - 1; r <= r0 + 1; r++)
                    {
                        int c0 = (int)Math.Round(wx / (S * R3) - .5f * (r & 1));
                        for (int c = c0 - 1; c <= c0 + 1; c++)
                        {
                            float dx = wx - Cx(c, r), dy = wy - Cy(r), g = (float)Math.Exp(-(dx * dx + dy * dy) / (S * S) * 2.4f); char t = Cell(c, r); sw += g;
                            if (t == 'h' || t == 'k') sh += g; if (t == 'm') { sh += g * 1.5f; sm += g; } if (t == 'f' || t == 'k') sf += g;
                        }
                    }
                    int o = j * gw + i; gH[o] = sh / sw; gM[o] = sm / sw; gF[o] = sf / sw; float wob = (Fbm(px / S * 2.2f, py / S * 2.2f + 90, 3) - .44f) * S * .5f;
                    gD[o] = Distance(roads, px + wob, py + wob) / S; gR[o] = Distance(rivers, px + wob, py - wob) / S;
                }
            });
            float Bi(float[] A, float x, float y) { int i = (int)x, j = (int)y; float fx = x - i, fy = y - j; int o = j * gw + i; return (A[o] * (1 - fx) + A[o + 1] * fx) * (1 - fy) + (A[o + gw] * (1 - fx) + A[o + gw + 1] * fx) * fy; }

            var Z = new float[W * GH]; var col = new Color32[W * GH]; var steep = new byte[W * GH]; var P = Palettes[season];
            Parallel.For(0, GH, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    float gx = x / (float)Step, gy = y / (float)Step, u = x / (float)S, v = y / (float)S, H0 = Bi(gH, gx, gy), m = Bi(gM, gx, gy), n = Fbm(u * 1.7f, v * 1.7f, 4) - .46f, rv = Bi(gR, gx, gy), bed = 1 - Smooth(.58f, .72f, rv);
                    float z = Smooth(.36f, .60f, H0) * Lift + Math.Max(0, H0 - 1) * .5f + n * .10f + (m > .02f ? m * Ridge(u * .9f + 3, v * .9f) * 1.2f : 0); // 고지는 가파른 벼랑 위의 평평한 땅이다
                    Z[y * W + x] = (z * (1 - bed) - bed * .24f) * S;
                }
            });
            float At(int x, int y) => Z[Math.Max(0, Math.Min(GH - 1, y)) * W + Math.Max(0, Math.Min(W - 1, x))];
            int e2 = Math.Max(4, (int)(S * .3f)); float right = S * R3 * (w - .5f), low = S * 1.5f * (h - 1);
            Parallel.For(0, GH, y =>
            {
                var c3 = new float[3];
                for (int x = 0; x < W; x++)
                {
                    float gx = x / (float)Step, gy = y / (float)Step, u = x / (float)S, v = y / (float)S, X = x0 + x, Y = y0 + y, m = Bi(gM, gx, gy), f = Bi(gF, gx, gy), dd = Bi(gD, gx, gy), rv = Bi(gR, gx, gy);
                    float z = At(x, y), dx = (At(x + 1, y) - At(x - 1, y)) * .5f, dy = (At(x, y + 1) - At(x, y - 1)) * .5f, sl = (float)Math.Sqrt(dx * dx + dy * dy);
                    // 빛은 왼쪽 위에서 든다. 앞을 보는 벼랑도 결이 보일 만큼 밝다.
                    float li = .50f + .76f * Math.Max(0, (dx * .52f - dy * .16f + .84f) / (float)Math.Sqrt(1 + sl * sl)), ao = Math.Max(-.26f, Math.Min(.14f, (z * 4 - At(x + e2, y) - At(x - e2, y) - At(x, y + e2) - At(x, y - e2)) / (S * 2.6f))), shade = 0;
                    for (int i = 1; i <= 12; i++) { float d = i * S * .09f; shade = Math.Max(shade, (At((int)(x - d * .95f), (int)(y - d * .3f)) - z - d * .8f) / (S * .12f)); }
                    li = (li + ao) * (1 - .42f * Math.Min(1, shade));
                    float n = Fbm(u * 2.6f + 9, v * 2.6f, 3), g = Noise(u * 19, v * 19) * .6f + Noise(x * .7f, y * .7f) * .4f, t = Smooth(.3f, .6f, n), sf = Smooth(.25f, .7f, f), sk = Math.Max(Smooth(.55f, 1.15f, sl), Smooth(.3f, .7f, m) * Smooth(.18f, .6f, sl)) * (snow ? .86f : .94f);
                    float sr = (1 - Smooth(.13f, .27f, dd + (g - .5f) * .12f)) * (1 - sk), rut = sr * (1 - Smooth(.012f, .035f, Math.Abs(dd - .09f))), water = 1 - Smooth(.58f, .63f, rv), foam = water * Smooth(.50f, .60f, rv + (g - .5f) * .08f), bank = (1 - Smooth(.64f, .86f, rv)) * (1 - water);
                    float rip = .84f + .34f * Fbm(u * 2.2f, v * 6, 3) + (snow ? .22f * Smooth(.55f, .6f, Noise(u * 1.4f, v * 2.4f)) : .16f * Smooth(.72f, .86f, Noise(u * 4, v * 17)));

                    float tall = 1 + .2f * Smooth(.05f, .55f, z / S) - .06f * (1 - Smooth(0, .3f, z / S)); // 높은 땅일수록 밝다
                    // 칸의 경계: 가장 가까운 두 칸까지의 거리 차이
                    float near = 1e9f, next = 1e9f; bool mine = false; int r0 = (int)Math.Round(Y / (1.5f * S));
                    for (int r = r0 - 1; r <= r0 + 1; r++) { int c0 = (int)Math.Round(X / (S * R3) - .5f * (r & 1)); for (int c = c0 - 1; c <= c0 + 1; c++) { float ex = X - Cx(c, r), ey = Y - Cy(r), q = ex * ex + ey * ey; if (q < near) { next = near; near = q; var k = Known(c, r); mine = k != '\0' && k != 'm'; } else if (q < next) next = q; } }
                    float line = mine ? (1 - Smooth(.012f, .03f, ((float)Math.Sqrt(next) - (float)Math.Sqrt(near)) * .5f / S)) * (1 - water * .5f) * (1 - sk * .6f) : 0;
                    float off = Math.Max(Math.Max(-X - S * .9f, X - right - S * .9f), Math.Max(-Y - S, Y - low - S)) / S, far = 1 - .34f * Smooth(0, 1.8f, off);
                    for (int k = 0; k < 3; k++)
                    {
                        float c = P.A[k] + (P.B[k] - P.A[k]) * t; c += (P.Forest[k] - c) * sf * .7f; c += (P.Road[k] - c) * sr * .85f; c += (P.Rock[k] * 1.12f - c) * sk; c *= (1 - bank * .2f) * (1 - rut * .16f) * (.82f + g * .36f) * li * tall;
                        if (water > 0) { c += (P.Water[k] * rip * (1 - .3f * Math.Min(1, shade)) - c) * water; c += (P.Water[k] * .5f + 104 - c) * foam * .38f; }
                        c3[k] = (c + (c * .5f - c) * line * .55f) * far;
                    }
                    col[y * W + x] = Finish(c3[0], c3[1], c3[2]); steep[y * W + x] = (byte)(255 * sk * (1 - water));
                }
            });

            // 비스듬히 내려다본 화면으로 옮긴다. 먼 쪽부터 덮어 그린다. 유니티 그림은 아래 줄이 먼저다.
            Pixels = new Color32[W * H];
            Parallel.For(0, W, x =>
            {
                int bottom = int.MinValue; var was = col[x];
                for (int y = 0; y < GH; y++)
                {
                    float sy = y * Tilt + up - At(x, y); int a = Math.Max(0, (int)Math.Round(sy)), b = Math.Min(H - 1, (int)Math.Round(sy + Tilt + 1)), from = bottom != int.MinValue && a > bottom ? bottom + 1 : a; var c = col[y * W + x]; float rock = steep[y * W + x] / 255f;
                    for (int q = from; q <= b; q++)
                    {
                        var o = b > from ? Color32.Lerp(was, c, (q - from + 1f) / (b - from + 1)) : c;
                        if (rock > .05f) // 벼랑의 가로 지층과 세로 갈라짐
                        { float k = 1 + rock * ((Noise(x * .035f + 7, q * .15f) - .5f) * .44f + (Noise(x * .12f, q * .085f + 31) - .5f) * .5f + (Noise(x * .42f, q * .4f) - .5f) * .34f); o.r = (byte)Math.Min(255, o.r * k); o.g = (byte)Math.Min(255, o.g * k); o.b = (byte)Math.Min(255, o.b * k); }
                        Pixels[(H - 1 - q) * W + x] = o;
                    }
                    bottom = b; was = c;
                }
                var last = col[(GH - 1) * W + x]; var dark = new Color32((byte)(last.r * .6f), (byte)(last.g * .6f), (byte)(last.b * .6f), 255);
                for (int q = bottom + 1; q < H; q++) Pixels[(H - 1 - q) * W + x] = dark;
                for (int q = 0; q < H && Pixels[q * W + x].a == 0; q++) Pixels[q * W + x] = dark;
                for (int q = H - 1; q >= 0 && Pixels[q * W + x].a == 0; q--) Pixels[q * W + x] = dark;
            });
            Scatter(gw, gD, gR, steep, x0, y0, up, At);
            Decorate(x0, y0, up, At, (x, y) => gR[Math.Max(0, Math.Min(gh - 1, (int)y / Step)) * gw + Math.Max(0, Math.Min(gw - 1, (int)x / Step))]);
        }

        /// <summary>채도를 조금 낮추고 시간대의 빛을 입힌다.</summary>
        Color32 Finish(float r, float g, float b)
        {
            float l = r * .3f + g * .59f + b * .11f; const float keep = .8f;
            byte F(float v, float light) => (byte)Math.Max(0, Math.Min(255, (l + (v - l) * keep) * light));
            return new Color32(F(r, Light.r), F(g, Light.g), F(b, Light.b), 255);
        }

        void Rect(float x, float y, float w, float h, float r, float g, float b, float alpha = 1)
        {
            var c = Finish(r, g, b);
            for (int j = Math.Max(0, (int)y); j < Math.Min(Height, (int)(y + h)); j++) for (int i = Math.Max(0, (int)x); i < Math.Min(Width, (int)(x + w)); i++)
                { int o = (Height - 1 - j) * Width + i; Pixels[o] = Color32.Lerp(Pixels[o], c, alpha); }
        }

        static readonly float[] Dry = { 132, 112, 82 };
        /// <summary>풀포기와 돌을 흩어 놓는다. 위를 향해 선 것들이라 내려다본 땅의 각도가 드러난다.</summary>
        void Scatter(int gw, float[] road, float[] river, byte[] steep, float x0, float y0, float up, Func<int, int, float> at)
        {
            var r = new Rng(4129); int GH = (int)((Height - up) / Tilt); var P = Palettes[season]; int n = Width * GH / 520;
            for (int i = 0; i < n; i++)
            {
                int x = 4 + (int)(r.Next() * (Width - 9)), y = 4 + (int)(r.Next() * (GH - 9)); float kind = (float)r.Next(), a = (float)r.Next(); int g = y / Step * gw + x / Step; if (steep[y * Width + x] > 60 || river[g] < .68f) continue;
                float sx = x, sy = y * Tilt + up - at(x, y); int o = (Height - 1 - Math.Max(0, Math.Min(Height - 1, (int)sy))) * Width + x; var c = Pixels[o]; float l = (c.r * .3f + c.g * .59f + c.b * .11f) / 100f;
                if (kind < .05f) { float w = 4 + a * 7, hh = w * .62f; Rect(sx - w * .3f, sy - hh * .25f, w * 1.4f, hh * .5f, 14, 14, 12, .4f); for (int q = 0; q < hh; q++) { float t = q / hh, half = w * .5f * (float)Math.Sqrt(Math.Max(.1f, 1 - (t - .55f) * (t - .55f) * 3.2f)), b = (1.28f - t * .72f) * l; Rect(sx - half, sy - hh + q, half * 2, 1, P.Rock[0] * b, P.Rock[1] * b, P.Rock[2] * b); } continue; }
                if (road[g] < .3f || snow && kind < .72f) continue;
                int blades = 3 + (int)(a * 4); Rect(sx - 2, sy - 1, blades * 2, 2, 12, 14, 10, .28f);
                for (int q = 0; q < blades; q++) { float tall = 4 + (float)r.Next() * 7, b = (1.02f + (float)r.Next() * .5f) * l; var A = snow ? Dry : q % 3 == 0 ? P.A : P.B; if (snow) b *= .62f; for (int z = 0; z < tall; z++) Rect(sx + q * 2 - blades + (q - blades / 2) * z * .12f, sy - z, 1, 1, A[0] * b * (.7f + z / tall * .5f), A[1] * b * (.7f + z / tall * .5f), A[2] * b * (.7f + z / tall * .4f), .85f); }
            }
        }

        void Decorate(float x0, float y0, float up, Func<int, int, float> at, Func<float, float, float> river)
        {
            var put = new List<(float y, Prop p)>();
            void Put(float X, float Y, string kind, float size, bool flip)
            {
                if (river(X - x0, Y - y0) < .74f) return; // 물에는 나무를 심지 않는다
                float sx = X - x0, sy = (Y - y0) * Tilt + up - at((int)Math.Round(X - x0), (int)Math.Round(Y - y0));
                put.Add((Y, new Prop { Kind = kind, Pos = new Vector2(Origin.x + sx / S, Origin.y - sy / S), Size = size, Flip = flip }));
            }
            // 싸우는 칸의 숲은 네 그루가 칸 한가운데를 둘러 모인다. 뿌리가 모두 칸 안에 든다. 지도 밖은 빽빽하게 심는다.
            var trees = new[] { (0f, -.30f, .74f), (-.44f, .10f, .70f), (.44f, .12f, .70f), (.02f, .52f, .66f) }; var outer = new[] { (-.50f, -.36f, 1f), (.40f, -.44f, 1.1f), (-.04f, -.62f, 1.15f), (.66f, .16f, .92f), (-.68f, .22f, .9f), (0f, .2f, 1.1f), (.2f, .6f, 1f) };
            for (int r = -4; r < map.Height + 5; r++) for (int c = -4; c < HexMap.Width + 4; c++)
                {
                    char t = Cell(c, r); var q = new Rng(c * 911 + r * 313 + 7); float R() => (float)q.Next(); float X = Cx(c, r), Y = Cy(r); string pine = snow ? "spine" : "pine";
                    if (t == 'f' || t == 'k')
                        foreach (var (a, b, z) in Known(c, r) != '\0' ? trees : outer)
                        {
                            float px = X + (a + R() * .1f - .05f) * S, py = Y + (b + R() * .1f - .05f) * S;
                            string k = season == "autumn" && R() > .42f ? "leaf" + (int)(R() * 3) : season == "summer" && R() > .7f ? "leaf3" : pine + (int)(R() * 3);
                            Put(px, py, k, 1.3f * z * (.9f + R() * .25f), R() <= .5f);
                        }
                    if (t == 'v') Put(X, Y + S * .42f, snow ? "shut" : "hut", 1.5f, R() <= .5f); // 집의 밑자리 한가운데가 칸의 한가운데에 온다
                    if (t == 'm' && R() > .4f) Put(X + (R() - .5f) * S, Y + S * .5f, pine + (int)(R() * 3), 1.1f, false);
                    if (t == '.' && Known(c, r) == '\0' && R() > .82f) Put(X - S * .6f, Y - S * .4f, pine + (int)(R() * 3), 1.05f, false);
                    if (t != 'b') continue;
                    float bx = X - x0, by = (Y - y0) * Tilt + up - at((int)(X - x0), (int)(Y - y0));
                    // 두께가 보이는 나무다리: 물에 진 그늘, 들보, 널, 난간. 강이 옆으로 흐르면 위아래로 건넌다.
                    float J = snow ? 74 : 26; bool side = "rb".IndexOf(Known(c - 1, r)) >= 0 && Known(c - 1, r) != '\0' || "rb".IndexOf(Known(c + 1, r)) >= 0 && Known(c + 1, r) != '\0';
                    if (side)
                    {
                        float half = S * .42f, y1 = by - S * .62f, y2 = by + S * .58f; int n = 19; Rect(bx + half, y1 + S * .2f, S * .3f, y2 - y1 - S * .1f, 6, 8, 9, .42f); Rect(bx - half, y2, half * 2, S * .12f, 58, 42, 28);
                        Rect(bx - half - S * .03f, y1 - S * .2f, S * .05f, y2 - y1 + S * .06f, 104 + J * .6f, 80 + J * .6f, 54 + J * .7f);
                        for (int i = 0; i < n; i++) { float v = 64 + (int)(R() * 34), z = (y2 - y1) / n; Rect(bx - half, y1 + i * z, half * 2, z - 1, v + J, v + J * .7f - 4, v + J * .5f - 22); Rect(bx - half, y1 + i * z + z - 1, half * 2, 1, 30, 24, 18, .8f); }
                        foreach (float e in new[] { -half - S * .03f, half - S * .02f }) { for (int i = 0; i < 5; i++) Rect(bx + e, y1 + (y2 - y1) * i / 4.1f - S * .22f, S * .065f, S * .27f, 74, 55, 36); Rect(bx + e, y1 - S * .22f, S * .05f, y2 - y1 + S * .02f, 124 + J * .6f, 97 + J * .6f, 66 + J * .7f); }
                    }
                    else
                    {
                    float L = bx - S * .92f, wide = S * 1.84f, top = by - S * .52f, deep = S * .5f;
                    Rect(L + S * .1f, by + S * .1f, wide, S * .34f, 6, 8, 9, .45f); Rect(L, top + deep, wide, S * .13f, 58, 42, 28);
                    for (int i = 0; i < 4; i++) Rect(L + S * (.14f + i * .5f), top + deep + S * .1f, S * .09f, S * .3f, 46, 34, 23);
                    for (int i = 0; i < 17; i++) { float v = 64 + (int)(R() * 34); Rect(L + i * wide / 17, top, wide / 17 - 1, deep, v + J, v + J * .7f - 4, v + J * .5f - 22); }
                    foreach (float rail in new[] { top - S * .02f, top + deep - S * .03f }) { for (int i = 0; i < 5; i++) Rect(L + i * wide / 4.2f, rail - S * .24f, S * .06f, S * .28f, 70, 52, 34); Rect(L, rail - S * .24f, wide, S * .055f, 118 + J * .6f, 92 + J * .6f, 62 + J * .7f); }
                    }
                }
            foreach (var p in put.OrderBy(p => p.y)) Props.Add(p.p);
            Shade();
        }

        // 햇빛은 왼쪽 위에서 든다. 땅 위의 그림자는 오른쪽 아래로 눕는다(땅 좌표).
        const float SunX = .943f, SunY = .333f;

        /// <summary>나무와 집의 그림자를 땅에 새긴다. 겹친 자리는 더 어두워지지 않는다.</summary>
        void Shade()
        {
            var dark = new float[Width * Height];
            Parallel.For(0, Height, y =>
            {
                int row = (Height - 1 - y) * Width;
                foreach (var p in Props)
                {
                    float fy = (Origin.y - p.Pos.y) * S, z = p.Size * S, dy = y - fy; if (dy < -z * .62f || dy > z * .5f) continue;
                    float fx = (p.Pos.x - Origin.x) * S; bool house = p.Kind.Contains("hut"), pine = p.Kind.Contains("pine"); float len = z * (house ? .34f : pine ? .74f : .56f);
                    for (int x = Math.Max(0, (int)(fx - z * .62f)), e = Math.Min(Width - 1, (int)(fx + z * 1.05f)); x <= e; x++)
                    {
                        float a = house ? House((x - fx) / z, dy / z, p.Flip, len / z) : Tree(x - fx, dy / Tilt, z, len, pine); if (a > dark[row + x]) dark[row + x] = a;
                    }
                }
            });
            float deep = Light.b < .7f ? .42f : .56f;
            for (int o = 0; o < dark.Length; o++) if (dark[o] > .01f) { float k = dark[o] * deep; var c = Pixels[o]; c.r = (byte)(c.r * (1 - k)); c.g = (byte)(c.g * (1 - k * .96f)); c.b = (byte)(c.b * (1 - k * .84f)); Pixels[o] = c; }
        }

        /// <summary>나무 그림자. 침엽수는 뾰족하게, 활엽수는 줄기 끝에 둥글게 눕는다. 뿌리 둘레는 늘 어둡다.</summary>
        static float Tree(float dx, float dy, float z, float len, bool pine)
        {
            float t = (dx * SunX + dy * SunY) / len, side = Math.Abs(dy * SunX - dx * SunY) / z, soft = .025f + .05f * Math.Max(0, t), root = 1 - Smooth(.05f, pine ? .30f : .2f, (float)Math.Sqrt(dx * dx + dy * dy) / z), a;
            if (pine) a = t < -.08f ? 0 : 1 - Smooth(-soft, soft, side - .27f * (1 - t));
            else { float q = (t - .66f) * len / z; a = Math.Max(t > 0 && t < .6f ? 1 - Smooth(.02f, .06f, side) : 0, 1 - Smooth(.20f, .38f, (float)Math.Sqrt(q * q * .8f + side * side))); }
            return Math.Max(a * (1 - .3f * Math.Max(0, Math.Min(1, t))), root * .95f);
        }

        /// <summary>집 그림자. 그림 속 집의 밑자리를 햇빛 반대쪽으로 끌어 넓힌다. 좌표는 그림의 너비를 1로 센다.</summary>
        static float House(float x, float y, bool flip, float len)
        {
            float best = 0;
            for (int i = 0; i <= 8; i++)
            {
                float k = i / 8f, px = x - SunX * len * k, py = y - SunY * Tilt * len * k; if (flip) px = -px;
                // 밑자리의 앞 모서리 (.12, 0), 왼쪽 (-.39, -.26), 오른쪽 (.44, -.16)
                float qx = px - .12f, qy = py - .005f, det = -.51f * -.165f - .32f * -.265f, a = (qx * -.165f - .32f * qy) / det, b = (-.51f * qy - qx * -.265f) / det;
                float edge = Math.Min(Math.Min(a, 1 - a), Math.Min(b, 1 - b)), v = Smooth(-.05f, .09f + .06f * k, edge) * (1 - .25f * k); if (v > best) best = v;
            }
            return best;
        }
    }
}
