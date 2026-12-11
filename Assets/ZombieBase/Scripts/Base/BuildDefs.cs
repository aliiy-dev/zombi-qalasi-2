using UnityEngine;

public enum BuildKind { WoodWall, StoneWall, Turret, SpikeTrap, Mine, GoldMine, Mortar, HQ }

// Clash of Clans uslubidagi qurilmalar. Baza yadrosi (HQ) darajasi nechta va qanday bino qurish mumkinligini belgilaydi.
public class BuildDef
{
    public BuildKind kind;
    public string name, desc;
    public int cost;
    public float hp;
    public Vector3 size;
    public int hqRequired = 1;
    public int maxLevel = 1;
    public int[] upgradeCosts = new int[0];
    public bool blocks = true;
    public bool trap;
    public System.Func<int, int> maxCount = hq => 99;
}

public static class BuildDB
{
    public static readonly BuildDef[] Placeable =
    {
        new BuildDef { kind = BuildKind.WoodWall, name = "Yog'och to'siq", desc = "Zombilar yo'lini to'sadi", cost = 200, hp = 500,
            size = new Vector3(3f, 2f, 0.5f), maxLevel = 3, upgradeCosts = new[] { 300, 600 }, maxCount = hq => 6 + 6 * hq },
        new BuildDef { kind = BuildKind.StoneWall, name = "Beton devor", desc = "Juda mustahkam devor", cost = 500, hp = 1600,
            size = new Vector3(3f, 2.4f, 0.8f), hqRequired = 2, maxLevel = 3, upgradeCosts = new[] { 800, 1500 }, maxCount = hq => 4 * hq },
        new BuildDef { kind = BuildKind.Turret, name = "Avto-minora", desc = "Yaqin zombilarga o'zi o'q uzadi", cost = 1500, hp = 700,
            size = new Vector3(1.4f, 1.9f, 1.4f), maxLevel = 5, upgradeCosts = new[] { 2000, 3500, 5500, 8000 }, maxCount = hq => hq },
        new BuildDef { kind = BuildKind.SpikeTrap, name = "Tikan tuzoq", desc = "Zombilarni yaralaydi va sekinlashtiradi", cost = 600, hp = 1,
            size = new Vector3(3f, 0.25f, 3f), maxLevel = 3, upgradeCosts = new[] { 900, 1800 }, blocks = false, trap = true, maxCount = hq => 2 * hq },
        new BuildDef { kind = BuildKind.Mine, name = "Mina", desc = "Zombi bosganda portlaydi (1 martalik)", cost = 300, hp = 1,
            size = new Vector3(0.8f, 0.2f, 0.8f), blocks = false, trap = true, maxCount = hq => 3 * hq },
        new BuildDef { kind = BuildKind.GoldMine, name = "Oltin kon", desc = "Har raund oxirida $ beradi", cost = 1200, hp = 600,
            size = new Vector3(2f, 2f, 2f), maxLevel = 3, upgradeCosts = new[] { 1500, 3000 }, maxCount = hq => hq },
        new BuildDef { kind = BuildKind.Mortar, name = "Minomyot", desc = "Uzoqdagi zombilar to'dasini portlatadi", cost = 4000, hp = 900,
            size = new Vector3(2f, 1.6f, 2f), hqRequired = 3, maxLevel = 3, upgradeCosts = new[] { 5000, 8000 }, maxCount = hq => Mathf.Max(0, hq - 2) },
    };

    public static readonly BuildDef HQ = new BuildDef
    {
        kind = BuildKind.HQ, name = "Baza yadrosi", cost = 0, hp = 3000, size = new Vector3(3f, 3f, 3f),
        maxLevel = 5, upgradeCosts = new[] { 2500, 5000, 8000, 12000 }, maxCount = hq => 1
    };

    public static BuildDef Get(BuildKind k)
    {
        if (k == BuildKind.HQ) return HQ;
        foreach (var d in Placeable) if (d.kind == k) return d;
        return null;
    }
}
