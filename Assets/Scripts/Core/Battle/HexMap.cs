using System;
using System.Collections.Generic;
using System.Linq;

namespace IndependenceWar.Core
{
    public readonly struct Hex : IEquatable<Hex>
    {
        public readonly int C, R;
        public Hex(int c, int r) { C = c; R = r; }
        public bool Equals(Hex o) => C == o.C && R == o.R;
        public override bool Equals(object o) => o is Hex h && Equals(h);
        public override int GetHashCode() => R * 100 + C;
        public static bool operator ==(Hex a, Hex b) => a.Equals(b);
        public static bool operator !=(Hex a, Hex b) => !a.Equals(b);

        public static int Distance(Hex a, Hex b)
        {
            int aq = a.C - (a.R - (a.R & 1)) / 2, bq = b.C - (b.R - (b.R & 1)) / 2;
            int dq = aq - bq, dr = a.R - b.R;
            return Math.Max(Math.Abs(dq), Math.Max(Math.Abs(dr), Math.Abs(dq + dr)));
        }
    }

    public sealed class Terrain
    {
        public string Name;
        public int Cost;
        /// <summary>받는 피해를 줄이는 비율(%). 음수면 더 맞는다.</summary>
        public int Cover;
        public double Height;
        /// <summary>몸을 숨기고 쏠 수 있는 곳(숲, 민가)</summary>
        public bool Shelter => Cover >= 30;
        public bool High => Height >= 1 && Cost < 50;

        public static readonly Dictionary<char, Terrain> All = new Dictionary<char, Terrain>
        {
            ['.'] = new Terrain { Name = "들판", Cost = 1 },
            ['d'] = new Terrain { Name = "길", Cost = 1, Cover = -15 },
            ['b'] = new Terrain { Name = "다리", Cost = 1, Cover = -25 },
            ['f'] = new Terrain { Name = "숲", Cost = 2, Cover = 35 },
            ['h'] = new Terrain { Name = "고지", Cost = 2, Cover = 20, Height = 1 },
            ['k'] = new Terrain { Name = "숲 고지", Cost = 3, Cover = 45, Height = 1 },
            ['m'] = new Terrain { Name = "절벽", Cost = 99, Height = 1.5 },
            ['r'] = new Terrain { Name = "강", Cost = 3, Cover = -35, Height = -.22 },
            ['v'] = new Terrain { Name = "민가", Cost = 1, Cover = 40 },
        };
    }

    /// <summary>13칸 너비의 육각 전장. 글자 한 자가 지형 하나다.</summary>
    public sealed class HexMap
    {
        public const int Width = 13;
        public readonly string[] Rows;
        public int Height => Rows.Length;
        public HexMap(string[] rows) { Rows = rows; }
        public char At(Hex p) => Rows[p.R][p.C];
        public Terrain Ter(Hex p) => Terrain.All[At(p)];

        static readonly int[][] Odd = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { 0, -1 }, new[] { 1, -1 }, new[] { 0, 1 }, new[] { 1, 1 } };
        static readonly int[][] Even = { new[] { 1, 0 }, new[] { -1, 0 }, new[] { -1, -1 }, new[] { 0, -1 }, new[] { -1, 1 }, new[] { 0, 1 } };

        public List<Hex> Neighbors(Hex p)
        {
            var list = new List<Hex>(6);
            foreach (var d in (p.R & 1) != 0 ? Odd : Even)
            {
                int c = p.C + d[0], r = p.R + d[1];
                if (c >= 0 && r >= 0 && c < Width && r < Height) list.Add(new Hex(c, r));
            }
            return list;
        }

        public IEnumerable<Hex> Cells()
        {
            for (int r = 0; r < Height; r++) for (int c = 0; c < Width; c++) yield return new Hex(c, r);
        }

