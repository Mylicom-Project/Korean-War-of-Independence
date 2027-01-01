using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>
    /// 게임의 시작점. 데이터를 읽고 첫 화면, 전략 화면, 전투를 오간다.
    /// 규칙(GameSession)이 화면에 부탁하는 일은 모두 이곳을 거친다.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameApp : MonoBehaviour, IGameView
    {
        public GameData Data { get; private set; }
        public GameSession Game { get; private set; }
        public AudioManager Audio { get; private set; }
        public Dialogs Dialogs { get; private set; }
        public CampView Camp { get; private set; }
        public BattleView Battle { get; private set; }
        public readonly Clock Clock = new Clock();
        public VisualElement Root { get; private set; }

        VisualElement titleScreen, toast, card, curtain, curtainRule;
        Label toastText, cardText, curtainDate, curtainName, curtainText; int curtainTurn;
        Button continueButton;
        float toastUntil;
        public bool AtTitle => !titleScreen.ClassListContains("hidden");

        void Start()
        {
            Application.targetFrameRate = 60;
            Ui.App = this;
            Data = GameAssets.LoadData(); SaveStore.Adopt();
            Audio = gameObject.AddComponent<AudioManager>();
            if (!FindAnyObjectByType<AudioListener>()) gameObject.AddComponent<AudioListener>();

            // 미리 굽지 않은 글자(직접 지은 이름 등)는 이 예비 글꼴이 그린다
            var spare = UnityEngine.TextCore.Text.FontAsset.CreateFontAsset(Resources.Load<Font>("Fonts/Paperlogy-5Medium")); spare.hideFlags = HideFlags.DontSave;
            var texts = GetComponent<UIDocument>().panelSettings.textSettings; var body = Resources.Load<UnityEngine.TextCore.Text.FontAsset>("Fonts/Body"); if (texts) texts.defaultFontAsset = body; if (texts) texts.fallbackFontAssets = new System.Collections.Generic.List<UnityEngine.TextCore.Text.FontAsset> { spare };
            var doc = GetComponent<UIDocument>().rootVisualElement;
            doc.panel.visualTree.style.unityFontDefinition = FontDefinition.FromSDFFont(body); // 펼침 목록처럼 화면 틀 밖에 뜨는 글
            doc.styleSheets.Add(Resources.Load<StyleSheet>("UI/Game"));
            Root = El("root"); doc.Add(Root);
            BuildTitle();
            Battle = gameObject.AddComponent<BattleView>(); Battle.Init(this);
            Camp = new CampView(this); Root.Add(Camp.Element);
            Dialogs = new Dialogs(Root);
            card = El("fill tcard", cardText = Text("", "m")); card.pickingMode = PickingMode.Ignore; Root.Add(card);
            curtain = El("fill curtain hidden", curtainDate = Text("", "strong d"), curtainName = Text("", "n"), curtainRule = El("r"), curtainText = Text("", "t")); curtain.pickingMode = PickingMode.Position; Root.Add(curtain);
            toastText = Text("", "frame"); toast = El("toast", toastText); toast.pickingMode = PickingMode.Ignore; Root.Add(toast);
            Root.RegisterCallback<PointerDownEvent>(_ => HideToast(), TrickleDown.TrickleDown); // 가운데를 가리므로 어디든 누르면 바로 걷힌다
            BindTooltip(); Pointer.Clear(); Pointer.Show("arrow"); Root.RegisterCallback<PointerMoveEvent>(e => mouse = e.position, TrickleDown.TrickleDown);
            ToTitle();
            if (!SaveStore.Noticed) Run(Notice());
        }

        /// <summary>처음 켰을 때의 안내문. 확인을 눌러야 걷히고, 그 뒤로는 다시 보이지 않는다.</summary>
        async Task Notice()
        {
            await Dialogs.Show("안내", "", null, new[] { Text(HelpText.Notice, "p") }, new List<Choice> { new Choice("확인", style: Choice.Must) });
            SaveStore.Noticed = true;
        }

        /// <summary>마우스를 올리면 짧은 설명을 띄운다.</summary>
        void BindTooltip()
        {
            var tip = Text("", "tooltip frame hidden"); Root.Add(tip);
            Root.RegisterCallback<PointerMoveEvent>(e =>
            {
                var v = e.target as VisualElement; while (v != null && string.IsNullOrEmpty(v.tooltip)) v = v.parent;
                tip.EnableInClassList("hidden", v == null); if (v == null) return;
                tip.text = v.tooltip; tip.BringToFront(); var r = v.worldBound; float w = Root.resolvedStyle.width;
                tip.style.left = Mathf.Clamp(r.x, 8, Mathf.Max(8, w - 350));
                if (r.y > Root.resolvedStyle.height * .6f) { tip.style.top = StyleKeyword.Auto; tip.style.bottom = Root.resolvedStyle.height - r.y + 6; } else { tip.style.bottom = StyleKeyword.Auto; tip.style.top = r.yMax + 6; }
            });
            Root.RegisterCallback<PointerDownEvent>(_ => tip.AddToClassList("hidden"), TrickleDown.TrickleDown);
        }

        Vector2 mouse;
        /// <summary>마우스 밑에 있는 것에 맞춰 커서를 바꾼다. 화면이 저절로 바뀌어도 맞도록 매번 본다.</summary>
        void DressPointer() => Pointer.Show(Covered ? "arrow" : Battle.Dragging || Camp.Dragging ? "grab" : Pointer.Pressable(Root.panel, mouse) ? "point" : Battle.Targeting && !Dialogs.IsOpen ? "target" : "arrow");
        void OnDestroy() => Pointer.Clear();

        void Update()
        {
            Clock.Tick(Time.deltaTime); DressPointer();
            if (toastUntil > 0 && Time.time > toastUntil) HideToast();
            bool typing = Root.panel?.focusController?.focusedElement is VisualElement f && (f is TextField || f.GetFirstAncestorOfType<TextField>() != null);
            if (Covered) return;
            if (Dialogs.IsOpen) Dialogs.Keys(typing);
            else if (Battle.Active) Battle.Keys();
            else if (Camp.Visible) Camp.Keys();
        }

        // ── 첫 화면 ──
        void BuildTitle()
        {
            titleScreen = Image(GameAssets.Scene("title"), "fill title"); titleScreen.pickingMode = PickingMode.Position; titleScreen.Add(new Motes("dust"));
            continueButton = Btn("이어 하기", () => Run(Continue()), "tbtn");
            titleScreen.Add(El("title-in", Text("1920", "title-year strong"), Text("대한독립전쟁", "title-name strong"), El("title-rule"), Text("사람을 모으고, 뜻을 모아, 나라를 되찾는다.", "title-sub strong"),
                El("title-menu", continueButton, Btn("새 이야기", () => Run(NewGame()), "tbtn"), Btn("하는 법", () => Run(Help()), "tbtn"))));
            var sound = SoundButton(); sound.RemoveFromClassList("btn"); sound.AddToClassList("tbtn"); titleScreen.Add(El("title-set", WindowButton(), sound));
            Root.Add(titleScreen);
        }

        /// <summary>전체 화면과 창 모드를 오간다.</summary>
        void SwitchWindow() { if (Window.Fixed) Toast("화면 전환은 빌드한 게임에서 된다"); else Window.Toggle(); }
        Button WindowButton() { var b = Btn(Window.Label, SwitchWindow, "tbtn sm"); b.schedule.Execute(() => b.text = Window.Label).Every(300); return b; }

        public Button SoundButton()
        {
            Button b = null;
            b = Btn("", () => { Audio.Toggle(); b.text = Audio.Muted ? "소리 켜기" : "소리 끄기"; }, "btn sm");
            b.text = Audio.Muted ? "소리 켜기" : "소리 끄기";
            b.schedule.Execute(() => b.text = Audio.Muted ? "소리 켜기" : "소리 끄기").Every(500);
            return b;
        }

        public void ToTitle()
        {
            Game = null;
            titleScreen.RemoveFromClassList("hidden"); Camp.Visible = false;
            continueButton.EnableInClassList("hidden", !SaveDialog.Any(this)); // 읽을 수 있는 기록이 있을 때만 단추를 보인다
            Audio.Play("title");
        }

        void EnterCamp()
        {
            titleScreen.AddToClassList("hidden"); Audio.Play("camp");
            Camp.Reset(); Camp.Visible = true; Render();
        }

        static int Seed() => unchecked((int)DateTime.Now.Ticks);

        async Task NewGame()
        {
            if (!await SaveDialog.MayReplaceAuto(this)) return;
            var o = await NewGameWizard.Run(this); if (o != null) await StartGame(o);
        }

        public async Task StartGame(NewGameOptions o)
        {
            Game = new GameSession(Data, this, Seed()); Game.Create(o);
            EnterCamp();
            await Game.Begin();
        }

        async Task Continue()
        {
            int n = await SaveDialog.Pick(this, "이어 하기", "이어 할 이야기를 고른다. 어느 것을 골라도 그 뒤의 진행은 자동 저장에 남는다.", false);
            if (n == SaveStore.Auto || n > 0 && await SaveDialog.MayReplaceAuto(this)) Load(n);
        }

        public void Load(int at)
        {
            var g = new GameSession(Data, this, Seed()); var s = SaveStore.Read(at);
            if (s == null || !g.Restore(s)) { Toast("기록을 읽을 수 없다"); return; }
            Game = g; EnterCamp();
        }

        async Task SaveAs()
        {
            int n = await SaveDialog.Pick(this, "저장한다", "지금 이야기를 남길 자리를 고른다. 자동 저장은 턴마다 바뀌지만, 이 자리의 기록은 다시 저장할 때까지 그대로 남는다.", true);
            if (n > 0) Toast(SaveStore.Write(n, Game.Serialize()) ? $"{n}번 자리에 저장했다" : "저장하지 못했다");
        }

        public Task Help()
        {
            var body = new List<VisualElement>();
            foreach (var (t, d) in HelpText.Sections) { body.Add(Text(t, "h3")); body.Add(Text(d)); }
            return Dialogs.Show("하는 법", "", null, body, new List<Choice> { Choice.Close("알겠다") }, "wide");
        }

        public async Task Menu()
        {
            if (Game.Busy || Dialogs.IsOpen) return;
            int i = await Dialogs.Show("메뉴", "", null, new VisualElement[0], new List<Choice> { Choice.Close("계속한다"), new Choice("저장한다"), new Choice("하는 법"), new Choice(Audio.Muted ? "소리 켜기" : "소리 끄기"), new Choice(Window.Label), new Choice("저장하고 처음 화면으로"), new Choice("저장하고 게임을 끝낸다") }, "nar");
            if (i == 1) await SaveAs();
            if (i == 2) await Help();
            if (i == 3) Audio.Toggle();
            if (i == 4) SwitchWindow();
            if (i == 5) { Save(); ToTitle(); }
            if (i == 6)
            {
                Save();
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        // ── 규칙이 부탁하는 일 ──
        public bool Headless => false;
        public Task<int> Ask(ModalRequest r) => Dialogs.Ask(r);
        public Task<bool> Muster(MusterPlan plan) => MusterDialog.Run(this, plan);

        public Task<bool> Haul(HaulPlan plan) => HaulDialog.Run(this, plan);

        public Task<List<string>> PickFounders(List<string> people, int min) => Forms.PickFounders(this, people, min);

        public async Task<string> AskFactionName(string suggested)
        {
            var f = new TextField("단체 이름") { value = suggested, maxLength = 10 };
            await Dialogs.Show("단체의 이름을 짓는다", "", null, new VisualElement[] { Text("깃발에 적을 이름이다."), f }, new List<Choice> { new Choice("이 이름으로 세운다") });
            return CleanName(f.value, suggested);
        }

        /// <summary>글자 꾸밈 표시로 읽힐 수 있는 글자를 걷어 낸다.</summary>
        public static string CleanName(string s, string fallback)
        {
            var t = new string((s ?? "").Where(c => c != '<' && c != '>' && !char.IsControl(c)).ToArray()).Trim();
            return t == "" ? fallback : t;
        }

        public async Task<BattleResult> Fight(BattleDef def, List<BattleUnit> squad, BattleOptions options, Rng rng)
        {
            await Cover(def.Date, def.Name, string.IsNullOrEmpty(def.Desc) ? "전장으로 향한다." : def.Desc); if (!this) return null;
            Camp.Visible = false;
            try { return await Battle.Fight(def, squad, options, rng); }
            finally { if (this) { Camp.Visible = true; Run(Reveal(.45f)); } }
        }

        // ── 장면을 바꾸는 막 ──
        /// <summary>막이 화면을 가리고 있다. 그동안 단추와 글쇠를 받지 않는다.</summary>
        public bool Covered { get; private set; }

        /// <summary>막을 내린다. 다 덮인 뒤에 끝나므로, 그다음에 화면을 바꾸면 준비하는 모습이 보이지 않는다.</summary>
        public async Task Cover(string date = "", string name = "", string text = "", float seconds = .35f)
        {
            int turn = ++curtainTurn; Covered = true; curtainDate.text = date ?? ""; curtainName.text = name; curtainText.text = text;
            curtainRule.style.display = name == "" ? DisplayStyle.None : DisplayStyle.Flex; curtainRule.style.width = 0;
            curtain.style.opacity = 0; curtain.RemoveFromClassList("hidden"); curtain.BringToFront();
            await Clock.Tween(seconds, k => { if (turn == curtainTurn) curtain.style.opacity = k; });
            if (name != "") _ = Clock.Tween(3.2f, k => { if (turn == curtainTurn) curtainRule.style.width = 360 * (1 - (1 - k) * (1 - k)); });
        }

        /// <summary>막을 걷는다. 새 화면이 몇 장 그려진 뒤에 걷기 시작한다.</summary>
        public async Task Reveal(float seconds = .8f)
        {
            int turn = curtainTurn; if (!Covered) return;
            for (int i = 0; i < 3; i++) await Clock.Wait(0);
            if (!this || turn != curtainTurn) return;
            await Clock.Tween(seconds, k => { if (turn == curtainTurn) curtain.style.opacity = 1 - k * k * (3 - 2 * k); });
            if (this && turn == curtainTurn) { curtain.AddToClassList("hidden"); Covered = false; }
        }

        public async Task TurnCard()
        {
            cardText.text = GameSession.WhenOf(Game.G.Turn); Audio.Fx("turn");
            card.AddToClassList("on"); await Clock.Wait(.85f); card.RemoveFromClassList("on"); await Clock.Wait(.2f);
        }

        public void Render() { if (Game != null) Camp.Render(); }
        public void Toast(string text)
        {
            toastText.text = text; toast.BringToFront(); toast.AddToClassList("on");
            toastUntil = Time.time + Mathf.Clamp(System.Text.RegularExpressions.Regex.Replace(text, "<[^>]+>", "").Length * .09f, 2.2f, 7f); // 소득과 손실까지 읽을 만큼 띄워 둔다
        }
        void HideToast() { toastUntil = 0; toast.RemoveFromClassList("on"); }
        /// <summary>창이 새로 떠도 아직 읽지 못한 결과가 뒤로 숨지 않게 한다.</summary>
        public void KeepToast() { if (toastUntil > 0) toast.BringToFront(); }
        public void Fx(string s) => Audio.Fx(s);
        public void Music(string t) => Audio.Play(t);
        public void Pop(string key, int value) => Camp.Pop(key, value);
        public void Save() { if (Game?.G != null && !Game.G.Over && !SaveStore.Write(SaveStore.Auto, Game.Serialize())) Toast("자동 저장을 하지 못했다"); }
        /// <summary>끝난 이야기의 자동 저장을 비운다. 직접 저장한 기록은 남는다.</summary>
        public void ClearSave() => SaveStore.Delete(SaveStore.Auto);
    }
}
