using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>광복에 이르는 길 하나와 그 조건. Goal에 닿으면 이룬 것이다.</summary>
    public sealed class EndingPath
    {
        public string Key, Name, Hint;
        /// <summary>이 길을 걸을 수 있는 처지</summary>
        public string Who = "";
        /// <summary>지금 처지로는 갈 수 없는 까닭. 갈 수 있으면 빈 글자</summary>
        public string Closed = "";
        public List<(string name, int now, int goal, string text)> Steps = new List<(string, int, int, string)>();
        public bool Ready => Closed == "" && Steps.All(s => s.now >= s.goal);
    }

    /// <summary>
    /// 세 갈래 결말. 연합국의 승인(allies), 연합군의 경성 탈환(seoul), 옥중의 광복(prison).
    /// 어느 것도 이루지 못하고 1945년 8월 15일이 오면 none으로 끝난다. 조건의 수치는 endings.json에 있다.
    /// </summary>
    public sealed partial class GameSession
    {
        EndingsFile Finale => Data.Finale;

        // ── 연합국의 지지 ──
        public int SupportOf(string c) => G.Support.TryGetValue(c, out var v) ? v : Finale.Allies[c].Start;
        /// <summary>지금 정세에서 오를 수 있는 데까지. 태평양전쟁이 터져야 끝까지 열린다.</summary>
        public SupportCap Cap => Finale.SupportCaps.Last(c => c.From <= G.Turn);
        public bool Recognized => Finale.Allies.Keys.All(c => SupportOf(c) > Finale.SupportOver);

        void Support(string c, int v)
        {
            int now = SupportOf(c), top = Math.Max(now, Cap.Cap);
            G.Support[c] = Clamp(now + v, 0, top);
            if (now <= Finale.SupportOver && G.Support[c] > Finale.SupportOver) { Note($"<b>{Josa(Finale.Allies[c].Name, "이", "가")} 한국의 독립을 지지하기로 했다.</b>", "good"); View.Toast($"{Finale.Allies[c].Name}의 지지를 얻었다"); Fx("good"); }
        }

        // ── 독립군과 군벌의 연합 ──
        /// <summary>바다 건너 미주의 단체는 병력을 보낼 수 없어 셈하지 않는다.</summary>
        string[] Others => Data.KoreanFactions.Where(f => f != G.FactionId && !Data.Factions[f].Far).ToArray();
        static readonly string[] Manchu = { "bong", "gil" };
        bool Rooted(string f) => Own(HomeOf(f)) == f;
        /// <summary>경성 탈환에 함께할 중국 세력. 만주의 두 군벌이고, 근거지를 잃은 군벌의 자리는 국민당이 잇는다.</summary>
        string[] Warlords => Manchu.Select(f => Rooted(f) ? f : "gmd").Distinct().ToArray();
        string WarlordNames => string.Join(", ", Warlords.Select(f => Fac(f).Name));
        /// <summary>모든 독립군 단체와 함께할 중국 세력이 우리와 손을 잡았는가</summary>
        public bool United => HasFaction && Others.All(Allied) && Warlords.All(Allied);

        /// <summary>이곳에서 교섭할 세력. 머무는 단체와 고을을 다스리는 군벌 가운데 우리와 사이가 가장 먼 쪽이다.</summary>
        public string TalkTo(string loc) => OrgsAt(loc).Concat(SideOf(loc) == "C" ? new[] { Own(loc) } : new string[0]).OrderBy(f => Rel(f) ?? 100).FirstOrDefault() ?? "";
        /// <summary>이곳에서 더 가까워질 수 있는 모든 상대</summary>
        public List<string> TalksAt(string loc) => OrgsAt(loc).Concat(SideOf(loc) == "C" ? new[] { Own(loc) } : new string[0]).Where(f => Rel(f) < 100 && !SentTo("dip", f)).OrderBy(f => Rel(f)).ToList();
        /// <summary>이곳에서 통합을 제의할 독립군 단체. 없으면 빈 글자</summary>
        public string HostAt(string loc) => OrgsAt(loc).OrderByDescending(f => Rel(f) ?? 0).FirstOrDefault() ?? "";

        public List<EndingPath> Paths()
        {
            var a = new EndingPath { Key = "allies", Who = "단체 소속", Name = "연합국의 지지", Hint = $"세 나라의 지지도를 모두 {Finale.SupportOver}% 넘게 올려 우리 편으로 세운다. 지금 정세로는 {Cap.Cap}%까지 오른다." + (string.IsNullOrEmpty(Cap.Desc) ? "" : $" {Cap.Desc}.") + (HasFaction ? "" : " 교섭은 단체에 들어가 소대장이 되면 할 수 있다.") };
            foreach (var c in Finale.Allies) a.Steps.Add((c.Value.Name, SupportOf(c.Key), Finale.SupportOver + 1, SupportText(c.Key)));
            var b = new EndingPath { Key = "seoul", Who = "단체 소속", Name = $"{Finale.City} 탈환", Hint = $"{Finale.City}에서 일본군을 몰아낸다. 독립군 단체와 {Josa(WarlordNames, "이", "가")} 관계 50 이상으로 손잡을수록 함께 싸우는 부대가 늘고 일본군의 증원이 준다. 홀로 치면 이기기 어렵다.", Closed = HasFaction ? "" : "단체에 들어가거나 새로 세워야 한다" };
            int city = Freed(Finale.City) ? 1 : 0;
            b.Steps.Add(("손잡은 세력", Joined, JoinedTop, $"{Joined}/{JoinedTop}")); b.Steps.Add(($"{Finale.City} 탈환", city, 1, city > 0 ? "탈환" : "아직"));
            var p = new EndingPath { Key = "prison", Who = "개인 활동, 단체 소속", Name = "의거", Hint = "요인 암살이나 기관 폭파에 직접 나선다. 홀로 의거에 나서거나, 단체 대표의 허락을 받아 단체 특수작전에 착수한다. 정보, 자금, 무기를 갖추고 목표가 있는 고을에 숨어든다." + (G.Strikes.Count > 0 ? $" 지금까지 {G.Strikes.Count}번 성공하고 빠져나왔다." : ""), Closed = Lord ? "단체를 이끄는 동안에는 직접 나서지 않고, 내무에서 특수임무 명령을 내린다" : "" };
            p.Steps.Add(("거사 성공", Math.Min(1, G.Strikes.Count), 1, G.Captive ? "옥중" : InJail ? "실패해 갇힘" : InOp ? "작전 중" : G.Strikes.Count > 0 ? $"{G.Strikes.Count}번" : "아직"));
            return new List<EndingPath> { a, b, p };
        }

        // ── 끝맺음 ──
        /// <summary>무너진 부대를 추스르고, 결말에 닿았는지 본다. 이야기가 끝났으면 true</summary>
        async Task<bool> Settled()
        {
            Check(); if (G.Over) return true;
            if (G.Scattered)
            {
                G.Scattered = false; View.Music("sorrow"); View.Render();
                await Tell("흩어진 사람들", Today, "혼자서 다시 걷는다", "night", "조직은 여기서 멈춘다. 밤사이 하나둘 자리를 떴고, 아침에는 당신만 남았다.\n그러나 싸움은 끝나지 않았다. 무소속으로 돌아가 다시 길을 찾는다.", "", Block.Rich(Dn("단체를 잃음") + Up("단체 가입과 설립, 의거를 할 수 있음")));
                View.Music("camp");
            }
            if (G.Captive) { Busy = true; await Prison(); return true; }
            if (Freed(Finale.City)) { Busy = true; await Conclude("seoul"); return true; }
            return false;
        }

        /// <summary>붙잡힌 뒤의 세월. 남은 해를 옥중에서 보내고 해방을 맞는다.</summary>
        async Task Prison()
        {
            G.Tasks.Clear(); G.Hunters.Clear(); G.Duty = null; View.Music("sorrow");
            int start = G.Turn;
            foreach (var s in Finale.Prison)
            {
                if (s.Turn != 0 && s.Turn <= start) continue;
                if (s.Turn != 0) { G.Turn = s.Turn; View.Render(); if (!Quiet) await View.TurnCard(); }
                await RunEvent(new EventRequest { Title = s.Title, Art = s.Art, Text = s.Desc, Choices = s.Choices.Select(EventChoice.From).ToList() });
            }
            G.Turn = Data.Balance.Turns; View.Render(); await Conclude("prison");
        }

        async Task Conclude(string key)
        {
            G.Over = true; G.Ending = key; Busy = false; View.ClearSave(); View.Music("ending");
            var e = Finale.Endings[key]; var k = Grade(); var life = (ByLeader ? Data.Events.Endings : Data.Events.LifeEndings)[k];
            var all = Lord ? Mine().Concat(G.Fallen).Concat(G.Men.Where(m => m.Value.Status == Status.Gone).Select(m => m.Key)) : G.Men.Where(m => Around(m.Value)).OrderByDescending(m => m.Value.Trust).Take(10).Select(m => m.Key);
            string Fate(Person m) => m.Status == Status.Dead ? "순국" : m.Status == Status.Gone ? "행방불명" : m.Jail > 0 ? "옥중" : m.Sworn ? "맹세한 동지" : m.Trust >= 70 ? "끝까지 함께함" : "각자의 길로";
            var faces = all.Distinct().Take(24).Select(i => (i, $"<b>{Name(i)}</b>\n{Fate(Man(i))}", Man(i).Status == Status.Dead || Man(i).Status == Status.Gone)).ToList();
            await Tell(string.IsNullOrEmpty(e.Title) ? life.Title : e.Title, $"{(key == "seoul" ? Today : "1945년 8월 15일")}, 등급 {k}", "처음으로", e.Art,
                $"{e.Desc}\n{(key == "prison" ? "" : life.Desc + " ")}이름을 남긴 이들과 이름 없이 스러진 이들 모두에게 이 이야기를 바친다.", "end", new Block { Kind = Block.Type.Gallery, Faces = faces }, Block.Stats(TallyStats()));
            View.ToTitle();
        }
    }
}
