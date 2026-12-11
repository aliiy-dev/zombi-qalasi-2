using UnityEngine;

// Deathmatch (CS2 uslubi) HUD'i: vaqt, ball va o'rin, o'ldirishlar lentasi, qurol menyusi (B), jadval (Tab), natija.
public partial class HUD
{
    void DrawDeathMatch(GameManager gm, OfflineMatch match, DeathMatch dm)
    {
        if (match.Finished) { DrawDeathResult(gm, dm); return; }
        int s = Mathf.CeilToInt(dm.Remaining);
        var rank = dm.Ranking();
        int leader = rank[0];

        // Yuqori: vaqt, o'z ballingiz, lider
        Fill(new Rect(W / 2 - 330, 8, 660, 96), new Color(0, 0, 0, 0.45f));
        Text(new Rect(W / 2 - 130, 12, 260, 52), $"{s / 60}:{s % 60:00}", sCenterBold, s <= 30 ? Red : Color.white);
        Text(new Rect(W / 2 - 330, 12, 200, 52), $"{dm.Points(0)} ball", sCenterBold, Gold);
        Text(new Rect(W / 2 + 130, 12, 200, 52), $"{dm.PlaceOf(0)}-o'rin / {dm.Count}", sCenterBold, Color.white);
        Text(new Rect(W / 2 - 330, 62, 660, 38), leader == 0 ? "Siz oldindasiz!" : $"Lider: {dm.NameOf(leader)} — {dm.Points(leader)} ball", sCenterSmall, leader == 0 ? Gold : Color.white);

        // O'ldirishlar lentasi (o'ng yuqori)
        float y = 14;
        for (int i = dm.Feed.Count - 1; i >= 0; i--)
        {
            var f = dm.Feed[i];
            if (Time.time - f.time > 7f) continue;
            Fill(new Rect(W - 560, y, 540, 34), new Color(0, 0, 0, f.mine ? 0.65f : 0.4f));
            Text(new Rect(W - 555, y, 530, 34), f.text, Style(19, TextAnchor.MiddleRight, f.mine), f.mine ? Gold : Color.white);
            y += 38;
        }

        bool dead = gm.LocalDead;
        if (dead)
        {
            Text(new Rect(0, RefH * 0.3f, W, 90), $"Tirilish: {dm.RespawnIn:0.0} s", sBig, Red);
            Text(new Rect(0, RefH * 0.3f + 95, W, 44), "B — qurol tanlash (keyingi tirilishda)", sCenterBold, Gold);
        }
        else if (gm.Weapons.ScopeActive) DrawScope();
        else DrawCrosshair(gm.Weapons.Spread, Time.unscaledTime);
        if (!dead && dm.Protected(0)) Text(new Rect(0, RefH / 2 + 60, W, 40), "Himoya", sCenter, Blue);

        Text(new Rect(30, RefH - 150, 520, 55), $"O'ldirish {dm.Kills(0)}   Sherik {dm.Assists(0)}   O'lim {dm.Deaths(0)}", sSmall, Color.white);
        Text(new Rect(30, RefH - 95, 420, 65), $"HP {gm.Health.HP:0}", sLabel, Color.white);
        var gun = gm.Weapons.Current;
        if (gun != null && !dead)
        {
            for (int i = 0; i < gm.Weapons.Slots.Count; i++)
            {
                var sl = gm.Weapons.Slots[i];
                bool cur = i == gm.Weapons.CurrentIndex;
                Text(new Rect(W - 530, RefH - 132 - (gm.Weapons.Slots.Count - 1 - i) * 26, 500, 26), $"{i + 1}. {sl.DisplayName}",
                    Style(cur ? 22 : 18, TextAnchor.MiddleRight, cur), cur ? Color.white : Dim);
            }
            Text(new Rect(W - 530, RefH - 95, 500, 65), $"{gun.DisplayName}   {gun.mag} / {gun.reserve}", sRight, gun.mag == 0 ? Red : Color.white);
        }
        if (!BombRound.ShopOpen) Text(new Rect(0, RefH - 44, W, 36), "B — qurol tanlash (tekin)   •   Tab — jadval", sCenterSmall, Dim);

        if (Controls.Held(Controls.HeroPanel)) DrawDeathTable(dm, 150);
        if (BombRound.ShopOpen) DrawWeaponMenu(dm);
    }

    void DrawDeathTable(DeathMatch dm, float top)
    {
        var rank = dm.Ranking();
        float x = W / 2 - 380;
        float[] cols = { 20, 80, 420, 520, 620, 700 };
        string[] head = { "#", "O'yinchi", "Ball", "O'ldir.", "Sherik", "O'lim" };
        Fill(new Rect(x, top, 760, 70 + rank.Count * 40), Panel);
        for (int c = 0; c < head.Length; c++) Text(new Rect(x + cols[c], top + 12, 140, 40), head[c], Style(20, TextAnchor.MiddleLeft, true), Gold);
        for (int i = 0; i < rank.Count; i++)
        {
            int id = rank[i];
            string[] cells = { (i + 1).ToString(), dm.NameOf(id), dm.Points(id).ToString(), dm.Kills(id).ToString(), dm.Assists(id).ToString(), dm.Deaths(id).ToString() };
            var st = Style(20, TextAnchor.MiddleLeft, id == 0);
            for (int c = 0; c < cells.Length; c++)
                Text(new Rect(x + cols[c], top + 58 + i * 40, c == 1 ? 330 : 90, 38), cells[c], st, id == 0 ? Gold : Color.white);
        }
    }

    void DrawWeaponMenu(DeathMatch dm)
    {
        int n = Mathf.Min(WeaponDB.All.Length, 10);
        float x = W / 2 - 320, y = 140;
        Fill(new Rect(x - 20, y - 20, 680, 150 + n * 60), Panel);
        Text(new Rect(x, y, 640, 56), "QUROL TANLASH (TEKIN)", sCenterBold, Color.white);
        for (int i = 0; i < n; i++)
        {
            var d = WeaponDB.All[i];
            bool have = i == dm.PlayerPistol || i == dm.PlayerPrimary;
            string kind = d.cls == WeaponClass.Pistol ? "to'pponcha" : "asosiy";
            if (GUI.Button(new Rect(x, y + 66 + i * 60, 640, 52), $"{(i + 1) % 10}.  {d.name}   ({kind}){(have ? "   ✓" : "")}", sButton)) dm.Choose(i);
        }
        Text(new Rect(x, y + 76 + n * 60, 640, 36), "B — yopish   •   1–9, 0 — tez tanlash", sCenterSmall, Color.white);
    }

    void DrawDeathResult(GameManager gm, DeathMatch dm)
    {
        Fill(new Rect(0, 0, W, RefH), Panel);
        int place = dm.PlaceOf(0);
        Text(new Rect(0, 40, W, 110), place == 1 ? "G'ALABA — 1-O'RIN" : $"{place}-O'RIN", sTitle, place == 1 ? Gold : Color.white);
        DrawDeathTable(dm, 170);
        float by = 170 + 70 + dm.Count * 40 + 30;
        if (GUI.Button(new Rect(W / 2 - 460, by, 440, 64), "YANA O'YNASH", sButton)) gm.Restart(false);
        if (GUI.Button(new Rect(W / 2 + 20, by, 440, 64), "BOSH MENYU", sButton)) gm.Restart(true);
    }
}
