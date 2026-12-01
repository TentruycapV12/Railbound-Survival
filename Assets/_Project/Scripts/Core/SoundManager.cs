using UnityEngine;

namespace TrainSimulator.Core
{
    public class SoundManager : MonoBehaviour
    {
        public static SoundManager Instance { get; private set; }

        private AudioSource trainLoopSource;
        private AudioSource ambientLoopSource;
        private AudioSource sfxSource;

        private AudioClip clipTrainChug;
        private AudioClip clipAmbientWind;
        private AudioClip clipChopWood;
        private AudioClip clipMineOre;
        private AudioClip clipRepairHammer;
        private AudioClip clipThrottle;
        private AudioClip clipSteamHiss;
        private AudioClip clipCraftForge;
        private AudioClip clipShotgunBlast;
        private AudioClip clipWeaponEquip;
        private AudioClip clipZombieGroan;
        private AudioClip clipBarricadeBuild;
        private AudioClip clipEatHeal;

        private const int SampleRate = 22050;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            trainLoopSource = gameObject.AddComponent<AudioSource>();
            trainLoopSource.loop = true;
            trainLoopSource.playOnAwake = false;
            trainLoopSource.volume = 0f;

            ambientLoopSource = gameObject.AddComponent<AudioSource>();
            ambientLoopSource.loop = true;
            ambientLoopSource.playOnAwake = false;
            ambientLoopSource.volume = 0.14f;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;

            GenerateClips();

            trainLoopSource.clip = clipTrainChug;
            trainLoopSource.Play();

            ambientLoopSource.clip = clipAmbientWind;
            ambientLoopSource.Play();
        }

        public void UpdateTrainAudio(float currentSpeed, float maxSpeed)
        {
            if (trainLoopSource == null) return;
            float norm = Mathf.Clamp01(currentSpeed / Mathf.Max(1f, maxSpeed));
            float targetVol = currentSpeed > 0.08f ? Mathf.Lerp(0.24f, 0.72f, norm) : 0.0f;
            float targetPitch = currentSpeed > 0.08f ? Mathf.Lerp(0.80f, 1.18f, norm) : 0.78f;
            trainLoopSource.volume = Mathf.MoveTowards(trainLoopSource.volume, targetVol, Time.deltaTime * 0.9f);
            trainLoopSource.pitch = Mathf.Lerp(trainLoopSource.pitch, targetPitch, Time.deltaTime * 4f);
        }

        public void PlayChopWood() => PlayOneShot(clipChopWood, 0.75f, Random.Range(0.92f, 1.08f));
        public void PlayMineOre() => PlayOneShot(clipMineOre, 0.72f, Random.Range(0.90f, 1.12f));
        public void PlayRepairHammer() => PlayOneShot(clipRepairHammer, 0.75f, Random.Range(0.95f, 1.05f));
        public void PlayThrottle() => PlayOneShot(clipThrottle, 0.80f, 1.0f);
        public void PlaySteamHiss() => PlayOneShot(clipSteamHiss, 0.65f, 1.0f);
        public void PlayCraftForge() => PlayOneShot(clipCraftForge, 0.82f, 1.0f);
        public void PlayShotgunBlast() => PlayOneShot(clipShotgunBlast, 0.95f, Random.Range(0.97f, 1.03f));
        public void PlayWeaponEquip() => PlayOneShot(clipWeaponEquip, 0.70f, Random.Range(0.96f, 1.04f));
        public void PlayZombieGroan() => PlayOneShot(clipZombieGroan, 0.55f, Random.Range(0.85f, 1.15f));
        public void PlayBarricadeBuild() => PlayOneShot(clipBarricadeBuild, 0.80f, Random.Range(0.95f, 1.08f));
        public void PlayEatHeal() => PlayOneShot(clipEatHeal, 0.65f, 1.0f);

        private void PlayOneShot(AudioClip clip, float volume, float pitch)
        {
            if (sfxSource == null || clip == null) return;
            sfxSource.pitch = pitch;
            sfxSource.PlayOneShot(clip, volume);
        }

