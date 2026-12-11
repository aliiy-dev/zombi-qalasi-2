using UnityEngine;

// Evakuatsiya vertolyoti: uzoqdan uchib keladi va oxirgi soniyalarda qo'nish maydoniga tushadi.
// Qo'nish maydonida qizil signal olovi (tutun va yorug'lik) yonadi.
public class Helicopter : MonoBehaviour
{
    Vector3 lz, start;
    float total, t;
    Transform rotor, tailRotor;
    Light spot;

    public static Helicopter Spawn(Vector3 landingZone, float duration)
    {
        // Signal olovi
        var flare = new GameObject("LZ Flare");
        flare.transform.position = landingZone + Vector3.up * 0.2f;
        var fl = flare.AddComponent<Light>();
        fl.type = LightType.Point;
        fl.color = new Color(1f, 0.15f, 0.1f);
        fl.range = 18f;
        fl.intensity = 6f;
        flare.AddComponent<FlareSmoke>();
        Shapes.Make(PrimitiveType.Cylinder, flare.transform, Vector3.zero, new Vector3(14f, 0.01f, 14f), GameAssets.Unlit(new Color(1f, 0.2f, 0.1f, 0.18f), true));
        Destroy(flare, duration + 5f);

        var go = new GameObject("Helicopter");
        var h = go.AddComponent<Helicopter>();
        h.lz = landingZone;
        h.total = duration;
        h.start = landingZone + new Vector3(-180f, 60f, 220f);
        go.transform.position = h.start;
        h.Build();
        return h;
    }

    void Build()
    {
        var body = GameAssets.Metal(new Color(0.18f, 0.22f, 0.16f));
        var dark = GameAssets.Metal(new Color(0.06f, 0.06f, 0.07f));
        var glass = GameAssets.Lit(new Color(0.1f, 0.15f, 0.2f), 0f, 0.95f);
        var t = transform;
        Shapes.Make(PrimitiveType.Capsule, t, new Vector3(0f, 1.6f, 0f), new Vector3(2.4f, 3f, 2.4f), body, false, new Vector3(90f, 0f, 0f));
        Shapes.Make(PrimitiveType.Sphere, t, new Vector3(0f, 1.8f, 2.4f), new Vector3(1.9f, 1.4f, 1.6f), glass);
        Shapes.Make(PrimitiveType.Capsule, t, new Vector3(0f, 2f, -5f), new Vector3(0.5f, 3f, 0.6f), body, false, new Vector3(90f, 0f, 0f));
        Shapes.Make(PrimitiveType.Cube, t, new Vector3(0f, 2.8f, -7.6f), new Vector3(0.15f, 1.6f, 0.9f), body);
        foreach (float x in new[] { -1.1f, 1.1f })
        {
            Shapes.Make(PrimitiveType.Cylinder, t, new Vector3(x, 0.1f, 0f), new Vector3(0.12f, 2.2f, 0.12f), dark, false, new Vector3(90f, 0f, 0f));
            Shapes.Make(PrimitiveType.Cube, t, new Vector3(x * 0.8f, 0.45f, 0.8f), new Vector3(0.1f, 0.7f, 0.1f), dark);
            Shapes.Make(PrimitiveType.Cube, t, new Vector3(x * 0.8f, 0.45f, -0.8f), new Vector3(0.1f, 0.7f, 0.1f), dark);
        }
        Shapes.Make(PrimitiveType.Cylinder, t, new Vector3(0f, 3.1f, 0f), new Vector3(0.3f, 0.3f, 0.3f), dark);
        rotor = Shapes.Pivot(t, new Vector3(0f, 3.45f, 0f), "Rotor");
        Shapes.Make(PrimitiveType.Cube, rotor, Vector3.zero, new Vector3(12f, 0.06f, 0.35f), dark);
        Shapes.Make(PrimitiveType.Cube, rotor, Vector3.zero, new Vector3(0.35f, 0.06f, 12f), dark);
        tailRotor = Shapes.Pivot(t, new Vector3(0.2f, 2.8f, -7.6f), "TailRotor");
        Shapes.Make(PrimitiveType.Cube, tailRotor, Vector3.zero, new Vector3(0.05f, 2f, 0.2f), dark);

        var sp = Shapes.Pivot(t, new Vector3(0f, 0.8f, 2.8f), "Spot");
        sp.localRotation = Quaternion.Euler(50f, 0f, 0f);
        spot = sp.gameObject.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.spotAngle = 45f;
        spot.range = 60f;
        spot.intensity = 30f;
        spot.color = new Color(1f, 0.95f, 0.85f);
    }

    void Update()
    {
        t += Time.deltaTime;
        rotor.Rotate(0f, 1500f * Time.deltaTime, 0f);
        tailRotor.Rotate(2000f * Time.deltaTime, 0f, 0f);

        float arrive = Mathf.Max(1f, total - 12f);
        Vector3 hover = lz + Vector3.up * 14f;
        if (t < arrive)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / arrive);
            Vector3 pos = Vector3.Lerp(start, hover, k);
            Vector3 dir = hover - start;
            dir.y = 0f;
            transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir) * Quaternion.Euler(8f, 0f, 0f));
        }
        else
        {
            float k = Mathf.Clamp01((t - arrive) / 10f);
            transform.position = Vector3.Lerp(hover, lz + Vector3.up * 0.1f, Mathf.SmoothStep(0f, 1f, k));
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Time.deltaTime * 2f);
        }
        if (t > total + 20f) Destroy(gameObject);
    }
}

// Qizil signal tutuni (doimiy zarrachalar)
public class FlareSmoke : MonoBehaviour
{
    void Start()
    {
        var ps = gameObject.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = 4f;
        main.startSpeed = 2.5f;
        main.startSize = new ParticleSystem.MinMaxCurve(1f, 2.2f);
        main.startColor = new Color(0.9f, 0.15f, 0.1f, 0.6f);
        main.gravityModifier = -0.05f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        var em = ps.emission;
        em.rateOverTime = 25f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.2f;
        transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 2f));
        var r = GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = GameAssets.I.particleTemplate;
        ps.Play();
    }
}
