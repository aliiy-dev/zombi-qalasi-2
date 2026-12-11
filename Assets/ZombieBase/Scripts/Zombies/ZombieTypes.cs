using UnityEngine;

public enum ZombieKind { Walker, Runner, Brute, Exploder, Boss, Spitter }

public class ZombieDef
{
    public ZombieKind kind;
    public string name;
    public float hpMult, baseSpeed, speedPerRound, maxSpeed, damage, attackRate, scale, buildingMult;
    public int bonusPoints, xp;
    public Color skin, shirt, pants, eyes;
}

// Zombi turlari. Raundlar o'tgan sari kuchliroq turlar paydo bo'ladi.
public static class ZombieDB
{
    static readonly ZombieDef[] defs =
    {
        new ZombieDef { kind = ZombieKind.Walker, name = "Zombi", hpMult = 1f, baseSpeed = 1.7f, speedPerRound = 0.22f, maxSpeed = 4.2f,
            damage = 22f, attackRate = 1f, scale = 1f, buildingMult = 1f, xp = 10,
            skin = new Color(0.45f, 0.52f, 0.4f), shirt = new Color(0.32f, 0.3f, 0.27f), pants = new Color(0.2f, 0.22f, 0.3f), eyes = new Color(1f, 0.85f, 0.2f) },
        new ZombieDef { kind = ZombieKind.Runner, name = "Yuguruvchi", hpMult = 0.7f, baseSpeed = 4.6f, speedPerRound = 0.06f, maxSpeed = 6.5f,
            damage = 16f, attackRate = 1.4f, scale = 0.92f, buildingMult = 1f, bonusPoints = 10, xp = 14,
            skin = new Color(0.52f, 0.45f, 0.36f), shirt = new Color(0.4f, 0.1f, 0.08f), pants = new Color(0.15f, 0.15f, 0.15f), eyes = new Color(1f, 0.1f, 0.1f) },
        new ZombieDef { kind = ZombieKind.Brute, name = "Bahaybat", hpMult = 4f, baseSpeed = 1.5f, speedPerRound = 0.1f, maxSpeed = 3.4f,
            damage = 45f, attackRate = 0.7f, scale = 1.55f, buildingMult = 3f, bonusPoints = 60, xp = 45,
            skin = new Color(0.36f, 0.32f, 0.4f), shirt = new Color(0.14f, 0.14f, 0.16f), pants = new Color(0.12f, 0.1f, 0.08f), eyes = new Color(1f, 0.3f, 0.1f) },
        new ZombieDef { kind = ZombieKind.Exploder, name = "Portlovchi", hpMult = 0.8f, baseSpeed = 3.2f, speedPerRound = 0.05f, maxSpeed = 4.5f,
            damage = 60f, attackRate = 1f, scale = 1.05f, buildingMult = 2f, bonusPoints = 20, xp = 18,
            skin = new Color(0.6f, 0.45f, 0.2f), shirt = new Color(0.45f, 0.28f, 0.05f), pants = new Color(0.25f, 0.2f, 0.1f), eyes = new Color(1f, 0.6f, 0f) },
        new ZombieDef { kind = ZombieKind.Boss, name = "Qo'mondon", hpMult = 25f, baseSpeed = 2.1f, speedPerRound = 0.05f, maxSpeed = 3.6f,
            damage = 70f, attackRate = 0.8f, scale = 2.4f, buildingMult = 4f, bonusPoints = 500, xp = 250,
            skin = new Color(0.26f, 0.18f, 0.2f), shirt = new Color(0.1f, 0.05f, 0.05f), pants = new Color(0.08f, 0.06f, 0.06f), eyes = new Color(0.8f, 0f, 1f) },
        new ZombieDef { kind = ZombieKind.Spitter, name = "Tupuruvchi", hpMult = 0.9f, baseSpeed = 2.2f, speedPerRound = 0.05f, maxSpeed = 3.5f,
            damage = 18f, attackRate = 1f, scale = 1.1f, buildingMult = 1.5f, bonusPoints = 30, xp = 22,
            skin = new Color(0.35f, 0.55f, 0.2f), shirt = new Color(0.2f, 0.3f, 0.1f), pants = new Color(0.15f, 0.18f, 0.1f), eyes = new Color(0.4f, 1f, 0.2f) },
    };

    public static ZombieDef Get(ZombieKind k) => defs[(int)k];
}
