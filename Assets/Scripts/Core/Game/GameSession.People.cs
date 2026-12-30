using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>사람을 만나는 일: 영입, 대화, 선물, 가르침, 겨루기, 맹세</summary>
    public sealed partial class GameSession
    {
        static readonly (string key, string text, string hint)[] Approaches =
        {
            ("cause", "나라의 앞날을 이야기한다", "대의를 중히 여기는 사람에게 통한다"),
            ("gain", "합당한 대우를 약속한다", "실리를 따지는 사람에게 통한다"),
            ("heart", "살아온 이야기를 듣는다", "인정에 움직이는 사람에게 통한다"),
        };

        static bool Around(Person m) => m.Status == Status.In || m.Status == Status.Npc || m.Status == Status.Found;
        /// <summary>지금 내 곁에 있어 만날 수 있는가</summary>
        public bool Here(string i) { var m = Man(i); return Bound == "" && Around(m) && m.Location == G.Location && m.Jail == 0 && m.Task == 0; }
        public List<string> Folk(string l) => G.Men.Where(m => Around(m.Value) && m.Value.Location == l && m.Value.Jail == 0).Select(m => m.Key).ToList();
        public int GiftCost => Lord ? 15 : 8;
        public int Wallet => Lord ? G.Funds : G.Purse;
        void Pay(int v) => Apply(new Effects { [Lord ? "funds" : "purse"] = -v });
        public string TrustName(string i) => Lord && Man(i).Status == Status.In ? "신뢰" : "친밀도";

        int WooChance(string i, string a) => Round(Clamp(50 + (Me.Stats[4] - 60) * .5 + Math.Min(60, G.Rep) * .3 + (Def(i).Pref == a ? 24 : -12) + Man(i).Will + (Man(i).Trust - 45) * .6 - Def(i).Hard + (G.Talent == "org" ? 5 : 0) + PupilHelp, 5.0, 96.0));

        Block Mug(string i, string effects) => Block.Mug(i, Name(i), $"{Def(i).Age}세, {Def(i).Role}", new[] { Data.Intro(i), Def(i).Say }.Where(s => !string.IsNullOrEmpty(s)), null, effects);
        Block Greet(string i, string words, string effects = null) => Block.Mug(i, Name(i), Def(i).Role, new[] { words }, null, effects);
        string Values(string i) => $"중시하는 것: <b>{(Man(i).Known ? Data.Rules.Prefs[Def(i).Pref] : "아직 모른다")}</b>";

        public async Task Woo(string i)
        {
            if (Locked || G.Ap < 1 || !HasFaction || Man(i).Status != Status.Found || Man(i).Location != G.Location || SentTo("hire", i)) return;
            Busy = true; bool known = Man(i).Known; const int cost = 20;
            var req = new ModalRequest { Title = $"{Josa(Name(i), "을", "를")} 만나다", Date = $"{G.Location}, 합류 면담", Style = "story", Blocks = { Mug(i, Values(i)) } };
            foreach (var a in Approaches) req.Choices.Add(new Choice(a.text, a.hint + (known ? $", 성공률 {WooChance(i, a.key)}%" : "") + (a.key == "gain" ? Dn($"군자금 -{cost}") : ""), a.key == "gain" && G.Funds < cost));
            req.Choices.Add(Choice.Close("다음에 다시 온다"));
            int c = await View.Ask(req);
            if (c < 3)
            {
                var s = Take(); G.Ap--; var a = Approaches[c].key; bool hit = Def(i).Pref == a;
                if (a == "gain") Apply(new Effects { ["funds"] = -cost });
                if (R.Next() * 100 < WooChance(i, a))
                {
                    Join(i, Math.Max(Man(i).Trust, hit ? 58 : 48)); Track("hire", 1); Merit(G_Hero, 14);
                    Done(s, $"<b>{Josa(Name(i), "이", "가")}</b> 동지가 되었다.", "good"); Fx("good"); View.Render();
                    var key = Def(i).Pref == "cause" ? "joinCause" : Def(i).Pref == "gain" ? "joinGain" : "joinHeart";
                    await Tell($"{Name(i)}, 동지가 되다", G.Location, "손을 맞잡는다", null, "", "story", Block.Mug(i, Name(i), "", new[] { Data.Line(i, key) }, string.Join("\n", Def(i).Traits.Select(t => $"<b>{t}</b> {Data.Rules.Traits[t].Desc}"))), SumBlock(s));
                }
                else
                {
                    Man(i).Will += 12; if (hit || R.Next() < .5) Man(i).Known = true;
                    Done(s, $"{Josa(Name(i), "이", "가")} 권유를 물렸다."); Fx("bad");
                    await Tell("아직은 아니다", G.Location, "다시 찾아오겠다고 한다", null, "", "story", Greet(i, Data.Line(i, "no")), SumBlock(s));
                }
            }
            Busy = false; View.Save(); View.Render();
        }

        public async Task Talk(string i)
        {
            if (Busy || G.Ap < 1 || !Here(i)) return;
            Busy = true; int g = Lord ? 20 : 8; var m = Man(i);
            var ef = $"{(Lord ? "신뢰" : "친밀도")} {Of("trust", m.Trust)}{(m.Known ? ", " + Values(i) : "")}";
            var req = new ModalRequest { Title = $"{Josa(Name(i), "과", "와")} 이야기를 나누다", Date = $"{G.Location}, 대화", Style = "story" };
            req.Blocks.Add(m.Known || m.Trust > 54 ? Greet(i, Data.Line(i, m.Trust > 74 ? "hi2" : m.Trust > 44 ? "hi1" : "hi0"), ef) : Mug(i, ef));
            foreach (var a in Approaches) req.Choices.Add(a.key == "gain" ? new Choice(Lord ? "수고한 값을 챙겨 준다" : "술과 밥을 산다", Wallet < g ? $"{(Lord ? "군자금" : "소지금")} {g} 필요" : Dn($"{(Lord ? "군자금" : "소지금")} -{g}"), Wallet < g) : new Choice(a.text));
            req.Choices.Add(Choice.Close("돌아간다"));
            int c = await View.Ask(req);
            if (c < 3)
            {
                var s = Take(); G.Ap--; var a = Approaches[c].key; bool hit = Def(i).Pref == a; int v = (hit ? 13 : 5) + Round((Me.Stats[4] - 55) / 12.0);
                if (a == "gain") Pay(g);
                if (hit) m.Known = true;
                Trust(i, v); Done(s, $"{Josa(Name(i), "과", "와")} 이야기를 나눴다.", "", hit ? "마음이 통했다" : "조금 가까워졌다"); Fx("heal");
                if (m.Status == Status.In || !Lord) await Tale(i);
            }
            Busy = false; View.Save(); View.Render();
        }

        static int BestStat(Person m) => Array.IndexOf(m.Stats, m.Stats.Max());

        /// <summary>믿음이 70에 이르면 마음속 이야기를 털어놓는다.</summary>
        async Task Tale(string i)
        {
            var m = Man(i); if (m.Trust < 70 || m.Told) return;
            var was = Take(); m.Told = m.Known = true; int n = BestStat(m), up = Lord ? 3 : 2; GrowStat(Lord ? i : G_Hero, n, up);
            if (!Data.Events.Tales.TryGetValue(i, out var s)) { Done(was, $"{Josa(Name(i), "이", "가")} 마음을 열었다.", "good", $"{Josa(Name(i), "이", "가")} 마음을 열었다"); return; }
            Apply(s.Effects); Done(was, $"{Name(i)}의 이야기를 들었다.", "good");
            await Tell(s.Name, Name(i), "고맙소, 동지", null, "", "story", Block.Mug(i, Name(i), "", new[] { s.Desc }), SumBlock(was));
        }

        public bool CanGift(string i) => !Busy && Man(i).Gift != G.Turn && Wallet >= GiftCost && Around(Man(i)) && (Lord || Here(i));
        public void Gift(string i)
        {
            if (!CanGift(i)) return;
            var s = Take(); Pay(GiftCost); int v = Def(i).Pref == "gain" ? 10 : 5; Man(i).Gift = G.Turn; Trust(i, v);
            Done(s, $"{Name(i)}에게 살림에 보탤 것을 건넸다.", "", "선물을 건넸다"); Fx("coin");
        }

        public bool CanRank(string i) => i != G_Hero && Man(i).Rank < 3 && Man(i).Merit >= Data.Rules.Ranks[Man(i).Rank + 1].Merit;
        public void Promote(string i)
        {
            if (Busy || !Lord || !CanRank(i) || G.Funds < 10) return;
            var s = Take(); Apply(new Effects { ["funds"] = -10 }); Man(i).Rank++; Trust(i, 12);
            Done(s, $"<b>{Name(i)}</b>, {Data.Rules.Ranks[Man(i).Rank].Name}에 오르다.", "good", $"{Name(i)} 진급"); Fx("stamp");
        }

        public async Task Oath(string i)
        {
            if (Busy || G.Ap < 1 || Man(i).Trust < 90 || PointlessOath(i) || !Here(i)) return;
            Busy = true; var s = Take(); G.Ap--; Man(i).Sworn = true; Man(i).Trust = 100; Apply(new Effects { ["morale"] = 5 });
            Done(s, $"<b>{Josa(Name(i), "과", "와")}</b> 생사를 함께하기로 맹세했다.", "good"); Fx("cheer");
            await Tell("손을 얹은 맹세", G.Location, "함께 가자", "camp", $"모닥불 앞에서 태극기를 펴고 두 사람이 손바닥을 얹었다. 살아서 못 가면 이름이라도 데려가자고 약속했다. {Josa(Name(i), "은", "는")} 이제 어떤 일이 있어도 당신을 떠나지 않는다.", "", Block.Rich(Up("이탈하지 않음") + Up("함께 출전하면 사기와 화력이 오른다")), SumBlock(s));
            Busy = false; View.Save(); View.Render();
        }

        public async Task Learn(string i)
        {
            if (Busy || G.Ap < 1 || !Here(i) || Man(i).Trust < 50) return;
            Busy = true; G.Ap--; var s = Take();
            var (gap, n) = Enumerable.Range(0, 5).Select(x => (Man(i).Stats[x] - Me.Stats[x], x)).OrderByDescending(x => x.Item1).First();
            bool ok = gap > 0 && R.Next() < .55 + gap / 90.0; int up = gap > 25 ? 2 : 1;
            if (ok) GrowStat(G_Hero, n, up);
            Trust(i, 3); Fx(ok ? "good" : "paper");
            await Tell("가르침", $"{G.Location}, {Name(i)}", "고맙습니다", null, "", "story", Greet(i, Data.Line(i, gap <= 0 ? "learnEnd" : ok ? "learnOk" : "learnNo")), SumBlock(s));
            Done(s, $"{Name(i)}에게 가르침을 청했다.", ok ? "good" : "");
            Busy = false; View.Save(); View.Render();
        }

        int SparChance(string i, int n) => Round(Clamp(50 + (Me.Stats[n] - Man(i).Stats[n]) * 1.3, 5.0, 95.0));

        public async Task Spar(string i)
        {
            if (Busy || G.Ap < 1 || !Here(i)) return;
            Busy = true; var S = Data.Rules.Stats;
            string Sub(int n) => $"{S[n]} {Me.Stats[n]} 대 {Man(i).Stats[n]}, 이길 가망 {SparChance(i, n)}%";
            int c = await View.Ask(new ModalRequest { Title = $"{Josa(Name(i), "과", "와")} 겨루다", Date = G.Location, Style = "story", Blocks = { Greet(i, Data.Line(i, "spar")) }, Choices = { new Choice("사격과 몸싸움으로 겨룬다", Sub(1)), new Choice("바둑판을 사이에 두고 논쟁한다", Sub(2)), Choice.Close("그만둔다") } });
            if (c < 2)
            {
                var s = Take(); G.Ap--; int n = c + 1; bool ok = R.Next() * 100 < SparChance(i, n), up = R.Next() < (ok ? .35 : .5);
                if (up) GrowStat(G_Hero, n);
                Trust(i, ok ? 8 : 6); if (ok) Apply(new Effects { ["rep"] = 1, ["merit"] = 3 });
                Fx(ok ? "good" : "melee"); Done(s, $"{Josa(Name(i), "과", "와")} 겨루어 {(ok ? "이겼다" : "졌다")}.", "", ok ? "겨루기에서 이겼다" : "겨루기에서 졌다"); await Tale(i);
            }
            Busy = false; View.Save(); View.Render();
        }

        /// <summary>지금 무엇을 하고 있는가</summary>
        public string Doing(string i)
        {
            var m = Man(i); var x = m.Task > 0 ? G.Tasks.Find(z => z.Id == m.Task) : null;
            if (m.Status == Status.Dead) return "순국";
            if (m.Status == Status.Gone) return "행방불명";
            if (m.Jail > 0) return $"구금 {m.Jail}턴 남음";
            if (m.Hurt > 0) return $"요양 {m.Hurt}턴";
            if (x != null) return $"{x.Location} {(x.Kind == "move" ? "이동 중" : TaskName(x.Kind))} {x.Left}턴";
            if (m.Task < 0) return "특수작전 동행 중";
            if (m.Post == "chief") return $"{m.Location} 책임자";
            if (m.Post == "biz") return $"{m.Location} {Data.Economy.Business[G.Businesses.Find(b => b.Manager == i)?.Kind ?? Pl(m.Location).Trade].Name} 책임자";
            return $"{m.Location} 대기";
        }
        public string HeroTitle => !HasFaction ? "무소속" : Lord ? (G.FactionId == "me" ? "대표" : "총사령") : Posts[Me.Rank].Name;
    }
}
