using System;
using System.IO;
using UnityEngine;

namespace IndependenceWar
{
    /// <summary>진행 기록 아홉 벌을 파일로 남긴다. 하나는 자동 저장, 여덟은 직접 저장하는 자리다. 쓰다가 끊겨도 앞 기록이 남도록 임시 파일을 거친다.</summary>
    public static class SaveStore
    {
        /// <summary>턴마다 저절로 저장되는 자리</summary>
        public const int Auto = 0;
        const int Manual = 8;
        /// <summary>직접 저장하는 자리는 1번부터 이 번호까지다. 아홉 자리를 모두 채워 둔 옛 기록은 9번도 그대로 보인다.</summary>
        public static int Slots => Exists(Manual + 1) ? Manual + 1 : Manual;
        static string folder;
        /// <summary>기록을 두는 폴더. 편집기에서 하던 이야기가 빌드한 게임에 보이지 않게 서로 다른 곳을 쓴다. 시험할 때는 다른 곳으로 바꾸어 실제 기록을 건드리지 않는다.</summary>
        public static string Folder { get => folder ?? (Application.isEditor ? Application.persistentDataPath : Path.Combine(Application.persistentDataPath, "saves")); set => folder = value; }

        static string PathOf(int slot) => Path.Combine(Folder, slot == Auto ? "save_auto.json" : $"save_{slot}.json");
        public static bool Exists(int slot) => File.Exists(PathOf(slot));
        public static DateTime When(int slot) => File.GetLastWriteTime(PathOf(slot));

        public static bool Write(int slot, string json) => Try("저장하지 못했습니다", () =>
        {
            string path = PathOf(slot), temp = path + ".tmp"; Directory.CreateDirectory(Folder); File.WriteAllText(temp, json);
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        });

        public static string Read(int slot) { string s = null; if (Exists(slot)) Try("기록을 읽지 못했습니다", () => s = File.ReadAllText(PathOf(slot))); return s; }
        public static void Delete(int slot) => Try("기록을 지우지 못했습니다", () => File.Delete(PathOf(slot)));

        /// <summary>자동 저장된 이야기가 직접 저장한 자리 어디에도 없는가. 덮이면 되돌릴 수 없다.</summary>
        public static bool AutoIsOnlyCopy()
        {
            var auto = Read(Auto); if (auto == null) return false;
            for (int n = 1; n <= Slots; n++) if (Read(n) == auto) return false;
            return true;
        }

        /// <summary>기록이 한 벌뿐이던 때의 파일과 옛 9번 기록을 빈 자리로 옮긴다. 빈 자리가 없으면 그대로 둔다.</summary>
        public static void Adopt() { Move(Path.Combine(Folder, "save.json")); Move(PathOf(Manual + 1)); }
        static void Move(string old)
        {
            if (!File.Exists(old)) return;
            for (int n = 1; n <= Manual; n++) if (!Exists(n)) { Try("옛 기록을 옮기지 못했습니다", () => File.Move(old, PathOf(n))); return; }
        }

        /// <summary>처음의 안내문을 확인했는가. 기록과 같은 폴더에 표시를 남긴다.</summary>
        public static bool Noticed
        {
            get => File.Exists(Path.Combine(Folder, "notice_read"));
            set { if (value) Try("안내 확인을 남기지 못했습니다", () => { Directory.CreateDirectory(Folder); File.WriteAllText(Path.Combine(Folder, "notice_read"), ""); }); }
        }

        static bool Try(string failed, Action act)
        {
            try { act(); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogWarning($"{failed}: {e.Message}"); return false; }
        }
    }
}
