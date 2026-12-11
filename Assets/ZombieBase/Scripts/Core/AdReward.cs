using UnityEngine;

// Reklama ko'rilgandan keyin beriladigan mukofot:
// 1) barcha qurollarning o'qlari to'ladi, 2) o'yinchi joni to'ladi, 3) baza yadrosi ta'mirlanadi.
public static class AdReward
{
    public static void GiveFull()
    {
        var gm = GameManager.I;
        if (gm == null) return;

        if (gm.Weapons != null)
            foreach (var w in gm.Weapons.Slots) w.Refill();

        if (gm.Health != null) gm.Health.HealFull();

        if (gm.HQ != null) gm.HQ.RepairFull();

        Sfx.Play2D(Sound.Build, 0.9f);
        HUD.Announce("O'qlar, jon va baza to'ldirildi!", new Color(1f, 0.82f, 0.25f));
    }

    // O'lgandan keyin tirilish: avval tiriladi, keyin hamma narsa to'ladi
    public static void Revive()
    {
        var gm = GameManager.I;
        if (gm == null) return;
        if (gm.LocalDead) gm.RespawnIfDead();   // multiplayer
        else gm.ReviveFromAd();                 // bitta o'yinchi (GameOver ekranidan)
        GiveFull();
    }

    // "O'qlarni to'ldirish" tugmasi — har raundda bir marta
    public static void Refill()
    {
        var gm = GameManager.I;
        if (gm == null) return;
        gm.MarkAdRefillUsed();
        GiveFull();
    }
}
