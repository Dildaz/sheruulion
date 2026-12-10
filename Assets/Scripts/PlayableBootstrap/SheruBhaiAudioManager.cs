using UnityEngine;

namespace SheruBhai.Bootstrap
{
    public sealed class SheruBhaiAudioManager : MonoBehaviour
    {
        private AudioSource _musicSource;
        private AudioSource _sfxSource;
        private AudioSource _engineIdleSource;
        private AudioSource _engineHighSource;
        private AudioSource _skidSource;
        private AudioSource _nitroSource;

        private AudioClip _clipMusic;
        private AudioClip _clipEngineStart;
        private AudioClip _clipEngineIdle;
        private AudioClip _clipEngineMed;
        private AudioClip _clipEngineHigh;
        private AudioClip _clipNitro;
        private AudioClip _clipBrakes;
        private AudioClip _clipSkid;
        private AudioClip _clipClick;
        private AudioClip _clipGear;
        private AudioClip _clipComplete;
        private AudioClip _clipCheckpoint;
        private AudioClip _clipPopup;
        private AudioClip[] _footsteps;
        private int _stepIndex;

        private void Awake()
        {
            _clipMusic = Resources.Load<AudioClip>("SheruBhaiAudio/GP_Music");
            _clipEngineStart = Resources.Load<AudioClip>("SheruBhaiAudio/EngineStart");
            _clipEngineIdle = Resources.Load<AudioClip>("SheruBhaiAudio/E36_Idle");
            _clipEngineMed = Resources.Load<AudioClip>("SheruBhaiAudio/E36_Med");
            _clipEngineHigh = Resources.Load<AudioClip>("SheruBhaiAudio/E36_High");
            _clipNitro = Resources.Load<AudioClip>("SheruBhaiAudio/Nitro");
            _clipBrakes = Resources.Load<AudioClip>("SheruBhaiAudio/Brakes");
            _clipSkid = Resources.Load<AudioClip>("SheruBhaiAudio/AsphaltSkid");
            _clipClick = Resources.Load<AudioClip>("SheruBhaiAudio/Btn_Click");
            _clipGear = Resources.Load<AudioClip>("SheruBhaiAudio/Car Gear switch 3");
            _clipComplete = Resources.Load<AudioClip>("SheruBhaiAudio/Complete");
            _clipCheckpoint = Resources.Load<AudioClip>("SheruBhaiAudio/CheckPointCollect");
            _clipPopup = Resources.Load<AudioClip>("SheruBhaiAudio/PopUp");
            _footsteps = new[]
            {
                Resources.Load<AudioClip>("SheruBhaiAudio/Asphalt (1)"),
                Resources.Load<AudioClip>("SheruBhaiAudio/Asphalt (2)"),
                Resources.Load<AudioClip>("SheruBhaiAudio/Asphalt (3)")
            };

            _musicSource = CreateSource("Music", loop: true, volume: 0.22f);
            _sfxSource = CreateSource("SFX", loop: false, volume: 0.7f);
            _engineIdleSource = CreateSource("EngineIdle", loop: true, volume: 0f);
            _engineHighSource = CreateSource("EngineHigh", loop: true, volume: 0f);
            _skidSource = CreateSource("Skid", loop: true, volume: 0f);
            _nitroSource = CreateSource("Nitro", loop: true, volume: 0f);

            if (_clipMusic != null)
            {
                _musicSource.clip = _clipMusic;
                _musicSource.Play();
            }

            if (_clipEngineIdle != null) _engineIdleSource.clip = _clipEngineIdle;
            if (_clipEngineHigh != null) _engineHighSource.clip = _clipEngineHigh ?? _clipEngineMed;
            if (_clipSkid != null) _skidSource.clip = _clipSkid;
            if (_clipNitro != null) _nitroSource.clip = _clipNitro;

            ApplyMusicMute();
        }

        private AudioSource CreateSource(string label, bool loop, float volume)
        {
            var go = new GameObject($"[Audio_{label}]");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = volume;
            return src;
        }

