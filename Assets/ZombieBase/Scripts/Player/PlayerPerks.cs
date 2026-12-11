using System.Collections.Generic;
using UnityEngine;

public enum PerkType { IronSkin, FastHands, DoubleTap, WindRunner, ThirdHand }

public class PerkDef
{
    public PerkType type;
    public string name, shortName, desc;
    public int cost;
    public Color color;
}

// Perk (ichimlik) mashinalari — Black Ops'dagi Juggernog, Speed Cola va boshqalarga o'xshash.
public static class PerkDB
{
    static readonly PerkDef[] defs =
    {
        new PerkDef { type = PerkType.IronSkin, name = "Temir Teri", shortName = "TT", desc = "Jon 100 → 250", cost = 2500, color = new Color(0.8f, 0.12f, 0.12f) },
        new PerkDef { type = PerkType.FastHands, name = "Tez Qo'l", shortName = "TQ", desc = "Qayta o'qlash 2 barobar tez", cost = 3000, color = new Color(0.15f, 0.7f, 0.25f) },
        new PerkDef { type = PerkType.DoubleTap, name = "Ikki Zarba", shortName = "IZ", desc = "Otish tezligi +33%, zarar +25%", cost = 2000, color = new Color(0.95f, 0.6f, 0.1f) },
        new PerkDef { type = PerkType.WindRunner, name = "Shamol Oyoq", shortName = "SO", desc = "Yurish tezligi +20%", cost = 2000, color = new Color(0.2f, 0.55f, 1f) },
        new PerkDef { type = PerkType.ThirdHand, name = "Uchinchi Qo'l", shortName = "UQ", desc = "3 ta qurol olib yurish", cost = 4000, color = new Color(0.55f, 0.9f, 0.3f) },
    };

    public static PerkDef Get(PerkType t) => defs[(int)t];
}

public class PlayerPerks : MonoBehaviour
{
    readonly List<PerkType> owned = new List<PerkType>();
    public IReadOnlyList<PerkType> Owned => owned;

    public bool Has(PerkType p) => owned.Contains(p);

    public void Add(PerkType p)
    {
        if (Has(p)) return;
        owned.Add(p);
        if (p == PerkType.IronSkin) GameManager.I.Health.HealFull();
    }

    public float ReloadMult => Has(PerkType.FastHands) ? 0.5f : 1f;
    public float FireRateMult => Has(PerkType.DoubleTap) ? 1.33f : 1f;
    public float DamageMult => Has(PerkType.DoubleTap) ? 1.25f : 1f;
    public float SpeedMult => Has(PerkType.WindRunner) ? 1.2f : 1f;
}
