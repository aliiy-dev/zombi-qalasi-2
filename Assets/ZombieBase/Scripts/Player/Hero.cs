using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// Dota 2 uslubidagi qahramon: tajriba (XP), daraja, mahorat ochkolari va 3 ta mahorat (Q, C, X-ulti).
public class Hero : MonoBehaviour
{
    public Transform cam;

    public int Level { get; private set; } = 1;
    public int XP { get; private set; }
    public int SkillPoints { get; private set; } = 1;
    public readonly int[] AbilityLevel = new int[3];
    readonly float[] cooldownEnd = new float[3];

    public const int MaxHeroLevel = 25;
    public static readonly string[] Names = { "Granata", "Zarba to'lqini", "Havo hujumi" };
    public static readonly int[] MaxLevels = { 4, 4, 3 };

    static readonly float[] GrenadeDmg = { 150, 300, 550, 900 };
    static readonly float[] GrenadeRadius = { 4.5f, 5f, 5.5f, 6f };
    static readonly float[] WaveDmg = { 80, 160, 280, 450 };
    static readonly float[] WaveRadius = { 6f, 7f, 8f, 9f };
    static readonly float[] WaveStun = { 1f, 1.5f, 2f, 2.5f };
    static readonly float[] StrikeDmg = { 400, 800, 1400 };
    static readonly int[] StrikeBombs = { 8, 10, 12 };

    public int XPToNext => 60 + Level * 40;
    public float DamageMult => 1f + 0.03f * (Level - 1);
    float AbilityScale => DamageMult * (1f + 0.05f * RoundManager.I.Round);

    public Key KeyFor(int i) => i == 0 ? Controls.Grenade : i == 1 ? Controls.Shockwave : Controls.Ultimate;

    public float Cooldown(int i)
    {
        int l = Mathf.Max(1, AbilityLevel[i]);
        return i == 0 ? 11f - l : i == 1 ? 18f - l : 100f - 15f * l;
    }

    public float CooldownLeft(int i) => Mathf.Max(0f, cooldownEnd[i] - Time.time);

    public bool CanLevel(int i, out string reason)
    {
        reason = null;
        if (AbilityLevel[i] >= MaxLevels[i]) { reason = "Maksimal daraja"; return false; }
        int need = i == 2 ? 6 + 6 * AbilityLevel[i] : 2 * AbilityLevel[i] + 1;
        if (Level < need) { reason = $"Qahramon darajasi {need} kerak"; return false; }
        if (SkillPoints <= 0) { reason = "Mahorat ochkosi yo'q"; return false; }
        return true;
    }

    public void LevelUpAbility(int i)
    {
        if (!CanLevel(i, out _)) return;
        SkillPoints--;
        AbilityLevel[i]++;
        Sfx.Play2D(Sound.LevelUp, 0.6f);
    }

    public void AddXP(int amount)
    {
        if (Level >= MaxHeroLevel) return;
        XP += amount;
        while (XP >= XPToNext && Level < MaxHeroLevel)
        {
            XP -= XPToNext;
            Level++;
            SkillPoints++;
            HUD.Announce($"DARAJA {Level}!", new Color(1f, 0.8f, 0.2f));
            Sfx.Play2D(Sound.LevelUp, 0.7f);
        }
    }

    public string Describe(int i)
    {
        switch (i)
        {
            case 0: return "Oldinga granata uloqtiradi. Atrofdagi zombilarni portlatadi.\n\n" +
                           "Zarar: 150 / 300 / 550 / 900\nRadius: 4.5 / 5 / 5.5 / 6 m\nQayta tiklanish: 10 / 9 / 8 / 7 s";
            case 1: return "Atrofingizdagi zombilarni zarba bilan uloqtiradi va hushidan ketkazadi.\n\n" +
                           "Zarar: 80 / 160 / 280 / 450\nRadius: 6 / 7 / 8 / 9 m\nHushsizlik: 1 / 1.5 / 2 / 2.5 s\nQayta tiklanish: 17 / 16 / 15 / 14 s";
            default: return "ULTI. Qaragan joyingizga havodan bombalar yog'diradi.\n\n" +
                            "Har bomba: 400 / 800 / 1400\nBombalar: 8 / 10 / 12\nQayta tiklanish: 85 / 70 / 55 s\n(6, 12, 18-darajalarda ochiladi)";
        }
    }

