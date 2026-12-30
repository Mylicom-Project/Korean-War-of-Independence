using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace IndependenceWar.Core
{
    /// <summary>씨앗을 정할 수 있는 난수. 같은 씨앗이면 어느 기기에서나 같은 결과가 나온다.</summary>
    public sealed class Rng
    {
        uint s;
        public Rng(int seed) { s = unchecked((uint)seed); }
        public double Next()
        {
            unchecked
            {
                s += 0x6D2B79F5u;
                uint t = (s ^ (s >> 15)) * (1u | s);
                t = (t + (t ^ (t >> 7)) * (61u | t)) ^ t;
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }
        public int Int(int n) => (int)(Next() * n);
        public bool Chance(double p) => Next() < p;
        public T Any<T>(IList<T> list) => list[Int(list.Count)];
        public List<T> Shuffle<T>(IEnumerable<T> source)
        {
            var a = source.ToList();
            for (int i = a.Count - 1; i > 0; i--) { int j = Int(i + 1); (a[i], a[j]) = (a[j], a[i]); }
            return a;
        }
    }

    public static class Num
    {
        public static int Round(double v) => (int)Math.Floor(v + .5);
        public static int Clamp(int v, int a, int b) => Math.Max(a, Math.Min(b, v));
        public static double Clamp(double v, double a, double b) => Math.Max(a, Math.Min(b, v));
    }

    /// <summary>한 번의 선택으로 얻는 것과 잃는 것</summary>
    public sealed class Deal { public string Label = ""; public List<string> Gains = new List<string>(), Losses = new List<string>(); }

    /// <summary>우리말 조사와 글 꾸미기</summary>
    public static class Ko
    {
        static int Tail(string w) => string.IsNullOrEmpty(w) ? 0 : w[w.Length - 1] - 0xAC00;
        /// <summary>받침이 있으면 a, 없으면 b를 붙인다. Josa("김도윤", "을", "를")</summary>
        public static string Josa(string w, string a, string b) { int c = Tail(w); return w + (c >= 0 && c % 28 != 0 ? a : b); }
        public static string Ro(string w) { int j = Tail(w) % 28; return w + (j != 0 && j != 8 ? "으로" : "로"); }

        public const string Good = "#b4c9a4", Bad = "#dd7a63", Muted = "#b5a98f", Gold = "#d9c496";
        public static string Up(string t) => $"<color={Good}>{t}</color>   ";
        public static string Dn(string t) => $"<color={Bad}>{t}</color>   ";

        static readonly Regex Mark = new Regex($"<color=({Good}|{Bad})>(.*?)</color>\\s*", RegexOptions.Singleline);
        static readonly Regex Money = new Regex("^(단체 )?(군자금|소지금|투자금)");

        /// <summary>얻는 것과 잃는 것이 섞인 글을 가른다. "성공 60%: "처럼 쌍점으로 끝나는 말은 그 뒤에 오는 묶음의 이름이 된다.</summary>
        public static (string plain, List<Deal> deals) Sort(string text)
        {
            var plain = new List<string>(); var deals = new List<Deal>(); int at = 0; text = text ?? "";
            void Say(string s)
            {
                s = s.Trim(); if (s == "") return;
                if (s.EndsWith(":")) { int i = s.LastIndexOf(". ", StringComparison.Ordinal); deals.Add(new Deal { Label = s.Substring(i < 0 ? 0 : i + 2).TrimEnd(':') }); s = i < 0 ? "" : s.Substring(0, i + 1); }
                if (s != "") plain.Add(s);
            }
            foreach (Match m in Mark.Matches(text))
            {
                Say(text.Substring(at, m.Index - at)); at = m.Index + m.Length; if (deals.Count == 0) deals.Add(new Deal());
                (m.Groups[1].Value == Good ? deals.Last().Gains : deals.Last().Losses).Add(m.Groups[2].Value);
            }
            Say(text.Substring(at));
            foreach (var d in deals) d.Losses = d.Losses.OrderBy(x => Money.IsMatch(x) ? 0 : 1).ToList();
            return (string.Join(" ", plain), deals);
        }
        public static string B(string t) => $"<b>{t}</b>";
        public static string Signed(int v) => v > 0 ? "+" + v : v.ToString();
    }
}
