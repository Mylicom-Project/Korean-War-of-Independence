using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>고을의 처지: 남의 나라 땅, 일본군에게 넘어간 중국 도시, 자리를 옮기는 임시정부. 시기는 places.json에 있다.</summary>
    public sealed partial class GameSession
    {
        /// <summary>중국과 러시아의 도시. 일본군이 들어오기 전까지는 추격과 공세가 없다.</summary>
        public bool Safe(string l) => Pl(l).Safe && !Fallen(l);
        bool Fallen(string l) => Pl(l).Fall != 0 && G.Turn >= Pl(l).Fall && !Pl(l).Reign.Any(z => z.At > Pl(l).Fall && z.At <= G.Turn);
        /// <summary>실제 역사에서 지금 그 고을을 다스리는 세력</summary>
        string RulerOf(string l) => Pl(l).Reign.Where(z => z.At <= G.Turn).Select(z => z.Who).LastOrDefault() ?? Pl(l).Owner;
        /// <summary>깃발이 없는 땅을 부르는 말</summary>
        public string LandName(string l) => Freed(l) ? $"{Fac(G.FactionId).Name} 세력권" + (Own(l) != "" ? $", {Fac(Own(l)).Name}" : "") : Own(l) != "" ? Fac(Own(l)).Name : Safe(l) ? Pl(l).Realm : Pl(l).Land != "" ? Pl(l).Land : Region(l) == "국내" ? "조선 땅" : Region(l) == "연해주" ? "러시아 땅" : "중국 땅";

        /// <summary>그 단체가 처음 머물던 고을</summary>
        string HomeOf(string f) => Data.Factions[f].Home;
        /// <summary>임시정부가 거쳐 가는 도시. 옮겨 간 차례대로</summary>
        public List<string> Seats() => Where.Where(l => Pl(l).Gov != null).OrderBy(l => Pl(l).Gov.At).ToList();
        string Government => Merged("imsi") ? G.FactionId : Root("imsi");

        /// <summary>이번 턴에 지도가 바뀌는 일. 임시정부가 먼저 떠나고 그다음에 도시가 넘어간다.</summary>
        async Task MapEvents()
        {
            foreach (var l in Where.Where(l => Pl(l).Gov?.At == G.Turn && l != G.Seat)) await MoveSeat(l);
            foreach (var l in Where) foreach (var z in Pl(l).Reign) if (z.At == G.Turn) Pass(l, z.Who);
            foreach (var l in Where.Where(l => Pl(l).Fall == G.Turn)) Occupy(l);
            Inherit();
        }

        /// <summary>중국과 일본의 세력권은 실제 역사를 따라 바뀐다. 처음부터 비어 있던 고을과 독립군 단체가 머무는 곳은 여기서 건드리지 않는다.</summary>
        void Pass(string l, string who)
        {
            if (Own(l) == who || (Own(l) == "" && Freed(l))) return; // 우리가 일본군에게서 되찾은 고을은 우리가 지킨다
            if (Data.Factions[who].Side == "J") { Overrun(l, who, Math.Max(20, Pl(l).Garrison)); Note($"<b>{Josa(l, "이", "가")} 일본군에게 넘어갔다.</b>", "bad"); return; }
            G.Owner[l] = who; G.Garrison[l] = Pl(l).Garrison; Note($"{Josa(l, "이", "가")} {Fac(who).Name}의 세력권이 되었다.", "event");
        }

        /// <summary>근거지를 잃은 만주 군벌의 자리는 국민당이 잇는다. 쌓아 둔 관계도 이어진다.</summary>
        void Inherit()
        {
            if (!HasFaction || !Rel("gmd").HasValue) return;
            int best = Manchu.Where(f => !Rooted(f)).Select(f => Rel(f) ?? 0).DefaultIfEmpty(0).Max(); if (G.Heir || Manchu.All(Rooted)) return;
            G.Heir = true; if (best <= Rel("gmd")) return;
            RelUp("gmd", best - Rel("gmd").Value); Note($"만주에서 쌓은 믿음을 국민당이 이어받았다. 국민당과의 관계 {Of("rel", Rel("gmd").Value)}.", "event");
        }

        async Task MoveSeat(string to)
        {
            string from = G.Seat, f = Government;
            bool led = Lord && f == G.FactionId; if ((led ? f != "imsi" || !Freed(from) : SeatOf(f) != from) || Risky(to)) { G.Seat = to; return; } // 스스로 자리를 옮긴 뒤에는 정해진 길을 따르지 않는다
            bool ours = MineAt(from), here = G.Location == from && ours && Bound == "";
            if (ours && Lord && Bound == "")
            {
                var why = Pl(from).Fall is var fall && fall > G.Turn && fall - G.Turn <= 24 ? $"일본군이 {from} 가까이 밀려온다고 한다. " : "";
                var req = new ModalRequest { Title = "임시정부의 짐", Date = $"{Today}, {from}", Art = "train", Text = $"중국 정부가 {Ro(to)} 옮기기를 권한다. {why}문서 궤짝과 태극기를 다시 싸야 할까." };
                req.Choices.Add(new Choice($"{Ro(to)} 옮긴다", "사람과 창고의 것을 옮긴다. 사업은 그대로 남는다", style: "go")); req.Choices.Add(new Choice($"{from}에 남는다", "도시가 넘어가면 쫓겨난다"));
                if (await View.Ask(req) == 1) { Note($"임시정부는 {from}에 남기로 했다.", "event"); return; }
            }
            Carry(f, to, 1); G.Seat = to; if (here) Go(to);
            Note($"<b>임시정부가 {from}에서 {Ro(to)} 자리를 옮겼다.</b>", "event");
            if (ours && Bound == "" && !Lord) await Tell("다시 싸는 짐", $"{Today}, {to}", "짐을 나른다", "train", $"임시정부가 {Josa(from, "을", "를")} 떠나 {Ro(to)} 옮겼다. 문서 궤짝마다 새끼줄을 두 번씩 감았다. 태극기는 맨 나중에 내려 맨 먼저 걸었다.", "", Block.Rich($"새로 머무는 곳: {to}"));
            else if (!Quiet) View.Toast($"임시정부가 {Ro(to)} 옮겼다");
        }

        /// <summary>일본군이 중국의 도시를 점령한다.</summary>
        void Occupy(string l)
        {
            Overrun(l, "jina", l == Data.Factions["jina"].Home ? 40 : 26); Note($"<b>{Josa(l, "이", "가")} 일본군에게 넘어갔다.</b>", "bad");
        }

        /// <summary>옛 저장에 새 고을과 세력, 사람을 채워 넣는다. 고을이 스물한 곳이던 7판은 이미 지나간 이동과 점령도 함께 옮긴다.</summary>
        void Fill()
        {
            if (G.OldFunds.HasValue) // 하나로 모아 두던 자원을 단체가 있던 고을의 창고로 옮긴다. 정보와 제자는 지금 있는 고을에 둔다
            {
                var x = G.StoreAt(""); x.Funds = G.OldFunds.Value; x.Members = G.OldMembers ?? 0; x.Morale = G.OldMorale ?? 65; x.Arms = G.OldArms ?? 1; x.Drill = G.OldDrill ?? 0; x.Horses = G.OldHorses ?? 0; x.Mg = G.OldMg ?? 0;
                var here = G.StoreAt(G.Location); here.Intel = G.OldIntel ?? 0; here.Pupils = G.OldPupils ?? 0;
                G.OldFunds = G.OldMembers = G.OldMorale = G.OldArms = G.OldDrill = G.OldHorses = G.OldMg = G.OldIntel = G.OldPupils = null;
            }
            if (G.Version >= 10) Plant();
            foreach (var l in Where.Where(l => !G.Owner.ContainsKey(l))) { G.Owner[l] = Pl(l).Owner; G.Garrison[l] = Pl(l).Garrison; G.Base[l] = Pl(l).Base; }
            foreach (var f in Data.FactionIds.Where(f => !G.Factions.ContainsKey(f))) G.Factions[f] = NewState(f);
            foreach (var d in Data.People.Values.Where(d => !d.Lord && d.Id != G_Hero && !G.Men.ContainsKey(d.Id))) G.Men[d.Id] = NewPerson(d);
            if (G.Version < 10) Resettle();
            if (G.Version < 11 && HasFaction) // 경비로 떼어 두었던 대원을 본대로 돌려보낸다
            {
                int kept = G.Guards.TryGetValue(G.FactionId, out var g) ? g : 0; G.Members += Math.Max(0, kept - (G.FactionId == "me" ? 5 : Pl(HomeOf(G.FactionId)).Garrison));
                foreach (var l in Where.Where(Freed)) { G.Members += Math.Max(0, G.Garrison[l] - 4); G.Garrison[l] = 0; }
            }
            void Know(string f, Dictionary<string, int> r) { if (r != null) foreach (var k in StartRelations(f)) if (!r.ContainsKey(k.Key)) r[k.Key] = k.Value; }
            if (HasFaction) Know(G.FactionId, G.Relations); foreach (var f in G.Factions) Know(f.Key, f.Value.Relations);
            G.DestinationSpot = G.DestinationSpot == "hq" ? "admin" : G.DestinationSpot == "field" || G.DestinationSpot == "tavern" ? "state" : G.DestinationSpot == "market" ? "money" : G.DestinationSpot;
            if (G.Version == 7)
            {
                var to = Seats().Last(l => Pl(l).Gov.At <= G.Turn);
                if (to != G.Seat) { bool here = MineAt(G.Seat) && G.Location == G.Seat && Bound == ""; if (Lord && Government == G.FactionId ? Freed(G.Seat) : SeatOf(Government) == G.Seat) { Carry(Government, to, 1); if (here) Go(to); } G.Seat = to; }
                foreach (var l in Where.Where(l => Fallen(l) && SideOf(l) != "J")) Occupy(l);
            }
            if (G.Version < 12) Redraw();
            if (G.Version < 13) foreach (var l in Where.Where(l => RulerOf(l) == "rus" && Own(l) == "" && !Freed(l))) { G.Owner[l] = "rus"; G.Garrison[l] = Pl(l).Garrison; } // 비어 있던 러시아의 도시에 주인을 세운다
            if (G.Version < 15) // 폭탄 재고를 없애고 그만큼 군마로 바꾼다
            {
                G.Horses = G.OldBomb; G.OldBomb = 0; foreach (var f in G.Factions.Values) { f.Horses = f.OldBomb; f.OldBomb = 0; }
                foreach (var x in G.Tasks.Where(x => x.Kind == "bomb")) x.Kind = "horse";
            }
            Gather(); G.Version = GameState.CurrentVersion;
        }

        /// <summary>중국 본토에 주인이 없던 옛 저장을 지금 때에 맞는 지도로 바꾼다. 우리 세력권은 그대로 둔다.</summary>
        void Redraw()
        {
            foreach (var l in Where.Where(l => Pl(l).Reign.Length > 0 && !Fallen(l)))
            {
                var who = RulerOf(l); bool east = Data.Factions[who].Side == "J";
                if (Own(l) == who || (east && (Held(l) || Risky(l)))) continue;
                if (east) Overrun(l, who, Math.Max(20, Pl(l).Garrison)); else { G.Owner[l] = who; G.Garrison[l] = Pl(l).Garrison; }
            }
            foreach (var l in Where.Where(l => Pl(l).Owner == "" && Pl(l).Fall == 0 && Risky(l))) { G.Owner[l] = ""; G.Garrison[l] = Pl(l).Garrison; } // 처음부터 비어 있던 고을은 다시 비운다
            foreach (var f in Data.KoreanFactions.Where(f => f != G.FactionId && f != "imsi" && Alive(f) && SeatOf(f) != "" && SeatOf(f) != HomeOf(f) && !Risky(HomeOf(f)))) GoHome(f);
            Inherit();
        }

        /// <summary>단체가 고을을 다스리던 옛 저장을 머무는 고을 하나와 세력권의 고을로 바꾼다. 사업은 고을마다 정해진 업종으로 바뀐다.</summary>
        void Resettle()
        {
            foreach (var f in Data.KoreanFactions.Append("me"))
            {
                if ((f == "me" && G.FactionId != "me") || (f != "me" && !Alive(f)) || G.Hq.ContainsKey(f)) continue;
                var had = Where.Where(l => G.Owner[l] == f).ToList(); var home = f == "me" ? "" : f == "imsi" ? G.Seat : HomeOf(f);
                var at = had.Contains(home) ? home : had.OrderByDescending(l => G.Base[l]).FirstOrDefault() ?? (f == "me" ? "" : G.Men.TryGetValue(Data.Factions[f].Leader, out var m) && !Risky(m.Location) ? m.Location : Risky(home) ? "하얼빈" : home);
                if (at != "") { G.Hq[f] = at; G.Guards[f] = had.Contains(at) ? G.Garrison[at] : 5; }
                foreach (var l in had) { G.Owner[l] = ""; if (f == G.FactionId && (Lord || Pl(l).Owner == "joseon")) { if (!G.Taken.ContainsKey(l)) G.Taken[l] = G.Turn; } else { G.Taken.Remove(l); if (Region(l) == "국내") G.Owner[l] = "joseon"; } }
            }
            foreach (var l in Where) if (G.Owner[l] == "me" || (G.Owner[l] != "" && Data.Factions[G.Owner[l]].Side == "K")) G.Owner[l] = "";
            Plant();
            foreach (var l in G.Chiefs.Keys.Where(l => !Held(l)).ToList()) { if (G.Men.TryGetValue(G.Chiefs[l], out var c)) c.Post = ""; G.Chiefs.Remove(l); }
            foreach (var g in G.Businesses.GroupBy(b => b.Location).ToList())
            {
                var keep = g.OrderByDescending(b => b.Level).First(); keep.Kind = Pl(g.Key).Trade;
                foreach (var b in g.Where(b => b != keep).ToList()) { G.Funds += 45; if (b.Manager != "" && G.Men.TryGetValue(b.Manager, out var m)) m.Post = ""; G.Businesses.Remove(b); }
            }
        }
    }
}
