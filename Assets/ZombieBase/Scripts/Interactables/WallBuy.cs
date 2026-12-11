using UnityEngine;

// Devorga osilgan qurol (Black Ops uslubi): [G] bilan sotib olish, qayta bosganda o'q-dori.
public class WallBuy : Interactable
{
    public string weaponId;
    WeaponDef def;

    void Start()
    {
        def = WeaponDB.Get(weaponId);
        var holder = Shapes.Pivot(transform, new Vector3(0f, 1.45f, -0.1f), "Display");
        var model = ViewModelBuilder.Build(def, 0, holder, out _, false, GameAssets.Lit(new Color(0.85f, 0.85f, 0.8f), 0.6f));
        model.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        model.transform.localScale = Vector3.one * 2.2f;
    }

    int AmmoCost(WeaponInstance w) => def.wallCost / 2 * (1 + w.level);

    public override string GetPrompt()
    {
        var have = GameManager.I.Weapons.Find(def.id);
        if (have != null) return $"[{Controls.Interact}] {def.name} o'q-dorisi — ${AmmoCost(have)}";
        return $"[{Controls.Interact}] {def.name} sotib olish — ${def.wallCost}";
    }

    public override void Interact()
    {
        var weapons = GameManager.I.Weapons;
        var have = weapons.Find(def.id);
        if (have != null)
        {
            if (have.IsFull)
            {
                HUD.Message("O'q-dori to'la");
                return;
            }
            if (!Economy.I.Spend(AmmoCost(have))) return;
            have.Refill();
            Sfx.Play2D(Sound.Buy, 0.7f);
            return;
        }
        if (!Economy.I.Spend(def.wallCost)) return;
        weapons.Give(def);
        Sfx.Play2D(Sound.Buy, 0.7f);
        HUD.Message($"{def.name} olindi!");
    }
}
