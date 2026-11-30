using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ProgressiveSample
{
    /// <summary>
    /// Procedural PCM Audio Synthesizer: creates crisp, pleasant, material-specific sound effects
    /// at startup (metal clangs, gold clinks, crystal chimes, shockwave thumps, shredder crits,
    /// forge chimes, tactical UI clicks, mission fanfares, and warp sweeps) with built-in throttling.
    /// </summary>
    public class ProceduralAudioBank : MonoBehaviour
    {
        public static ProceduralAudioBank Instance { get; private set; }

        private const int SampleRate = 22050;

        private AudioSource _uiSource;
        private AudioSource _worldSource;
        private readonly List<AudioClip> _ownedClips = new();

        private AudioClip _metalHitClip;
        private AudioClip _goldHitClip;
        private AudioClip _crystalHitClip;
        private AudioClip _shatterClip;
        private AudioClip _megaShatterClip;
        private AudioClip _shockwaveClip;
        private AudioClip _shredCrunchClip;
        private AudioClip _critChimeClip;
        private AudioClip _buyClickClip;
        private AudioClip _contractFanfareClip;
        private AudioClip _warpClip;
        private AudioClip _forgeAnvilClip;
        private AudioClip _ascensionChordClip;

        private float _lastShredSfxTime = -10f;
        private float _lastCritSfxTime = -10f;
        private float _lastHitSfxTime = -10f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatic()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            _uiSource = gameObject.AddComponent<AudioSource>();
            _uiSource.spatialBlend = 0f;
            _uiSource.playOnAwake = false;

            var worldGo = new GameObject("WorldProceduralAudio");
            worldGo.transform.SetParent(transform, false);
            _worldSource = worldGo.AddComponent<AudioSource>();
            _worldSource.spatialBlend = 0f;
            _worldSource.playOnAwake = false;

            SynthesizeAllClips();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;

            for (int i = 0; i < _ownedClips.Count; i++)
            {
                if (_ownedClips[i] != null)
                    Destroy(_ownedClips[i]);
            }
            _ownedClips.Clear();
        }

        private void SynthesizeAllClips()
        {
            _metalHitClip = CreateClip("SFX_MetalHit", 0.14f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * 310f * t) * 0.45f +
                 Mathf.Sin(2f * Mathf.PI * 760f * t) * 0.30f +
                 Noise(n) * 0.35f) * Mathf.Exp(-t * 28f));

            _goldHitClip = CreateClip("SFX_GoldHit", 0.18f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * 1180f * t) * 0.45f +
                 Mathf.Sin(2f * Mathf.PI * 1770f * t) * 0.32f +
                 Mathf.Sin(2f * Mathf.PI * 2650f * t) * 0.18f) * Mathf.Exp(-t * 20f));

            _crystalHitClip = CreateClip("SFX_CrystalHit", 0.24f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.42f +
                 Mathf.Sin(2f * Mathf.PI * 1980f * t) * 0.32f +
                 Mathf.Sin(2f * Mathf.PI * 3168f * t) * 0.20f) * Mathf.Exp(-t * 14f));

            _shatterClip = CreateClip("SFX_Shatter", 0.22f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(170f, 55f, t / 0.22f) * t) * 0.55f +
                 Noise(n) * 0.55f) * Mathf.Exp(-t * 16f));

            _megaShatterClip = CreateClip("SFX_MegaShatter", 0.42f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(140f, 38f, t / 0.42f) * t) * 0.60f +
                 Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.22f * Mathf.Exp(-t * 8f) +
                 Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.18f * Mathf.Exp(-t * 9f) +
                 Noise(n) * 0.45f * Mathf.Exp(-t * 14f)) * Mathf.Exp(-t * 6.5f));

            _shockwaveClip = CreateClip("SFX_Shockwave", 0.28f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * Mathf.Lerp(190f, 44f, t / 0.28f) * t) * 0.72f +
                 Noise(n) * 0.28f * Mathf.Exp(-t * 20f)) * Mathf.Exp(-t * 11f));

            _shredCrunchClip = CreateClip("SFX_ShredCrunch", 0.08f, (t, n) =>
                (Noise(n) * 0.42f + Mathf.Sin(2f * Mathf.PI * 165f * t) * 0.32f) * Mathf.Exp(-t * 36f));

            _critChimeClip = CreateClip("SFX_CritChime", 0.26f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * 1046.5f * t) * 0.42f +
                 Mathf.Sin(2f * Mathf.PI * 1568f * t) * 0.35f +
                 Mathf.Sin(2f * Mathf.PI * 2093f * t) * 0.22f) * Mathf.Exp(-t * 12f));

            _buyClickClip = CreateClip("SFX_BuyClick", 0.16f, (t, n) =>
            {
                float freq = t < 0.065f ? 587.3f : 880f;
                return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.55f +
                        Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.20f) * Mathf.Exp(-t * 18f);
            });

            _contractFanfareClip = CreateClip("SFX_ContractFanfare", 0.48f, (t, n) =>
            {
                float freq = t < 0.12f ? 523.25f : (t < 0.24f ? 659.25f : 783.99f);
                float env = Mathf.Exp(-(t % 0.12f) * 8f) * (1f - t / 0.52f);
                return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.48f +
                        Mathf.Sin(2f * Mathf.PI * freq * 2f * t) * 0.22f) * Mathf.Clamp01(env);
            });

            _warpClip = CreateClip("SFX_Warp", 0.32f, (t, n) =>
            {
                float freq = Mathf.Lerp(260f, 920f, t / 0.32f);
                return (Mathf.Sin(2f * Mathf.PI * freq * t) * 0.52f +
                        Mathf.Sin(2f * Mathf.PI * freq * 1.5f * t) * 0.24f) * Mathf.Sin((t / 0.32f) * Mathf.PI);
            });

            _forgeAnvilClip = CreateClip("SFX_ForgeAnvil", 0.30f, (t, n) =>
                (Mathf.Sin(2f * Mathf.PI * 680f * t) * 0.45f +
                 Mathf.Sin(2f * Mathf.PI * 1020f * t) * 0.32f +
                 Mathf.Sin(2f * Mathf.PI * 1680f * t) * 0.18f) * Mathf.Exp(-t * 11f));

            _ascensionChordClip = CreateClip("SFX_Ascension", 0.72f, (t, n) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / 0.10f) * Mathf.PI * 0.5f) * Mathf.Exp(-t * 3.2f);
                return (Mathf.Sin(2f * Mathf.PI * 261.63f * t) * 0.32f +
                        Mathf.Sin(2f * Mathf.PI * 392.00f * t) * 0.28f +
                        Mathf.Sin(2f * Mathf.PI * 523.25f * t) * 0.25f +
                        Mathf.Sin(2f * Mathf.PI * 783.99f * t) * 0.20f) * env;
            });
        }

        private AudioClip CreateClip(string clipName, float durationSec, Func<float, int, float> sampleFn)
        {
            int samples = Mathf.Max(64, Mathf.RoundToInt(durationSec * SampleRate));
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;
                data[i] = Mathf.Clamp(sampleFn(t, i), -0.95f, 0.95f);
            }

            var clip = AudioClip.Create(clipName, samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            _ownedClips.Add(clip);
            return clip;
        }

        private static float Noise(int index)
        {
            uint x = (uint)(index * 747796405 + 2891336453);
            x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return ((x & 0xFFFF) / 32768f) - 1f;
        }

        public static void PlayMaterialHit(ResourceType type)
        {
            if (Instance == null || Instance._worldSource == null) return;
            if (Time.unscaledTime - Instance._lastHitSfxTime < 0.045f) return;
            Instance._lastHitSfxTime = Time.unscaledTime;

            AudioClip clip = type switch
            {
                ResourceType.Copper => Instance._metalHitClip,
                ResourceType.Gold => Instance._goldHitClip,
                ResourceType.Crystal => Instance._crystalHitClip,
                ResourceType.Meteorite => Instance._metalHitClip,
                ResourceType.CoreMatter => Instance._crystalHitClip,
                _ => null
            };

            if (clip == null) return;
            Instance._worldSource.pitch = Random.Range(0.92f, 1.10f);
            Instance._worldSource.PlayOneShot(clip, 0.42f);
        }

        public static void PlayNodeShatter(bool isMega)
        {
            if (Instance == null || Instance._worldSource == null) return;
            Instance._worldSource.pitch = isMega ? Random.Range(0.92f, 1.02f) : Random.Range(0.94f, 1.12f);
            Instance._worldSource.PlayOneShot(isMega ? Instance._megaShatterClip : Instance._shatterClip, isMega ? 0.58f : 0.38f);
        }

        public static void PlayShockwave()
        {
            if (Instance == null || Instance._worldSource == null) return;
            Instance._worldSource.pitch = Random.Range(0.92f, 1.05f);
            Instance._worldSource.PlayOneShot(Instance._shockwaveClip, 0.46f);
        }

        public static void PlayShredderTick(bool isCrit)
        {
            if (Instance == null || Instance._worldSource == null) return;
            float now = Time.unscaledTime;
            if (isCrit)
            {
                if (now - Instance._lastCritSfxTime < 0.28f) return;
                Instance._lastCritSfxTime = now;
                Instance._uiSource.pitch = Random.Range(0.96f, 1.06f);
                Instance._uiSource.PlayOneShot(Instance._critChimeClip, 0.34f);
            }
            else
            {
                if (now - Instance._lastShredSfxTime < 0.22f) return;
                Instance._lastShredSfxTime = now;
                Instance._worldSource.pitch = Random.Range(0.88f, 1.14f);
                Instance._worldSource.PlayOneShot(Instance._shredCrunchClip, 0.16f);
            }
        }

        public static void PlayBuySuccess()
        {
            if (Instance == null || Instance._uiSource == null) return;
            Instance._uiSource.pitch = Random.Range(0.98f, 1.05f);
            Instance._uiSource.PlayOneShot(Instance._buyClickClip, 0.42f);
        }

        public static void PlayContractComplete()
        {
            if (Instance == null || Instance._uiSource == null) return;
            Instance._uiSource.pitch = 1f;
            Instance._uiSource.PlayOneShot(Instance._contractFanfareClip, 0.50f);
        }

        public static void PlayWarp()
        {
            if (Instance == null || Instance._uiSource == null) return;
            Instance._uiSource.pitch = Random.Range(0.96f, 1.06f);
            Instance._uiSource.PlayOneShot(Instance._warpClip, 0.44f);
        }

        public static void PlayAlloyCrafted()
        {
            if (Instance == null || Instance._worldSource == null) return;
            Instance._worldSource.pitch = Random.Range(0.95f, 1.05f);
            Instance._worldSource.PlayOneShot(Instance._forgeAnvilClip, 0.30f);
        }

        public static void PlayAscension()
        {
            if (Instance == null || Instance._uiSource == null) return;
            Instance._uiSource.pitch = 1f;
            Instance._uiSource.PlayOneShot(Instance._ascensionChordClip, 0.62f);
        }
    }
}
