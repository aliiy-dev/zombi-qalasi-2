using UnityEngine;

// Qurol kuchaytirish stansiyasi (Pack-a-Punch'ga o'xshash): +1 dan +5 gacha.
public class UpgradeStation : Interactable
{
    public override string GetPrompt()
    {
        var w = GameManager.I.Weapons.Current;
        if (w == null) return null;
        if (w.level >= WeaponInstance.MaxLevel) return $"{w.DisplayName} — maksimal darajada";
        return $"[{Controls.Interact}] {w.DisplayName} → +{w.level + 1} kuchaytirish — ${WeaponInstance.UpgradeCosts[w.level]}   (zarar ×1.45, o'q +25%)";
    }

    public override void Interact()
    {
        var wc = GameManager.I.Weapons;
        var w = wc.Current;
        if (w == null || w.level >= WeaponInstance.MaxLevel) return;
        if (!Economy.I.Spend(WeaponInstance.UpgradeCosts[w.level])) return;
        w.level++;
        w.Refill();
        wc.Equip();
        Color c = ViewModelBuilder.UpgradeColor(w.level);
        FX.Flash(transform.position + Vector3.up * 2f, c, 10f, 8f, 0.8f);
        FX.Burst(transform.position + Vector3.up * 1.7f, Vector3.up, c, 40, 4f, 0.12f, 1f, -0.2f, 60f);
        Sfx.Play2D(Sound.PowerUp, 0.8f);
        HUD.Announce(w.DisplayName, c);
    }
}
