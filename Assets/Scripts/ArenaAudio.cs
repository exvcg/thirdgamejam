using UnityEngine;

namespace BullFighting
{
    // Each cue maps to a SoundClip asset in Resources/ArenaSounds.
    enum ArenaCue
    {
        GateOpen, Hoof, Snort, Cape, Dash, Brake, Hit, Wall, Fence, Debris, Cheer,
        Strike, Fall, Victory, Defeat, DashBoom
    }

    sealed class ArenaAudio : System.IDisposable
    {
        // Keep playback state off shared assets and separate from gameplay randomness.
        struct Playback
        {
            public SoundClip sound;
            public int index;
            public float readyAt;
        }

        readonly Playback[] cues;
        readonly AudioSource[] voices = new AudioSource[8];
        readonly System.Random random = new();
        readonly SoundClip track;
        readonly AudioSource music;
        float musicFade;
        public const float MusicFadeSeconds = 0.4f;

        public ArenaAudio(GameObject owner)
        {
            var ids = (ArenaCue[])System.Enum.GetValues(typeof(ArenaCue));
            cues = new Playback[ids.Length];
            foreach (var id in ids)
            {
                var sound = Resources.Load<SoundClip>("ArenaSounds/" + id);
                if (!sound || sound.clips == null || sound.clips.Length == 0)
                    Debug.LogWarning($"Missing or empty SoundClip for {id}.", owner);
                else cues[(int)id].sound = sound;
            }
            for (int i = 0; i < voices.Length; i++)
            {
                voices[i] = owner.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                voices[i].spatialBlend = 0f;
            }

            // The score continues through effect resets, including stage entrances.
            track = Resources.Load<SoundClip>("ArenaMusic");
            if (!track || track.clips == null || track.clips.Length == 0 || !track.clips[0])
            {
                Debug.LogWarning("Missing music clip in ArenaMusic.", owner);
                return;
            }
            music = owner.AddComponent<AudioSource>();
            music.playOnAwake = false;
            music.spatialBlend = 0f;
            music.loop = true;
            music.clip = track.clips[0];
            music.volume = 0f;
        }

        public void TickMusic(bool active, float unscaledDeltaTime)
        {
            if (!music || !track || unscaledDeltaTime <= 0f) return;
            if (musicFade == 0f)
            {
                if (!active) return;
                music.pitch = track.basePitch;
                music.Play();
            }
            musicFade = Mathf.MoveTowards(musicFade, active ? 1f : 0f, unscaledDeltaTime / MusicFadeSeconds);
            music.volume = musicFade * track.volume;
            if (musicFade == 0f) music.Stop();
        }

        public void StopMusic()
        {
            musicFade = 0f;
            if (music) music.Stop();
        }

        public void Play(ArenaCue cue, float volume = 1f, float pitch = 1f)
        {
            ref var state = ref cues[(int)cue];
            var sound = state.sound;
            float now = Time.unscaledTime;
            if (!sound || now < state.readyAt || volume <= 0f || sound.volume <= 0f) return;
            var clips = sound.clips;
            if (clips == null || clips.Length == 0) return;

            // Each simultaneous sound has its own pitch, including during rapid hoofbeats.
            foreach (var voice in voices)
            {
                if (!voice || !voice.isActiveAndEnabled || voice.isPlaying) continue;
                var clip = clips[state.index % clips.Length];
                state.index = (state.index + 1) % clips.Length;
                if (!clip) return;
                voice.clip = clip;
                voice.volume = Mathf.Clamp01(sound.volume * volume);
                voice.pitch = sound.basePitch * pitch * (1f + sound.pitchVariation * (2f * (float)random.NextDouble() - 1f));
                voice.Play();
                state.readyAt = now + sound.minimumInterval;
                return;
            }
        }

        public void StopEffects()
        {
            foreach (var voice in voices)
                if (voice) voice.Stop();
            for (int i = 0; i < cues.Length; i++)
            {
                cues[i].readyAt = 0f;
                cues[i].index = 0;
            }
        }

        public void Dispose()
        {
            if (music) Object.Destroy(music);
            foreach (var voice in voices)
                if (voice) Object.Destroy(voice);
        }
    }
}
