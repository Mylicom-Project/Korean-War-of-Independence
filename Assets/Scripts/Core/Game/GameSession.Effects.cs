using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>효과의 설명과 적용. 둘 다 같은 데이터에서 나오므로 글과 실제가 어긋나지 않는다.</summary>
    public sealed partial class GameSession
    {
        static readonly Dictionary<string, string> Labels = new Dictionary<string, string>
        {
            ["funds"] = "군자금", ["members"] = "대원", ["morale"] = "사기", ["rep"] = "명성", ["heat"] = "경계도", ["intel"] = "정보", ["arms"] = "무장", ["drill"] = "훈련도", ["horse"] = "군마", ["mg"] = "기관총",
            ["relAll"] = "모든 단체 관계", ["trustAll"] = "동지 신뢰", ["purse"] = "소지금", ["merit"] = "공적", ["tired"] = "부상", ["grow"] = "능력", ["supAll"] = "연합국 지지도", ["pupil"] = "제자",
        };
        static readonly HashSet<string> FactionOnly = new HashSet<string> { "members", "morale", "arms", "drill", "horse", "mg" };

        public string Label(string k) => k.StartsWith("rel:") ? $"{Fac(k.Substring(4)).Short} 관계" : k.StartsWith("sup:") ? $"{Finale.Allies[k.Substring(4)].Name} 지지도" : k == "trustAll" && !Lord ? "동료 친밀도" : Data.Groups.RelationNames.TryGetValue(k, out var n) ? n : Labels[k];
        /// <summary>대원 1은 열 명, 군마 1은 열 필이므로 화면에는 열을 곱해 보인다.</summary>
        public static int Shown(string k, int v) => k == "members" || k == "horse" ? v * 10 : v;

        bool Skipped(string k) => (!HasFaction && (FactionOnly.Contains(k) || k.StartsWith("rel"))) || (Lord && (k == "merit" || k == "purse"));

        /// <summary>공적은 단체가 매기는 것이다. 개인으로 활동할 때는 그만한 일이 이름으로 남는다.</summary>
        Effects Suited(Effects e)
        {
            int m = e.Get("merit"); if (HasFaction || m == 0) return e;
            var x = new Effects(e); x.Remove("merit"); if (m > 0) x.Plus("rep", Math.Max(1, Round(m / 5.0))); return x;
        }

        public string Describe(Effects e)
        {
            e = Suited(e);
            var sb = new StringBuilder();
            foreach (var kv in e)
            {
                string k = kv.Key; int v = Real(k, kv.Value);
                if (v == 0 || Skipped(k)) continue;
                bool good = k == "heat" || k == "tired" ? v < 0 : v > 0;
                var t = k == "tired" ? "다쳐서 행동력 -1" : k == "grow" ? "능력 하나 +1" : $"{(k == "funds" && !HasFaction ? "소지금" : Label(k))} {Signed(Shown(k, v))}";
                sb.Append(good ? Up(t) : Dn(t));
            }
            return sb.ToString();
        }

        /// <summary>실제로 더해지는 값. 무소속이 얻는 군자금은 일부만 제 몫이 되고, 여러 단체의 관계는 덜 움직인다.</summary>
        int Real(string k, int v) => k == "funds" && !HasFaction && v > 0 ? Round(v * .4) : k == "relAll" || Data.Groups.RelationGroups.ContainsKey(k) ? Round(v * .6) : v;

        public void Trust(string i, int v)
        {
            if (!G.Men.TryGetValue(i, out var m)) return;
            if (m.Status == Status.In || m.Status == Status.Npc || m.Status == Status.Found) m.Trust = Clamp(m.Trust + v, 0, Top("trust"));
        }

        public void Apply(Effects e, bool quiet = false)
        {
            foreach (var kv in Suited(e).ToList())
            {
                string k = kv.Key; int v = Real(k, kv.Value);
                if (v == 0 || Skipped(k)) continue;
                var key = k == "funds" && !HasFaction ? "purse" : k; bool plain = Counted.Contains(key); int was = plain ? Value(key) : 0;
                if (k.StartsWith("rel:")) RelUp(k.Substring(4), v);
                else if (k.StartsWith("sup:")) Support(k.Substring(4), v);
                else if (k == "supAll") { foreach (var c in Finale.Allies.Keys) Support(c, v); }
                else if (Data.Groups.RelationGroups.TryGetValue(k, out var group)) { foreach (var f in group) RelUp(f, v); }
                else if (k == "relAll") { foreach (var f in Data.KoreanFactions) RelUp(f, v); }
                else if (k == "trustAll")
                {
                    var who = Lord ? Mine() : G.Men.Where(m => (m.Value.Status == Status.In || m.Value.Status == Status.Npc) && m.Value.Location == G.Location).Select(m => m.Key).ToList();
                    foreach (var i in who) Trust(i, v);
                }
                else if (k == "merit") Me.Merit += v;
                else if (k == "grow") GrowStat(G_Hero, R.Int(5), v);
                else if (k == "tired") G.Tired = true;
                else if (k == "funds" && !HasFaction) G.Purse = Math.Max(0, G.Purse + v);
                else Add(k, v);
                if (!quiet && !Quiet && plain && InSight(key) && Value(key) != was) View.Pop(key, Value(key) - was);
            }
        }

        /// <summary>위쪽 막대에 보이는 창고의 값인가. 주인공이 없는 고을의 변화는 막대에 띄우지 않는다.</summary>
        bool InSight(string k) => k == "intel" || k == "pupil" ? Here_ == G.Location : !FactionOnly.Contains(k) && k != "funds" || StoreKey(Here_) == StoreKey(G.Location);

        void Add(string k, int v)
        {
            switch (k)
            {
                case "funds": G.Funds = Clamp(G.Funds + v, 0, 9999); break;
                case "members": G.Members = Clamp(G.Members + v, 0, 9999); break;
                case "morale": G.Morale = Clamp(G.Morale + v, 0, Top("morale")); break;
                case "rep": G.Rep = Clamp(G.Rep + v, 0, 9999); break;
                case "heat": G.Heat = Clamp(G.Heat + v, 0, Top("heat")); break;
                case "intel": G.Intel = Clamp(G.Intel + v, 0, Top("intel")); break;
                case "arms": G.Arms = Clamp(G.Arms + v, 0, Top("arms")); break;
                case "drill": G.Drill = Clamp(G.Drill + v, 0, Top("drill")); break;
                case "horse": G.Horses = Clamp(G.Horses + v, 0, 9999); break;
                case "mg": G.Mg = Clamp(G.Mg + v, 0, 9999); break;
                case "pupil": G.Pupils = Clamp(G.Pupils + v, 0, PupilTop); break;
                case "purse": G.Purse = Clamp(G.Purse + v, 0, 9999); break;
                default: throw new ArgumentException($"알 수 없는 효과: {k}");
            }
        }

        void GrowStat(string i, int n, int v = 1) => Man(i).Stats[n] = Clamp(Man(i).Stats[n] + v, 0, Top("stat"));

        void RelUp(string f, int v)
        {
            if (!G.Relations.ContainsKey(f) || !Alive(f) || Data.Factions[f].Side == "J") return;
            G.Relations[f] = Clamp(G.Relations[f] + v, 0, Top("rel"));
            if (G.Relations[f] < 50 || G.Allies.Contains(f)) return;
            G.Allies.Add(f);
            Note($"<b>{Josa(Fac(f).Name, "과", "와")}</b> 협력하게 되었다. {Data.Factions[f].Perk}.", "good");
            Fx("good"); View.Toast($"{Fac(f).Name}, 협력하기로 하다");
        }

        public void Note(string text, string tone = "")
        {
            G.Log.Insert(0, new LogEntry { Date = WhenOf(G.Turn), Text = text, Tone = tone });
            if (G.Log.Count > 110) G.Log.RemoveRange(110, G.Log.Count - 110);
        }

        /// <summary>맡은 임무의 진행을 올린다.</summary>
        void Track(string k, int v)
        {
            var d = G.Duty; if (d == null || d.Kind != k || v <= 0) return;
            bool was = d.Got >= d.Need; d.Got += v;
            if (was || d.Got < d.Need) return;
            Note($"맡은 임무를 이루었다: {Data.Work.Duties[k].Name}. 다음 회의에서 공적이 오른다.", "good");
            View.Toast("맡은 임무를 이루었다"); Fx("good");
        }

        void Merit(string i, int v) => Man(i).Merit += v;

        // ── 사건 ──
        sealed class EventChoice
        {
            public string Text, Sub, Who; public Effects E, Ok, Ng; public int Chance; public Action Then;
            public static EventChoice From(ChoiceDef c) => new EventChoice { Text = c.Text, E = c.Effects, Ok = c.Success, Ng = c.Failure, Chance = c.Chance };
        }

        sealed class EventRequest
        {
            public string Title, Art, Text, Music; public List<Block> Blocks = new List<Block>(); public List<EventChoice> Choices;
            public static EventRequest From(StoryEvent s, IEnumerable<EventChoice> c = null) => new EventRequest { Title = s.Title, Art = s.Art, Text = s.Desc, Music = s.Music, Choices = (c ?? s.Choices.Select(EventChoice.From)).ToList() };
        }

        async Task RunEvent(EventRequest ev)
        {
            foreach (var c in ev.Choices.Where(c => c.Chance > 0)) { c.Ng = new Effects(c.Ng ?? new Effects()); if (c.Ng.Get("rep") > -EventFail) c.Ng["rep"] = -EventFail; } // 사건에서 실패하면 명성도 잃는다
            if (ev.Music != null) View.Music(ev.Music);
            var cs = ev.Choices.Select(c =>
            {
                var first = c.E ?? c.Ok ?? new Effects(); var own = c.E ?? new Effects();
                bool off = (first.Get("funds") < 0 && Cash < -first.Get("funds")) || own.Get("purse") < -G.Purse;
                return new Choice(c.Text, c.Sub ?? (c.Chance > 0 ? $"성공 {c.Chance}%: {Describe(c.Ok)} 실패: {Describe(c.Ng)}" : Describe(own)), off, c.Who);
            }).ToList();
            if (cs.All(c => c.Off)) cs.Add(new Choice("가진 것이 없다. 지켜볼 수밖에 없다", Describe(new Effects { ["morale"] = -3 })));
            int i = await View.Ask(new ModalRequest { Title = ev.Title, Art = ev.Art, Text = ev.Text, Blocks = ev.Blocks, Choices = cs, Date = Today });
            var s = Take();
            if (i >= ev.Choices.Count) { Apply(new Effects { ["morale"] = -3 }); Done(s, $"{ev.Title}: 가진 것이 없어 지켜보기만 했다.", "bad", "지켜볼 수밖에 없었다"); }
            else
            {
                var c = ev.Choices[i];
                if (c.Chance > 0)
                {
                    bool ok = R.Next() * 100 < c.Chance; Apply(ok ? c.Ok : c.Ng);
                    await Verdict(s, ok, ev.Title, c.Text + ".");
                }
                else { Apply(c.E ?? new Effects()); c.Then?.Invoke(); Done(s, $"{ev.Title}: {c.Text}.", "event", c.Text); }
            }
            View.Render();
        }

        /// <summary>단추 하나짜리 알림 창</summary>
        Task<int> Tell(string title, string date, string button, string art = null, string text = "", string style = "", params Block[] blocks) =>
            View.Ask(new ModalRequest { Title = title, Date = date, Art = art, Text = text, Style = style, Blocks = blocks.Where(b => b != null).ToList(), Choices = { new Choice(button) } });
    }
}
