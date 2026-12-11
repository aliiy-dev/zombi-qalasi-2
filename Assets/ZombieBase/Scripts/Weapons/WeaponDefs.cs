using UnityEngine;

public enum WeaponClass { Pistol, SMG, Rifle, Sniper, Shotgun, LMG }
public enum FireMode { Semi, Auto }

// Qurol xususiyatlari (CS2 dagi qurollardan ilhomlangan).
public class WeaponDef
{
    public string id, name;
    public WeaponClass cls;
    public FireMode mode;
    public float damage, fireRate, reloadTime, spread, aimSpread, recoil;
    public float headMult = 2f, moveMult = 1f, zoomFov = 55f, range = 120f;
    public int magSize, maxReserve, pellets = 1, penetration = 1, wallCost;
    public bool boxOnly;
    public Color color;
    public Sound sound;
}

public static class WeaponDB
{
    public static readonly WeaponDef[] All =
    {
        new WeaponDef { id = "glock", name = "Glock-18", cls = WeaponClass.Pistol, mode = FireMode.Semi, damage = 30, fireRate = 6.5f,
            magSize = 20, maxReserve = 120, reloadTime = 2.2f, spread = 1.2f, aimSpread = 0.4f, headMult = 2.5f, recoil = 0.8f,
            color = new Color(0.18f, 0.18f, 0.2f), sound = Sound.Pistol },
        new WeaponDef { id = "usp", name = "USP-S", cls = WeaponClass.Pistol, mode = FireMode.Semi, damage = 40, fireRate = 5f,
            magSize = 12, maxReserve = 96, reloadTime = 2.2f, spread = 1f, aimSpread = 0.2f, headMult = 3f, recoil = 1f,
            wallCost = 500, color = new Color(0.22f, 0.24f, 0.22f), sound = Sound.Pistol },
        new WeaponDef { id = "deagle", name = "Desert Eagle", cls = WeaponClass.Pistol, mode = FireMode.Semi, damage = 110, fireRate = 2.4f,
            magSize = 7, maxReserve = 49, reloadTime = 2.2f, spread = 2.2f, aimSpread = 0.3f, headMult = 3f, recoil = 3.5f, penetration = 2,
            wallCost = 1200, color = new Color(0.62f, 0.62f, 0.64f), sound = Sound.Sniper },
        new WeaponDef { id = "mp9", name = "MP9", cls = WeaponClass.SMG, mode = FireMode.Auto, damage = 26, fireRate = 14f,
            magSize = 30, maxReserve = 240, reloadTime = 2.1f, spread = 2.4f, aimSpread = 1.2f, recoil = 0.5f,
            wallCost = 1000, color = new Color(0.14f, 0.14f, 0.15f), sound = Sound.Smg },
        new WeaponDef { id = "p90", name = "P90", cls = WeaponClass.SMG, mode = FireMode.Auto, damage = 26, fireRate = 13.5f,
            magSize = 50, maxReserve = 300, reloadTime = 3.3f, spread = 2.2f, aimSpread = 1f, recoil = 0.45f,
            boxOnly = true, color = new Color(0.32f, 0.36f, 0.28f), sound = Sound.Smg },
        new WeaponDef { id = "nova", name = "Nova", cls = WeaponClass.Shotgun, mode = FireMode.Semi, damage = 26, fireRate = 1.2f,
            magSize = 8, maxReserve = 64, reloadTime = 3.2f, spread = 6f, aimSpread = 4.5f, headMult = 1.5f, recoil = 4f, pellets = 9,
            range = 40f, wallCost = 900, color = new Color(0.35f, 0.22f, 0.12f), sound = Sound.Shotgun },
        new WeaponDef { id = "ak47", name = "AK-47", cls = WeaponClass.Rifle, mode = FireMode.Auto, damage = 36, fireRate = 10f,
            magSize = 30, maxReserve = 180, reloadTime = 2.5f, spread = 2f, aimSpread = 0.5f, headMult = 3f, recoil = 1.1f, penetration = 2,
            wallCost = 1500, color = new Color(0.42f, 0.24f, 0.1f), sound = Sound.Rifle },
        new WeaponDef { id = "m4a4", name = "M4A4", cls = WeaponClass.Rifle, mode = FireMode.Auto, damage = 33, fireRate = 11f,
            magSize = 30, maxReserve = 180, reloadTime = 3.1f, spread = 1.6f, aimSpread = 0.35f, headMult = 3f, recoil = 0.9f, penetration = 2,
            wallCost = 1400, color = new Color(0.2f, 0.21f, 0.2f), sound = Sound.Rifle },
        new WeaponDef { id = "awp", name = "AWP", cls = WeaponClass.Sniper, mode = FireMode.Semi, damage = 450, fireRate = 0.75f,
            magSize = 5, maxReserve = 40, reloadTime = 3.7f, spread = 6f, aimSpread = 0f, headMult = 4f, recoil = 5f, penetration = 6,
            zoomFov = 20f, moveMult = 0.85f, range = 250f, boxOnly = true, color = new Color(0.2f, 0.33f, 0.2f), sound = Sound.Sniper },
        new WeaponDef { id = "negev", name = "Negev", cls = WeaponClass.LMG, mode = FireMode.Auto, damage = 35, fireRate = 13f,
            magSize = 150, maxReserve = 300, reloadTime = 5.7f, spread = 3f, aimSpread = 1.5f, recoil = 0.6f, penetration = 2,
            moveMult = 0.8f, boxOnly = true, color = new Color(0.28f, 0.28f, 0.26f), sound = Sound.Lmg },
    };

    public static WeaponDef Get(string id)
    {
        foreach (var w in All) if (w.id == id) return w;
        return null;
    }
}

// O'yinchi qo'lidagi aniq bir qurol: kuchaytirish darajasi va o'qlari bilan.
public class WeaponInstance
{
    public const int MaxLevel = 5;
    public static readonly int[] UpgradeCosts = { 2000, 3500, 5500, 8000, 12000 };

    public readonly WeaponDef def;
    public int level, mag, reserve;

    public WeaponInstance(WeaponDef def, int level = 0)
    {
        this.def = def;
        this.level = level;
        Refill();
    }

    public float Damage => def.damage * Mathf.Pow(1.45f, level);
    public int MagSize => Mathf.RoundToInt((Operation.Custom && Operation.Attachment==3?1.4f:1)*def.magSize * (1f + 0.25f * level));
    public int MaxReserve => Mathf.RoundToInt(def.maxReserve * (1f + 0.25f * level));
    public float FireRate => def.fireRate * (1f + 0.08f * level);
    public string DisplayName => level > 0 ? $"{def.name} +{level}" : def.name;
    public bool IsFull => mag >= MagSize && reserve >= MaxReserve;

    public void Refill()
    {
        mag = MagSize;
        reserve = MaxReserve;
    }
}