    void Update()
    {
        if (!GameManager.InputActive || GameManager.I.Build.Active) return;
        for (int i = 0; i < 3; i++)
            if (Controls.Pressed(KeyFor(i))) TryCast(i);
    }

    void TryCast(int i)
    {
        if (AbilityLevel[i] == 0)
        {
            HUD.Message($"{Names[i]} hali o'rganilmagan — [{Controls.HeroPanel}] ni bosing");
            Sfx.Play2D(Sound.Denied, 0.5f);
            return;
        }
        if (CooldownLeft(i) > 0f)
        {
            Sfx.Play2D(Sound.Denied, 0.4f);
            return;
        }
        cooldownEnd[i] = Time.time + Cooldown(i);
        int l = AbilityLevel[i] - 1;
        switch (i)
        {
            case 0:
                Grenade.Throw(cam.position + cam.forward * 0.6f, cam.forward * 18f + Vector3.up * 3f, GrenadeRadius[l], GrenadeDmg[l] * AbilityScale);
                Sfx.Play2D(Sound.Melee, 0.5f, 0.8f);
                break;
            case 1:
                Shockwave(WaveRadius[l], WaveDmg[l] * AbilityScale, WaveStun[l]);
                break;
            case 2:
                Vector3 target = cam.position + Shapes.Flat(cam.forward) * 30f;
                int mask = ~((1 << Layers.Player) | (1 << Layers.IgnoreRaycast) | (1 << Layers.Zombie));
                if (Physics.Raycast(cam.position, cam.forward, out var hit, 120f, mask, QueryTriggerInteraction.Ignore)) target = hit.point;
                target.y = Mathf.Max(target.y, 0f);
                StartCoroutine(Airstrike(target, StrikeDmg[l] * AbilityScale, StrikeBombs[l]));
                break;
        }
    }

    void Shockwave(float radius, float damage, float stun) => Combat.Shockwave(transform.position, radius, damage, stun);

    IEnumerator Airstrike(Vector3 center, float damage, int bombs)
    {
        const float radius = 7f;
        var marker = Shapes.Make(PrimitiveType.Cylinder, null, center + Vector3.up * 0.05f, new Vector3(radius * 2f, 0.01f, radius * 2f),
            GameAssets.Unlit(new Color(1f, 0.1f, 0.05f, 0.3f), true));
        HUD.Announce("HAVO HUJUMI!", new Color(1f, 0.4f, 0.1f));
        Sfx.Play2D(Sound.PowerUp, 0.7f, 0.5f);
        yield return new WaitForSeconds(1.2f);
        for (int b = 0; b < bombs; b++)
        {
            Vector2 r = Random.insideUnitCircle * radius;
            Vector3 p = center + new Vector3(r.x, 0f, r.y);
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 60f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) p = hit.point;
            Combat.Explode(p + Vector3.up * 0.5f, 4.5f, damage, DamageSource.Ability, false, false, true);
            yield return new WaitForSeconds(0.18f);
        }
        Destroy(marker);
    }
}

public class Grenade : MonoBehaviour
{
    float fuse = 1.4f, radius, damage;
    Light blink;

    public static void Throw(Vector3 pos, Vector3 velocity, float radius, float damage)
    {
        var go = Shapes.Make(PrimitiveType.Sphere, null, pos, Vector3.one * 0.18f, GameAssets.Metal(new Color(0.2f, 0.28f, 0.15f)), true);
        go.name = "Granata";
        go.layer = Layers.IgnoreRaycast;
        var rb = go.AddComponent<Rigidbody>();
        rb.mass = 0.5f;
        rb.linearVelocity = velocity;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        var g = go.AddComponent<Grenade>();
        g.radius = radius;
        g.damage = damage;
        g.blink = go.AddComponent<Light>();
        g.blink.color = Color.red;
        g.blink.range = 3f;
    }

    void Update()
    {
        fuse -= Time.deltaTime;
        blink.intensity = Mathf.Sin(Time.time * 30f) > 0f ? 3f : 0f;
        if (fuse > 0f) return;
        Combat.Explode(transform.position, radius, damage, DamageSource.Ability, false, false, true);
        Destroy(gameObject);
    }
}
