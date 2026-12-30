using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using IndependenceWar.Core;
using UnityEngine.UIElements;
using static IndependenceWar.Ui;

namespace IndependenceWar
{
    /// <summary>저장 자리를 보여 주고 하나를 고르게 한다. 자동 저장은 읽을 때만 맨 위에 나온다. 이미 찬 자리에 쓸 때는 한 번 더 묻는다.</summary>
    static class SaveDialog
    {
        static SaveSummary Look(GameApp app, int slot) => SaveStore.Exists(slot) ? GameSession.Summarize(app.Data, SaveStore.Read(slot) ?? "") : null;
        static string Title(SaveSummary s) => $"{s.Name}, {s.Side}{(s.Post != "" ? " " + s.Post : "")}";
        static string Detail(SaveSummary s, int slot) => $"{s.Date}, {s.Location}, {s.Difficulty}\n{SaveStore.When(slot):yyyy-MM-dd HH:mm} 저장";

        /// <summary>이어 할 수 있는 기록이 하나라도 있는가</summary>
        public static bool Any(GameApp app) => Enumerable.Range(SaveStore.Auto, SaveStore.Slots + 1).Any(n => Look(app, n) != null);

        /// <summary>고른 자리의 번호. 돌아가면 -1</summary>
        /// <param name="write">true면 쓸 자리를, 아니면 읽을 기록을 고른다</param>
        public static async Task<int> Pick(GameApp app, string title, string note, bool write)
        {
            while (true)
            {
                int first = write ? 1 : SaveStore.Auto, last = SaveStore.Slots; var looks = new Dictionary<int, SaveSummary>(); var cs = new List<Choice>();
                for (int n = first; n <= last; n++)
                {
                    bool auto = n == SaveStore.Auto, full = SaveStore.Exists(n); var s = looks[n] = Look(app, n); string head = auto ? $"<color={Ko.Gold}>자동 저장</color>  " : $"{n}. ", wide = auto ? "auto " : "";
                    cs.Add(s != null ? new Choice(head + Title(s), Detail(s, n), style: wide)
                        : new Choice(head + (full ? "읽을 수 없는 기록" : "빈자리"), full ? $"{SaveStore.When(n):yyyy-MM-dd HH:mm} 저장\n이어 할 수 없다" : auto ? "턴을 마칠 때마다 이 자리에 저장된다" : "아직 저장한 이야기가 없다", !write, style: wide + Choice.Keep));
                }
                cs.Add(Choice.Close("돌아간다"));
                int slot = await app.Dialogs.Show(title, "", null, new VisualElement[] { Text(note, "tip") }, cs, "mid slots", true) + first;
                if (slot > last) return -1;
                if (!write || !SaveStore.Exists(slot)) return slot;
                var old = looks[slot]; if (await Sure(app, $"{slot}번 자리에 덮어쓸까", old, slot, "덮어쓰면 이 기록은 되돌릴 수 없다.", "덮어쓴다")) return slot;
            }
        }

        static async Task<bool> Sure(GameApp app, string title, SaveSummary old, int slot, string warn, string yes)
        {
            var body = new VisualElement[] { Text(old != null ? $"<b>{Title(old)}</b>\n{Detail(old, slot)}" : "읽을 수 없는 기록이 들어 있다.", "p"), Text(warn, "warn") };
            return await app.Dialogs.Show(title, "", null, body, new List<Choice> { new Choice(yes, style: Choice.Do), Choice.Close("돌아간다") }, "nar") == 0;
        }

        /// <summary>다른 이야기를 시작하면 자동 저장이 덮인다. 따로 저장해 두지 않은 이야기면 먼저 묻는다.</summary>
        public static async Task<bool> MayReplaceAuto(GameApp app)
        {
            var old = Look(app, SaveStore.Auto); if (old == null || !SaveStore.AutoIsOnlyCopy()) return true;
            return await Sure(app, "자동 저장을 덮어쓸까", old, SaveStore.Auto, "따로 저장하지 않은 이야기다. 계속하면 자동 저장이 새로 고른 이야기로 바뀐다. 남겨 두려면 이어 하기로 열어 메뉴에서 저장한다.", "계속한다");
        }
    }
}
