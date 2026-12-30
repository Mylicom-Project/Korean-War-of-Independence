using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IndependenceWar.Core
{
    /// <summary>
    /// 부대 전투의 규칙. 화면이 없어도 끝까지 돌아간다(자동 진행).
    /// 화면은 <see cref="IBattleView"/>로 연출을 받고, 플레이어의 명령은 공개 메서드로 내린다.
    /// </summary>
    public sealed partial class BattleSim
    {
        public readonly GameData Data;
        public readonly BattleDef Def;
        public readonly HexMap Map;
        public readonly List<BattleUnit> Units = new List<BattleUnit>();
        public readonly List<Hex> Spawn;
        readonly Rng rng;
        readonly IBattleView view;
        readonly BattleOptions opt;
        readonly List<Wave> waves;
        readonly TaskCompletionSource<BattleResult> end = new TaskCompletionSource<BattleResult>();
        int uid;
        bool done;

        public int Turn = 1, MaxTurn, Kills;
        /// <summary>D 배치, P 우리 차례, A 동료 차례, E 적의 차례</summary>
        public char Phase = 'D';
        public bool Busy, Auto;
        public readonly bool Surprise;
        /// <summary>win, lose 또는 null</summary>
        public string Outcome;

        static readonly int[][] DefaultSpawn = { new[] { 1, 4 }, new[] { 1, 2 }, new[] { 1, 6 }, new[] { 0, 3 }, new[] { 0, 5 }, new[] { 1, 5 }, new[] { 1, 3 }, new[] { 0, 4 }, new[] { 0, 2 }, new[] { 0, 6 } };

        public BattleSim(GameData data, BattleDef def, List<BattleUnit> squad, BattleOptions options, Rng random, IBattleView battleView)
        {
            Data = data; Def = def; opt = options; rng = random; view = battleView;
            Map = def.Map != null ? new HexMap(def.Map) : HexMap.Generate(def.Seed);
            MaxTurn = def.Turns > 0 ? def.Turns : 10;
            Surprise = def.Ambush != 0 || options.Ambush;
            waves = def.Waves.Select(w => new Wave { Turn = w.Turn, Foes = w.Foes }).ToList();
            Spawn = (def.Spawn ?? DefaultSpawn).Select(p => new Hex(p[0], p[1])).ToList(); if (squad.Count > Spawn.Count) Widen(squad.Count + 4);
            for (int i = 0; i < squad.Count; i++)
            {
                var u = squad[i];
                u.Id = ++uid; u.Side = 'P'; u.Facing = 1; u.MaxMen = u.Men; u.Pos = Spawn[i];
                Units.Add(u);
            }
            foreach (var f in def.Foes)
            {
                var p = new Hex(f.C, f.R);
                if (At(p) != null || Map.Ter(p).Cost > 50)
                {
                    var alt = Spread(p).Where(q => At(q) == null && Map.Ter(q).Cost < 50).ToList();
                    if (alt.Count > 0) p = alt[0];
                }
                if (def.Guard) // 지키는 적은 바로 옆의 좋은 자리를 먼저 차지한다
                    p = Map.Neighbors(p).Where(q => At(q) == null && Map.Ter(q).Cost < 50 && q.C >= p.C - 1).OrderByDescending(q => Strength(Map.Ter(q))).Select(q => Strength(Map.Ter(q)) > Strength(Map.Ter(p)) ? q : p).DefaultIfEmpty(p).First();
                var u = MakeFoe(f.Kind, p);
                if (!string.IsNullOrEmpty(f.Name)) u.Name = f.Name;
                if (def.Guard) u.Guard = 4;
                Units.Add(u);
            }
        }

        /// <summary>부대가 정해 둔 자리보다 많으면 가까운 땅부터 배치할 자리를 넓힌다. 적과는 되도록 두 칸을 띄운다.</summary>
        void Widen(int need)
        {
            var home = Spawn.ToList(); var foes = Def.Foes.Select(f => new Hex(f.C, f.R)).ToList(); var land = PathMap.Build(Map, home[0], 99, Map.BaseCost, null);
            foreach (int gap in new[] { 3, 2, 1 })
            {
                var more = Map.Cells().Where(p => land.Has(p) && !Spawn.Contains(p) && Map.At(p) != 'r' && foes.All(f => Hex.Distance(f, p) >= gap)).OrderBy(p => home.Min(h => Hex.Distance(h, p))).Take(need - Spawn.Count).ToList();
                Spawn.AddRange(more); if (Spawn.Count >= need) return;
            }
        }

        /// <summary>전투를 시작한다. 화면이 없으면 곧바로 끝까지 자동으로 싸운다.</summary>
        public Task<BattleResult> Run()
        {
            if (view == null) { Auto = true; Phase = 'P'; _ = AutoTurn(); }
            return end.Task;
        }

        BattleUnit MakeFoe(string kind, Hex p)
        {
            var f = Data.Army.Foes[kind];
            int n = Num.Round(f.Men * opt.FoeMen * Def.Scale * (.9 + rng.Next() * .2));
            int id = ++uid;
            var names = Data.Army.FoeNames;
            return new BattleUnit
            {
                Id = id, Side = 'E', Kind = kind, Name = f.Name, Power = f.Power, Range = f.Range, MinRange = f.MinRange, Move = f.Move, Gun = f.Gun, Shots = f.Shots,
                Horse = f.Horse != 0, Boss = f.Boss != 0, Toughness = f.Guard, Stats = f.Stats.Concat(new[] { 50, 50 }).ToArray(),
                Captain = string.IsNullOrEmpty(f.Rank) ? "" : $"{names[(id * 7 + (Def.Seed != 0 ? Def.Seed : 3)) % names.Length]} {f.Rank}",
                Men = n, MaxMen = n, Morale = f.Boss != 0 ? 95 : Fresh, Drill = 2, Pos = p, Facing = -1, Ops = f.Ops.ToList()
            };
        }

        // ── 살피기 ──
        public BattleUnit At(Hex p) => Units.Find(u => u.Alive && u.Pos == p);
        public List<BattleUnit> Live(char side) => Units.Where(u => u.Alive && u.Side == side).ToList();
        static char Foe(BattleUnit u) => u.Side == 'P' ? 'E' : 'P';
        static int Dist(BattleUnit a, BattleUnit b) => Hex.Distance(a.Pos, b.Pos);
        bool Within(Hex p, string kinds) => kinds.IndexOf(Map.At(p)) >= 0;

        int Cost(BattleUnit u, Hex p)
        {
            var t = Map.Ter(p);
            if (u.Light && t.Cost < 9) return Math.Min(t.Cost, Map.At(p) == 'r' ? 2 : 1);
            return u.Horse && Within(p, "fk") ? t.Cost + 1 : t.Cost;
        }

        PathMap Paths(BattleUnit u, Hex from, int limit, bool solid = true) =>
            PathMap.Build(Map, from, limit, p => Cost(u, p), solid ? p => { var o = At(p); return o != null && o.Side != u.Side; } : (Func<Hex, bool>)null);

        IEnumerable<Hex> Spread(Hex p) => PathMap.Build(Map, p, 9, Map.BaseCost, null).Entries.Select(e => e.Pos);

        /// <summary>이번 차례에 갈 수 있는 칸</summary>
        public PathMap Reach(BattleUnit u)
        {
            if (u.Pinned > 0) return PathMap.Single(u.Pos);
            var d = Paths(u, u.Pos, u.Move);
            d.Remove(d.Entries.Where(e => { var o = At(e.Pos); return o != null && o != u; }).Select(e => e.Pos).ToList());
            return d;
        }

        // ── 계산 ──
        double Attack(BattleUnit u) => (u.Stats[1] * .65 + u.Stats[0] * .35) * u.Power * (1 + u.Drill * .03) * (1 + u.Buff) * (u.Weakened > 0 ? .75 : 1)
            * (u.Morale < 30 ? .78 : .86 + u.Morale * .002) * (u.Side == 'E' ? opt.FoeAttack : 1);

        static double Defense(BattleUnit u) => (u.Stats[0] * .7 + u.Stats[2] * .3) * (1 + u.Drill * .03) * (u.Morale < 30 ? .85 : 1) * u.Toughness;

        static int Strength(Terrain t) => t.Cover + (t.High ? 30 : 0);

        // 지형의 힘. 받는 피해는 Terrain.Cover가 정한다.
        public const double HighFire = .35, LowFire = .25, ShelterFire = .15, LeastDamage = .2;

        /// <summary>낮은 곳을 내려다보는 자리인가</summary>
        bool Above(Hex a, Hex b) => Map.Ter(a).Height - Map.Ter(b).Height >= 1;

        /// <summary>그 자리에서 그 칸까지 닿는 거리. 고지의 소총은 낮은 곳으로 한 칸 더 쏜다. 기관총은 바로 앞만 쏜다.</summary>
        public int RangeAt(BattleUnit a, Hex from, Hex to) => a.Range + (a.Range >= 2 && a.Range < 5 && Above(from, to) ? 1 : 0);

        /// <summary>칸이 주는 이점과 불리함. 줄마다 하나씩</summary>
        public List<string> GroundNotes(Hex p, bool shooter = true)
        {
            var t = Map.Ter(p); var L = new List<string>();
            if (t.Cover != 0) L.Add($"받는 피해 {(t.Cover > 0 ? "-" : "+")}{Math.Abs(t.Cover)}%");
            if (t.High) { L.Add($"낮은 곳 공격 +{HighFire * 100:0}%"); L.Add($"낮은 곳에서 받는 피해 -{LowFire * 100:0}%"); if (shooter) L.Add("낮은 곳으로 사거리 +1"); }
            if (t.Shelter && shooter) L.Add($"숨어서 사격 +{ShelterFire * 100:0}%");
            return L;
        }

        /// <summary>예상 피해와 그 까닭</summary>
        /// <param name="rush">달려들어 치는 공격. 엄폐가 절반만 듣는다.</param>
        public Forecast Calc(BattleUnit a, BattleUnit t, double mult = 1, double morale = 0, Hex? from = null, Hex? targetAt = null, bool rush = false)
        {
            Hex F = from ?? a.Pos, T = targetAt ?? t.Pos;
            int d = Hex.Distance(F, T);
            Terrain tt = Map.Ter(T), ft = Map.Ter(F);
            var f = new Forecast { Distance = d };
            double k = mult, guard = 1;
            int cov = tt.Cover;
            bool shell = a.Artillery, over = shell && (cov > 0 || Above(T, F)); if (shell && cov > 0) cov = 0; else if (cov > 0 && rush) cov /= 2; // 포격은 엄폐를 무시하고, 돌격 앞에서는 엄폐가 절반만 듣는다
            if (cov != 0) { guard *= 1 - cov / 100.0; f.Reasons.Add($"{tt.Name}{(cov > 0 ? " 엄폐 -" : " +")}{Math.Abs(cov)}%"); }
            if (over) f.Reasons.Add("포격, 엄폐와 고지 무시");
            if (Above(T, F) && !shell) { guard *= 1 - LowFire; f.Reasons.Add($"높은 곳의 적 -{LowFire * 100:0}%"); }
            if (t.Defending) { guard *= .75; f.Reasons.Add("방어 -25%"); }
            if (t.Dug) { guard *= .5; f.Reasons.Add("참호 -50%"); }
            k *= Math.Max(LeastDamage, guard);
            if (Above(F, T) && !shell) { k *= 1 + HighFire; f.Reasons.Add($"고지에서 공격 +{HighFire * 100:0}%"); }
            if (ft.Shelter && !shell && (a.Range > 1 || a.Gun == "mg") && !rush) { k *= 1 + ShelterFire; f.Reasons.Add($"숨어서 사격 +{ShelterFire * 100:0}%"); }
            if (d > 2 && a.Range < 5) { k *= .85; f.Reasons.Add("먼 거리 -15%"); }
            int fl = Math.Min(2, Map.Neighbors(T).Count(n => { var x = At(n); return x != null && x != a && x.Side == a.Side; }));
            if (fl > 0) { k *= 1 + fl * .12; f.Reasons.Add($"협공 +{fl * 12}%"); }
            if (Surprise && t.Side == 'E' && Turn == 1) { k *= 1.2; f.Reasons.Add("기습 +20%"); }
            f.Damage = Math.Max(1, 1.95 * Math.Sqrt(a.Men) * Attack(a) / Defense(t) * k);
            f.Morale = Math.Min(60, f.Damage / t.MaxMen * 62 + morale);
            return f;
        }

        bool InRange(BattleUnit a, Hex from, Hex to) { int d = Hex.Distance(from, to); return a.Power > 0 && d <= RangeAt(a, from, to) && d >= Math.Max(1, a.MinRange); }
        public bool CanHit(BattleUnit a, BattleUnit t, Hex? from = null)
        {
            Hex F = from ?? a.Pos;
            return InRange(a, F, t.Pos) && !(t.Hidden > 0 && Hex.Distance(F, t.Pos) > 1);
        }
        public bool CanCounter(BattleUnit t, BattleUnit a) => t.Alive && t.Pinned == 0 && !t.Confused && !(Surprise && t.Side == 'E' && Turn == 1) && CanHit(t, a);

        // ── 연출 도우미 ──
        Task Wait(int ms) => view?.Wait(ms) ?? Task.CompletedTask;
        void Fx(string s) => view?.Fx(s);
        void Float(BattleUnit u, string t, string c, bool big = false) => view?.Float(u, t, c, big);
        Task Banner(string a, string b, string tone) => view?.Banner(a, b, tone) ?? Task.CompletedTask;
        void Changed() => view?.Changed();

        // ── 움직임과 공격 ──
        public async Task<bool> MoveUnit(BattleUnit u, List<Hex> path)
        {
            foreach (var p in path)
            {
                if (view != null) await view.Step(u, u.Pos, p);
                u.Pos = p;
                foreach (var w in Units.ToList())
                {
                    if (!w.Alive || w.Hidden == 0 || w.Side == u.Side || Dist(w, u) > Math.Min(2, w.Range)) continue;
                    w.Hidden = 0;
                    Fx("whistle"); Float(w, "매복!", "#e6d49a", true);
                    await Wait(260);
                    await Fire(w, u, 1.7, 16, false);
                    if (u.Alive) { u.Pinned = u.Side == 'P' ? 2 : 1; Float(u, "발이 묶임", "#e59a7c"); }
                    return u.Alive;
                }
            }
            return true;
        }

        async Task Hurt(BattleUnit t, double damage, double morale = 0, bool critical = false)
        {
            int dmg = Math.Min(t.Men, Math.Max(1, Num.Round(damage)));
            t.Men -= dmg;
            t.Morale = Num.Clamp(t.Morale - morale, 0, 100);
            view?.Hit(t, dmg, critical);
            if (t.Men > 0 && t.Morale <= 0) { t.Left = t.Men; t.Men = 0; t.Routed = true; Float(t, "철수", "#e59a7c", true); }
            if (t.Men > 0) return;
            if (!t.Routed) Float(t, "궤멸", "#f0c878", true);
            if (t.Side == 'E') Kills++;
            foreach (var a in Live(t.Side)) if (Dist(a, t) <= 2) a.Morale = Num.Clamp(a.Morale - (t.Boss || t.Hero ? 14 : 7), 1, 100);
            foreach (var a in Live(Foe(t))) a.Morale = Num.Clamp(a.Morale + (Dist(a, t) <= 2 ? 6 : 2), 0, 100);
            if (view != null) await view.Fall(t);
        }

        public async Task Fire(BattleUnit a, BattleUnit t, double mult = 1, double morale = 0, bool counter = true, double counterMult = .5, bool quick = false, bool rush = false)
        {
            var f = Calc(a, t, mult, morale, null, null, rush);
            bool melee = f.Distance == 1 && a.Range == 1 && a.Gun != "mg";
            if (view != null) await view.Shoot(a, t, melee, quick);
            bool crit = rng.Next() < .08 + (a.Stats[1] - 60) * .002;
            if (t.Alive) a.Morale = Num.Clamp(a.Morale + 2, 0, 100);
            await Hurt(t, f.Damage * (.9 + rng.Next() * .2) * (crit ? 1.35 : 1), f.Morale * (crit ? 1.2 : 1), crit);
            await Wait(quick ? 60 : 200);
            if (view != null) await view.ShootEnd(a, t, melee, quick);
            if (counter && CanCounter(t, a)) { await Wait(120); Float(t, "반격", "#e6c4a4"); await Fire(t, a, counterMult, 0, false); }
        }

        // ── 승패 ──
        public bool Judge()
        {
            if (Outcome != null) return true;
            bool win = MoraleOf('E') <= 0, lose = MoraleOf('P') <= 0;
            if (!win && !lose) return false;
            Outcome = win ? "win" : "lose";
            return true;
        }

        /// <summary>병력을 모두 잃으면 전군의 사기가 이만큼 내려간다.</summary>
        public const double LossToll = 60;
        const int Fresh = 82; // 갓 들어온 적 부대의 사기

        /// <summary>전군의 사기. 남은 부대의 평균 사기에서 잃은 병력만큼 뺀다. 0이 되면 병력이 남아 있어도 철수한다. 오고 있는 증원도 함께 센다.</summary>
        public double MoraleOf(char side)
        {
            double coming = side == 'E' ? waves.Where(w => w.Turn > Turn).Sum(w => w.Foes.Sum(f => Data.Army.Foes[f.Kind].Men)) * opt.FoeMen * Def.Scale : 0;
            var live = Live(side); double men = live.Sum(u => u.Men), all = Units.Where(u => u.Side == side).Sum(u => u.MaxMen) + coming;
            if (men + coming <= 0) return 0;
            return Num.Clamp((live.Sum(u => u.Morale * u.Men) + Fresh * coming) / (men + coming) - (1 - (men + coming) / all) * LossToll, 0, 100);
        }

        /// <summary>전투가 끝났을 때 진 쪽에 남아 있는 병력</summary>
        public int Remaining(char side) => Live(side).Sum(u => u.Men);

        void CheckTurnLimit()
        {
            if (Outcome != null || Turn <= MaxTurn) return;
            Outcome = "lose";
        }

        public string ObjectiveText() => $"적을 모두 물리치거나 사기를 0으로 꺾는다 ({Math.Max(0, MaxTurn - Turn + 1)}차례 안에)";

        // ── 특수작전 ──
        Hex? ChargeSpot(BattleUnit u, BattleUnit t, int m)
        {
            var d = Paths(u, u.Pos, m + 1);
            var spots = Map.Neighbors(t.Pos).Where(n => (d.Has(n) && At(n) == null) || n == u.Pos).OrderBy(n => Hex.Distance(u.Pos, n)).ToList();
            return spots.Count > 0 ? spots[0] : (Hex?)null;
        }

        public Hex? ChargeFrom(BattleUnit u, BattleUnit t, string op) => ChargeSpot(u, t, Data.Army.Ops[op].Range);
        public int OpRange(BattleUnit u, string k) { int r = Data.Army.Ops[k].Range; return r == 0 || k == "suppress" && u.Gun == "mg" ? u.Range : r; }

        public List<BattleUnit> Targets(BattleUnit u, string k)
        {
            var o = Data.Army.Ops[k];
            int R = OpRange(u, k);
            if (o.On == "foe")
                return Live(Foe(u)).Where(f =>
                {
                    int d = Dist(u, f);
                    if (k == "focus") return CanHit(u, f);
                    if ((f.Hidden > 0 && d > 1) || d > R) return false;
                    if (k == "charge" || k == "break") return ChargeSpot(u, f, o.Range).HasValue;
                    return true;
                }).ToList();
            if (o.On == "ally")
                return Live(u.Side).Where(a => Dist(a, u) <= R && (k == "relay" ? a != u && a.Acted && !a.Ai : a.Men < a.MaxMen)).ToList();
            return new List<BattleUnit> { u };
        }

        /// <summary>쓸 수 없는 까닭. 쓸 수 있으면 빈 글자</summary>
        public string OpBlocked(BattleUnit u, string k)
        {
            var o = Data.Army.Ops[k];
            if (u.Cooldown(k) > 0) return $"{u.Cooldown(k)}차례 뒤";
            if (o.Arm != null && u.Kind != o.Arm) return "기마 부대만";
            if (k == "ambush" && !Within(u.Pos, "fkhv")) return "숲·민가·고지에서";
            return o.On != "self" && Targets(u, k).Count == 0 ? "대상 없음" : "";
        }

        public static int ConfuseChance(BattleUnit u, BattleUnit t) => Num.Round(ConfuseRaw(u, t));
        static double ConfuseRaw(BattleUnit u, BattleUnit t) => Num.Clamp(62 + (u.Stats[2] - t.Stats[2]) * 1.2, 25, 95);
        public static double SnipeMorale(BattleUnit u) => 22 + Math.Max(0, u.Stats[1] - 60) * .4 + (u.Sniper ? 6 : 0);
        public static double BombDamage(BattleUnit u, BattleUnit t) => 15 + u.Stats[1] * .08;

        public async Task UseOp(BattleUnit u, BattleUnit t, string k)
        {
            var sk = Data.Army.Ops[k];
            bool P = u.Side == 'P';
            if (view != null)
            {
                if (u.PersonId != "") await view.CutIn(u, sk.Name);
                else { Float(u, sk.Name, "#f0c878", true); Fx("skill"); await Wait(420); }
            }
            u.Cooldowns[k] = sk.Cooldown;
            switch (k)
            {
                case "focus": await Fire(u, t, 1.35, 4, false); break;
                case "relay": t.Moved = t.Acted = t.Defending = false; Float(t, "재행동", "#c4d8e4"); Fx("good"); break;
                case "charge":
                case "break":
                    var c = ChargeSpot(u, t, sk.Range);
                    if (c.HasValue) await MoveUnit(u, Paths(u, u.Pos, sk.Range + 1).PathTo(c.Value));
                    if (u.Alive && u.Pinned == 0 && Dist(u, t) == 1)
                    {
                        int rng0 = u.Range; string gun0 = u.Gun;
                        u.Range = 1; u.Gun = "sword";
                        Fx("cheer");
                        await Fire(u, t, k == "charge" ? 1.8 : 1.6, 12, k == "charge", .35, false, true);
                        u.Range = rng0; u.Gun = gun0;
                    }
                    break;
                case "rally":
                    foreach (var a in Live(u.Side)) if (Dist(a, u) <= 2) { a.Morale = Num.Clamp(a.Morale + 20, 0, 100); a.Buff = .15; Float(a, "사기 +20", "#bcd3b2"); }
                    Fx("heal");
                    break;
                case "suppress":
                    await Fire(u, t, .85, 5, false);
                    if (t.Alive) { t.Pinned = P ? 1 : 2; Float(t, "제압", "#e59a7c"); }
                    break;
                case "snipe":
                    if (view != null) await view.Snipe(u, t);
                    double g = SnipeMorale(u);
                    t.Weakened = 2;
                    await Hurt(t, Math.Max(3, t.Men * .06), g, true);
                    if (t.Alive) Float(t, $"사기 -{Num.Round(g)}", "#e59a7c");
                    break;
                case "confuse":
                    bool ok = rng.Next() * 100 < ConfuseRaw(u, t);
                    if (ok) { t.Confused = true; t.Morale = Num.Clamp(t.Morale - 10, 1, 100); Float(t, "혼란", "#b9a6c9", true); } else Float(t, "간파당함", "#cfd8da");
                    Fx(ok ? "good" : "miss"); await Wait(420);
                    break;
                case "medic":
                    int heal = Math.Min(Num.Round((t.MaxMen - t.Men) * .4), t.MaxMen - t.Men);
                    t.Men += heal; if (heal > 0) Float(t, $"+{heal}", "#bcd3b2");
                    Fx("heal");
                    break;
                case "dig": u.Dug = true; Float(u, "참호", "#b4cbd9"); Fx("stamp"); break;
                case "ambush": u.Hidden = 3; Float(u, "몸을 숨겼다", "#b4cbd9"); Fx("paper"); break;
                case "joint":
                    foreach (var a in Live(u.Side)) if (t.Alive && a.Hidden == 0 && (a == u || CanHit(a, t))) await Fire(a, t, a == u ? 1 : .6, 0, false, .5, true);
                    break;
                case "bomb":
                    if (view != null) await view.Throw(u, t);
                    foreach (var f in Live(Foe(u))) if (Dist(f, t) <= 1) await Hurt(f, (15 + u.Stats[1] * .08) * (f == t ? 1 : .7), 12);
                    break;
            }
            u.Acted = true;
        }

        // ── 차례 ──
        void Begin(char side)
        {
            foreach (var u in Live(side))
            {
                u.Moved = u.Acted = u.Defending = u.Dug = false; u.Buff = 0;
                foreach (var k in u.Cooldowns.Keys.ToList()) if (u.Cooldowns[k] > 0) u.Cooldowns[k]--;
                if (u.Weakened > 0) u.Weakened--;
                if (u.Hidden > 0) u.Hidden--;
                if (side == 'P' && u.Confused) { u.Acted = u.Moved = true; u.Confused = false; Float(u, "혼란", "#b9a6c9"); }
            }
        }

        async Task SpawnWave()
        {
            foreach (var w in waves)
            {
                if (w.Turn != Turn || w.Done) continue;
                w.Done = true;
                Fx("whistle"); await Banner("적 증원", "새 부대가 전장에 들어온다", "red");
                foreach (var f in w.Foes)
                {
                    var p = new Hex(f.C, f.R);
                    if (At(p) != null || Map.Ter(p).Cost > 50)
                    {
                        var free = Spread(p).Where(q => At(q) == null).ToList();
                        if (free.Count == 0) continue;
                        p = free[0];
                    }
                    Units.Add(MakeFoe(f.Kind, p));
                }
            }
        }

        public async Task EndTurn()
        {
            if (Busy || Phase != 'P') return;
            Busy = true; Phase = 'A'; Changed();
            if (view != null)
            {
                var al = Live('P').Where(u => u.Ai && !(u.Acted && u.Moved)).ToList();
                if (al.Count > 0)
                {
                    await Banner("동료 부대", "", "blue");
                    foreach (var u in al) { if (Outcome != null) break; if (u.Alive) { await Act(u); await Wait(80); } Judge(); }
                }
            }
            Phase = 'E';
            foreach (var u in Live('P')) if (!u.Acted && u.Power > 0 && u.Hidden == 0) u.Defending = true;
            Changed();
            if (!Judge())
            {
                Begin('E');
                if (!(Surprise && Turn == 1))
                {
                    await Banner("적의 차례", "", "red");
                    foreach (var u in Live('E').OrderBy(x => x.Pos.C).ToList())
                    {
                        if (Outcome != null) break;
                        if (u.Power > 0 && u.Alive) { await Act(u); await Wait(110); Judge(); }
                        u.Confused = false;
                        if (u.Pinned > 0) u.Pinned--;
                    }
                }
                else await Banner("기습 성공", "적이 한 차례 움직이지 못한다", "blue");
            }
            if (Outcome == null) { Turn++; CheckTurnLimit(); }
            if (Outcome == null)
            {
                await SpawnWave(); Begin('P');
                foreach (var u in Live('P')) if (u.Pinned > 0) u.Pinned--;
                Phase = 'P';
                await Banner($"{Turn}번째 차례", ObjectiveText(), "blue");
            }
            Busy = false; Changed();
            if (Outcome != null) { await Finish(); return; }
            if (Auto) await AutoTurn();
        }

        public async Task AutoTurn()
        {
            if (Busy || Phase != 'P' || Outcome != null) return;
            Busy = true; Changed();
            foreach (var u in Live('P').OrderBy(x => x.Ops.Contains("relay")).ToList())
            {
                if (Outcome != null || !Auto) break;
                if (!u.Acted || !u.Moved) { await Act(u); await Wait(80); }
                Judge();
            }
            Busy = false;
            if (Outcome != null) { await Finish(); return; }
            if (Auto) await EndTurn(); else Changed();
        }

        public async Task Finish(bool retreat = false)
        {
            if (done) return;
            done = true; Busy = true;
            if (retreat) Outcome = "lose";
            Changed();
            bool win = Outcome == "win";
            if (view != null) await view.Finish(win, retreat);
            var ours = Units.Where(u => u.Side == 'P').ToList();
            end.TrySetResult(new BattleResult
            {
                Win = win, Retreat = retreat, Kills = Kills,
                Lost = ours.Where(u => u.Kind != "ally" && !u.Guest).Sum(u => Math.Max(0, u.MaxMen - (u.Routed ? u.Left : Math.Max(0, u.Men)))),
                Routed = ours.Where(u => u.Routed && u.PersonId != "").Select(u => u.PersonId).ToList(),
                Down = ours.Where(u => !u.Alive && u.PersonId != "").Select(u => u.PersonId).ToList()
            });
        }
    }
}
