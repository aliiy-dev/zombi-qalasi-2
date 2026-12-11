using UnityEngine;

// CS rejimi HUD'i: hisob, raund vaqti, bomba, pul, sotib olish menyusi (B).
public partial class HUD
{
    static readonly Color Red = new Color(1f, 0.32f, 0.22f);
    static readonly Color Blue = new Color(0.35f, 0.7f, 1f);

    void DrawBomb(GameManager gm, BombRound r, bool armor, System.Func<int, bool> buy)
    {
        int team = BombRound.LocalTeam;
        bool attacker = r.Attackers == team;
        bool dead = gm.LocalDead;
        bool planted = r.State == BombRound.Phase.Planted;
        int s = Mathf.Max(0, Mathf.CeilToInt(r.Clock));

        // B / 1–6 tugmalari BombVisual.Update'da ishlanadi

        // Yuqori: hisob va vaqt
        Fill(new Rect(W / 2 - 330, 8, 660, 96), new Color(0, 0, 0, 0.45f));
        Text(new Rect(W / 2 - 330, 12, 200, 52), $"KO'K  {r.Wins[0]}", sCenterBold, Blue);
        Text(new Rect(W / 2 + 130, 12, 200, 52), $"{r.Wins[1]}  QIZIL", sCenterBold, Red);
        Text(new Rect(W / 2 - 130, 12, 260, 52), planted ? $"BOMBA {s}" : $"{s / 60}:{s % 60:00}", sCenterBold, planted ? Red : Color.white);
        Text(new Rect(W / 2 - 330, 62, 660, 38), $"Raund {r.Round + 1}/{BombRound.Half * 2}   •   Siz {(team == 0 ? "KO'K" : "QIZIL")}: {(attacker ? "HUJUM" : "HIMOYA")}", sCenterSmall, Gold);

        // Bosqich xabarlari
        string phase = r.State switch
        {
            BombRound.Phase.Freeze => $"Raund {s} soniyada boshlanadi   •   B — sotib olish",
            BombRound.Phase.Live when r.CanBuy => $"B — sotib olish ({Mathf.CeilToInt(BombRound.BuyTime - r.Elapsed)} s)",
            BombRound.Phase.Ended => (r.LastWinner == 0 ? "KO'K" : "QIZIL") + " jamoa yutdi — " + r.LastReason,
            _ => ""
        };
        if (phase.Length > 0) Text(new Rect(0, 112, W, 44), phase, sCenter, r.State == BombRound.Phase.Ended ? (r.LastWinner == team ? Blue : Red) : Color.white);

        // Nuqta va bomba belgilari
        var sites = ArenaMap.Sites;
        for (int i = 0; i < sites.Length; i++) Marker(sites[i] + Vector3.up * 2.5f, i == 0 ? "A" : "B", r.Site == i ? Red : Gold);
        if (planted) Marker(r.BombPos + Vector3.up * 0.6f, "BOMBA", Red);
        else if (r.State == BombRound.Phase.Live && attacker && r.Dropped) Marker(r.BombPos + Vector3.up * 0.6f, "BOMBA (oling)", Gold);

        // Qo'yish / zararsizlantirish
        if (r.Worker == BombRound.LocalId && r.Progress > 0)
        {
            float k = Mathf.Clamp01(r.Progress / r.WorkTime);
            Fill(new Rect(W / 2 - 220, RefH / 2 + 70, 440, 26), new Color(0, 0, 0, 0.6f));
            Fill(new Rect(W / 2 - 218, RefH / 2 + 72, 436 * k, 22), planted ? Blue : Red);
            Text(new Rect(0, RefH / 2 + 100, W, 40), planted ? "Zararsizlantirilmoqda…" : "Bomba qo'yilmoqda…", sCenter, Color.white);
        }
        else if (!dead)
        {
            string hint = "";
            if (r.State == BombRound.Phase.Live && attacker && !r.Dropped && r.Carrier == BombRound.LocalId)
                hint = BombRound.SiteAt(gm.player.position, sites) >= 0 ? $"{Controls.Interact}, E yoki sichqoncha tugmasini bosib turing — bomba qo'yish" : "Bomba sizda — A yoki B nuqtaga olib boring";
            else if (planted && !attacker)
                hint = BombRound.FireDefuse ? $"{Controls.Interact}, E yoki sichqoncha tugmasini bosib turing — zararsizlantirish" : "Bombani toping va zararsizlantiring!";
            if (hint.Length == 0 && gm.Weapons.Current != null)
            {
                var drop = GunDrop.Nearest(gm.player.position, 1.7f);
                if (drop != null) hint = $"Yerdagi qurol: {drop.Def.name} (G — qo'ldagi qurolni tashlash)";
            }
            if (hint.Length > 0) Text(new Rect(0, RefH - 200, W, 44), hint, sCenterBold, Gold);
        }

        // Pastki panel
        if (dead)
        {
            Text(new Rect(0, RefH * 0.14f, W, 90), "DEAD", sBig, Red);
            string specHint = gm.Motor.SpectateFree
                ? "ERKIN KUZATUV — ESDF: uchish  •  Space/Ctrl: tepaga/pastga  •  LMB: o'yinchini kuzatish"
                : $"KUZATILMOQDA: {gm.Motor.SpectateName}   •   LMB: keyingi  •  RMB: erkin parvoz";
            Text(new Rect(0, RefH - 190, W, 44), specHint, sCenterBold, Gold);
        }
        else if (gm.Weapons.ScopeActive) DrawScope();
        else DrawCrosshair(gm.Weapons.Spread, Time.unscaledTime);
        Text(new Rect(30, RefH - 150, 400, 55), $"$ {r.GetMoney(BombRound.LocalId)}", sLabel, new Color(0.45f, 0.95f, 0.45f));
        Text(new Rect(30, RefH - 95, 420, 65), $"HP {gm.Health.HP:0}" + (armor ? "   ZIRH" : ""), sLabel, Color.white);
        var gun = gm.Weapons.Current;
        if (gun != null)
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
        if (!dead && attacker && !r.Dropped && r.Carrier == BombRound.LocalId && r.State != BombRound.Phase.Planted)
            Text(new Rect(W - 530, RefH - 195, 500, 44), "BOMBA (C4)", sRight, Red);

        if (BombRound.ShopOpen) DrawShop(r, attacker, buy);
    }

    void DrawShop(BombRound r, bool attacker, System.Func<int, bool> buy)
    {
        float x = W / 2 - 300, y = 200;
        Fill(new Rect(x - 20, y - 20, 640, 600), Panel);
        Text(new Rect(x, y, 600, 56), "SOTIB OLISH", sCenterBold, Color.white);
        Text(new Rect(x, y + 52, 600, 36), $"Pul: $ {r.GetMoney(BombRound.LocalId)}   •   {Mathf.Max(0, Mathf.CeilToInt(BombRound.BuyTime - r.Elapsed))} s", sCenterSmall, Gold);
        int money = r.GetMoney(BombRound.LocalId);
        for (int i = 0; i < 6; i++)
        {
            int price = BombRound.Price(BombRound.ItemId(i, attacker));
            GUI.enabled = money >= price;
            if (GUI.Button(new Rect(x, y + 100 + i * 72, 600, 62), $"{i + 1}.  {BombRound.ItemName(i, attacker)}   —   $ {price}", sButton)) buy(i);
        }
        GUI.enabled = true;
        Text(new Rect(x, y + 538, 600, 36), "B — yopish   •   1–6 — tez sotib olish", sCenterSmall, Color.white);
    }

    void Marker(Vector3 world, string label, Color color)
    {
        if (cam == null) return;
        var p = cam.WorldToScreenPoint(world);
        if (p.z <= 0) return;
        Text(new Rect(p.x / scale - 110, (Screen.height - p.y) / scale - 20, 220, 40), label, sCenterBold, color);
    }
}
