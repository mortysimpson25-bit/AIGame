using UnityEngine;

namespace ZombieRoad
{
    public enum Score { HarbourLight, Breakwater, LastLantern }
    public enum Cue { Tap, Advance, Recruit, Discover, Repair, Home, Retreat, Warn, Volley, Pulse, Frost, Siren }

    public static class Preferences
    {
        public static string Key(string suffix)
        {
#if DAWN_DEVICE_VERIFICATION
            if (DevicePlaythrough.Enabled) return "Dawn.Verify." + suffix;
#endif
            return "Dawn.Shore." + suffix;
        }
        public static bool ReducedMotion { get; private set; }
        public static bool Music { get; private set; }
        public static bool Effects { get; private set; }
        public static void Load()
        {
            ReducedMotion = PlayerPrefs.GetInt(Key("Still"), 0) == 1;
            Music = PlayerPrefs.GetInt(Key("Music"), 1) == 1;
            Effects = PlayerPrefs.GetInt(Key("Effects"), 1) == 1;
        }
        public static void Switch(int index)
        {
            if (index == 0) Music = !Music;
            if (index == 1) Effects = !Effects;
            if (index == 2) ReducedMotion = !ReducedMotion;
            PlayerPrefs.SetInt(Key("Still"), ReducedMotion ? 1 : 0);
            PlayerPrefs.SetInt(Key("Music"), Music ? 1 : 0);
            PlayerPrefs.SetInt(Key("Effects"), Effects ? 1 : 0);
            PlayerPrefs.Save();
        }
    }

    public sealed class DawnAudio : MonoBehaviour
    {
        static DawnAudio instance;
        readonly AudioSource[] tracks = new AudioSource[2];
        readonly AudioSource[] voices = new AudioSource[8];
        readonly AudioClip[] cues = new AudioClip[System.Enum.GetNames(typeof(Cue)).Length];
        readonly AudioClip[] music = new AudioClip[System.Enum.GetNames(typeof(Score)).Length];
        float[] ready;
        int current, next;
        float duck;

        AudioSource Voice(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0;
            source.loop = loop;
            source.volume = 0;
            source.priority = loop ? 24 : 96;
            return source;
        }

        static AudioClip Clip(string title)
        {
            var clip = Resources.Load<AudioClip>("Afterlight/" + title);
            if (clip == null) Debug.LogError("Missing Dawn cue: " + title);
            return clip;
        }

        void Awake()
        {
            instance = this;
            Preferences.Load();
            ready = new float[cues.Length];
            for (int i = 0; i < tracks.Length; i++) tracks[i] = Voice(true);
            for (int i = 0; i < voices.Length; i++) voices[i] = Voice(false);
            for (int i = 0; i < cues.Length; i++) cues[i] = Clip(((Cue)i).ToString());
            for (int i = 0; i < music.Length; i++) music[i] = Clip(((Score)i).ToString());
        }

        public static void Theme(Score score)
        {
            if (instance != null) instance.Crossfade(score);
        }

        void Crossfade(Score score)
        {
            var clip = music[(int)score];
            if (clip == null || tracks[current].clip == clip) return;
            current = 1 - current;
            var source = tracks[current];
            if (source.clip == clip && source.isPlaying) return;
            source.Stop();
            source.clip = clip;
            source.volume = 0;
            if (Preferences.Music) source.Play();
        }

        public static void Play(Cue cue, float volume = .78f)
        {
            if (instance == null || !Preferences.Effects) return;
            int index = (int)cue;
            var clip = instance.cues[index];
            float now = Time.unscaledTime;
            if (clip == null || now < instance.ready[index]) return;
            instance.ready[index] = now + (cue == Cue.Volley ? .12f : .04f);
            var voice = instance.voices[instance.next++ % instance.voices.Length];
            voice.Stop();
            voice.clip = clip;
            voice.volume = volume;
            voice.pitch = cue == Cue.Volley ? 1f + .024f * (instance.next % 5 - 2) : 1;
            voice.Play();
            if (cue == Cue.Home || cue == Cue.Retreat || cue == Cue.Siren)
                instance.duck = now + clip.length;
        }

        void Update()
        {
            if (!Preferences.Effects)
                foreach (var voice in voices) if (voice.isPlaying) voice.Stop();
            bool quiet = Time.timeScale == 0 || Time.unscaledTime < duck;
            for (int i = 0; i < tracks.Length; i++)
            {
                var source = tracks[i];
                bool audible = Preferences.Music && i == current && source.clip != null;
                if (audible && !source.isPlaying) source.Play();
                float target = audible ? (quiet ? .12f : .39f) : 0;
                source.volume = Mathf.MoveTowards(source.volume, target, Time.unscaledDeltaTime * .68f);
                if (!audible && source.volume <= 0 && source.isPlaying) source.Stop();
            }
        }

        void OnDestroy() { if (instance == this) instance = null; }
    }
}
