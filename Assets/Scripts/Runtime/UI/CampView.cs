using System;
using System.Collections.Generic;
using System.Linq;
using IndependenceWar.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>전략 화면: 위의 숫자, 고을, 아래의 말과 행동력. 정보판은 CampPanels.cs, 지도는 CampMap.cs에 있다.</summary>
    public sealed partial class CampView
    {
        readonly GameApp app;
        public readonly VisualElement Element;
        readonly VisualElement header, stage, footer, city, map, mapSheet;
        readonly Dictionary<string, VisualElement> stats = new Dictionary<string, VisualElement>();
        ScrollView menuScroll, panelScroll;
        string menuKey = "", panelKey = "", mapAt = "";
        bool onMap; string spot = "", tab = "", spotOp = "";

        GameSession S => app.Game;
        GameState G => app.Game.G;

        public CampView(GameApp app)
        {
            this.app = app;
            city = El("fill"); map = El("fill");
            mapSheet = El(""); mapSheet.style.position = Position.Absolute;
            map.AddToClassList("map"); map.Add(mapSheet);
            header = El("header"); stage = El("stage", city, map); footer = El("footer");
            Element = El("fill camp hidden", header, stage, footer);
            BindDrag();
        }

        public bool Visible { get => !Element.ClassListContains("hidden"); set => Element.EnableInClassList("hidden", !value); }
        public void Reset() { onMap = false; spot = tab = ""; mapAt = lens = ""; framed = false; zone = ""; zoom = Zone.FirstZoom; }

        /// <summary>시험과 단추가 함께 쓰는 화면 이동</summary>
        public void Open(bool showMap, string showSpot = "", string showTab = "") { onMap = showMap; spot = showSpot; tab = showTab; Render(); }

        public void Keys()
        {
            if (S == null || S.Busy) return;
            if (Input.GetKeyDown(KeyCode.Escape)) { if (tab != "") tab = ""; else if (spot != "") spot = ""; else onMap = !onMap; Render(); }
            else if (Input.GetKeyDown(KeyCode.Space)) { onMap = !onMap; Render(); }
            else if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) EndTurn();
        }

        void EndTurn() { if (!S.Busy && !app.Dialogs.IsOpen) Run(S.EndTurn()); }
        void Done() { app.Save(); Render(); }

        public void Render()
        {
            if (S?.G == null) return;
            Element.EnableInClassList("covert", S.Bound != ""); if (S.InOp && spotOp != G.Op) { onMap = false; tab = ""; spot = "state"; S.Selected = G.Location; } spotOp = G.Op;
            Header(); Footer(); Panel();
            city.EnableInClassList("hidden", onMap); map.EnableInClassList("hidden", !onMap);
            if (onMap) Map(); else City();
            if (panel != null) panel.BringToFront();
            app.Audio.Mood(S.InJail ? "sorrow" : S.InOp ? "covert" : "camp");
        }

        // ── 위 ──
        void Header()
        {
            header.Clear(); stats.Clear();
            header.Add(Text($"<size=16><color={Ko.Muted}>{GameSession.Year(G.Turn)}년</color></size>  {GameSession.DateOf(G.Turn)}", "date strong"));
            header.Add(Flag(G.FactionId)); header.Add(Text(S.HasFaction ? S.Fac(G.FactionId).Name : "무소속", "strong"));
            if (S.Bound == "") header.Add(Text(S.Standing, "standing strong" + (S.HasFaction ? " group" : "")));
            if (S.Bound != "") header.Add(Text(S.InJail ? $"옥중, {G.Jail}턴 남음" : "특수작전 수행", "opbadge strong"));
            var s = El("stats grow");
            void Add(string k, string name, string v, string extra = "", bool hot = false)
            {
                var e = El("stat k-" + k + (hot ? " hot" : ""), Text(name, "n"), Text(v, "v"), extra != "" ? Text(extra, "x") : null);
                e.pickingMode = PickingMode.Position; e.tooltip = Tips[k]; stats[k] = e; s.Add(e);
            }
            if (S.Lord)
            {
                var key = S.StoreKey(G.Location); int net = S.NetOf(key); bool many = S.StoreKeys().Count > 1; // 지금 일하는 고을의 창고를 보인다
                if (many) s.Add(Text(GameSession.StoreName(key), "stat-at")); // 고을 이름은 맨 앞에 한 번만 적는다
                Add("funds", "군자금", G.Funds.ToString(), Ko.Signed(net), G.Funds + net < 0);
                Add("members", "병력", (G.Members * 10).ToString(), S.Troops != G.Members ? $"명, 전체 {S.Troops * 10}" : "명", S.Troops < 8);
                if (many) { var all = string.Join("\n", S.StoreKeys().Select(k => { var z = G.StoreAt(k); return $"{k}: 군자금 {z.Funds}, 병력 {z.Members * 10}명, 사기 {z.Morale}"; })); stats["funds"].tooltip += "\n" + all; stats["members"].tooltip += "\n" + all; }
                Add("morale", "사기", G.Morale.ToString(), "/" + GameSession.Top("morale"), G.Morale < 30);
            }
            else
            {
                if (S.HasFaction) Add("merit", "공적", S.Me.Merit.ToString(), S.Me.Rank < 5 ? "/ " + S.Posts[S.Me.Rank + 1].Merit : "");
                Add("purse", "소지금", G.Purse.ToString());
            }
            if (!S.Lord || S.FameLevel > 0) Add("rep", "명성", G.Rep.ToString(), S.FameLevel > 0 ? $"{GameSession.Of("fame", S.FameLevel)}단계" : "");
            if (S.FameLevel > 0 || G.Heat >= S.ChaseAt) Add("heat", "경계도", G.Heat.ToString(), "/" + GameSession.Top("heat") + (S.Bound != "" ? "" : G.Hunters.Count > 0 ? ", 추격 중" : S.Covered ? ", 은신" : $", 추격 {S.ChaseAt}"), G.Heat >= S.ChaseAt || G.Hunters.Count > 0);
            header.Add(s);
            foreach (var (k, n) in Tabs()) header.Add(Btn(n, () => { tab = tab == k ? "" : k; Render(); }, "btn sm" + (tab == k ? " on" : "")));
            header.Add(Btn("메뉴", () => Run(app.Menu()), "btn sm"));
        }

        static readonly Dictionary<string, string> Tips = new Dictionary<string, string>
        {
            ["funds"] = "이 고을의 일과 출전, 유지비에 쓴다. 세력권 밖에서는 가장 가까운 세력권 고을의 돈을 쓴다. 작은 숫자는 턴마다 드나드는 돈", ["members"] = "이 고을에서 출전할 수 있는 대원. 모든 고을을 더해 30명 아래로 줄면 무너진다", ["morale"] = "이 고을 부대의 사기. 0이 되면 이곳의 부대가 흩어진다. 식사 모임과 고을 정비, 승리로 오른다",
            ["merit"] = "쌓이면 다음 회의에서 승진한다", ["purse"] = "내 돈. 선물과 식사 모임에 쓴다", ["rep"] = "영입과 교섭, 모금을 돕는다. 단계가 오를수록 밀정이 알아보기 쉽고 토벌대가 더 일찍 쫓아온다", ["heat"] = "추격 옆의 숫자에 이르면 토벌대가 쫓아온다. 군무에서 잠행하면 내려가고 두 턴 동안 자취를 감춘다",
        };

        public void Pop(string key, int value)
        {
            if (!stats.TryGetValue(key, out var e)) return;
            var l = Text(Ko.Signed(GameSession.Shown(key, value)), "pop " + ((key == "heat" ? value < 0 : value > 0) ? "good" : "warn"));
            e.Add(l); l.schedule.Execute(() => l.AddToClassList("go")).ExecuteLater(30); l.schedule.Execute(l.RemoveFromHierarchy).ExecuteLater(1400);
        }

        // ── 아래 ──
        void Footer()
        {
            footer.Clear();
            footer.Add(Tile("me", () => OpenPerson(GameSession.G_Hero), "select", Face(GameSession.G_Hero), El("", Text(S.Name(GameSession.G_Hero), "nm"), Text(S.Working() is var busy && busy != "" ? busy : S.HeroTitle, busy != "" ? "gold small" : "muted small"))));
            var (who, line) = S.Advice(); var d = G.Duty; bool ok = d != null && d.Got >= d.Need, mine = S.HasFaction && !S.Lord && d != null && S.Bound == "";
            var want = S.Bound == "" ? S.Wanting : "";
            var head = mine ? $"<size=15><color={Ko.Muted}>맡은 임무</color></size>  {app.Data.Work.Duties[d.Kind].Name}  <color={(ok ? Ko.Good : Ko.Gold)}>{GameSession.Shown(d.Kind, d.Got)}/{GameSession.Shown(d.Kind, d.Need)}</color>" : S.InOp ? $"<size=15><color={Ko.Muted}>특수작전</color></size>  <color={Ko.Gold}>{S.OpName}</color>" : want != "" ? $"<size=15><color={Ko.Muted}>임무</color></size>  {want} 책임자 임명  <color={Ko.Gold}>{S.ErrandLeft}턴 남음</color>" : who != GameSession.G_Hero ? S.Name(who) : "";
            // 스스로 하는 생각이면 바로 왼쪽의 초상과 이름을 되풀이하지 않는다
            footer.Add(El("say thin", who != GameSession.G_Hero ? Face(who) : null, El("grow", head != "" ? Text(head, "h") : null, Text(line, "p"), Needs()), want != "" && S.Heads().Count > 0 ? Btn(mine ? $"{want} 책임자 고르기" : "책임자 고르기", () => Run(Forms.ChooseChief(app, want, Done)), "btn go sm", !S.Busy) : null, Jump(mine && !ok ? d.Kind : null)));
            var gems = El("gems"); for (int i = 0; i < app.Data.Balance.ActionPoints; i++) gems.Add(El("gem" + (i < G.Ap ? "" : " off")));
            footer.Add(El("aps", Text("행동력", "muted small"), gems));
            int idle = S.Lord ? S.Crew().Count(S.Idle) : 0;
            footer.Add(Btn2("턴 마침", (G.Ap > 0 ? $"행동력 {G.Ap}/{app.Data.Balance.ActionPoints}" : "행동 끝") + (idle > 0 ? $", 대기 {idle}명" : ""), EndTurn, "btn end" + (G.Ap == 0 && idle == 0 ? " go" : ""), !S.Busy));
        }

        /// <summary>무소속일 때 독백 아래에 적는 단체 설립 조건. 갖춘 것은 초록, 모자란 것은 붉은색이다.</summary>
        VisualElement Needs()
        {
            var need = S.FoundNeeds(); if (need.Count == 0) return null;
            var row = El("needs", Text("단체 설립 조건", "k")); foreach (var (name, value, ok) in need) row.Add(Text($"{name} <color={(ok ? Ko.Good : Ko.Bad)}>{value}</color>", "n"));
            return row;
        }

        /// <summary>맡은 임무나 가던 길로 바로 데려가는 단추</summary>
        Button Jump(string duty)
        {
            if (G.Ap < 1 && !S.Busy) return null;
            if (!S.InJail && G.Destination != "" && G.Destination != G.Location) return !S.CanGo(G.Destination) && !S.Busy ? null : Btn($"{Ko.Ro(G.Destination)} 계속 이동", () => Travel(G.Destination, G.DestinationSpot), "btn go sm", S.CanGo(G.Destination));
            var st = S.OpNext(); var to = st != null ? (st.Location, st.Spot) : duty != null ? S.DutyPlace(duty) : ((string, string)?)null; if (to == null) return null;
            var (l, sp) = to.Value;
            if (l != G.Location) return !S.CanGo(l) && !S.Busy ? null : Btn($"{Ko.Ro(l)} 이동", () => Travel(l, sp), "btn go sm", G.Ap > 0 && !S.Busy);
            return (!onMap && S.Selected == l && spot == sp) || (GameSession.Ministries.Contains(sp) && !S.SpotOpen(sp, l)) || (duty != null && !GameSession.Ministries.Any(m => S.OpenMenu(m, l).Any(g => g.keys.Any(S.Assigned))) && !(duty == "dip" && S.OpenPartners(l).Count > 0)) ? null : Btn("바로가기", () => { S.Selected = l; Open(false, sp); }, "btn go sm");
        }

        void Travel(string to, string sp = "")
        {
            async System.Threading.Tasks.Task Go() { if (await S.Travel(to, sp)) { onMap = false; spot = sp ?? ""; tab = ""; Render(); } }
            Run(Go());
        }

        /// <summary>배경 그림을 아주 천천히 다가갔다 물러나게 한다.</summary>
        static VisualElement Alive(VisualElement e)
        {
            void Move() { float t = Time.unscaledTime, k = 1.035f + Mathf.Sin(t * .07f) * .03f; e.style.scale = new Vector2(k, k); e.style.translate = new Translate(Mathf.Sin(t * .05f) * 9, Mathf.Cos(t * .043f) * 5); }
            Move(); e.schedule.Execute(Move).Every(33); return e;
        }
        bool G_Winter(string l) => S.Season == "winter" && S.Pl(l).Latitude > 36;
        // ── 고을 ──
        void City()
        {
            var L = S.Selected; bool at = L == G.Location; city.Clear();
            city.style.overflow = Overflow.Hidden;
            var scene = S.SceneOf(L); city.Add(Alive(Image(GameAssets.Scene(scene), "fill cover"))); city.Add(new Motes(scene.StartsWith("burn") || scene == "townfire" ? "ember" : scene == "villagesnow" || G_Winter(L) ? "snow" : "dust")); city.Add(Image(GameAssets.Texture("UI/vignette"), "fill shade"));
            if (!GameSession.SpotKeys.Contains(spot) || (spot == "post" ? S.Roads(L).Count == 0 : spot != "home" && !S.SpotOpen(spot, L))) spot = "";
            void Go(string k) { spot = spot == k ? "" : k; Render(); }

            var plate = El("plate frame", El("row", Flag(S.FlagAt(L), "big"), El("", Text(L, "nm"), Text(S.SideName(L), "muted"))));
            plate.Add(Scroll("", S.InOp ? OpList() : null, Fold("고을 형편", b => PlaceInfo(b, L), "place")));
            var left = El("lefts"); left.pickingMode = PickingMode.Ignore; left.Add(plate); city.Add(left); // 판이 길어지면 아래 단추를 덮지 않고 안에서 굴린다
            left.Add(El("sites frame", Text("사람과 길", "muted small"), Site("home", S.Folk(L).Count > 0 ? $"{S.Folk(L).Count}명이 머문다" : "머무는 사람이 없다"), S.Roads(L).Count == 0 ? null : Site("post", $"갈 수 있는 고을 {S.Roads(L).Count}곳")));
            VisualElement Site(string k, string sub) => Btn2(GameSession.Spots[k].name, sub, () => Go(k), "btn line " + k + (spot == k ? " on" : ""), true, "select");
            left.Add(Btn("지도 보기", () => Open(true, spot), "btn viewbtn"));

            var row = El("spots"); row.pickingMode = PickingMode.Ignore;
            var open = GameSession.Ministries.Where(k => S.SpotOpen(k, L)).ToList();
            foreach (var k in open) row.Add(Tile("btn dep-" + k + (spot == k ? " on" : ""), () => Go(k), "select", Image(GameAssets.Desk(k), "ico"), El("col", Text(GameSession.Spots[k].name, "t"), Text(S.SpotBrief(k), "s"))));
            // 고를 것이 없는 부서는 숨기고, 하나도 없으면 까닭을 한 줄로 적는다
            if (open.Count == 0) row.Add(Text(S.Bound != "" ? $"{S.Bound}. 지금 할 수 있는 일이 없다." : !at ? $"당신은 {G.Location}에 있다. 이곳에 와야 일을 할 수 있다." : G.Ap < 1 ? "행동력을 다 썼다. 턴을 마치면 다시 찬다." : "지금 이 고을에서 할 수 있는 일이 없다.", "tip frame idle"));
            city.Add(row);
            if (spot == "") { menuKey = ""; return; }

            var body = Scroll("body"); body.Add(Text(S.SpotDesc(spot), "tip"));
            city.Add(El("menu frame dep-" + spot, El("ph-head", El("row", GameSession.Ministries.Contains(spot) ? Image(GameAssets.Desk(spot), "ico") : null, Text(GameSession.Spots[spot].name)), Btn("닫기", () => { spot = ""; Render(); }, "btn sm")), body));
            Keep(ref menuScroll, ref menuKey, body, L + spot);
            if (spot == "home")
            {
                var folk = S.Folk(L); // 사람은 숙소에서만 보인다
                if (folk.Count == 0) body.Add(Text("만날 사람이 없다. 내무의 동지 찾기나 군무의 탐문으로 숨은 인물을 찾는다.", "tip"));
                foreach (var i in folk) body.Add(PersonRow(i, S.Man(i).Faction != "" ? S.Fac(S.Man(i).Faction).Short : "무소속"));
            }
            else if (spot == "post")
                foreach (var to in S.Roads(L))
                    body.Add(Command(to, S.Fare(L, to), "", "", S.SideName(to) + (G.Hunters.Contains(to) ? $", <color={Ko.Bad}>토벌대가 있다</color>" : ""), () => Travel(to)));
            else Commands(body, L);
        }

        /// <summary>부서의 메뉴. 지금 고를 수 있는 것만 보인다. 고를 것이 여럿인 갈래는 창을 띄워 그 안에서 고른다.</summary>
        void Commands(VisualElement body, string L)
        {
            var menu = S.OpenMenu(spot, L); if (S.Bound != "") { Bound(body, L, menu); return; }
            // 단체에 몸담은 사람에게는 단체의 일과 개인의 일을 나누어 보인다. 단체의 대표에게는 모두 제 일이다.
            bool split = S.HasFaction && !S.Lord; VisualElement team = El(""), own = El("");
            void Door(VisualElement to, string name, string sub, string more, bool duty, Action open) => to.Add(El("cmd", Tile("btn line", open, "click", El("col", Text(name + (duty ? $"  <size=15><color={Ko.Gold}>맡은 임무</color></size>" : ""), "t"), Text(sub, "s"), more != "" ? Text(more, "s") : null), Text("열기", "muted small"))));

            if (spot == "money" && S.ShopOpen(L)) Door(team, "사업", G.Businesses.Count > 0 ? $"운영하는 곳 {G.Businesses.Count}, 턴마다 {Ko.Signed(S.BusinessTotal())}" : "아직 운영하는 곳이 없다", "", false, () => Run(ShopList(L)));
            var P = spot == "foreign" ? S.OpenPartners(L) : new List<string>();
            if (P.Count > 0) Door(team, "다른 단체와 이웃 세력", string.Join(", ", new[] { ("독립군 단체", P.Count(f => S.Fac(f).Side == "K")), ("중국 세력", P.Count(f => S.Fac(f).Side != "K" && !S.Russian(f))), ("러시아 세력", P.Count(S.Russian)) }.Where(x => x.Item2 > 0).Select(x => $"{x.Item1} {x.Item2}곳")), $"협력하는 곳 {S.Partners().Count(S.Allied)}/{S.Partners().Count}", S.Assigned("dip"), () => Run(PartnerList()));
            foreach (var (head, keys) in menu)
            {
                var to = split && !keys.Any(GameSession.IsGroupWork) ? own : team;
                if (keys.Count == 1 && keys[0] != "quit" && keys[0] != "squad") { var on = new List<VisualElement>(); Cards(keys, L, on, on, a => a); foreach (var e in on) to.Add(e); continue; }
                var more = head == "연합국" ? string.Join(", ", app.Data.Finale.Allies.Select(c => $"{c.Value.Name} {S.SupportText(c.Key)}")) : "";
                Door(to, head, string.Join(", ", keys.Select(S.CommandTitle)), more, keys.Any(S.Assigned), () => Run(CardList(head, keys, L)));
            }
            if (split && team.childCount > 0) body.Add(Text("단체의 일", "side-h team"));
            body.Add(team);
            if (own.childCount > 0) { body.Add(Text("개인의 일", "side-h")); body.Add(own); }
            if (S.DutyLack(spot, L) is var lack && lack != "") body.Add(Text(lack, "tip")); // 맡은 임무가 숨었을 때만 까닭을 글로 적는다
            var far = S.Elsewhere(spot, L); // 장소 때문에 숨은 일은 어디로 가면 되는지 글로 알린다
            if (far.Count > 0) { var box = El("teamwork", Text("다른 고을에서 할 수 있는 일", "side-h")); foreach (var g in far.GroupBy(x => x.near)) box.Add(Ledger(g.Key, string.Join(", ", g.Select(x => x.name)))); body.Add(box); }
            if (!S.HasFaction) GroupOnly(body);
        }

        /// <summary>특수작전 중이거나 갇혔을 때. 할 일이 몇 없으므로 창을 띄우지 않고 늘어놓는다.</summary>
        void Bound(VisualElement body, string L, List<(string head, List<string> keys)> menu)
        {
            foreach (var (head, keys) in menu)
            {
                var on = new List<VisualElement>(); Cards(keys, L, on, on, a => a);
                body.Add(Text(head, "h3 group")); foreach (var e in on) body.Add(e);
            }
        }

        /// <summary>명령마다 단추를 만들어 단체의 일과 개인의 일로 가른다.</summary>
        /// <param name="via">눌렀을 때 할 일을 감싼다. 창 안에서는 창을 먼저 닫는다.</param>
        void Cards(IEnumerable<string> keys, string L, List<VisualElement> on, List<VisualElement> mine, Func<Action, Action> via)
        {
            bool at = L == G.Location;
            foreach (var k in keys)
            {
                if (S.IsAction(k))
                {
                    var a = S.Actions[k];
                    (GameSession.IsGroupWork(k) ? on : mine).Add(Command(a.Title?.Invoke() ?? a.Name, a.Ap, a.About?.Invoke() ?? a.Info, at ? S.ActDeal(a) : "", at ? a.Detail() : "", via(() => DoAction(k, L))));
                    continue;
                }
                var t = app.Data.Tasks[k]; var pn = S.Plan(k, new[] { GameSession.G_Hero }, L, t.NeedsRich != 0 ? S.RichAt(L).FirstOrDefault() ?? "" : "", t.NeedsStake != 0 ? 30 : 0);
                string line = $"{GameSession.Span(pn.Days)}. 성공 {pn.Chance}%" + (pn.Risk > 14 ? $", <color={Ko.Bad}>위험 {pn.Risk}%</color>" : "") + (S.Now(pn.Effects) is var now && now != "" ? ". " + now : "");
                on.Add(Command(t.Name, S.ApOf(k), t.Desc, S.TaskDeal(k, pn, S.CostOf(k, L), true), line, via(() => Run(S.DoSelf(k)))));
            }
        }

        /// <summary>한 갈래의 명령을 늘어놓은 창. 고르면 창을 닫고 그 일을 한다.</summary>
        async System.Threading.Tasks.Task CardList(string head, List<string> keys, string L)
        {
            if (app.Dialogs.IsOpen || S.Locked) return;
            Action next = null; Action Via(Action a) => () => { next = a; app.Dialogs.Close(0); };
            var on = new List<VisualElement>(); var mine = S.HasFaction && !S.Lord ? new List<VisualElement>() : on; Cards(keys, L, on, mine, Via);
            var box = El(""); void Put(string title, List<VisualElement> z) { if (z.Count == 0) return; if (title != "") box.Add(Text(title, "h3 group")); var g = El("sides cards"); foreach (var e in z) g.Add(e); box.Add(g); }
            if (mine == on) Put("", on); else { Put("단체의 일", on); Put("개인의 일", mine); }
            await app.Dialogs.Show(head, $"{L}, {GameSession.Spots[spot].name}", null, new[] { box }, new List<Choice> { Choice.Close("닫는다") }, "mid dep-" + spot); next?.Invoke();
        }

        /// <summary>개인으로 활동하는 동안에는 할 수 없는 단체의 일. 단추가 아니라 이름만 적는다.</summary>
        void GroupOnly(VisualElement body)
        {
            var box = El("teamwork", Text("단체에 속해야 할 수 있는 일", "side-h team"));
            foreach (var g in GameSession.GroupWork[spot].GroupBy(k => GameSession.CommandRank[k]).OrderBy(g => g.Key)) box.Add(Ledger($"{S.Posts[g.Key].Name}부터", string.Join(", ", g.Select(S.CommandName))));
            box.Add(Text("독립군 단체의 대표가 머무는 고을에 가서 내무의 단체 가입을 고르면 단체에 들어간다.", "tip")); body.Add(box);
        }

        VisualElement Command(string name, int ap, string info, string gain, string detail, Action act)
        {
            VisualElement T(string t, string c) => string.IsNullOrEmpty(t) ? null : Text(t, c);
            var b = Tile("btn line", act, "click", El("col", El("row", Text(name, "t"), ap > 0 ? El("apcost", Text("행동력", "dh"), Gems(Mathf.Min(ap, 3))) : null), T(info, "s"), T(detail, "s"), Caption(gain)));
            b.SetEnabled(!S.Busy);
            return El("cmd", b);
        }

        void DoAction(string k, string L)
        {
            if (k == "orders") OpenDispatch(L);
            else if (k == "chief") Run(Forms.ChooseChief(app, L, Done));
            else Run(S.Act(k));
        }

        /// <summary>특수작전의 절차표. 다음에 할 일은 금빛으로 보인다.</summary>
        VisualElement OpList()
        {
            var e = El("oplist", Text("거사 절차", "muted small")); var next = S.OpNext();
            foreach (var s in S.OpSteps()) e.Add(El("opstep" + (s.Done ? " done" : s.Name == next.Name ? " now" : ""), Text(s.Name, "grow"), Text(s.Done ? "마침" : s.Need > 1 ? $"{s.Got}/{s.Need}" : "아직")));
            return e;
        }

        void PlaceInfo(VisualElement b, string l)
        {
            PlaceFacts(b, l); b.Add(Text(S.FeatureText(l), "small"));
            b.style.width = 330;
        }

        /// <summary>그 고을의 주인과 머무는 단체, 지키는 병력, 업종</summary>
        void PlaceFacts(VisualElement b, string l)
        {
            if (G.StoreAt(l) is var mind && (mind.Intel > 0 || mind.Pupils > 0)) b.Add(Ledger("정보와 제자", $"정보 {GameSession.Of("intel", mind.Intel)}, 제자 {GameSession.Of("pupil", mind.Pupils)}"));
            b.Add(Ledger("다스리는 곳", S.LandName(l))); foreach (var f in S.OrgsAt(l)) b.Add(Ledger("머무는 단체", S.Fac(f).Short + (S.Rel(f).HasValue ? $", 관계 {GameSession.Of("rel", S.Rel(f).Value)}" : "")));
            var c = S.Own(l); if (S.SideOf(l) == "C" && S.Rel(c).HasValue) b.Add(Ledger("이곳 세력과의 관계", GameSession.Of("rel", S.Rel(c).Value)));
            if (S.MineAt(l) || S.Freed(l)) { b.Add(Ledger("창고", StoreText(l))); b.Add(Ledger("지키는 힘", $"{S.GuardAt(l) * 10}명 몫")); } else if (S.GuardAt(l) > 0) b.Add(Ledger(S.OrgsAt(l).Count > 0 ? "단체 경비" : "수비", $"{S.GuardAt(l) * 10}명")); if (S.Held(l)) { b.Add(Ledger("고을 기반", GameSession.Of("base", G.Base[l]))); b.Add(Ledger("고을 책임자", S.PlaceHead(l))); }
            var shop = S.BusinessAt(l); b.Add(Ledger("동포 지지", GameSession.Of("favor", S.FavorOf(l)))); b.Add(Ledger("할 수 있는 사업", app.Data.Economy.Business[S.Pl(l).Trade].Name + (shop != null ? $" {GameSession.Of("shop", shop.Level)}단계 운영 중" : "")));
        }

        void OpenPerson(string i) { if (!S.Busy && !app.Dialogs.IsOpen) Run(PersonDialog.Run(app, i, Done)); }
        void OpenDispatch(string loc) { if (!S.Locked && !app.Dialogs.IsOpen) Run(DispatchDialog.Run(app, loc, Done)); }

        VisualElement PersonRow(string i, string sub) => Tile("btn line person", () => OpenPerson(i), "select", Face(i),
            El("col", Text(S.Name(i), "t"), Text(sub, "s")), El("", Text(S.TrustName(i), "muted small"), Text(Of("trust", S.Man(i).Trust), "n" + (S.Man(i).Trust >= 70 ? " good" : ""))));

        /// <summary>같은 판을 다시 그릴 때는 읽던 자리를 지킨다.</summary>
        static void Keep(ref ScrollView old, ref string key, ScrollView now, string newKey)
        {
            if (old != null && key == newKey) { var o = old.scrollOffset; now.RegisterCallbackOnce<GeometryChangedEvent>(_ => now.schedule.Execute(() => now.scrollOffset = o)); }
            old = now; key = newKey;
        }
    }
}
