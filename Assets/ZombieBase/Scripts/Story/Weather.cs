using UnityEngine;

// Dinamik ob-havo: har 3-raundda yomg'ir, vaqti-vaqti bilan chaqmoq va momaqaldiroq.
public class Weather : MonoBehaviour
{
    public static Weather I { get; private set; }
    public bool Raining { get; private set; }

    ParticleSystem rain;
    Light sun;
    float baseSunIntensity, baseFog, nextLightning, flash;
    int lastRound = -1;

    void Awake() => I = this;

    void Start()
    {
        sun = RenderSettings.sun;
        if (sun != null) baseSunIntensity = sun.intensity;
        baseFog = RenderSettings.fogDensity;   // sahna quruvchi bergan qiymat (kunduzgi xaritada ingichka)

        // Yomg'ir kamerani kuzatib yuradi
        var go = new GameObject("Rain");
        go.transform.SetParent(GameManager.I.Motor.cam, false);
        go.transform.localPosition = new Vector3(0f, 12f, 4f);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = rain.main;
        main.loop = true;
        main.startLifetime = 1.2f;
        main.startSpeed = 22f;
        main.startSize3D = true;
        main.startSizeX = 0.02f;
        main.startSizeY = 0.6f;
        main.startSizeZ = 0.02f;
        main.startColor = new Color(0.7f, 0.75f, 0.85f, 0.35f);
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 4000;
        var em = rain.emission;
        em.rateOverTime = 2500f;
        var shape = rain.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(40f, 40f, 1f);
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = GameAssets.Unlit(new Color(0.75f, 0.8f, 0.9f, 0.3f), true);
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.04f;
        r.lengthScale = 1f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        nextLightning = Time.time + Random.Range(20f, 40f);
    }

    void Update()
    {
        var rm = RoundManager.I;
        if (rm.Round != lastRound)
        {
            lastRound = rm.Round;
            bool shouldRain = rm.Round > 0 && rm.Round % 3 == 0;
            if (shouldRain && !Raining)
            {
                rain.Play();
                StoryManager.I?.Radio("Qo'mondon", "Yomg'ir boshlandi... Ko'rinish yomonlashadi. Quloq soling — ular ovozdan topiladi.");
            }
            else if (!shouldRain && Raining) rain.Stop();
            Raining = shouldRain;
        }

        // Chaqmoq: yomg'ir paytida tez-tez, oddiy paytda kamdan-kam
        if (GameManager.I.State == GameState.Playing && Time.time > nextLightning)
        {
            nextLightning = Time.time + (Raining ? Random.Range(8f, 18f) : Random.Range(45f, 90f));
            flash = 1f;
            Sfx.Play2D(Sound.Explosion, 0.5f, 0.35f);
        }
        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3f);
        float flicker = flash > 0f ? flash * (0.6f + 0.4f * Mathf.Sin(Time.time * 60f)) : 0f;
        if (sun != null) sun.intensity = baseSunIntensity * (Raining ? 0.7f : 1f) + flicker * 4f;
        RenderSettings.fogDensity = Mathf.MoveTowards(RenderSettings.fogDensity, Raining ? baseFog * 2.2f : baseFog, Time.deltaTime * 0.002f);
    }
}

