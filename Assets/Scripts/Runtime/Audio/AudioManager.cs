using System.Collections.Generic;
using UnityEngine;

namespace IndependenceWar
{
    /// <summary>배경음악과 효과음. 음악 위에는 아무 소리도 깔지 않는다.</summary>
    public sealed class AudioManager : MonoBehaviour
    {
        const string MuteKey = "muted";
        const float FadeSeconds = 1.2f;
        AudioSource[] music;
        const int Voices = 20; // 한꺼번에 울리는 효과음의 수
        AudioSource[] voices;
        int active, voice;
        float duck = 1;
        string track = "";
        readonly float[] fades = new float[2];
        /// <summary>같은 이름 뒤에 번호가 붙은 소리들. 번갈아 골라 되풀이가 귀에 남지 않게 한다.</summary>
        readonly Dictionary<string, List<AudioClip>> variants = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> last = new Dictionary<string, float>();

        public bool Muted { get; private set; }

        void Awake()
        {
            music = new[] { Source(true), Source(true) };
            voices = new AudioSource[Voices]; for (int i = 0; i < Voices; i++) voices[i] = Source(false);
            Muted = PlayerPrefs.GetInt(MuteKey, 0) == 1;
            AudioListener.volume = Muted ? 0 : 1;
        }

        AudioSource Source(bool loop)
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.loop = loop; s.playOnAwake = false; s.spatialBlend = 0; s.volume = loop ? 0 : 1;
            return s;
        }

        AudioClip Clip(string path)
        {
            if (!clips.TryGetValue(path, out var c)) clips[path] = c = Resources.Load<AudioClip>("Audio/" + path);
            return c;
        }

        /// <summary>곡을 바꾼다. 빈 글자를 주면 잦아들며 멎는다.</summary>
        public void Play(string name)
        {
            if (name == track) return;
            track = name; active = 1 - active;
            var s = music[active];
            var L = Tunes(name); s.clip = L.Count == 0 ? null : L[Next(name, L.Count)]; s.loop = L.Count < 2; s.time = 0;
            fades[active] = s.volume = 0;
            if (s.clip) s.Play();
        }

        /// <summary>때에 따라 거점의 음악을 바꾼다. 이야기나 전투의 곡이 흐르는 동안에는 건드리지 않는다.</summary>
        public void Mood(string name) { if (track == "camp" || track == "covert" || track == "sorrow") Play(name); }

        readonly Dictionary<string, List<AudioClip>> tunes = new Dictionary<string, List<AudioClip>>();
        readonly Dictionary<string, int> played = new Dictionary<string, int>();
        /// <summary>이름이 같고 번호가 붙은 곡들. 한 곡이 끝나면 다음 곡으로 넘어간다.</summary>
        List<AudioClip> Tunes(string name)
        {
            if (tunes.TryGetValue(name, out var L)) return L;
            tunes[name] = L = new List<AudioClip>(); if (name == "") return L;
            var one = Clip("Music/" + name); if (one) { L.Add(one); return L; }
            for (int i = 1; i < 9; i++) { var c = Clip($"Music/{name}{i}"); if (!c) break; L.Add(c); }
            return L;
        }
        int Next(string name, int count) { played[name] = played.TryGetValue(name, out int n) ? (n + 1) % count : 0; return played[name]; }

        void Turn()
        {
            var s = music[active]; if (s.loop || !s.clip || !s.isPlaying || s.time < s.clip.length - FadeSeconds * 1.5f) return;
            var t = track; track = ""; Play(t);
        }

        List<AudioClip> Variants(string name)
        {
            if (variants.TryGetValue(name, out var L)) return L;
            variants[name] = L = new List<AudioClip>(); var one = Resources.Load<AudioClip>("Audio/Sfx/" + name); if (one) L.Add(one);
            for (int i = 1; i < 9; i++) { var c = Resources.Load<AudioClip>($"Audio/Sfx/{name}{i}"); if (!c) break; L.Add(c); }
            return L;
        }

        /// <summary>누르는 소리. 뒤에 있을수록 앞선다.</summary>
        static readonly string[] Touch = { "select", "click", "close", "popup", "send" };
        int touchFrame = -1, touchRank, touchVoice;

        public void Fx(string name) => Fx(name, 1, 0);

        /// <param name="pan">왼쪽 -1, 오른쪽 1</param>
        public void Fx(string name, float volume, float pan)
        {
            var L = Variants(name); if (L.Count == 0) return;
            float now = Time.unscaledTime;
            if (last.TryGetValue(name, out var t) && now - t < .04f) return; // 한꺼번에 겹쳐 찢어지는 것을 막는다
            int rank = System.Array.IndexOf(Touch, name);
            if (rank >= 0) // 한 번 누를 때 단추와 창의 소리가 겹치지 않게 앞선 것 하나만 낸다
            {
                if (touchFrame == Time.frameCount && touchRank > rank) return;
                if (touchFrame == Time.frameCount) voices[touchVoice].Stop();
                touchFrame = Time.frameCount; touchRank = rank; touchVoice = (voice + 1) % Voices;
            }
            last[name] = now; voice = (voice + 1) % Voices; var s = voices[voice]; s.clip = L[Random.Range(0, L.Count)]; s.volume = volume; s.panStereo = pan; s.pitch = L.Count > 1 ? Random.Range(.94f, 1.06f) : 1; s.Play();
        }

        /// <summary>큰 소리가 날 때 음악을 잠깐 낮춘다.</summary>
        public void Duck(float to) => duck = Mathf.Min(duck, to);

        public void Toggle()
        {
            Muted = !Muted;
            AudioListener.volume = Muted ? 0 : 1;
            PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0); PlayerPrefs.Save();
        }

        void Update()
        {
            Turn(); float d = Time.unscaledDeltaTime / FadeSeconds; duck = Mathf.MoveTowards(duck, 1, Time.unscaledDeltaTime * .55f);
            for (int i = 0; i < 2; i++)
            {
                fades[i] = Mathf.MoveTowards(fades[i], i == active ? 1 : 0, d); music[i].volume = fades[i] * duck;
                if (i != active && music[i].isPlaying && music[i].volume <= 0) music[i].Stop();
            }
        }
    }
}
