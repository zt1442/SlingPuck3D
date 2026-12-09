using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace SlingPuck
{
    /// <summary>
    /// All sound goes through here (pre-placed AudioSource pool + AudioMixer groups).
    /// It only LISTENS to GameEvents — it never drives the game.
    /// Clips are wired in the Inspector from Assets/Audio.
    /// The 8 SFX AudioSources are pre-placed components on this same GameObject
    /// (wired by the scene, collected with GetComponents in Awake) — never
    /// added at runtime. A 9th pre-placed AudioSource on this object is the
    /// dedicated music source (musicSource, looped, Music group) — it is
    /// excluded from the SFX pool. Mute is persisted in PlayerPrefs and
    /// applied to the mixer's exposed MasterVolume parameter.
    /// Music starts on match start (Countdown) and stops on quit-to-menu;
    /// it pauses with the pause menu and resumes with it. Nothing plays
    /// before the first tap: StartMatch only runs from the Start button.
    /// </summary>
    public class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Header("Mixer")]
        public AudioMixer mixer;
        public AudioMixerGroup musicGroup;
        public AudioMixerGroup sfxGroup;
        public AudioMixerGroup uiGroup;

        [Header("Music (pre-placed dedicated source, looped, Music group)")]
        public AudioSource musicSource;
        public AudioClip musicClip;
        public float musicVolume = 0.35f;

        [Header("Clips (wired in the Inspector)")]
        public AudioClip shot;
        public AudioClip impact;
        public AudioClip rail;
        public AudioClip gate;
        public AudioClip winRound;
        public AudioClip winMatch;
        public AudioClip click;
        public AudioClip countdown;
        public AudioClip go;
        public AudioClip overtime;
        public AudioClip stretch;
        public AudioClip lose;

        public const string MutedPrefKey = "SlingPuck_Muted";
        const string MasterVolumeParam = "MasterVolume";
        const int PoolSize = 8;
        readonly List<AudioSource> _sources = new List<AudioSource>();
        float _lastImpactTime;

        /// <summary>True when muted (persisted in PlayerPrefs).</summary>
        public bool IsMuted { get; private set; }

        /// <summary>True while the music loop is playing (diagnostics / tests).</summary>
        public bool MusicPlaying => musicSource != null && musicSource.isPlaying;

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Debug.LogError("AudioManager: duplicate instance on " + name + " — disabling. Exactly one AudioManager must be placed in the scene.");
                enabled = false;
                return;
            }
            Instance = this;
            // 8 pre-placed SFX AudioSource components on this GameObject,
            // plus the dedicated music source (excluded from the SFX pool).
            _sources.AddRange(GetComponents<AudioSource>());
            if (musicSource != null) _sources.Remove(musicSource);
            if (_sources.Count < PoolSize)
                Debug.LogError("AudioManager: only " + _sources.Count + " SFX AudioSources found on this GameObject — place exactly " + PoolSize + " pre-placed AudioSource components here plus the dedicated musicSource (see ARCHITECTURE.md §7.1).");
            foreach (var src in _sources)
            {
                src.playOnAwake = false;
                if (src.outputAudioMixerGroup == null) src.outputAudioMixerGroup = sfxGroup;
            }
            if (musicSource == null) Debug.LogError("AudioManager: musicSource is not wired in the Inspector (dedicated pre-placed AudioSource on this GameObject, routed to the Music group).");
            else
            {
                musicSource.playOnAwake = false;
                musicSource.loop = true;
                musicSource.clip = musicClip;
                musicSource.volume = Mathf.Clamp01(musicVolume);
                if (musicGroup != null) musicSource.outputAudioMixerGroup = musicGroup;
            }
            if (musicClip == null) Debug.LogError("AudioManager: musicClip is not wired in the Inspector (Assets/Audio/music_loop.wav).");
            if (mixer == null) Debug.LogError("AudioManager: mixer is not wired in the Inspector (Assets/Audio/SlingPuckMixer.mixer).");
            if (sfxGroup == null) Debug.LogError("AudioManager: sfxGroup is not wired in the Inspector.");
            if (uiGroup == null) Debug.LogError("AudioManager: uiGroup is not wired in the Inspector.");
            if (musicGroup == null) Debug.LogError("AudioManager: musicGroup is not wired in the Inspector.");
            IsMuted = PlayerPrefs.GetInt(MutedPrefKey, 0) == 1;
            ApplyMute();
        }

        void OnEnable()
        {
            GameEvents.PhaseChanged += OnPhaseChanged;
            GameEvents.ShotFired += OnShotFired;
            GameEvents.GateCrossed += OnGateCrossed;
            GameEvents.PuckImpacted += OnPuckImpacted;
            GameEvents.RoundWon += OnRoundWon;
            GameEvents.MatchWon += OnMatchWon;
            GameEvents.CountdownChanged += OnCountdownChanged;
            GameEvents.OvertimeChanged += OnOvertimeChanged;
        }

        void OnDisable()
        {
            GameEvents.PhaseChanged -= OnPhaseChanged;
            GameEvents.ShotFired -= OnShotFired;
            GameEvents.GateCrossed -= OnGateCrossed;
            GameEvents.PuckImpacted -= OnPuckImpacted;
            GameEvents.RoundWon -= OnRoundWon;
            GameEvents.MatchWon -= OnMatchWon;
            GameEvents.CountdownChanged -= OnCountdownChanged;
            GameEvents.OvertimeChanged -= OnOvertimeChanged;
        }

        void OnPhaseChanged(GamePhase phase)
        {
            // Music lifecycle: start on match start (Countdown, reached only
            // via the Start button — the first-tap audio unlock), keep it
            // through rounds, pause it with the pause menu, stop it on quit.
            switch (phase)
            {
                case GamePhase.Countdown: StartMusic(); break;
                case GamePhase.Playing: ResumeMusic(); break;
                case GamePhase.Paused: PauseMusic(); break;
                case GamePhase.Menu: StopMusic(); break;
            }
        }

        public void StartMusic()
        {
            if (musicSource == null || musicClip == null) return;
            if (musicSource.isPlaying) return;
            musicSource.clip = musicClip;
            musicSource.volume = Mathf.Clamp01(musicVolume);
            musicSource.Play();
        }

        public void StopMusic()
        {
            if (musicSource == null) return;
            musicSource.Stop();
        }

        public void PauseMusic()
        {
            if (musicSource == null) return;
            musicSource.Pause();
        }

        public void ResumeMusic()
        {
            if (musicSource == null || musicClip == null) return;
            if (musicSource.isPlaying) return;
            musicSource.UnPause();
            // UnPause is a no-op if never started (e.g. resumed to Playing
            // from a state where music was never started); start instead.
            if (!musicSource.isPlaying) musicSource.Play();
        }

        void OnShotFired(ShotCommand cmd) => Play(shot, 0.5f + cmd.power * 0.5f);
        void OnGateCrossed(Vector3 pos, PlayerSide entered) => Play(gate, 1f);
        void OnRoundWon(PlayerSide winner) => Play(winRound, 1f);
        void OnMatchWon(PlayerSide winner) => Play(winMatch, 1f);
        void OnCountdownChanged(int v) => Play(v == 0 ? go : countdown, 1f);
        void OnOvertimeChanged(bool on) { if (on) Play(overtime, 1f); }

        void OnPuckImpacted(Vector3 pos, float strength)
        {
            // Throttle: impacts happen in bursts during collisions.
            if (Time.time - _lastImpactTime < 0.05f) return;
            _lastImpactTime = Time.time;
            Play(strength > 0.6f ? rail : impact, 0.4f + strength * 0.6f);
        }

        public void PlayClick() => Play(click, 1f, uiGroup);
        public void PlayStretch() => Play(stretch, 0.6f);

        /// <summary>Mute/unmute everything. Persisted in PlayerPrefs and applied to the mixer master volume.</summary>
        public void SetMuted(bool muted)
        {
            IsMuted = muted;
            PlayerPrefs.SetInt(MutedPrefKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            ApplyMute();
        }

        void ApplyMute()
        {
            if (mixer == null) return;
            // MasterVolume is an exposed parameter on the Master group of
            // SlingPuckMixer (-80 dB = silent, 0 dB = full).
            if (!mixer.SetFloat(MasterVolumeParam, IsMuted ? -80f : 0f))
                Debug.LogWarning("AudioManager: mixer has no exposed '" + MasterVolumeParam + "' parameter — mute was not applied. Expose MasterVolume on the Master group of SlingPuckMixer.");
        }

        public void Play(AudioClip clip, float volume = 1f, AudioMixerGroup group = null)
        {
            if (clip == null) return;
            foreach (var src in _sources)
            {
                if (src.isPlaying) continue;
                src.outputAudioMixerGroup = group ?? sfxGroup;
                src.clip = clip;
                src.volume = Mathf.Clamp01(volume);
                src.Play();
                return;
            }
            if (_sources.Count == 0) return;
            // All busy: steal the first source.
            var first = _sources[0];
            first.outputAudioMixerGroup = group ?? sfxGroup;
            first.clip = clip;
            first.volume = Mathf.Clamp01(volume);
            first.Play();
        }
    }
}