        public void ToggleMusicMute()
        {
            SheruBhaiGameState.MusicMuted = !SheruBhaiGameState.MusicMuted;
            ApplyMusicMute();
        }

        public void ApplyMusicMute()
        {
            if (_musicSource != null)
            {
                _musicSource.mute = SheruBhaiGameState.MusicMuted;
            }
        }

        public void PlayClick()
        {
            if (_clipClick != null) _sfxSource.PlayOneShot(_clipClick, 0.55f);
        }

        public void PlayComplete()
        {
            if (_clipComplete != null) _sfxSource.PlayOneShot(_clipComplete, 0.8f);
        }

        public void PlayCheckpoint()
        {
            if (_clipCheckpoint != null) _sfxSource.PlayOneShot(_clipCheckpoint, 0.75f);
        }

        public void PlayPopup()
        {
            if (_clipPopup != null) _sfxSource.PlayOneShot(_clipPopup, 0.6f);
        }

        public void PlayEngineStart()
        {
            if (_clipEngineStart != null) _sfxSource.PlayOneShot(_clipEngineStart, 0.75f);
            if (_engineIdleSource.clip != null && !_engineIdleSource.isPlaying) _engineIdleSource.Play();
            if (_engineHighSource.clip != null && !_engineHighSource.isPlaying) _engineHighSource.Play();
        }

        public void PlayGearShift()
        {
            if (_clipGear != null) _sfxSource.PlayOneShot(_clipGear, 0.35f);
        }

        public void PlayFootstep(bool sprinting)
        {
            if (_footsteps == null || _footsteps.Length == 0) return;
            var clip = _footsteps[_stepIndex % _footsteps.Length];
            _stepIndex++;
            if (clip != null)
            {
                _sfxSource.pitch = Random.Range(0.92f, 1.08f);
                _sfxSource.PlayOneShot(clip, sprinting ? 0.5f : 0.32f);
                _sfxSource.pitch = 1f;
            }
        }

        public void UpdateVehicleAudio(bool active, float normalizedSpeed, float throttle, bool braking, bool nitro)
        {
            if (!active)
            {
                _engineIdleSource.volume = Mathf.MoveTowards(_engineIdleSource.volume, 0f, 3f * Time.deltaTime);
                _engineHighSource.volume = Mathf.MoveTowards(_engineHighSource.volume, 0f, 3f * Time.deltaTime);
                _skidSource.volume = Mathf.MoveTowards(_skidSource.volume, 0f, 4f * Time.deltaTime);
                _nitroSource.volume = Mathf.MoveTowards(_nitroSource.volume, 0f, 4f * Time.deltaTime);
                return;
            }

            if (_engineIdleSource.clip != null && !_engineIdleSource.isPlaying) _engineIdleSource.Play();
            if (_engineHighSource.clip != null && !_engineHighSource.isPlaying) _engineHighSource.Play();

            float rpm = Mathf.Clamp01(normalizedSpeed * 0.85f + Mathf.Abs(throttle) * 0.25f + (nitro ? 0.25f : 0f));
            _engineIdleSource.volume = Mathf.Lerp(0.32f, 0.10f, rpm);
            _engineIdleSource.pitch = Mathf.Lerp(0.85f, 1.45f, rpm);

            _engineHighSource.volume = Mathf.Lerp(0.05f, 0.42f, rpm);
            _engineHighSource.pitch = Mathf.Lerp(0.75f, 1.85f, rpm);

            bool shouldSkid = braking && normalizedSpeed > 0.18f;
            if (shouldSkid && _skidSource.clip != null && !_skidSource.isPlaying) _skidSource.Play();
            _skidSource.volume = Mathf.MoveTowards(_skidSource.volume, shouldSkid ? 0.4f : 0f, 4f * Time.deltaTime);

            if (nitro && _nitroSource.clip != null && !_nitroSource.isPlaying) _nitroSource.Play();
            _nitroSource.volume = Mathf.MoveTowards(_nitroSource.volume, nitro ? 0.45f : 0f, 5f * Time.deltaTime);
        }
    }
}
