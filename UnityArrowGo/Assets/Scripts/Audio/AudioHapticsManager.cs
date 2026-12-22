using System.Collections.Generic;
using UnityEngine;

namespace ArrowGo.Audio
{
    public enum SfxType
    {
        ArrowClick,
        Whoosh,
        Combo,
        Bump,
        Tap,
        Hint,
        Arrange,
        Pop,
        Reward,
        Success,
        Fail,
        KeyboardOk,
        KeyboardBlocked,
        Yay
    }

    public enum HapticType
    {
        LightTap,
        Success,
        Error,
        Medium
    }

    /// <summary>
    /// Low-latency pooled audio & native Android haptic controller.
    /// Preloads 11 lightweight WAV assets from Resources/Audio/ and reuses bounded AudioSources.
    /// </summary>
    public sealed class AudioHapticsManager : MonoBehaviour
    {
        private const int PoolSize = 6;
        private readonly AudioSource[] _sources = new AudioSource[PoolSize];
        private readonly Dictionary<SfxType, AudioClip> _clips = new Dictionary<SfxType, AudioClip>(16);
        private readonly Dictionary<SfxType, float> _lastPlayedTime = new Dictionary<SfxType, float>(16);

        private int _nextSource;
        private bool _soundEnabled = true;
        private bool _musicEnabled = false;
        private bool _hapticsEnabled = true;
        private bool _isAppPaused = false;

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject _vibrator;
        private int _androidSdkInt;
        private AndroidJavaClass _vibrationEffectClass;
#endif

        public bool SoundEnabled
        {
            get => _soundEnabled;
            set
            {
                _soundEnabled = value;
                if (!value) StopAllSfx();
            }
        }

        public bool MusicEnabled
        {
            get => _musicEnabled;
            set => _musicEnabled = value; // Reserved for optional background track; no forced music added
        }

        public bool HapticsEnabled
        {
            get => _hapticsEnabled;
            set => _hapticsEnabled = value;
        }

        private void Awake()
        {
            for (int i = 0; i < PoolSize; i++)
            {
                var src = gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.priority = 64;
                _sources[i] = src;
            }

            PreloadClips();
            InitAndroidHaptics();
        }

        private void PreloadClips()
        {
            LoadClip(SfxType.ArrowClick, "Audio/sfx_arrow_click");
            LoadClip(SfxType.Whoosh, "Audio/sfx_whoosh");
            LoadClip(SfxType.Combo, "Audio/sfx_combo");
            LoadClip(SfxType.Bump, "Audio/sfx_bump");
            LoadClip(SfxType.Tap, "Audio/sfx_tap");
            LoadClip(SfxType.Hint, "Audio/sfx_hint");
            LoadClip(SfxType.Arrange, "Audio/sfx_arrange");
            LoadClip(SfxType.Pop, "Audio/sfx_pop");
            LoadClip(SfxType.Reward, "Audio/sfx_reward");
            LoadClip(SfxType.Success, "Audio/sfx_success");
            LoadClip(SfxType.Fail, "Audio/sfx_fail");
            LoadClip(SfxType.KeyboardOk, "Audio/sfx_keyboard_ok");
            LoadClip(SfxType.KeyboardBlocked, "Audio/sfx_keyboard_blocked");
            LoadClip(SfxType.Yay, "Audio/sfx_yay");
        }

        private void LoadClip(SfxType type, string path)
        {
            var clip = Resources.Load<AudioClip>(path);
            if (clip != null)
            {
                clip.LoadAudioData();
                _clips[type] = clip;
            }
        }

        private void InitAndroidHaptics()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var version = new AndroidJavaClass("android.os.Build$VERSION");
                _androidSdkInt = version.GetStatic<int>("SDK_INT");

                using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                if (activity != null)
                {
                    _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                }
                if (_androidSdkInt >= 26)
                {
                    _vibrationEffectClass = new AndroidJavaClass("android.os.VibrationEffect");
                }
            }
            catch
            {
                _vibrator = null;
            }
#endif
        }

        public void PlaySfx(SfxType type, float volume = 0.85f, float pitch = 1.0f)
        {
            if (!_soundEnabled || _isAppPaused) return;
            if (!_clips.TryGetValue(type, out AudioClip clip) || clip == null) return;

            float now = Time.unscaledTime;
            if (_lastPlayedTime.TryGetValue(type, out float prev) && (now - prev) < 0.028f)
            {
                // Avoid excessive stacking / audio clipping
                return;
            }
            _lastPlayedTime[type] = now;

            AudioSource src = _sources[_nextSource];
            _nextSource = (_nextSource + 1) % PoolSize;
            src.Stop();
            src.clip = clip;
            src.volume = Mathf.Clamp01(volume);
            src.pitch = Mathf.Clamp(pitch, 0.5f, 2.0f);
            src.Play();
        }

        public void PlayKeyboardSound(bool isBlocked)
        {
            float pitchVar = 0.96f + Random.value * 0.08f;
            if (isBlocked)
                PlaySfx(SfxType.KeyboardBlocked, 0.85f, pitchVar);
            else
                PlaySfx(SfxType.KeyboardOk, 0.80f, pitchVar);
        }

        public void PlayYay()
        {
            PlaySfx(SfxType.Yay, 0.85f, 1.0f);
        }

        public void PlayCombo(int comboStep)
        {
            float[] scale = { 1f, 1.122f, 1.26f, 1.335f, 1.498f, 1.682f, 1.888f, 2.0f };
            float pitch = scale[Mathf.Clamp(comboStep, 0, scale.Length - 1)];
            PlaySfx(SfxType.Combo, 0.72f, pitch);
        }

        public void TriggerHaptic(HapticType type)
        {
            if (!_hapticsEnabled || _isAppPaused) return;

#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                if (_vibrator == null) return;
                long ms = type switch
                {
                    HapticType.LightTap => 10,
                    HapticType.Medium => 18,
                    HapticType.Success => 22,
                    _ => 42
                };
                int amp = type switch
                {
                    HapticType.LightTap => 60,
                    HapticType.Medium => 120,
                    HapticType.Success => 160,
                    _ => 220
                };
                if (_androidSdkInt >= 26 && _vibrationEffectClass != null)
                {
                    using var effect = _vibrationEffectClass.CallStatic<AndroidJavaObject>("createOneShot", ms, amp);
                    _vibrator.Call("vibrate", effect);
                }
                else
                {
                    _vibrator.Call("vibrate", ms);
                }
            }
            catch
            {
                // Device lacks vibrator hardware or permission disabled
            }
#endif
        }

        private void StopAllSfx()
        {
            for (int i = 0; i < _sources.Length; i++)
                _sources[i]?.Stop();
        }

        private void OnApplicationPause(bool paused)
        {
            _isAppPaused = paused;
            AudioListener.pause = paused;
            if (paused) StopAllSfx();
        }

        private void OnDestroy()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            _vibrator?.Dispose();
            _vibrationEffectClass?.Dispose();
#endif
        }
    }
}
