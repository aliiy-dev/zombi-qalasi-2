using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum ArenaRule { TeamDeathmatch, Hardpoint, GunGame, Domination, SearchDestroy, KillConfirmed, Headquarters, FreeForAll, KnockOut, Rescue, Bomb, Deathmatch }

public sealed class OfflineMatch : MonoBehaviour
{
    public static OfflineMatch Current { get; private set; }
    public static ArenaRule Rule = ArenaRule.Bomb;
    public static int Difficulty => Mathf.Min(BombRound.Skill, 2);
    public static bool Replay;
    public static readonly string[] RuleNames = { "Team Deathmatch", "Hardpoint", "Qurol poygasi", "Domination", "Terminal hujumi", "Kill Confirmed", "Headquarters", "Free-for-All", "Knock Out", "Evakuatsiya", "Bomba (CS)", "Deathmatch (CS2)" };
    public static bool FFA => Rule == ArenaRule.FreeForAll || Rule == ArenaRule.Deathmatch;
    public static string[] SkillNames => BombRound.SkillNames;
    public readonly List<ArenaSoldier> Soldiers = new List<ArenaSoldier>();
    public readonly int[] Score = new int[2];
    public float Remaining { get; private set; } = 300f;
    public bool Finished { get; private set; }
    public float RespawnTime { get; private set; }
    public int ObjectiveIndex { get; private set; }
    public int Holder { get; private set; } = -1;
    public Vector3 Objective => points[ObjectiveIndex];
    public int Limit => Rule == ArenaRule.Hardpoint ? 100 : Rule == ArenaRule.GunGame ? WeaponDB.All.Length : 30;
    public int PlayerTier { get; private set; }
    readonly Vector3[] points = new Vector3[3];
    float captureClock, rotationClock;
    GameObject beacon;
    GameManager gm;

    public static void Begin(GameManager game)
    {
        if (Current != null || Net.Online) return;
        var match = game.gameObject.AddComponent<OfflineMatch>();
        Current = match;
        match.gm = game;
        game.StartGame();
        RoundManager.I.enabled = false;
        game.Build.enabled = game.Interactor.enabled = game.Hero.enabled = false;
        StoryManager.I.enabled = false;
        ArenaMap.Current=0;
        if(Operation.Current==null)ArenaMap.Prepare(game);
        else if(Rule==ArenaRule.Bomb || Rule==ArenaRule.Deathmatch)Rule=ArenaRule.TeamDeathmatch;
        if(Rule==ArenaRule.Bomb)BombMatch.Create(match,game);
        if(Rule==ArenaRule.Deathmatch)DeathMatch.Create(match,game);
        FieldSentry.ResetRound();
        match.PlacePlayer();
        match.EquipPlayer();
        for (int i = 0; i < 3; i++)
            match.points[i] = Ground(new Vector3(i == 0 ? 0 : i == 1 ? -12 : 12, 0, i == 0 ? -6 : 7));
        if (Rule == ArenaRule.Hardpoint)
        {
            match.beacon = Shapes.Make(PrimitiveType.Cylinder, match.transform, Vector3.zero,
                new Vector3(7, 0.025f, 7), GameAssets.Lit(new Color(0.15f, 0.65f, 0.85f)));
            match.beacon.transform.position = match.Objective + Vector3.up * 0.05f;
        }
        for (int i = 1; i < (Operation.Range?1:10); i++)
            match.Soldiers.Add(ArenaSoldier.Create(match, i < 5 ? 0 : 1, i % 5));
        if((int)Rule>=3 && Rule!=ArenaRule.Bomb && Rule!=ArenaRule.Deathmatch) ObjectiveMatch.Begin(match);
        if(BombMatch.Current!=null) BombMatch.Current.Kickoff();
        if(DeathMatch.Current!=null) DeathMatch.Current.Kickoff();
        Debug.Log("[Arena] START " + Rule + " 5v5 bots=" + match.Soldiers.Count);
    }

    void OnDestroy() { if (Current == this) Current = null; }
    public static Vector3 Ground(Vector3 guess)
    {
        return NavMesh.SamplePosition(guess, out var hit, 12f, NavMesh.AllAreas) ? hit.position : guess;
    }

    public Vector3 Spawn(int team, int slot)
    {
        if (BombMatch.Current != null) return ArenaMap.Spawn(BombMatch.Current.R.Attackers == team, slot);
        if (DeathMatch.Current != null) return DeathMatch.Current.RandomSpawn(team == 0 && slot == 0 ? 0 : -1);
        return ArenaMap.Spawn(team == 0, slot);
    }

