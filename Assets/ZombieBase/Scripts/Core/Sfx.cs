using System.Collections.Generic;
using UnityEngine;

public enum Sound
{
    Pistol, Rifle, Smg, Shotgun, Sniper, Lmg, Turret, Empty, Reload, Hit, HeadHit, Kill,
    ZombieGroan, ZombieAttack, ZombieDeath, Explosion, Buy, Denied, RoundStart, RoundEnd,
    PowerUp, Build, LevelUp, Melee, Hurt, Step, Radio, Spit, Acid, Impact
}

// Ovozlar tayyor fayllardan emas, matematik formulalardan yaratiladi (protsedural audio).
// Keyinchalik haqiqiy .wav fayllar bilan almashtirish mumkin.
[DefaultExecutionOrder(-150)]
public class Sfx : MonoBehaviour
{
    // Haqiqiy ovoz fayllari (Editor quruvchi Assets/ZombieBase/Audio dan to'ldiradi). Bo'sh bo'lsa — protsedural ovoz.
    [System.Serializable]
    public class Bank
    {
        public Sound sound;
        public AudioClip[] clips;
        public float volume = 1f;
    }

    public List<Bank> banks = new List<Bank>();
    public AudioClip ambientLoop;

    const int Rate = 44100;
    const float MasterBoost = 1.4f;
    static Sfx I;
    static readonly System.Random rng = new System.Random(1234);
    Dictionary<Sound, AudioClip> clips;
    Dictionary<Sound, Bank> bankMap;
    AudioSource[] pool;
    int next;

    delegate float SampleFn(float t, float k);

    void Awake()
    {
        I = this;
        Generate();
        bankMap = new Dictionary<Sound, Bank>();
        foreach (var b in banks)
            if (b.clips != null && b.clips.Length > 0) bankMap[b.sound] = b;

        pool = new AudioSource[24];
        for (int i = 0; i < pool.Length; i++)
        {
            pool[i] = gameObject.AddComponent<AudioSource>();
            pool[i].playOnAwake = false;
            pool[i].spatialBlend = 0f;
        }

        // Fon ovozi olib tashlandi (doimiy shivirlash/shovqin bo'lmasin)
    }

    static AudioClip Pick(Sound s, out float vol)
    {
        vol = 1f;
        if (I.bankMap.TryGetValue(s, out var b))
        {
            vol = b.volume;
            return b.clips[Random.Range(0, b.clips.Length)];
        }
        return I.clips[s];
    }

    public static void Play2D(Sound s, float volume = 1f, float pitch = 1f)
    {
        if (I == null) return;
        var src = I.pool[I.next];
        I.next = (I.next + 1) % I.pool.Length;
        src.clip = Pick(s, out float bankVol);
        src.pitch = pitch;
        src.volume = Mathf.Clamp01(volume * bankVol * MasterBoost);
        src.Play();
    }

