using System.Collections.Generic;
using UnityEngine;

// Offline CS rejimi: siz (KO'K, id 0) + 4 bot ittifoqchi va 5 bot raqib, BombRound qoidalari bilan.
public sealed class BombMatch : MonoBehaviour
{
    public static BombMatch Current { get; private set; }
    public readonly BombRound R = new BombRound();
    public int Plan { get; private set; }               // hujumchi botlar boradigan nuqta (0=A, 1=B)
    public int PlayerPistol = -1, PlayerPrimary = -1;
    public bool PlayerArmor;
    OfflineMatch match;
    GameManager gm;
    readonly List<BombRound.Actor> actors = new List<BombRound.Actor>();

    public bool PlayerAttacks => R.Attackers == 0;

    public static BombMatch Create(OfflineMatch arena, GameManager game)
    {
        var bm = arena.gameObject.AddComponent<BombMatch>();
        Current = bm; bm.match = arena; bm.gm = game;
        BombRound.Active = bm.R; BombRound.LocalId = 0; BombRound.LocalTeam = 0;
        BombRound.BuyHandler = bm.Buy;
        bm.PlayerPistol = BombRound.DefaultPistol(false);
        bm.Plan = Random.Range(0, 2);
        return bm;
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
        if (BombRound.BuyHandler == (System.Func<int, bool>)Buy) BombRound.BuyHandler = null;
        if (BombRound.Active == R) BombRound.Active = null;
        BombRound.ShopOpen = false;
    }

    // Barcha botlar yaratilgandan keyin chaqiriladi
    public void Kickoff()
    {
        GunDrop.Clear();
        Collect();
        R.Begin(actors);
        foreach (var bot in match.Soldiers) bot.ResetForRound(true, R.Attackers == bot.Team);
        BotsBuy();
        Debug.Log("[Bomb] START plan=" + (Plan == 0 ? "A" : "B") + " carrier=" + R.Carrier);
    }

    void Collect()
    {
        actors.Clear();
        bool use = BombRound.LocalUseHeld();
        actors.Add(new BombRound.Actor { id = 0, team = 0, alive = !gm.LocalDead, use = use, pos = gm.player.position });
        for (int i = 0; i < match.Soldiers.Count; i++)
        {
            var b = match.Soldiers[i];
            actors.Add(new BombRound.Actor { id = i + 1, team = b.Team, alive = b.Alive, use = b.WantsUse, pos = b.transform.position });
        }
    }

    public int IdOf(ArenaSoldier bot) => bot == null ? 0 : match.Soldiers.IndexOf(bot) + 1;
    public bool IsCarrier(ArenaSoldier bot) => !R.Dropped && R.Carrier == IdOf(bot) && R.State == BombRound.Phase.Live;

    public void OnKill(ArenaSoldier attacker) => R.OnKill(IdOf(attacker));

    public bool Buy(int item)
    {
        if (gm.LocalDead) return false;
        bool ok = R.TryBuy(0, item, PlayerAttacks, ref PlayerPistol, ref PlayerPrimary, ref PlayerArmor);
        if (ok) { BombRound.ApplyLoadout(gm.Weapons, PlayerPistol, PlayerPrimary, true); Sfx.Play2D(Sound.Buy, 0.6f); }
        else Sfx.Play2D(Sound.Denied, 0.6f);
        return ok;
    }

    public float PlayerDamage(float amount, bool head) => PlayerArmor && !head ? amount * 0.65f : amount;

    void Update()
    {
        if (match.Finished || gm.State != GameState.Playing) return;
        Collect();
        UpdateDrops();
        var before = R.State;
        bool restart = R.Tick(Time.deltaTime, actors, ArenaMap.Sites);
        match.Score[0] = R.Wins[0]; match.Score[1] = R.Wins[1];
        if (before != R.State)
        {
            if (R.State == BombRound.Phase.Planted) { Sfx.PlayAt(Sound.Reload, R.BombPos, 1f); HUD.Announce("BOMBA QO'YILDI", new Color(1f, 0.4f, 0.1f)); }
            if (R.State == BombRound.Phase.Ended) RoundOver();
            if (R.State == BombRound.Phase.MatchOver) { match.FinishBomb(); return; }
        }
        if (restart) NewRound();
        if (R.State != BombRound.Phase.Freeze && R.CanBuy == false) BombRound.ShopOpen = false;
    }