        /// <summary>씨앗으로 만드는 임의 전장. 양쪽이 반드시 만날 수 있는 지형만 내놓는다.</summary>
        public static HexMap Generate(int seed)
        {
            var rng = new Rng(seed);
            const int w = Width, h = 9;
            char[][] g = null;
            bool ok = false;
            for (int tries = 0; !ok && tries < 40; tries++)
            {
                g = Enumerable.Range(0, h).Select(_ => Enumerable.Repeat('.', w).ToArray()).ToArray();
                void Blob(char t, int n, int size)
                {
                    for (int i = 0; i < n; i++)
                    {
                        int c = (int)(2 + rng.Next() * 9), q = (int)(rng.Next() * h);
                        for (int j = 0; j < size; j++)
                        {
                            if (c > 0 && c < w && q >= 0 && q < h) g[q][c] = t == 'h' && g[q][c] == 'f' ? 'k' : t;
                            c += rng.Int(3) - 1;
                            q += rng.Int(3) - 1;
                        }
                    }
                }
                Blob('f', 5, 6); Blob('h', 3, 5); Blob('m', 2, 3);
                if (rng.Next() > .5)
                {
                    int c = 5 + rng.Int(3), bridge = 2 + rng.Int(5);
                    for (int q = 0; q < h; q++)
                    {
                        if (c >= 0 && c < w) g[q][c] = q == bridge ? 'b' : 'r';
                        if (rng.Next() > .6 && q != bridge) c += rng.Next() > .5 ? 1 : -1;
                    }
                }
                else
                {
                    int q = 3 + rng.Int(3);
                    for (int c = 0; c < w; c++)
                    {
                        g[q][c] = 'd';
                        if (rng.Next() > .7) q = Num.Clamp(q + (rng.Next() > .5 ? 1 : -1), 1, h - 2);
                    }
                }
                for (int i = 0; i < 3; i++) { int row = (int)(rng.Next() * h), col = (int)(3 + rng.Next() * 9); g[row][col] = 'v'; }
                for (int q = 1; q < 8; q++) for (int c = 0; c < 2; c++) if ("mrh".IndexOf(g[q][c]) >= 0) g[q][c] = '.';
                for (int q = 2; q < 7; q++) if ("mr".IndexOf(g[q][11]) >= 0) g[q][11] = '.';

                var map = new HexMap(g.Select(x => new string(x)).ToArray());
                var reach = PathMap.Build(map, new Hex(1, 4), 99, map.BaseCost, null);
                ok = new[] { 2, 3, 4, 5, 6 }.All(q => reach.TryGet(new Hex(11, q), out var e) && e.Cost < 24)
                    && new[] { 1, 2, 3, 5, 6, 7 }.All(q => reach.Has(new Hex(1, q)));
            }
            if (!ok) return new HexMap(Enumerable.Range(0, h).Select(q => q == 4 ? "ddddddddddddd" : q % 3 != 0 ? "....f...h...." : "...f..h...f..").ToArray());
            return new HexMap(g.Select(x => new string(x)).ToArray());
        }

        public int BaseCost(Hex p) => Ter(p).Cost;
    }

    /// <summary>한 칸에서 퍼져 나가며 구한 이동 비용 지도</summary>
    public sealed class PathMap
    {
        public sealed class Entry { public int Cost; public Hex Pos; public Hex? Prev; }

        readonly Dictionary<Hex, Entry> map = new Dictionary<Hex, Entry>();
        public IEnumerable<Entry> Entries => map.Values;
        public bool Has(Hex p) => map.ContainsKey(p);
        public bool TryGet(Hex p, out Entry e) => map.TryGetValue(p, out e);
        public void Remove(IEnumerable<Hex> cells) { foreach (var p in cells) map.Remove(p); }

        public static PathMap Single(Hex p)
        {
            var m = new PathMap();
            m.map[p] = new Entry { Pos = p };
            return m;
        }

        /// <param name="blocked">지나갈 수 없는 칸(적이 선 칸). 없으면 null</param>
        public static PathMap Build(HexMap field, Hex from, int limit, Func<Hex, int> cost, Func<Hex, bool> blocked)
        {
            var m = new PathMap();
            m.map[from] = new Entry { Pos = from };
            var open = new List<Hex> { from };
            while (open.Count > 0)
            {
                for (int i = 1; i < open.Count; i++) // 값이 같으면 먼저 온 칸이 앞에 남는 정렬
                {
                    var x = open[i]; int k = m.map[x].Cost, j = i - 1;
                    while (j >= 0 && m.map[open[j]].Cost > k) { open[j + 1] = open[j]; j--; }
                    open[j + 1] = x;
                }
                var cur = open[0]; open.RemoveAt(0);
                int cd = m.map[cur].Cost;
                foreach (var n in field.Neighbors(cur))
                {
                    int co = cost(n);
                    if (co > 50 || (blocked != null && blocked(n))) continue;
                    int nd = cd + co;
                    if (nd > limit) continue;
                    if (m.map.TryGetValue(n, out var e)) { if (nd >= e.Cost) continue; e.Cost = nd; e.Prev = cur; }
                    else m.map[n] = new Entry { Cost = nd, Pos = n, Prev = cur };
                    open.Add(n);
                }
            }
            return m;
        }

        public List<Hex> PathTo(Hex p)
        {
            var path = new List<Hex>();
            if (!map.TryGetValue(p, out var e)) return path;
            while (e != null && e.Prev.HasValue) { path.Insert(0, e.Pos); map.TryGetValue(e.Prev.Value, out e); }
            return path;
        }
    }
}
