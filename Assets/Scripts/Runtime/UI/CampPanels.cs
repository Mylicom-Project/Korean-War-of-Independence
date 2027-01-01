using System;
using System.Collections.Generic;
using System.Linq;
using IndependenceWar.Core;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>위 단추로 펼치는 정보판: 정세, 인물, 세력, 기록</summary>
    public sealed partial class CampView
    {
        VisualElement panel;
        bool compare, onlyIdle; int sortBy = -1;

        IEnumerable<(string key, string name)> Tabs()
        {
            yield return ("goal", "정세"); yield return ("ppl", "인물");
            yield return ("fac", "세력"); yield return ("log", "기록");
        }

        void Panel()
        {
            panel?.RemoveFromHierarchy(); panel = null;
            var t = Tabs().FirstOrDefault(z => z.key == tab); if (t.key == null) { tab = ""; panelKey = ""; return; }
            var b = Scroll("body"); panel = El("panel frame", El("ph-head", Text(t.name), Btn("닫기", () => { tab = ""; Render(); }, "btn sm")), b);
            switch (tab) { case "goal": Goal(b); break; case "ppl": People(b); break; case "fac": Factions(b); break; default: Log(b); break; }
            stage.Add(panel); Keep(ref panelScroll, ref panelKey, b, tab);
        }

        /// <summary>창고 하나의 형편</summary>
        string StoreText(string key)
        {
            var z = G.StoreAt(key); return $"군자금 {z.Funds}{(S.Lord ? $" (턴마다 {Ko.Signed(S.NetOf(key))})" : "")}, 병력 {z.Members * 10}명\n<size=15><color={Ko.Muted}>사기 {GameSession.Of("morale", z.Morale)}, 무장 {GameSession.Of("arms", z.Arms)}, 훈련도 {GameSession.Of("drill", z.Drill)}"
                + (z.Horses > 0 ? $", 군마 {z.Horses * 10}필" : "") + (z.Mg > 0 ? $", 기관총 {z.Mg}정" : "") + "</color></size>";
        }

        void Goal(VisualElement b)
        {
            // 앞날의 사건은 알리지 않는다. 싸움이 코앞일 때만 소문이 돈다
            if (S.WarNear) b.Add(El("ord", El("grow", Text("들려오는 소문", "muted small"), Text("일본군이 움직인다", "strong").Also(e => e.style.fontSize = 24), Text(S.Lord ? "큰 싸움이 벌어질 듯하다. 참가할지는 그때 정한다." : S.HasFaction ? "큰 싸움이 벌어질 듯하다. 나설지는 단체의 지도부가 정한다." : "큰 싸움이 벌어질 듯하다. 함께할지는 그때 정한다.", "small"))));
            b.Add(Text("우리가 걷는 길", "h3"));
            foreach (var p in S.Paths())
            {
                b.Add(Text(p.Name + (p.Ready ? $"  <size=15><color={Ko.Good}>이루었다</color></size>" : $"  <size=15><color={Ko.Muted}>{(p.Closed != "" ? p.Closed : p.Who)}</color></size>"), "strong"));
                if (p.Closed == "") foreach (var (n, v, g, t) in p.Steps) b.Add(El("goal", Text(n, "k"), Gauge(100f * v / g, v >= g ? "green" : ""), Text(t, "n" + (v >= g ? " good" : ""))));
                b.Add(Text(p.Hint, "tip"));
            }
            b.Add(Text(S.Lord ? "우리의 발자취" : "이루고 싶은 것", "h3"));
            foreach (var (n, v, g) in S.Goals()) b.Add(El("goal", Text(n, "k"), Gauge(100f * v / g, v >= g ? "green" : ""), Text($"{v}/{g}", "n" + (v >= g ? " good" : ""))));
            if (G.Policy != null) b.Add(Ledger("지금의 방침", $"{GameSession.PolicyWords[G.Policy.Category].name}  {Ko.Up(app.Data.Work.Categories[G.Policy.Category] + " 임무 +10%")}"));
            b.Add(Fold("살림 자세히", x =>
            {
                if (S.HasFaction)
                {
                    foreach (var k in S.StoreKeys()) x.Add(Ledger(GameSession.StoreName(k), StoreText(k)));
                    if (S.StoreKeys().Count > 1 || G.Convoys.Count > 0) x.Add(Ledger("모두 더하면", $"군자금 {S.AllFunds}, 병력 {S.Troops * 10}명"));
                    foreach (var c in G.Convoys) x.Add(Ledger("수송 중", $"{c.From}에서 {Ko.Ro(c.To)}, {c.Left}턴 남음. 군자금 {c.Load.Funds}, 대원 {c.Load.Members * 10}명"));
                }
                if (G.Pupils > 0) x.Add(Ledger($"{G.Location} 제자", $"{GameSession.Of("pupil", G.Pupils)}. 동지를 찾고 맞는 성공률 +{S.PupilHelp}%")); foreach (var c in app.Data.Finale.Allies.Where(c => S.PatronsOf(c.Key) > 0)) x.Add(Ledger($"{c.Value.Name} 유력자", $"{GameSession.Of("patron", S.PatronsOf(c.Key))}명. 얻는 지지 +{S.PatronsOf(c.Key) * 15}%"));
                x.Add(Ledger("명성", G.Rep + (S.FameLevel > 0 ? $", {GameSession.Of("fame", S.FameLevel)}단계" : ""))); foreach (var z in G.Stores.Where(z => z.Value.Intel > 0)) x.Add(Ledger($"{z.Key} 정보", GameSession.Of("intel", z.Value.Intel))); x.Add(Ledger("경계도", $"{GameSession.Of("heat", G.Heat)}, {S.ChaseAt}부터 추격{(S.Covered ? ". 자취를 감추었다" : "")}")); if (S.FameLevel > 0 && S.Bound == "") x.Add(Ledger("밀정이 알아볼 위험", $"턴마다 {S.SpyChance()}%"));
            }));
            if (S.Lord) return;
            b.Add(Fold(S.HasFaction ? "신분과 권한" : "단체에 들어가면 열리는 일", x =>
            {
                for (int i = 0; i < S.Posts.Length; i++)
                {
                    int n = i; var p = S.Posts[i]; var opens = GameSession.CommandRank.Where(k => k.Value == n).Select(k => S.CommandName(k.Key)).ToList(); bool now = S.HasFaction && i == S.Me.Rank;
                    x.Add(Ledger(now ? $"<color={Ko.Gold}><b>{p.Name}</b></color>" : p.Name, $"<size=15><color={Ko.Muted}>공적 {p.Merit}</color></size>\n{(opens.Count > 0 ? string.Join(", ", opens) : p.Desc)}"));
                }
            }));
        }

        void People(VisualElement b)
        {
            bool L = S.Lord; var mine = S.Mine().Where(i => !onlyIdle || S.Idle(i)).ToList();
            mine = (compare && sortBy >= 0 && sortBy < 5 ? mine.OrderByDescending(i => S.Man(i).Stats[sortBy]) : L && !compare ? mine.OrderByDescending(S.Idle) : mine.OrderByDescending(i => S.Man(i).Trust)).ToList();
            if (mine.Count == 0 && !onlyIdle) b.Add(Text("함께하는 동지가 아직 없다.", "tip"));
            else
            {
                b.Add(El("row", Text($"{(L ? "동지" : "동료")} {mine.Count}명", "h3 grow"), L || S.May("orders") ? Btn(onlyIdle ? "모두 보기" : "대기만", () => { onlyIdle = !onlyIdle; Render(); }, "btn sm") : null, Btn(compare ? "간단히" : "능력 견주기", () => { compare = !compare; Render(); }, "btn sm")));
                if (compare)
                {
                    var h = El("row"); h.Add(Text("이름", "muted grow"));
                    for (int i = 0; i < 6; i++) { int n = i; h.Add(Btn(i < 5 ? app.Data.Rules.Stats[i] : L ? "신뢰" : "친밀", () => { sortBy = n; Render(); }, "btn sm cell" + (i == 5 ? " last" : "") + (sortBy == i ? " on" : ""))); }
                    b.Add(h);
                    foreach (var i in mine)
                    {
                        var kids = new List<VisualElement> { Text(S.Name(i), "t grow") };
                        foreach (var v in S.Man(i).Stats) kids.Add(Text(Of("stat", v), "cell" + (v >= 80 ? " good" : v < 40 ? " muted" : "")));
                        kids.Add(Text(Of("trust", S.Man(i).Trust), "cell last")); b.Add(Tile("btn line table", () => OpenPerson(i), "select", kids.ToArray()));
                    }
                }
                else foreach (var i in mine) b.Add(PersonRow(i, S.Doing(i) + (L && S.CanRank(i) ? $", <color={Ko.Good}>진급할 수 있음</color>" : "")));
            }
            var found = G.Men.Where(m => m.Value.Status == Status.Found).Select(m => m.Key).ToList();
            b.Add(Fold($"무소속 인물 {found.Count}명", x => { if (found.Count == 0) x.Add(Text("내무의 동지 찾기나 군무의 탐문으로 숨은 인물을 찾는다.", "tip")); foreach (var i in found) x.Add(PersonRow(i, S.Man(i).Location)); }, "found"));
            var known = G.Men.Where(m => m.Value.Status == Status.Npc && (m.Value.Trust > 34 || m.Value.Location == G.Location)).OrderByDescending(m => m.Value.Trust).Select(m => m.Key).ToList();
            if (known.Count > 0) b.Add(Fold($"다른 단체의 지인 {known.Count}명", x => { foreach (var i in known.Take(14)) x.Add(PersonRow(i, $"{S.Fac(S.Man(i).Faction).Short}, {S.Man(i).Location}")); }, "known"));
        }

        /// <summary>교섭할 수 있는 모든 상대를 늘어놓은 창. 고르면 그 상대와 할 일을 고르고, 그만두면 목록으로 돌아온다.</summary>
        async System.Threading.Tasks.Task PartnerList()
        {
            while (!app.Dialogs.IsOpen && !S.Locked)
            {
                string who = ""; var L = S.OpenPartners(G.Location); var box = El(""); if (L.Count == 0) return;
                void Side(string head, IEnumerable<string> fs)
                {
                    if (!fs.Any()) return; box.Add(Text(head, "h3 group")); var grid = El("sides partners"); box.Add(grid);
                    foreach (var f in fs)
                    {
                        var seat = S.MeetAt(f); int rel = S.Rel(f) ?? 0;
                        var e = Tile("btn line", () => { who = f; app.Dialogs.Close(0); }, "click", Flag(f), El("col", Text(S.Fac(f).Short, "t"), Text(S.With(f) ? $"<color={Ko.Gold}>이곳에 있다</color>" : $"{seat}, 거리 {S.Hops(G.Location, seat)}", "s"), Text($"관계 <b>{(rel >= 50 ? $"<color={Ko.Good}>{rel}</color>" : rel.ToString())}</b>/{GameSession.Top("rel")}, {S.Stance(f)}", "s")));
                        grid.Add(e);
                    }
                }
                Side("독립군 단체", L.Where(f => S.Fac(f).Side == "K")); Side("중국 세력", L.Where(f => S.Fac(f).Side != "K" && !S.Russian(f))); Side("러시아 세력", L.Where(S.Russian));
                await app.Dialogs.Show("다른 단체와 이웃 세력", $"{G.Location}, 외무", null, new[] { box }, new List<Choice> { Choice.Close("닫는다") }, "mid dep-foreign");
                if (who == "") return;
                if (await S.Parley(who) != "") return;
            }
        }

        /// <summary>사업 창. 열거나 키우거나 책임자를 바꾼 뒤에는 목록으로 돌아온다.</summary>
        async System.Threading.Tasks.Task ShopList(string at)
        {
            while (!app.Dialogs.IsOpen && !S.Locked)
            {
                Func<System.Threading.Tasks.Task> next = null; var box = El(""); Business(box, at, a => { next = a; app.Dialogs.Close(0); }); Earnings(box);
                await app.Dialogs.Show("사업", $"{at}, 재무", null, new[] { box }, new List<Choice> { Choice.Close("닫는다") }, "mid dep-money");
                if (next == null) return; await next(); Done(); // 열거나 키운 뒤에는 목록으로 돌아온다
            }
        }

        void Business(VisualElement b, string at, Action<Func<System.Threading.Tasks.Task>> pick)
        {
            b.Add(Ledger(S.Lord ? "군자금" : "단체 군자금", $"{at} {S.FundsAt(at)}")); b.Add(Text("사업은 그 고을의 창고에서 돈을 쓰고, 번 돈도 그곳에 쌓인다. 세력권 밖의 사업은 가장 가까운 세력권 고을의 창고를 쓴다.", "tip"));
            b.Add(Text($"운영하는 사업  <size=15><color={Ko.Muted}>턴마다 {Ko.Signed(S.BusinessTotal())}</color></size>", "h3 group"));
            string purse = S.Lord ? "군자금" : "단체 군자금", trade = S.Pl(at).Trade;
            if (S.CanOpenShop(at))
            {
                var kind = app.Data.Economy.Business[trade]; int price = S.BusinessCost(trade);
                b.Add(Command($"{at}에 {kind.Name} 열기", 0, kind.Desc, Ko.Up($"턴마다 수입 {kind.Income}") + Ko.Dn($"{purse} -{price}"), $"수색 위험 {(kind.Risk < 3 ? "낮음" : "보통")}", () => pick(() => { S.OpenBusiness(at); return System.Threading.Tasks.Task.CompletedTask; })));
            }
            foreach (var z in G.Businesses.OrderByDescending(z => z.Location == at))
            {
                var d = app.Data.Economy.Business[z.Kind]; int cost = S.BusinessCost(z.Kind, z.Level);
                bool staff = z.Manager != "" || S.Heads().Count > 0; var who = !staff ? El("ph") : Tile("pick", () => pick(() => Forms.ChooseManager(app, z, () => { })), "select", z.Manager != "" ? Face(z.Manager) : El("ph")); who.tooltip = staff ? "책임자 바꾸기" : "";
                b.Add(El("row shop", who, El("grow", Text($"{z.Location} {d.Name} {GameSession.Of("shop", z.Level)}단계", "strong"), Text(z.Age == 0 && z.Shut > 0 ? "다음 턴에 문을 연다" : z.Shut > 0 ? $"수색으로 {z.Shut}턴 휴업" : $"수입 {S.BusinessIncome(z, true)}, 수색 위험 {S.BusinessRisk(z)}%", "small"), z.Manager == "" ? Text(staff ? "책임자가 없다. 왼쪽 칸을 눌러 앉힌다" : "책임자가 없다", "small warn") : null),
                    z.Level >= GameSession.ShopTop || z.Age == 0 || S.FundsAt(z.Location) < cost ? null : Btn($"키우기 -{cost}", () => pick(() => { S.GrowBusiness(z.Id); return System.Threading.Tasks.Task.CompletedTask; }), "btn sm", !S.Locked)));
            }
        }

        void Earnings(VisualElement b)
        {
            var earn = G.Earned.Where(e => e.Value > 0).OrderByDescending(e => e.Value).ToList();
            if (earn.Count > 0) b.Add(Fold("지금까지 번 돈", x => { foreach (var e in earn) x.Add(Ledger(e.Key == "biz" ? "사업 수입" : e.Key == "etc" ? "그 밖" : app.Data.Tasks[e.Key].Name, e.Value.ToString())); }, "earned"));
        }

        void Factions(VisualElement b)
        {
            void One(string f)
            {
                var z = S.Fac(f); var c = S.Cities(f); bool with = f != "me" && S.Merged(f), gone = with || (f != "me" && S.Root(f) != f), us = f == G.FactionId; var rel = S.Rel(f);
                var state = with ? "우리와 통합" : gone ? $"{S.Fac(S.Root(f)).Short}에 들어감" : us ? (S.Lord ? "우리 단체" : $"우리 단체, 대표는 {S.SeatOf(f)}에 있음") + (S.Lands().Count > 0 ? $", 세력권 {S.Lands().Count}곳" : S.Lord ? ", 세력권 없음" : "") : (S.Allied(f) ? "협력 중, " : "") + (c.Count > 2 ? $"다스리는 고을 {c.Count}곳" : z.Side == "K" ? $"대표는 {c.FirstOrDefault()}에 있음" : string.Join("·", c));
                b.Add(El("row", Flag(f, "big"), El("grow", Text(z.Name, "strong"), Text(state, "muted small")), us || gone || z.Side == "J" || !rel.HasValue ? null : Text($"<size=15><color={Ko.Muted}>관계</color></size> {Of("rel", rel ?? 0)}", rel >= 50 ? "good strong" : "strong")).Also(e => e.style.marginTop = 10));
                b.Add(Fold("자세히", x =>
                {
                    x.Add(El("row", Face(z.Leader), El("grow", Text($"{S.Name(z.Leader)} {z.Title}", "strong"), Text($"“{S.FactionSay(f)}”", "small")).Also(e => e.style.marginLeft = 12)));
                    x.Add(Ledger("병력", $"{S.TroopsOf(f) * 10}명")); if (c.Count > 0) x.Add(Ledger(us && S.Lord ? "세력권" : z.Side == "K" ? "대표가 있는 곳" : "다스리는 고을", string.Join("·", c)));
                    if (us && S.Lands().Count > 0) x.Add(Ledger("세력권", string.Join("·", S.Lands())));
                    if (z.Perk != "" && z.Side != "J") x.Add(Ledger("협력하면", Ko.Up(z.Perk)));
                }, "fac" + f));
            }
            b.Add(Text("독립군 단체", "h3")); if (G.FactionId == "me") One("me"); foreach (var f in app.Data.KoreanFactions) One(f);
            b.Add(Text("중국 세력", "h3")); foreach (var f in S.Chinese.Where(f => !S.Russian(f))) One(f); if (S.Chinese.Any(S.Russian)) { b.Add(Text("러시아 세력", "h3")); One("rus"); }
            b.Add(Text("일본군", "h3")); One("joseon"); One("gwandong"); One("pojo"); if (S.Cities("jina").Count > 0) One("jina");
            if (!S.HasFaction) return;
            var rich = app.Data.Economy.Rich.Where(r => S.RichState(r.Key) > 0).ToList();
            b.Add(Fold($"친일 부호 명부 {rich.Count}명", x =>
            {
                if (rich.Count == 0) x.Add(Text("정보 수집이나 탐문으로 찾아낸다.", "tip"));
                foreach (var kv in rich) { var r = kv.Value; x.Add(Ledger(r.Name, $"<size=15><color={Ko.Muted}>{r.Job}, {r.Location}</color></size>\n{r.Desc}\n{(S.RichState(kv.Key) == 2 ? Ko.Up("회수함") : $"재산 {r.Wealth}, 경비 {(r.Guard > 70 ? "삼엄" : r.Guard > 61 ? "보통" : "허술")}")}")); }
            }, "rich"));
        }

        void Log(VisualElement b)
        {
            foreach (var l in G.Log) b.Add(Ledger(l.Date, l.Tone == "good" ? $"<color={Ko.Good}>{l.Text}</color>" : l.Tone == "bad" ? $"<color={Ko.Bad}>{l.Text}</color>" : l.Tone == "event" ? $"<color={Ko.Gold}>{l.Text}</color>" : l.Text));
        }
    }
}
