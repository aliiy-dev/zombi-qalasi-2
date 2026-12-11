using UnityEngine;

// Tupuruvchi zombining kislota to'pi: yoy bo'ylab uchadi, yerga tushgach zaharli ko'lmak qoldiradi.
public class AcidBall : MonoBehaviour
{
    Vector3 from, to;
    float t, duration, damage;

    public static void Launch(Vector3 from, Vector3 to, float damage)
    {
        var go = Shapes.Make(PrimitiveType.Sphere, null, from, Vector3.one * 0.3f, GameAssets.Lit(new Color(0.4f, 1f, 0.15f), 3f));
        go.name = "Acid";
        var a = go.AddComponent<AcidBall>();
        a.from = from;
        a.to = to;
        a.damage = damage;
        a.duration = Mathf.Clamp(Vector3.Distance(from, to) / 14f, 0.4f, 1.3f);
        var l = go.AddComponent<Light>();
        l.color = new Color(0.4f, 1f, 0.2f);
        l.range = 3f;
        l.intensity = 2f;
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / duration);
        transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 2.5f;
        if (k < 1f) return;
        FX.Burst(to + Vector3.up * 0.2f, Vector3.up, new Color(0.35f, 0.9f, 0.1f), 25, 3f, 0.12f, 0.6f, 1f, 70f);
        Sfx.PlayAt(Sound.Acid, to, 0.9f);
        AcidPool.Create(to, damage);
        NetGame.I?.HostFx(2, to, 1.7f);
        Destroy(gameObject);
    }
}

public class AcidPool : MonoBehaviour
{
    float life = 6f, tick, damage;
    bool visualOnly;
    const float Radius = 1.7f;
    static readonly System.Collections.Generic.List<(Transform t, IDamageable d)> players = new System.Collections.Generic.List<(Transform, IDamageable)>();

    public static void Create(Vector3 pos, float damage, bool visualOnly = false)
    {
        if (Physics.Raycast(pos + Vector3.up * 2f, Vector3.down, out var hit, 5f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) pos = hit.point;
        var go = Shapes.Make(PrimitiveType.Cylinder, null, pos + Vector3.up * 0.03f, new Vector3(Radius * 2f, 0.01f, Radius * 2f),
            GameAssets.Lit(new Color(0.3f, 0.85f, 0.1f), 1.2f, 0.9f));
        go.name = "Acid Pool";
        var a = go.AddComponent<AcidPool>();
        a.damage = damage;
        a.visualOnly = visualOnly;
    }

    void Update()
    {
        life -= Time.deltaTime;
        transform.localScale = new Vector3(Radius * 2f, 0.01f, Radius * 2f) * Mathf.Clamp01(life / 1.5f + 0.2f);
        if (life <= 0f)
        {
            Destroy(gameObject);
            return;
        }
        if (visualOnly) return;
        tick -= Time.deltaTime;
        if (tick > 0f) return;
        tick = 0.5f;
        NetGame.LivingPlayers(players);
        foreach (var pl in players)
        {
            Vector3 d = pl.t.position - transform.position;
            if (Mathf.Abs(d.y) < 1.5f && new Vector2(d.x, d.z).magnitude < Radius) pl.d.TakeDamage(damage * 0.5f);
        }
    }
}
