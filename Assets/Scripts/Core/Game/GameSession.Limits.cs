using System;
using System.Collections.Generic;
using System.Linq;

namespace IndependenceWar.Core
{
    /// <summary>수치의 한계. 셈할 때와 화면에 적을 때 같은 값을 쓴다.</summary>
    public sealed partial class GameSession
    {
        public const int ShopTop = 3, MgTop = 3;
        static readonly Dictionary<string, int> Tops = new Dictionary<string, int>
        {
            ["morale"] = 100, ["heat"] = 100, ["intel"] = 15, ["arms"] = 5, ["drill"] = 6, ["pupil"] = PupilTop, ["patron"] = PatronTop, ["shop"] = ShopTop,
            ["trust"] = 100, ["rel"] = 100, ["favor"] = 100, ["base"] = 100, ["stat"] = 99,
        };

        /// <summary>그 수치가 오를 수 있는 끝. 정해진 끝이 없으면 0</summary>
        public static int Top(string k) => k == "fame" ? FameSteps.Length : Tops.TryGetValue(k.StartsWith("rel:") ? "rel" : k, out var v) ? v : 0;
        /// <summary>"58/100"처럼 한계와 함께 적은 글</summary>
        public static string Of(string k, int v) => Top(k) > 0 ? $"{v}/{Top(k)}" : v.ToString();

        /// <summary>지금 정세에서 그 나라의 지지가 오를 수 있는 끝</summary>
        public int SupportTop(string c) => Math.Max(SupportOf(c), Cap.Cap);
        public string SupportText(string c) => $"{SupportOf(c)}/{SupportTop(c)}%";

        /// <summary>한계가 있는 수치면 지금 값과 한계, 아니면 빈 글</summary>
        string NowOf(string k)
        {
            if (k.StartsWith("sup:")) return SupportText(k.Substring(4));
            if (k.StartsWith("rel:")) return Rel(k.Substring(4)) is int r ? Of(k, r) : "";
            return Top(k) > 0 && Counted.Contains(k) ? Of(k, Value(k)) : "";
        }

        /// <summary>한계에 걸려 헛되이 넘치는 몫을 뺀 효과. 단추의 획득과 손실에는 실제로 변할 만큼만 적는다.</summary>
        Effects Real(Effects e)
        {
            var x = new Effects(e);
            foreach (var k in e.Keys)
            {
                int now, top;
                if (k.StartsWith("sup:")) { now = SupportOf(k.Substring(4)); top = SupportTop(k.Substring(4)); }
                else if (k.StartsWith("rel:") && Rel(k.Substring(4)) is int r) { now = r; top = Top(k); }
                else if (Top(k) > 0 && Counted.Contains(k)) { now = Value(k); top = Top(k); }
                else continue;
                x[k] = Num.Clamp(e[k], -now, top - now); if (x[k] == 0) x.Remove(k);
            }
            return x;
        }

        /// <summary>일을 하기 전에 보는 "지금 무장 2/5, 사기 40/100"</summary>
        public string Now(Effects e)
        {
            var L = e.Where(x => x.Value != 0 && !Skipped(x.Key)).SelectMany(x => x.Key == "supAll" ? Finale.Allies.Keys.Select(c => "sup:" + c) : new[] { x.Key })
                .Select(k => (k, v: NowOf(k))).Where(x => x.v != "").Select(x => $"{Label(x.k)} {x.v}").ToList();
            return L.Count > 0 ? "지금 " + string.Join(", ", L) : "";
        }
    }
}
