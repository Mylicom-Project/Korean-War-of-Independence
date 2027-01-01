using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using IndependenceWar.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>지도: 끌어서 옮기고 바퀴로 넓히고 좁힌다. 그림은 축척이 고른 도법이라 어디서나 같은 자로 잰다.</summary>
    public sealed partial class CampView
    {
        const float CardSide = 440;
        /// <summary>1km가 차지하는 화면 크기</summary>
        float zoom = 2; Vector2 at0, dragFrom, dragAt; bool drag, dragged, framed;
        string lens = "", zone = "";
        /// <summary>지금 보고 있는 지도판. 고른 고을을 따라간다.</summary>
        MapZone Zone => Place.Zones[zone];
        bool Inside(string l) => S.Pl(l).Zone == zone;
        IEnumerable<string> Shown => app.Data.PlaceNames.Where(Inside);
        /// <summary>동아시아 지도를 멀리서 볼 때는 깃발을 작게 그린다.</summary>
        bool Small => zone == "" && zoom < .8f;
        /// <summary>다른 지도판으로 이어지는 뱃길이 닿는 지도 끝(%)</summary>
        Vector2 Edge => zone == "" ? new Vector2(100, 80) : new Vector2(0, 61);
        readonly Dictionary<string, VisualElement> nodes = new Dictionary<string, VisualElement>();
        readonly List<(Label t, float x, float y)> regions = new List<(Label, float, float)>();
        readonly VisualElement rule = El("scale", El("bar"), Text("", "small"));

        /// <summary>지도에서 따로 짚어 볼 수 있는 것</summary>
        static readonly (string key, string name, string mark, string tip)[] Lenses =
        {
            ("do", "13도", "도", "13도의 주요 도시"), ("jin", "국내 진공", "진", "국내로 들어갈 때의 요충지"), ("gov", "임시정부", "임", "임시정부가 머문 도시"), ("aim", "거사 목표", "", "개인이 특수작전으로 노릴 수 있는 고을"),
        };
        static readonly (string name, float x, float y, string classes, string zone)[] Names =
        {
            ("동해", 89.1f, 40.8f, "sea", ""), ("황해", 64.2f, 54.9f, "sea", ""), ("남해", 77.4f, 60.2f, "sea", ""), ("발해", 53.9f, 45.1f, "sea", ""), ("동중국해", 68.6f, 73.9f, "sea", ""), ("만주", 69.1f, 20.8f, "", ""), ("연해주", 91.1f, 23.5f, "", ""), ("제주", 74.1f, 61.5f, "tiny", ""), ("울릉도", 85.86f, 47.73f, "tiny isle", ""), ("독도", 88.84f, 48.26f, "tiny isle keep", ""),
            ("태평양", 42, 40, "sea", "us"), ("미국", 80, 34, "", "us"), ("멕시코", 75, 72, "tiny", "us"),
        };

        bool Fits(string k, string l) => k == "do" ? S.Pl(l).Province != "" : k == "jin" ? S.Pl(l).Thrust != "" : k == "gov" ? S.Pl(l).Gov?.At <= G.Turn : k == "aim" && AimsAt(l).Any();
        IEnumerable<TargetDef> AimsAt(string l) => app.Data.Finale.Targets.Where(t => t.Value.Location == l && t.Value.From <= G.Turn && !G.Strikes.Contains(t.Key)).Select(t => t.Value);

        float Wide => map.resolvedStyle.width; float High => map.resolvedStyle.height;
        bool Sized => !float.IsNaN(Wide) && Wide > 0 && High > 0;
        /// <summary>지도가 화면을 가득 채우는 가장 작은 배율. 이보다 넓게 보면 지도 밖의 빈 곳이 드러난다.</summary>
        float MinZoom => Mathf.Max(Wide / Zone.Width, High / Zone.Height);
        float MaxZoom => Mathf.Max(MinZoom, Zone.MaxZoom);
        Vector2 Spot(string l) => new Vector2(S.Pl(l).X / 100 * Zone.Width, S.Pl(l).Y / 100 * Zone.Height) * zoom;

        /// <summary>지도를 끌고 있는가</summary>
        public bool Dragging => Visible && drag && dragged;

        void BindDrag()
        {
            // 고을을 누르면 지도를 새로 그리면서 단추가 사라져 손을 뗀 신호가 오지 않을 수 있다. 그래서 움직일 때마다 아직 누르고 있는지 본다.
            mapSheet.RegisterCallback<PointerDownEvent>(e => { if (e.button != 0) return; drag = true; dragged = false; dragFrom = e.position; dragAt = at0; }, TrickleDown.TrickleDown);
            Element.RegisterCallback<PointerMoveEvent>(Drag, TrickleDown.TrickleDown);
            Element.RegisterCallback<PointerUpEvent>(_ => drag = false, TrickleDown.TrickleDown); Element.RegisterCallback<PointerCancelEvent>(_ => drag = false, TrickleDown.TrickleDown); Element.RegisterCallback<PointerLeaveEvent>(_ => drag = false);
            mapSheet.RegisterCallback<WheelEvent>(e => { Zoom(Mathf.Pow(1.18f, -Mathf.Clamp(e.delta.y, -3, 3)), map.WorldToLocal(e.mousePosition)); e.StopPropagation(); });
            map.RegisterCallback<GeometryChangedEvent>(_ => { if (onMap && S?.G != null) { if (framed) PlaceMap(at0); else Center(); } });
        }

        void Drag(PointerMoveEvent e)
        {
            if (!drag) return; if ((e.pressedButtons & 1) == 0) { drag = false; return; }
            var d = (Vector2)e.position - dragFrom; if (d.magnitude > 8) dragged = true; if (dragged) PlaceMap(dragAt + d);
        }

        /// <summary>왼쪽 위 모서리를 놓는다. 지도 밖의 빈 곳은 어느 쪽으로도 보이지 않는다.</summary>
        void PlaceMap(Vector2 p)
        {
            if (!Sized) return; zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom); float w = Zone.Width * zoom, h = Zone.Height * zoom;
            at0 = new Vector2(Mathf.Clamp(p.x, Mathf.Min(0, Wide - w), 0), Mathf.Clamp(p.y, Mathf.Min(0, High - h), 0));
            mapSheet.style.left = at0.x; mapSheet.style.top = at0.y; mapSheet.style.width = w; mapSheet.style.height = h;
        }

        void Zoom(float by, Vector2 around)
        {
            if (!Sized) return; float to = Mathf.Clamp(zoom * by, MinZoom, MaxZoom); var p = around - (around - at0) * (to / zoom); zoom = to; PlaceMap(p); Declutter();
        }

        void Center() { if (!Sized) return; PlaceMap(new Vector2(Wide, High) / 2 - Spot(S.Selected)); framed = true; Declutter(); }
        /// <summary>고른 곳이 가장자리에 있거나 고을 판에 가릴 때만 지도를 옮긴다.</summary>
        void Reveal() { if (!Sized) return; var p = at0 + Spot(S.Selected); if (!framed || p.x < 470 || p.x > Wide - 160 || p.y < 90 || p.y > High - 130) Center(); }

        /// <summary>고을들이 한눈에 들어오게 맞춘다.</summary>
        void Frame(IEnumerable<string> places)
        {
            var L = places.ToList(); if (L.Count == 0 || !Sized) return; float x0 = L.Min(l => S.Pl(l).X) / 100 * Zone.Width, x1 = L.Max(l => S.Pl(l).X) / 100 * Zone.Width, y0 = L.Min(l => S.Pl(l).Y) / 100 * Zone.Height, y1 = L.Max(l => S.Pl(l).Y) / 100 * Zone.Height;
            zoom = Mathf.Clamp(Mathf.Min((Wide - CardSide - 190) / Mathf.Max(60, x1 - x0), (High - 165) / Mathf.Max(60, y1 - y0)), MinZoom, Mathf.Max(MinZoom, Zone.FirstZoom));
            PlaceMap(new Vector2((Wide + CardSide - 60) / 2, High / 2 + 5) - new Vector2(x0 + x1, y0 + y1) / 2 * zoom); framed = true; Declutter();
        }

        void Roads(MeshGenerationContext c)
        {
            if (S?.G == null) return; var p = c.painter2D;
            void Line(string a, string b, float width, Color color) { p.lineWidth = width; p.strokeColor = color; p.BeginPath(); p.MoveTo(Spot(a)); p.LineTo(Spot(b)); p.Stroke(); }
            foreach (var a in Shown)
                foreach (var b in S.Pl(a).Adjacent)
                {
                    if (!Inside(b)) { p.lineWidth = 2.5f; p.strokeColor = new Color(.72f, .86f, .93f, .6f); p.BeginPath(); p.MoveTo(Spot(a)); p.LineTo(new Vector2(Edge.x / 100 * Zone.Width, Edge.y / 100 * Zone.Height) * zoom); p.Stroke(); continue; }
                    if (string.CompareOrdinal(a, b) >= 0) continue;
                    bool on = a == G.Location || b == G.Location, sea = S.Pl(a).Sea.Contains(b);
                    Line(a, b, on ? 3.5f : 2, on ? new Color(1, .93f, .75f, .85f) : sea ? new Color(.72f, .86f, .93f, .4f) : new Color(1, .93f, .75f, .34f));
                }
            if (lens != "gov" || zone != "") return;
            var L = S.Seats().Where(l => Fits("gov", l)).ToList(); for (int i = 1; i < L.Count; i++) Line(L[i - 1], L[i], 5, new Color(.93f, .72f, .3f, .95f));
        }

        /// <summary>우리 고을에 붙이는 단체 이름</summary>
        string OurName(string l) => lens == "" && S.Held(l) ? $" <color={Ko.Gold}>{S.Fac(G.FactionId).Short}</color>" : "";

        /// <summary>작게 볼 때 겹치는 깃발과 이름을 감춘다. 지금 있는 곳, 고른 곳, 짚어 보는 곳, 우리 고을이 먼저다.</summary>
        void Declutter()
        {
            if (S?.G == null) return; var shown = new List<Rect>(); var spots = new List<Vector2>(); mapSheet.EnableInClassList("far", Small);
            int Weight(string l) => (l == G.Location ? 900 : 0) + (l == S.Selected ? 800 : 0) + (lens != "" && Fits(lens, l) ? 400 : 0) + (S.Held(l) ? 200 : 0) + (l == app.Data.Finale.City || S.OrgsAt(l).Count > 0 ? 150 : 0) + (S.Pl(l).Province != "" ? 60 : 0) + (Fits("gov", l) ? 40 : 0) + G.Base[l] / 2;
            float far = Small ? 20 : 26, half = Small ? 12 : 17; var on = new List<string>();
            foreach (var l in app.Data.PlaceNames.Where(nodes.ContainsKey).OrderByDescending(Weight))
            {
                var c = Spot(l); bool hide = l != G.Location && l != S.Selected && (spots.Any(q => (q - c).magnitude < far) || (Inside(G.Location) && new Rect(Spot(G.Location).x - 23 - half, Spot(G.Location).y - 78 - half, 46 + half * 2, 56 + half * 2).Contains(c))); nodes[l].EnableInClassList("hidden", hide); if (hide) continue;
                spots.Add(c); on.Add(l); shown.Add(new Rect(c.x - half, c.y - half, half * 2, half * 2)); if (l == G.Location) shown.Add(new Rect(c.x - 23, c.y - 78, 46, 56));
            }
            // 깃발 자리를 모두 정한 뒤에 이름을 빈 쪽에 놓는다. 네 쪽이 다 막히면 이름을 감춘다.
            foreach (var l in on)
            {
                var c = Spot(l); var lab = (Label)nodes[l].Q(className: "lab"); float w = 0; string plain = (string)lab.userData, ours = OurName(l); bool must = l == G.Location || l == S.Selected;
                Rect At(string k) => k == "l" ? new Rect(c.x - 23 - w, c.y - 12, w, 24) : k == "u" ? new Rect(c.x - w / 2, c.y - 44, w, 24) : k == "d" ? new Rect(c.x - w / 2, c.y + 22, w, 24) : new Rect(c.x + 23, c.y - 12, w, 24);
                var first = string.IsNullOrEmpty(S.Pl(l).LabelSide) ? "r" : S.Pl(l).LabelSide; string side = null;
                foreach (var t in ours == "" ? new[] { plain } : new[] { l + ours + plain.Substring(l.Length), plain }) // 단체 이름까지 놓을 자리가 없으면 고을 이름만 적는다
                {
                    lab.text = t; w = Regex.Replace(t, "<[^>]*>", "").Sum(ch => ch > 255 ? 18 : 10) + 4;
                    side = new[] { first, "r", "l", "u", "d" }.FirstOrDefault(k => !shown.Any(q => q.Overlaps(At(k)))); if (side != null) break;
                }
                lab.EnableInClassList("hidden", side == null && !must); if (side == null) { if (!must) continue; side = first; }
                foreach (var k in new[] { "r", "l", "u", "d" }) lab.EnableInClassList(k, k == side); shown.Add(At(side));
            }
            foreach (var (t, x, y) in regions)
            {
                var c = new Vector2(x / 100 * Zone.Width, y / 100 * Zone.Height) * zoom; if (t.ClassListContains("keep")) continue; float w = t.text.Length * (t.ClassListContains("tiny") ? 16 : 34), h = t.ClassListContains("tiny") ? 18 : 30; if (t.ClassListContains("isle")) c.y += 18;
                t.EnableInClassList("hidden", shown.Any(q => q.Overlaps(new Rect(c.x - w / 2, c.y - h / 2, w, h))));
            }
            int km = new[] { 25, 50, 100, 200, 500, 1000, 2000 }.FirstOrDefault(k => k * zoom >= 90); if (km == 0) km = 1000;
            rule.ElementAt(0).style.width = km * zoom; (rule.ElementAt(1) as Label).text = $"{km}km"; mapSheet.MarkDirtyRepaint();
        }

        void Map()
        {
            var L = S.Selected; if (S.Pl(L).Zone != zone) { zone = S.Pl(L).Zone; zoom = Zone.FirstZoom; framed = false; mapAt = ""; lens = ""; }
            mapSheet.Clear(); nodes.Clear(); regions.Clear();
            for (int y = 0; y < Zone.Rows; y++) for (int x = 0; x < Zone.Cols; x++)
            {
                var t = Image(GameAssets.Texture($"Art/Map/{Zone.File}{(S.Season == "winter" ? "_w" : "")}_{y}{x}"), "tile"); // 이음매가 보이지 않게 조금씩 겹친다
                t.style.left = Length.Percent(100f * x / Zone.Cols); t.style.top = Length.Percent(100f * y / Zone.Rows); t.style.width = Length.Percent(100f / Zone.Cols + .03f); t.style.height = Length.Percent(100f / Zone.Rows + .03f); mapSheet.Add(t);
            }
            var lines = El("fill"); lines.pickingMode = PickingMode.Ignore; lines.generateVisualContent += Roads; mapSheet.Add(lines);
            foreach (var (name, x, y, classes, _) in Names.Where(n => n.zone == zone)) { var t = Text(name, "region " + classes); t.style.left = Length.Percent(x); t.style.top = Length.Percent(y); mapSheet.Add(t); regions.Add((t, x, y)); }
            foreach (var l in Shown)
            {
                var p = S.Pl(l); bool here = l == G.Location, fits = lens == "" || Fits(lens, l); var side = string.IsNullOrEmpty(p.LabelSide) ? "r" : p.LabelSide; int aims = lens == "aim" ? AimsAt(l).Count() : 0;
                var note = G.Hunters.Contains(l) ? $" <color={Ko.Bad}>토벌대</color>" : !fits ? "" : lens == "do" ? $" <color={Ko.Gold}>{p.Province}</color>" : lens == "gov" ? $" <color={Ko.Gold}>{GameSession.Year(p.Gov.At) - (p.Gov.At == 1 ? 1 : 0)}</color>" : lens == "aim" ? $" <color={Ko.Gold}>{aims}</color>" : "";
                var marks = El("marks", Lenses.Where(z => z.mark != "" && Fits(z.key, l)).Select(z => (VisualElement)Text(z.mark, "mark " + z.key)).ToArray());
                var n = Tile("node" + (l == L ? " sel" : "") + (fits || here ? "" : " dim"), () => { if (dragged) return; drag = false; S.Selected = l; Render(); }, "click", Flag(S.FlagAt(l)), marks, Text(l + OurName(l) + note, "lab " + side).Also(e => e.userData = l + note), here ? Face(GameSession.G_Hero) : null);
                n.Q(className: "flag").pickingMode = PickingMode.Position; // 깃발이 누르는 자리다
                n.RegisterCallback<PointerMoveEvent>(Drag); // 깃발을 누른 채 끌어도 지도가 움직인다. 누른 단추가 신호를 혼자 받기 때문이다
                n.style.left = Length.Percent(p.X); n.style.top = Length.Percent(p.Y); mapSheet.Add(n); nodes[l] = n;
            }
            foreach (var l in new[] { L, G.Location }) if (nodes.TryGetValue(l, out var top)) top.BringToFront(); // 고른 곳과 지금 있는 곳의 이름은 다른 깃발에 가리지 않는다
            var other = Place.Zones.First(z => z.Key != zone); // 다른 지도판으로 건너가는 표지
            void Cross() { drag = false; S.Selected = S.Pl(G.Location).Zone == other.Key ? G.Location : other.Value.Port; Render(); }
            var gate = Btn(zone == "" ? "하와이와 미주로" : "상하이와 동아시아로", () => { if (!dragged) Cross(); }, "btn sm gate" + (zone == "" ? " east" : "")); gate.RegisterCallback<PointerMoveEvent>(Drag); gate.style.left = Length.Percent(Edge.x); gate.style.top = Length.Percent(Edge.y); mapSheet.Add(gate);
            if (mapAt != L) { mapAt = L; Reveal(); } else PlaceMap(at0);
            Declutter();

            foreach (var old in map.Children().Where(e => e != mapSheet).ToList()) old.RemoveFromHierarchy();
            var left = El("lefts"); left.pickingMode = PickingMode.Ignore; left.Add(PlaceCard(L)); map.Add(left); left.Add(Btn($"{Ko.Ro(G.Location)}", () => { S.Selected = G.Location; Open(false); }, "btn viewbtn"));
            if (zone == "") { var bar = El("lenses"); foreach (var z in Lenses) bar.Add(Btn(z.name, () => { lens = lens == z.key ? "" : z.key; Render(); if (lens != "") Frame(app.Data.PlaceNames.Where(l => Fits(lens, l))); }, "btn sm" + (lens == z.key ? " on" : "")).Also(e => e.tooltip = z.tip));
            map.Add(bar); }
            map.Add(rule); map.Add(El("mapkeys", Btn("넓게", () => Zoom(1 / 1.4f, new Vector2(Wide, High) / 2), "btn sm"), Btn("가까이", () => Zoom(1.4f, new Vector2(Wide, High) / 2), "btn sm"), Btn(other.Value.Name, Cross, "btn sm"), zone != "" ? null : Btn("한반도", () => Frame(app.Data.PlaceNames.Where(l => S.Pl(l).Region == "국내")), "btn sm"), Btn("가장 넓게", () => Zoom(.01f, new Vector2(Wide, High) / 2), "btn sm"), Btn("내 위치", () => { S.Selected = mapAt = G.Location; Render(); zoom = Zone.FirstZoom; Center(); }, "btn sm")));
        }

        VisualElement PlaceCard(string L)
        {
            var p = S.Pl(L); bool at = L == G.Location; int hops = S.Hops(G.Location, L); var folk = S.Folk(L); int jobs = G.Tasks.Count(x => x.Location == L && x.Kind != "move");
            var facts = El("facts"); void Fact(string k, string v) { if (v != "") facts.Add(Text($"<color={Ko.Gold}>{k}</color>  {v}", "small")); }
            Fact("13도", p.Province != "" ? $"{p.Province}의 중심 도시" : ""); Fact("국내 진공", p.Thrust); Fact("임시정부", p.Gov != null && p.Gov.At <= G.Turn ? p.Gov.Text + (L == S.SeatOf(S.Root("imsi")) ? ". 지금 이곳에 있다" : "") : "");
            if (S.HasFaction && S.Risky(L)) { var from = S.Front(L); Fact("공격로", from.Count > 0 ? $"{string.Join(", ", from)}에서 육로로 칠 수 있다" : "육로로 이어진 고을을 먼저 되찾아야 칠 수 있다"); }
            var aims = AimsAt(L).ToList(); Fact("거사 목표", string.Join(", ", aims.Select(t => t.Name)));
            return El("placecard frame", El("body", El("row", Flag(S.FlagAt(L), "big"), El("grow", Text(L, "strong").Also(e => e.style.fontSize = 28), Text(S.SideName(L), "muted"))),
                El("row", Btn(at ? "고을로 들어간다" : "고을을 살핀다", () => Open(false), "btn go grow"), at || (!S.CanGo(L) && !S.Busy) ? null : Btn2("이동", $"행동력 {hops}{(hops > G.Ap ? ", 여러 턴" : "")}", () => Travel(L), "btn grow", G.Ap > 0 && !S.Busy && !S.InJail)).Also(e => { e.style.marginTop = 10; e.style.alignItems = Align.Stretch; }),
                Scroll("", S.InOp ? OpList() : null, facts.childCount > 0 ? facts : null, Text(S.FeatureText(L), "small"), Fold("자세히", b =>
                {
                    b.Add(Text(p.Desc, "tip")); if (p.History != "") b.Add(Text(p.History, "tip")); PlaceFacts(b, L);
                    if (jobs > 0) b.Add(Ledger("진행 중인 임무", $"{jobs}개"));
                    var w = El("wrap"); foreach (var i in folk.Take(12)) w.Add(Tile("pick", () => OpenPerson(i), "select", Face(i)).Also(x => x.tooltip = S.Name(i))); b.Add(w);
                }, "mapinfo"))));
        }
    }
}
