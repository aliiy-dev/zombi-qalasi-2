using System.Collections.Generic;
using UnityEngine;

public enum PowerUpType { MaxAmmo, InstaKill, DoublePoints, Nuke, Carpenter }

// O'lgan zombilardan tushadigan bonuslar (Black Ops uslubi). Multiplayerda: xost boshqaradi, effekt hamma o'yinchiga ta'sir qiladi.
public class PowerUp : MonoBehaviour
{
    public static readonly List<PowerUp> Active = new List<PowerUp>();
    public static float InstaKillUntil;
    public static bool InstaKill => Time.time < InstaKillUntil;

    static readonly string[] Names = { "MAKS O'Q-DORI", "BIR ZARBADA O'LDIRISH", "IKKI BAROBAR OCHKO", "YADRO BOMBASI", "DURADGOR" };
    static readonly Color[] Colors =
    {
        new Color(0.3f, 1f, 0.3f), new Color(1f, 0.2f, 0.2f), new Color(1f, 0.85f, 0.1f), new Color(1f, 0.5f, 0.1f), new Color(0.4f, 0.7f, 1f)
    };

    public PowerUpType Type { get; private set; }
    public int NetId { get; set; }
    public string Name => Names[(int)Type];
    public Color Color => Colors[(int)Type];

    float spawnTime;
    Transform visual;
    Vector3 basePos;

    static readonly List<(Transform t, IDamageable d)> players = new List<(Transform, IDamageable)>();

    public static PowerUp Spawn(PowerUpType type, Vector3 pos)
    {
        var go = new GameObject("PowerUp " + type);
        go.transform.position = pos + Vector3.up;
        var p = go.AddComponent<PowerUp>();
        p.Type = type;
        p.spawnTime = Time.time;
        p.basePos = go.transform.position;
        p.visual = Shapes.Make(PrimitiveType.Cube, go.transform, Vector3.zero, Vector3.one * 0.45f, GameAssets.Lit(p.Color, 3f)).transform;
        Shapes.Make(PrimitiveType.Sphere, p.visual, Vector3.zero, Vector3.one * 1.5f, GameAssets.Unlit(new Color(p.Color.r, p.Color.g, p.Color.b, 0.25f), true));
        var l = go.AddComponent<Light>();
        l.color = p.Color;
        l.range = 5f;
        l.intensity = 3f;
        return p;
    }

    void OnEnable() => Active.Add(this);
    void OnDisable() => Active.Remove(this);

    void Update()
    {
        float age = Time.time - spawnTime;
        visual.gameObject.SetActive(age < 20f || Mathf.Sin(age * 20f) > 0f);
        visual.Rotate(40f * Time.deltaTime, 90f * Time.deltaTime, 0f);
        transform.position = basePos + Vector3.up * Mathf.Sin(age * 3f) * 0.15f;

        // Mijozda bonus faqat ko'rinish — uni xost boshqaradi
        if (Net.IsClient) return;
        if (age > 25f)
        {
            NetGame.I?.HostPowerTaken(this);
            Destroy(gameObject);
            return;
        }
        if (!GameManager.WorldRunning) return;
        NetGame.LivingPlayers(players);
        foreach (var pl in players)
        {
            if (Vector3.Distance(pl.t.position + Vector3.up, transform.position) >= 1.6f) continue;
            Collect();
            return;
        }
    }

    void Collect()
    {
        // Faqat xost/yakka: dunyoga ta'sir (zombilarni o'ldirish, binolarni tuzatish, insta-kill)
        switch (Type)
        {
            case PowerUpType.InstaKill:
                InstaKillUntil = Time.time + 30f;
                break;
            case PowerUpType.Nuke:
                foreach (var z in RoundManager.I.Alive.ToArray()) z.KillSilently();
                break;
            case PowerUpType.Carpenter:
                foreach (var b in Buildable.All.ToArray()) b.RepairFull();
                break;
        }
        NetGame.I?.HostPowerTaken(this);
        ApplyEffect(Type);
        Destroy(gameObject);
    }

    // Har bir o'yinchida: shaxsiy effekt (o'q-dori, pul) va e'lon
    public static void ApplyEffect(PowerUpType type)
    {
        var gm = GameManager.I;
        switch (type)
        {
            case PowerUpType.MaxAmmo: gm.Weapons.RefillAll(); break;
            case PowerUpType.DoublePoints: Economy.I.DoublePointsUntil = Time.time + 30f; break;
            case PowerUpType.Nuke:
                Economy.I.Add(400, false);
                FX.Flash(gm.player.position + Vector3.up * 10f, new Color(1f, 0.6f, 0.2f), 8f, 100f, 1f);
                break;
            case PowerUpType.Carpenter: Economy.I.Add(200, false); break;
        }
        HUD.Announce(Names[(int)type], Colors[(int)type]);
        Sfx.Play2D(Sound.PowerUp, 0.9f);
    }
}