    bool wasDead;
    // Qurollar: o'lgan o'yinchi/bot qurolini tashlaydi; bo'sh uyachaga avtomatik, aks holda E bilan almashtiriladi
    void UpdateDrops()
    {
        if (gm.LocalDead && !wasDead)
        {
            int w = GunDrop.DropOf(PlayerPistol, PlayerPrimary);
            GunDrop.Spawn(w, gm.player.position);
            if (w == PlayerPrimary) PlayerPrimary = -1; else PlayerPistol = -1;
        }
        wasDead = gm.LocalDead;
        if (!gm.LocalDead)
        {
            if (GameManager.InputActive && Controls.Pressed(Controls.Interact) && !BombRound.FireDefuse && gm.Weapons.Current != null)
            {
                var cur = gm.Weapons.Current;
                int idx = System.Array.IndexOf(WeaponDB.All, cur.def);
                if (idx >= 0)
                {
                    var dropped = GunDrop.Spawn(idx, gm.player.position + Shapes.Flat(gm.player.forward) * 1.1f);
                    if (dropped != null) dropped.BlockUntil = Time.time + 1.0f;
                    if (cur.def.cls == WeaponClass.Pistol) PlayerPistol = -1; else PlayerPrimary = -1;
                    gm.Weapons.Slots.Remove(cur);
                    if (gm.Weapons.Slots.Count > 0) gm.Weapons.SelectSlot(0);
                    else gm.Weapons.ShowRig(false);
                    HUD.Message(cur.def.name + " tashlandi");
                    Sfx.Play2D(Sound.Buy, 0.35f);
                }
            }
            int oldPrimary = PlayerPrimary, oldPistol = PlayerPistol;
            if (GunDrop.TryTake(gm.player.position, false, ref PlayerPistol, ref PlayerPrimary))
            {
                BombRound.ApplyLoadout(gm.Weapons, PlayerPistol, PlayerPrimary, true);
                var taken = WeaponDB.All[PlayerPrimary != oldPrimary ? PlayerPrimary : PlayerPistol];
                HUD.Message(taken.name + " olindi");
                Sfx.Play2D(Sound.Buy, 0.5f);
            }
        }
        foreach (var bot in match.Soldiers)
        {
            if (!bot.Alive || bot.Primary >= 0) continue;
            if (GunDrop.TryTake(bot.transform.position, false, ref bot.Pistol, ref bot.Primary)) bot.SetLoadout(bot.Pistol, bot.Primary, bot.Armor);
        }
    }

    public void OnBotDown(ArenaSoldier bot)
    {
        int w = GunDrop.DropOf(bot.Pistol, bot.Primary);
        GunDrop.Spawn(w, bot.transform.position);
        if (w == bot.Primary) bot.Primary = -1; else bot.Pistol = -1;
    }

    void RoundOver()
    {
        bool won = R.LastWinner == 0;
        HUD.Announce(won ? "RAUND SIZNIKI" : "RAUND YUTQAZILDI", won ? new Color(0.3f, 0.75f, 1f) : new Color(1f, 0.25f, 0.2f));
        HUD.Message(R.LastReason);
        Debug.Log($"[Bomb] ROUND {R.Round + 1} winner={R.LastWinner} reason={R.LastReason} score={R.Wins[0]}-{R.Wins[1]}");
        if (R.LastReason == "Bomba portladi") Explode();
    }

    void Explode()
    {
        FX.Explosion(R.BombPos, BombRound.BlastRadius * 0.5f);
        Sfx.PlayAt(Sound.Explosion, R.BombPos, 1f);
        if (!gm.LocalDead && (gm.player.position - R.BombPos).sqrMagnitude < BombRound.BlastRadius * BombRound.BlastRadius)
            gm.Health.TakeDamage(1000);
        foreach (var bot in match.Soldiers)
            if (bot.Alive && (bot.transform.position - R.BombPos).sqrMagnitude < BombRound.BlastRadius * BombRound.BlastRadius) bot.Kill();
    }

    void NewRound()
    {
        bool half = R.Round == BombRound.Half;
        GunDrop.Clear();
        if (half) { HUD.Announce("TOMONLAR ALMASHDI", Color.white); Plan = Random.Range(0, 2); }
        else Plan = Random.value < 0.6f ? Plan : 1 - Plan;
        // O'lganlar va yarim vaqtda hamma qurolni yo'qotadi; tirik qolganlar qurolini saqlaydi
        if (gm.LocalDead || half) { PlayerPrimary = -1; PlayerArmor = false; PlayerPistol = BombRound.DefaultPistol(PlayerAttacks); }
        gm.RespawnIfDead();
        gm.Health.HealFull();
        match.PlaceLocal(ArenaMap.Spawn(PlayerAttacks, 0), PlayerAttacks ? 0 : 180);
        BombRound.ApplyLoadout(gm.Weapons, PlayerPistol, PlayerPrimary);
        foreach (var bot in match.Soldiers) bot.ResetForRound(half || !bot.Alive, R.Attackers == bot.Team);
        BotsBuy();
    }

    // Botlar pulga qarab sotib oladi (CS iqtisodi: to'liq xarid yoki tejash)
    void BotsBuy()
    {
        for (int i = 0; i < match.Soldiers.Count; i++)
        {
            var bot = match.Soldiers[i];
            int id = i + 1;
            bool attack = R.Attackers == bot.Team;
            int pistol = bot.Pistol, primary = bot.Primary; bool armor = bot.Armor;
            int money = R.GetMoney(id);
            int rifle = BombRound.Price(attack ? "ak47" : "m4a4");
            if (primary < 0)
            {
                if (money >= 4750 + 650 && i % 5 == 4) R.TryBuy(id, 4, attack, ref pistol, ref primary, ref armor);
                else if (money >= rifle) R.TryBuy(id, 3, attack, ref pistol, ref primary, ref armor);
                else if (money >= 1250 + 650 && R.Round != 0 && R.Round != BombRound.Half) R.TryBuy(id, 1, attack, ref pistol, ref primary, ref armor);
            }
            if (!armor && R.GetMoney(id) >= 650) R.TryBuy(id, 5, attack, ref pistol, ref primary, ref armor);
            if (primary < 0 && R.GetMoney(id) >= 700 && Random.value < 0.4f) R.TryBuy(id, 0, attack, ref pistol, ref primary, ref armor);
            bot.SetLoadout(pistol, primary, armor);
        }
    }
}