    public static bool RoundBased=>Rule==ArenaRule.SearchDestroy || Rule==ArenaRule.Rescue || Rule==ArenaRule.KnockOut || Rule==ArenaRule.Bomb;
    public void ResetTeams()
    {
        RespawnTime=0;
        gm.RespawnIfDead();gm.Health.HealFull();PlacePlayer();EquipPlayer();
        foreach(var bot in Soldiers)bot.ReturnToSpawn();
    }
    void PlacePlayer() => PlaceLocal(Spawn(0, 0), BombMatch.Current != null && BombMatch.Current.R.Attackers != 0 ? 180 : 0);
    public void PlaceLocal(Vector3 position, float yaw)
    {
        var controller = gm.player.GetComponent<CharacterController>();
        controller.enabled = false;
        gm.player.position = position + Vector3.up * 0.12f;
        controller.enabled = true;
        gm.Motor.SetLook(yaw, 0);
    }

    void EquipPlayer()
    {
        var bomb = BombMatch.Current;
        if (bomb != null) { BombRound.ApplyLoadout(gm.Weapons, bomb.PlayerPistol, bomb.PlayerPrimary); return; }
        var dm = DeathMatch.Current;
        if (dm != null) { BombRound.ApplyLoadout(gm.Weapons, dm.PlayerPistol, dm.PlayerPrimary); return; }
        gm.Weapons.Slots.Clear();
        if (Rule == ArenaRule.GunGame) gm.Weapons.Give(WeaponDB.All[PlayerTier]);
        else
        {
            gm.Weapons.Give(WeaponDB.Get("glock"));
            gm.Weapons.Give(WeaponDB.All[Operation.Loadout]);
        }
    }

    public void PlayerDown()
    {
        if (RespawnTime > 0 || Finished) return;
        RespawnTime = 3f;
    }

    public void Award(int team, ArenaSoldier attacker,Vector3 position)
    {
        if(BombMatch.Current!=null){if(attacker!=null || team==0)BombMatch.Current.OnKill(attacker);return;}
        if(DeathMatch.Current!=null) return;   // ballar DeathMatch.Killed da
        if(ObjectiveMatch.Current!=null){ObjectiveMatch.Current.OnKill(team,attacker,position);return;}
        if(Operation.Current!=null) { if(attacker==null)Operation.Current.Elimination(); return; }
        if (Finished || Rule == ArenaRule.Hardpoint) return;
        if (Rule == ArenaRule.GunGame)
        {
            int tier = attacker == null ? ++PlayerTier : ++attacker.Tier;
            Score[team] = Mathf.Max(Score[team], tier);
            if (tier < Limit && attacker == null) EquipPlayer();
        }
        else Score[team]++;
        if (Score[team] >= Limit) End();
    }

    void Update()
    {
        if (gm.State != GameState.Playing || Finished) return;
        if(Operation.Current==null && Rule!=ArenaRule.GunGame && !FFA && Rule!=ArenaRule.Bomb && GameManager.InputActive && Controls.Pressed(Controls.Grenade))FieldSentry.Deploy(gm);
        float dt = Time.deltaTime;
        if(BombMatch.Current!=null || DeathMatch.Current!=null) return;
        if(Operation.Current==null) Remaining -= dt;
        if (Remaining <= 0) { End(); return; }
        if (RespawnTime > 0 && !RoundBased)
        {
            RespawnTime = Mathf.Max(0, RespawnTime - dt);
            if (RespawnTime == 0)
            {
                gm.RespawnIfDead();
                PlacePlayer();
                EquipPlayer();
            }
        }
        if (Rule != ArenaRule.Hardpoint) return;
        rotationClock += dt;
        if (rotationClock >= 45)
        {
            rotationClock = captureClock = 0;
            ObjectiveIndex = (ObjectiveIndex + 1) % points.Length;
            beacon.transform.position = Objective + Vector3.up * 0.05f;
        }
        bool blue = !gm.LocalDead && NearPoint(gm.player.position), red = false;
        foreach (var soldier in Soldiers)
            if (soldier.Alive && NearPoint(soldier.transform.position))
            {
                if (soldier.Team == 0) blue = true; else red = true;
            }
        int owner = blue == red ? -1 : blue ? 0 : 1;
        if (owner != Holder) captureClock = 0;
        Holder = owner;
        if (Holder < 0) return;
        captureClock += dt;
        if (captureClock >= 1) { captureClock -= 1; if (++Score[Holder] >= Limit) End(); }
    }

    bool NearPoint(Vector3 position) => (position - Objective).sqrMagnitude < 13f;

    public void FinishBomb() => End();
    public void FinishObjective(int team) {if(Score[team]<=Score[1-team])Score[team]=Score[1-team]+1;End();}
    void End()
    {
        Finished = true;
        gm.Pause();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Debug.Log($"[Arena] END {Score[0]}-{Score[1]}");
    }
}
