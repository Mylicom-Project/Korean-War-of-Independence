using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 시대에 따른 단체 개편. 합칠지, 지금 이름으로 남을지는 플레이어가 고른다. 내용은 reforms.json에 있다.
    /// 합친 단체 가운데 하나(core)가 새 이름으로 남고 나머지는 거기에 들어간다. 우리 단체가 끼어 있으면 언제나 우리가 core다.
    /// </summary>
    public sealed partial class GameSession
    {
        readonly Dictionary<string, (string key, Faction look)> _looks = new Dictionary<string, (string, Faction)>();
        Dictionary<string, ReformMake> _makes;

        /// <summary>새 단체마다 붙는 열쇠. "턴.선택지.차례"</summary>
        Dictionary<string, ReformMake> Makes => _makes ??= Data.Reforms.SelectMany(r => r.Value.Choices.SelectMany((c, i) => c.Make.Select((m, k) => (key: $"{r.Key}.{i}.{k}", m)))).ToDictionary(x => x.key, x => x.m);

        /// <summary>이름을 바꾼 단체의 새 모습. 바꾼 적이 없으면 null</summary>
        Faction NewLook(string f)
        {
            if (G == null || !G.Renamed.TryGetValue(f, out var key)) return null;
            if (_looks.TryGetValue(f, out var old) && old.key == key) return old.look;
            if (!Makes.TryGetValue(key, out var m)) return null;
            var z = Data.Factions[f].Clone(); z.Name = m.Name; z.Short = m.Short; z.Mark = m.Mark; z.Desc = m.Desc; z.Intro = m.Say;
            _looks[f] = (key, z); return z;
        }

        /// <summary>단체를 소개하는 대표의 말</summary>
        public string FactionSay(string f) { var z = Fac(f); return z.Intro ?? (Data.Dialogue.FactionIntro.TryGetValue(f, out var s) ? s : z.Desc); }

        /// <summary>다른 단체에 들어갔으면 지금 속한 단체, 아니면 자기 자신</summary>
        public string Root(string f)
        {
            while (G.Factions.TryGetValue(f, out var s) && s.Into != "") f = s.Into;
            return f;
        }

        /// <summary>새 단체에 모일 수 있는 이들. 첫째가 core다. 우리 단체가 끼면 우리와 협력하는 단체만 들어온다.</summary>
        List<string> Gathering(ReformMake m)
        {
            var all = m.From.Select(Root).Distinct().Where(Alive).ToList();
            if (!HasFaction || !all.Contains(G.FactionId)) return all;
            return all.Where(f => f == G.FactionId || Allied(f)).OrderBy(f => f == G.FactionId ? 0 : 1).ToList();
        }

        /// <summary>우리에게 들어오며 가져오는 것. 여러 단체가 한꺼번에 오므로 유지비가 치솟지 않게 통합보다 적게 데려온다</summary>
        Effects Dowry(string f) { var r = G.Factions[f]; return new Effects { ["members"] = Round(r.Members * .12), ["funds"] = Round(r.Funds * .5) }; }

        string Outcome(ReformMake m)
        {
            var who = Gathering(m); if (who.Count == 0) return "";
            var names = string.Join(", ", who.Select(f => Fac(f).Short)); bool ours = who[0] == G.FactionId;
            var t = who.Count == 1 ? $"{Josa(names, "이", "가")} {Ro(m.Name)} 이름을 바꾼다. " : $"{Josa(names, "이", "가")} {Ro(m.Name)} 합친다. ";
            if (ours) { var gifts = who.Skip(1).Select(Dowry).ToList(); t += Describe(new Effects { ["members"] = gifts.Sum(e => e.Get("members")), ["funds"] = gifts.Sum(e => e.Get("funds")) }); }
            var away = ours ? m.From.Select(Root).Distinct().Where(f => Alive(f) && !who.Contains(f)).Select(f => Fac(f).Short).ToList() : new List<string>();
            return away.Count > 0 ? t + $"관계가 50보다 낮은 {Josa(string.Join(", ", away), "은", "는")} 들어오지 않는다. " : t;
        }

        void Found(ReformMake m)
        {
            var who = Gathering(m); if (who.Count == 0) return;
            string core = who[0]; bool ours = HasFaction && core == G.FactionId;
            var old = string.Join(", ", who.Select(f => Fac(f).Short));
            if (HasFaction && !ours && who.All(f => Rel(f) != null)) { int mean = Round(who.Average(f => (double)Rel(f).Value)); G.Relations[core] = mean; if (mean < 50) G.Allies.Remove(core); }
            foreach (var f in who.Skip(1))
            {
                var r = G.Factions[f];
                var seat = SeatOf(f); if (!ours) { var k = G.Factions[core]; k.Members += Round(r.Members * .7); k.Funds += Round(r.Funds * .5); k.Horses += r.Horses; k.Mg += r.Mg; k.Arms = Math.Max(k.Arms, r.Arms); k.Drill = Math.Max(k.Drill, r.Drill); }
                Fold(f, core); if (ours) Welcome(f, seat, new Effects(Dowry(f)) { ["horse"] = r.Horses, ["mg"] = Math.Min(1, r.Mg) });
                foreach (var p in G.Men.Values.Where(p => p.Faction == f))
                {
                    p.Faction = core; p.Post = "";
                    if (ours && p.Status == Status.Npc) { p.Status = Status.In; p.Trust = Math.Max(52, p.Trust); p.Idle = 0; }
                }
                r.Into = core; r.Members = r.Funds = r.Horses = r.Mg = 0; G.Renamed.Remove(f);
            }
            G.Renamed[core] = Makes.First(x => x.Value == m).Key;
            Note($"<b>{Josa(old, "이", "가")} {Ro(m.Name)} {(who.Count > 1 ? "합쳤다" : "이름을 바꾸었다")}.</b>", "good");
            if (HasFaction && !ours) RelUp(core, 1);
        }

        /// <param name="late">자리를 비운 동안 온 일을 뒤늦게 정한다</param>
        async Task Reform(ReformEvent ev, bool late = false)
        {
            var open = ev.Choices.Where(c => c.Make.Count == 0 || c.Make.Any(m => Gathering(m).Count > 0)).ToList();
            if (open.All(c => c.Make.Count == 0)) return; // 모일 단체가 이미 우리와 하나가 되었다
            bool ours = HasFaction && open.Any(c => c.Make.Any(m => Gathering(m).Contains(G.FactionId)));
            var ask = !HasFaction ? "양쪽에서 당신의 생각을 묻는 편지가 왔다." : Lord ? ours ? "우리 단체의 이름이 걸린 일이다. 당신이 정해야 한다." : "대표들이 당신의 뜻을 물어 왔다." : ours ? "총회의 표가 꼭 반으로 갈렸다. 당신의 한 표가 남았다." : "대표들이 우리 단체의 뜻을 물었고, 답장을 쓰는 일이 당신에게 왔다.";
            var cs = open.Select(c => new EventChoice
            {
                Text = c.Text, E = new Effects(c.Effects ?? new Effects()),
                Sub = (string.IsNullOrEmpty(c.Note) ? "" : c.Note + ". ") + string.Concat(c.Make.Select(Outcome)) + (c.Make.Count == 0 ? "단체와 이름이 바뀌지 않는다. " : "") + Describe(c.Effects ?? new Effects()),
                Then = () => { foreach (var m in c.Make) Found(m); if (c.Make.Count > 0) Fx("cheer"); },
            });
            await RunEvent(new EventRequest { Title = ev.Title, Art = ev.Art, Music = ev.Music, Text = (late ? "자리를 비운 동안 미루어진 일이다. " : "") + ev.Desc + "\n" + ask, Choices = cs.ToList() });
        }
    }
}