        private void GenerateClips()
        {
            // 1. Load REAL recorded steam locomotive loop from Resources/Audio/Train_RealLoop (replaces old synth!)
            clipTrainChug = Resources.Load<AudioClip>("Audio/Train_RealLoop");
            clipWeaponEquip = Resources.Load<AudioClip>("Audio/Deagle_Equip_CS");

            // 2. Ambient wind loop (2.0s soft filtered noise)
            clipAmbientWind = BuildClip("SFX_Wind", 2.0f, (t, dur) =>
            {
                float mod = 0.6f + 0.4f * Mathf.Sin(t * Mathf.PI);
                return (PseudoNoise(t * 310f) * 0.25f + Mathf.Sin(t * 110f) * 0.04f) * mod;
            });

            // 3. Chop wood (0.18s woody thud)
            clipChopWood = BuildClip("SFX_ChopWood", 0.18f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 28f);
                float body = Mathf.Sin(2f * Mathf.PI * (145f - t * 320f) * t);
                float crack = PseudoNoise(t * 2400f) * Mathf.Exp(-t * 45f) * 0.55f;
                return (body * 0.7f + crack) * env;
            });

            // 4. Mine ore (0.26s metallic pick ring)
            clipMineOre = BuildClip("SFX_MineOre", 0.26f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 16f);
                float ping = Mathf.Sin(2f * Mathf.PI * 1420f * t) * 0.4f + Mathf.Sin(2f * Mathf.PI * 2180f * t) * 0.25f;
                float crunch = PseudoNoise(t * 4000f) * Mathf.Exp(-t * 40f) * 0.5f;
                return (ping + crunch) * env;
            });

            // 5. Repair hammer (0.24s deep iron clang)
            clipRepairHammer = BuildClip("SFX_RepairHammer", 0.24f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 14f);
                float clang = Mathf.Sin(2f * Mathf.PI * 620f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * 980f * t) * 0.35f;
                return clang * env;
            });

            // 6. Throttle lever (0.22s mechanical clunk + short steam burst)
            clipThrottle = BuildClip("SFX_Throttle", 0.22f, (t, dur) =>
            {
                float clunk = Mathf.Sin(2f * Mathf.PI * 180f * t) * Mathf.Exp(-t * 32f) * 0.7f;
                float steam = t > 0.05f ? PseudoNoise(t * 2800f) * Mathf.Exp(-(t - 0.05f) * 18f) * 0.45f : 0f;
                return clunk + steam;
            });

            // 7. Steam hiss (0.55s)
            clipSteamHiss = BuildClip("SFX_SteamHiss", 0.55f, (t, dur) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
                return PseudoNoise(t * 5000f) * env * 0.5f;
            });

            // 8. Forge strike (0.35s)
            clipCraftForge = BuildClip("SFX_CraftForge", 0.35f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 11f);
                float bell = Mathf.Sin(2f * Mathf.PI * 880f * t) * 0.55f + Mathf.Sin(2f * Mathf.PI * 1320f * t) * 0.35f;
                return bell * env;
            });

            // 9. Desert Eagle .50 AE CS2/CS1.6-style heavy gunshot (falls back to synth if file missing)
            clipShotgunBlast = Resources.Load<AudioClip>("Audio/Deagle_Shot_CS");
            if (clipShotgunBlast == null)
            {
                clipShotgunBlast = BuildClip("SFX_ShotgunBlast", 0.32f, (t, dur) =>
                {
                    float env = Mathf.Exp(-t * 14f);
                    float boom = Mathf.Sin(2f * Mathf.PI * (110f - t * 240f) * t) * 0.7f;
                    float crack = PseudoNoise(t * 4800f) * Mathf.Exp(-t * 18f) * 0.85f;
                    return (boom + crack) * env;
                });
            }

            // 10. Zombie groan (0.45s low raspy growl)
            clipZombieGroan = BuildClip("SFX_ZombieGroan", 0.45f, (t, dur) =>
            {
                float env = Mathf.Sin(Mathf.Clamp01(t / dur) * Mathf.PI);
                float f = 95f - t * 35f;
                float voice = Mathf.Sin(2f * Mathf.PI * f * t) * 0.5f + Mathf.Sin(2f * Mathf.PI * f * 1.48f * t) * 0.3f;
                float rasp = PseudoNoise(t * 750f) * 0.25f;
                return (voice + rasp) * env * 0.75f;
            });

            // 11. Barricade nail/build (0.22s double thump)
            clipBarricadeBuild = BuildClip("SFX_Barricade", 0.22f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 20f);
                return (Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.65f + PseudoNoise(t * 2100f) * 0.35f) * env;
            });

            // 12. Eat / Heal chime (0.20s soft tone)
            clipEatHeal = BuildClip("SFX_EatHeal", 0.20f, (t, dur) =>
            {
                float env = Mathf.Exp(-t * 16f);
                return Mathf.Sin(2f * Mathf.PI * 520f * t) * env * 0.45f;
            });
        }

        private float PseudoNoise(float x)
        {
            return Mathf.Sin(x * 12.9898f + 78.233f) * 43758.5453f % 1f * 2f - 1f;
        }

        private AudioClip BuildClip(string clipName, float duration, System.Func<float, float, float> sampleFn)
        {
            int count = Mathf.Max(128, Mathf.RoundToInt(SampleRate * duration));
            float[] data = new float[count];
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)SampleRate;
                data[i] = Mathf.Clamp(sampleFn(t, duration), -0.95f, 0.95f);
            }
            AudioClip clip = AudioClip.Create(clipName, count, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
