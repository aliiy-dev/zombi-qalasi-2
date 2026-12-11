using UnityEngine;

// Perk mashinasi: doimiy kuchaytirish sotib olinadi (jon, tez o'qlash, otish tezligi...).
public class PerkMachine : Interactable
{
    public PerkType perk;

    public override string GetPrompt()
    {
        var d = PerkDB.Get(perk);
        if (GameManager.I.Perks.Has(perk)) return $"{d.name} — sizda bor";
        return $"[{Controls.Interact}] {d.name} — ${d.cost}   ({d.desc})";
    }

    public override void Interact()
    {
        var perks = GameManager.I.Perks;
        if (perks.Has(perk)) return;
        var d = PerkDB.Get(perk);
        if (!Economy.I.Spend(d.cost)) return;
        perks.Add(perk);
        FX.Flash(transform.position + Vector3.up * 2f, d.color, 8f, 6f, 0.6f);
        Sfx.Play2D(Sound.PowerUp, 0.8f, 1.2f);
        HUD.Announce(d.name.ToUpper(), d.color);
    }
}