    public static void PlayAt(Sound s, Vector3 pos, float volume = 1f, float pitch = 1f)
    {
        if (I == null) return;
        var go = new GameObject("Sfx " + s);
        go.transform.position = pos;
        var src = go.AddComponent<AudioSource>();
        src.clip = Pick(s, out float bankVol);
        src.volume = Mathf.Clamp01(volume * bankVol * MasterBoost);
        src.pitch = pitch;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Logarithmic;
        src.minDistance = 4f;
        src.maxDistance = 70f;
        src.dopplerLevel = 0f;
        src.Play();
        Destroy(go, src.clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
    }

    // Past chastotali shamol shovqini (10 soniyalik takrorlanuvchi)
    static AudioClip MakeWind()
    {
        int n = Rate * 10;
        var data = new float[n];
        float y = 0f, slow = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            y += 0.02f * (N() - y);
            slow = 0.6f + 0.4f * Mathf.Sin(t * 0.6f) * Mathf.Sin(t * 0.23f + 1f);
            float edge = Mathf.Min(1f, Mathf.Min(t, 10f - t) * 2f);
            data[i] = y * 6f * slow * edge;
        }
        var clip = AudioClip.Create("wind", n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static float N() => (float)(rng.NextDouble() * 2.0 - 1.0);
    static float Sin(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
    static float Saw(float f, float t) => 2f * (t * f - Mathf.Floor(t * f + 0.5f));
    static float Sq(float f, float t) => Sin(f, t) >= 0f ? 1f : -1f;

    static AudioClip Make(string name, float dur, SampleFn fn, float lowpass = 1f)
    {
        int n = Mathf.CeilToInt(dur * Rate);
        var data = new float[n];
        float y = 0f, peak = 0.0001f;
        for (int i = 0; i < n; i++)
        {
            float t = i / (float)Rate;
            y += lowpass * (fn(t, t / dur) - y);
            data[i] = y;
            peak = Mathf.Max(peak, Mathf.Abs(y));
        }
        float norm = 0.9f / peak;
        for (int i = 0; i < n; i++) data[i] *= norm;
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Gun(string name, float dur, float decay, float thump, float lp) =>
        Make(name, dur, (t, k) => (N() * 0.8f + Sin(thump * (1f - k * 0.5f), t) * Mathf.Exp(-t * 25f) * 1.3f) * Mathf.Exp(-t * decay), lp);

    void Generate()
    {
        clips = new Dictionary<Sound, AudioClip>
        {
            [Sound.Pistol] = Gun("pistol", 0.3f, 16f, 140f, 0.45f),
            [Sound.Rifle] = Gun("rifle", 0.35f, 12f, 95f, 0.4f),
            [Sound.Smg] = Gun("smg", 0.2f, 22f, 150f, 0.55f),
            [Sound.Shotgun] = Gun("shotgun", 0.5f, 8f, 70f, 0.3f),
            [Sound.Sniper] = Gun("sniper", 0.9f, 5f, 55f, 0.28f),
            [Sound.Lmg] = Gun("lmg", 0.3f, 13f, 85f, 0.4f),
            [Sound.Turret] = Gun("turret", 0.15f, 28f, 180f, 0.6f),
            [Sound.Empty] = Make("empty", 0.05f, (t, k) => N() * Mathf.Exp(-t * 120f), 0.9f),
            [Sound.Reload] = Make("reload", 0.5f, (t, k) => N() * (Mathf.Exp(-t * 90f) + (t > 0.3f ? Mathf.Exp(-(t - 0.3f) * 90f) : 0f)), 0.7f),
            [Sound.Hit] = Make("hit", 0.07f, (t, k) => Sin(1900f, t) * (1f - k)),
            [Sound.HeadHit] = Make("headhit", 0.1f, (t, k) => Sin(2700f, t) * (1f - k)),
            [Sound.Kill] = Make("kill", 0.12f, (t, k) => (Sin(1300f, t) + Sin(1950f, t) * 0.5f) * (1f - k)),
            [Sound.ZombieGroan] = Make("groan", 1.0f, (t, k) => (Saw(70f + 12f * Mathf.Sin(t * 7f), t) + N() * 0.3f) * Mathf.Sin(Mathf.PI * k), 0.15f),
            [Sound.ZombieAttack] = Make("zattack", 0.35f, (t, k) => (Saw(110f, t) * 0.6f + N()) * Mathf.Exp(-t * 8f), 0.25f),
            [Sound.ZombieDeath] = Make("zdeath", 0.7f, (t, k) => (Saw(130f - 80f * k, t) + N() * 0.4f) * (1f - k), 0.2f),
            [Sound.Explosion] = Make("explosion", 1.4f, (t, k) => (N() + Sin(45f, t) * 1.5f * Mathf.Exp(-t * 4f)) * Mathf.Exp(-t * 3.5f), 0.08f),
            [Sound.Buy] = Make("buy", 0.4f, (t, k) => (t < 0.13f ? Sin(880f, t) : Sin(1320f, t)) * (1f - k)),
            [Sound.Denied] = Make("denied", 0.3f, (t, k) => Sq(110f, t) * 0.5f * (1f - k), 0.5f),
            [Sound.RoundStart] = Make("roundstart", 2.8f, (t, k) => (Sin(55f, t) + Sin(65.4f, t) * 0.8f + Sin(82.4f, t) * 0.6f + Saw(27.5f, t) * 0.3f) * Mathf.Sin(Mathf.PI * k) * (0.7f + 0.3f * Mathf.Sin(t * 9f)), 0.3f),
            [Sound.RoundEnd] = Make("roundend", 1.6f, (t, k) => Sin(t < 0.4f ? 440f : t < 0.8f ? 554f : t < 1.2f ? 659f : 880f, t) * (1f - k)),
            [Sound.PowerUp] = Make("powerup", 0.7f, (t, k) => Sin(400f + 900f * k, t) * (1f - k * 0.5f)),
            [Sound.Build] = Make("build", 0.3f, (t, k) => (Sin(80f, t) + N() * 0.5f) * Mathf.Exp(-t * 14f), 0.3f),
            [Sound.LevelUp] = Make("levelup", 0.9f, (t, k) => Sin(t < 0.2f ? 523f : t < 0.4f ? 659f : t < 0.6f ? 784f : 1046f, t) * (1f - k)),
            [Sound.Melee] = Make("melee", 0.2f, (t, k) => N() * Mathf.Sin(Mathf.PI * k), 0.35f),
            [Sound.Hurt] = Make("hurt", 0.3f, (t, k) => (Sin(60f, t) * 1.5f + N() * 0.5f) * Mathf.Exp(-t * 10f), 0.3f),
            [Sound.Step] = Make("step", 0.12f, (t, k) => N() * Mathf.Exp(-t * 40f), 0.15f),
            [Sound.Impact] = Make("impact", 0.08f, (t, k) => N() * Mathf.Exp(-t * 60f), 0.5f),
            [Sound.Radio] = Make("radio", 0.5f, (t, k) => (N() * 0.6f + Sq(1200f, t) * 0.2f) * (k < 0.15f || k > 0.85f ? 1f : 0.25f), 0.6f),
            [Sound.Spit] = Make("spit", 0.4f, (t, k) => (N() + Saw(220f - 120f * k, t) * 0.5f) * Mathf.Exp(-t * 7f), 0.35f),
            [Sound.Acid] = Make("acid", 0.6f, (t, k) => N() * (0.5f + 0.5f * Mathf.Sin(t * 90f)) * (1f - k), 0.5f),
        };
    }
}
