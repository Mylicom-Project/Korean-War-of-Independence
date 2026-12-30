using System;
using System.Collections.Generic;
using System.Linq;
using static IndependenceWar.Core.Ko;
using static IndependenceWar.Core.Num;

namespace IndependenceWar.Core
{
    /// <summary>교육과 여론, 유력자: 강연, 유학 지원, 방송, 국제회의, 집회, 포섭</summary>
    public sealed partial class GameSession
    {
        public const int PupilTop = 20, PatronTop = 3;
        /// <summary>길러 낸 제자가 사람을 이어 준다. 동지를 찾고 맞아들이는 일의 성공률에 더한다.</summary>
        public int PupilHelp => G.Pupils / 2;
        /// <summary>그 나라에서 우리를 돕는 유력자의 수</summary>
        public int PatronsOf(string c) => G.Patrons.TryGetValue(c, out var v) ? v : 0;
        /// <summary>유력자가 교섭의 성과를 키우는 배율</summary>
        double Backing(string c) => 1 + PatronsOf(c) * .15;

        /// <summary>한 번 하고 나면 쉬어야 하는 턴</summary>
        static readonly Dictionary<string, int> Rests = new Dictionary<string, int> { ["abroad"] = 4, ["radio"] = 3, ["conf"] = 12, ["lobby"] = 3 };
        int RestLeft(string k) => G.Next.TryGetValue(k, out var t) ? Math.Max(0, t - G.Turn) : 0;
        void Rested(string k) { if (Rests.TryGetValue(k, out var n)) G.Next[k] = G.Turn + n; }

        /// <summary>지금 우리말 방송을 내보낼 수 있는 방송국이 있는가</summary>
        public bool OnAir(string l) => Pl(l).Radio > 0 && Year(G.Turn) >= Pl(l).Radio && !Risky(l);

        /// <summary>그곳에서 만날 수 있는 유력자의 나라. 유학은 어디서든 세 나라로 보낼 수 있다.</summary>
        public List<string> NationsFor(string k, string loc) => k == "abroad" ? Finale.Allies.Keys.ToList() : Finale.Allies.Keys.Where(c => Data.Tasks[c].Regions.Contains(Region(loc)) && PatronsOf(c) < PatronTop).ToList();

        /// <summary>임무의 대상을 부르는 말</summary>
        public string ArgName(string k, string a) => Data.Tasks[k].NeedsFaction != 0 ? Fac(a).Name : Data.Tasks[k].Nation != 0 ? $"{Finale.Allies[a].Name} {(k == "abroad" ? "대학교" : "유력자")}" : Data.Tasks[k].NeedsRich != 0 ? $"{Data.Economy.Rich[a].Job} {Data.Economy.Rich[a].Name}" : Name(a);

        /// <summary>교육과 외무의 일이 성공한 뒤 따라오는 것</summary>
        void SettleOutreach(Assignment x, TaskReport r)
        {
            switch (x.Kind)
            {
                case "lecture":
                    AddFavor(x.Location, 3); var near = G.Men.Where(m => m.Value.Status == Status.Hidden && m.Value.Location == x.Location).Select(m => m.Key).ToList();
                    if (near.Count == 0 || R.Next() >= .3 + PupilHelp * .02) break;
                    var i = R.Any(near); var p = Man(i); p.Status = Status.Found; p.Will = Math.Max(p.Will, 12);
                    r.Text += $" {Def(i).Role} <b>{Name(i)}</b>도 뒷자리에서 듣고 있었다."; r.Voice += $" {Def(i).Role} <b>{Name(i)}</b>도 와서 들었습니다. 만나 보시지요."; r.FaceExtra = i; break;
                case "radio": foreach (var l in Where.Where(l => Region(l) == "국내")) AddFavor(l, 2); break;
                case "rally": AddFavor(x.Location, 8); break;
                case "lobby": G.Patrons[x.Arg] = Math.Min(PatronTop, PatronsOf(x.Arg) + 1); break;
            }
        }

        /// <summary>효과표에 담기지 않는 소득</summary>
        string OutreachGain(string k) => k == "lecture" ? Up("동포 지지 +3") : k == "radio" ? Up("국내 모든 고을의 동포 지지 +2") : k == "rally" ? Up("동포 지지 +8") : k == "lobby" ? Up("그 나라에 얻는 지지 +15%") : "";
    }
}
