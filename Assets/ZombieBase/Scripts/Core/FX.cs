using UnityEngine;
using UnityEngine.Rendering;

// Vizual effektlar: qon, uchqun, portlash, o'q izi, yorug'lik chaqnashi.
public static class FX
{
    public static void Burst(Vector3 pos, Vector3 dir, Color color, int count, float speed, float size, float life,
        float gravity = 1f, float angle = 35f)
    {
        var go = new GameObject("FX");
        go.transform.position = pos;
        go.transform.rotation = dir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(dir) : Quaternion.identity;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 0.1f;
        main.loop = false;
        main.playOnAwake = false;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life * 0.5f, life);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size);
        main.startColor = color;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count;
        main.stopAction = ParticleSystemStopAction.Destroy;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = angle;
        shape.radius = 0.05f;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = GameAssets.I.particleTemplate;
        r.shadowCastingMode = ShadowCastingMode.Off;
        ps.Play();
    }

    public static void Blood(Vector3 pos, Vector3 dir, int count = 10) =>
        Burst(pos, dir, new Color(0.52f, 0.03f, 0.02f), count, 3.5f, 0.09f, 0.6f, 1.5f, 40f);   // haqiqiy: to'q qizil qon

    public static void Impact(Vector3 pos, Vector3 normal)
    {
        Burst(pos, normal, new Color(0.55f, 0.5f, 0.42f), 7, 3f, 0.05f, 0.45f, 1f, 30f);
        Burst(pos, normal, new Color(1f, 0.8f, 0.4f), 3, 5f, 0.025f, 0.15f, 0.5f, 25f);
        if (Random.value < 0.5f) Sfx.PlayAt(Sound.Impact, pos, 0.5f, Random.Range(0.85f, 1.15f));
    }

    public static void Explosion(Vector3 pos, float radius)
    {
        Burst(pos, Vector3.up, new Color(1f, 0.55f, 0.1f), 45, radius * 2.2f, 0.45f, 0.5f, -0.2f, 90f);
        Burst(pos, Vector3.up, new Color(1f, 0.9f, 0.5f), 20, radius * 3f, 0.08f, 0.8f, 1f, 70f);
        Burst(pos, Vector3.up, new Color(0.16f, 0.15f, 0.14f), 30, radius * 1.1f, 1f, 1.6f, -0.3f, 80f);
        Flash(pos + Vector3.up, new Color(1f, 0.6f, 0.2f), 12f, radius * 3f, 0.3f);
        Sfx.PlayAt(Sound.Explosion, pos, 1f, Random.Range(0.85f, 1.1f));
        var gm = GameManager.I;
        if (gm != null)
        {
            float d = Vector3.Distance(gm.player.position, pos);
            gm.Motor.Shake(Mathf.Clamp01(1f - d / (radius * 5f)) * 0.6f);
        }
    }

    public static void Tracer(Vector3 from, Vector3 to, Color color, float width = 0.02f)
    {
        var go = new GameObject("Tracer");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
        lr.startWidth = width;
        lr.endWidth = width * 0.4f;
        lr.sharedMaterial = GameAssets.Unlit(color);
        lr.shadowCastingMode = ShadowCastingMode.Off;
        lr.receiveShadows = false;
        go.AddComponent<TimedFx>().Init(0.05f);
    }

    public static void Flash(Vector3 pos, Color color, float intensity, float range, float duration)
    {
        var go = new GameObject("Flash");
        go.transform.position = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        go.AddComponent<TimedFx>().Init(duration);
    }
}

// Qisqa muddatli effektni asta so'ndirib, keyin o'chirib tashlaydi.
public class TimedFx : MonoBehaviour
{
    float life, t, startIntensity;
    Light lightComp;
    LineRenderer line;

    public void Init(float duration)
    {
        life = duration;
        lightComp = GetComponent<Light>();
        line = GetComponent<LineRenderer>();
        if (lightComp != null) startIntensity = lightComp.intensity;
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(1f - t / life);
        if (lightComp != null) lightComp.intensity = startIntensity * k;
        if (line != null) line.widthMultiplier = k;
        if (t >= life) Destroy(gameObject);
    }
}
