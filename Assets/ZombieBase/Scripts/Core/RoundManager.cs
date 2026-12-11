using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// Raundlar: tayyorgarlik vaqti (qurilish) -> zombilar hujumi -> daromad -> keyingi raund.
// Har raundda zombilar soni, joni va tezligi oshadi. 10-raunddan keyin evakuatsiya (g'alaba) mumkin.
// Multiplayerda raundlarni faqat xost boshqaradi, mijozlar holatni xostdan oladi.
[DefaultExecutionOrder(-80)]
public class RoundManager : MonoBehaviour
{
    public static RoundManager I { get; private set; }

    public Transform[] spawnPoints;
    public Transform landingZone;
    public float firstPrepTime = 25f;
    public float prepTime = 30f;
    public int maxAlive = 24;
    public const int ExfilMinRound = 10;
    public const float ExfilDuration = 90f;

    public int Round { get; private set; }
    public bool InCombat { get; private set; }
    public float PrepTimeLeft { get; private set; }
    public int Remaining => Net.IsClient ? netRemaining : toSpawn + Alive.Count;
    public readonly List<Zombie> Alive = new List<Zombie>();

    public bool ExfilActive { get; private set; }
    public float ExfilTimeLeft { get; private set; }

    public bool PlayerInLZ => InLZ(GameManager.I.player.position);

    public bool InLZ(Vector3 pos)
    {
        if (landingZone == null) return false;
        Vector3 d = pos - landingZone.position;
        d.y = 0f;
        return d.magnitude < 7f;
    }

    int toSpawn, bossesLeft, spawnedThisRound, powerUpsThisRound, netRemaining;
    float spawnTimer;

    public static int ZombieCount(int r) => Mathf.RoundToInt(6 + r * 2.5f + r * r * 0.15f);
    public static float ZombieHealth(int r) => r < 10 ? 150f + 100f * (r - 1) : 950f * Mathf.Pow(1.09f, r - 9);
    float SpawnInterval => ExfilActive ? 0.3f : Mathf.Max(0.35f, 2f - Round * 0.08f) / (1f + 0.3f * (Players - 1));
    static int Players => NetGame.I != null ? NetGame.I.PlayerCount : 1;

    void Awake() => I = this;

    public void BeginGame()
    {
        Round = 0;
        InCombat = false;
        PrepTimeLeft = firstPrepTime;
    }

    void Update()
    {
        if (!GameManager.WorldRunning) return;

        if (Net.IsClient)
        {
            // Mijoz: faqat raundni erta boshlashni so'rashi mumkin
            if (!InCombat && GameManager.InputActive && (Controls.Pressed(Controls.StartRound) || Controls.Pressed(Key.NumpadEnter)))
                NetGame.I?.SendStartRound();
            PrepTimeLeft = Mathf.Max(0f, PrepTimeLeft - Time.deltaTime);
            if (ExfilActive) ExfilTimeLeft = Mathf.Max(0f, ExfilTimeLeft - Time.deltaTime);
            return;
        }
        if (StoryManager.I != null && StoryManager.I.IntroActive) return;

        if (ExfilActive)
        {
            UpdateExfil();
            return;
        }

        if (!InCombat)
        {
            PrepTimeLeft -= Time.deltaTime;
            bool skip = GameManager.InputActive && (Controls.Pressed(Controls.StartRound) || Controls.Pressed(Key.NumpadEnter));
            if (PrepTimeLeft <= 0f || skip) StartRound();
            return;
        }

        TickSpawning();
        if (toSpawn == 0 && Alive.Count == 0) EndRound();
    }

    void TickSpawning()
    {
        spawnTimer -= Time.deltaTime;
        int cap = (ExfilActive ? maxAlive + 8 : maxAlive) + 6 * (Players - 1);
        if (spawnTimer <= 0f && toSpawn > 0 && Alive.Count < cap)
        {
            spawnTimer = SpawnInterval;
            SpawnOne();
        }
    }

    void StartRound()
    {
        Round++;
        bossesLeft = Round % 5 == 0 ? Round / 5 : 0;
        toSpawn = Mathf.RoundToInt(ZombieCount(Round) * (1f + 0.5f * (Players - 1))) + bossesLeft;
        spawnedThisRound = 0;
        powerUpsThisRound = 0;
        spawnTimer = 1f;
        InCombat = true;
        RoundStartFx();
    }

    void RoundStartFx()
    {
        HUD.Announce($"RAUND {Round}", new Color(0.85f, 0.05f, 0.05f));
        if (Round % 5 == 0) HUD.Message("DIQQAT: Qo'mondon zombi kelmoqda!");
        Sfx.Play2D(Sound.RoundStart, 0.9f);
        StoryManager.I?.OnRoundStart(Round);
    }

    void EndRound()
    {
        InCombat = false;
        PrepTimeLeft = prepTime;
        int income = GameManager.I.HQ.Income;
        foreach (var b in Buildable.All)
            if (b is GoldMine g) income += g.Income;
        NetGame.I?.HostRoundEnd(income);
        RoundEndLocal(income);
    }

    // Raund tugashi (har bir o'yinchida): daromad, jonni tiklash, yiqilganlarni tiriltirish
    void RoundEndLocal(int income)
    {
        Economy.I.Add(income, false);
        GameManager.I.RespawnIfDead();
        GameManager.I.Health.HealFull();
        HUD.Announce($"RAUND {Round} TUGADI", new Color(0.3f, 1f, 0.4f));
        HUD.Message($"Daromad: +${income} (baza va oltin konlar)");
        Sfx.Play2D(Sound.RoundEnd, 0.8f);
        StoryManager.I?.OnRoundEnd(Round);
        if (Round == ExfilMinRound) StoryManager.I?.Radio("Qo'mondon", $"Evakuatsiya endi mumkin! Yadro yonidagi radioga boring va [{Controls.Interact}] bosing.");
    }

    public void ClientRoundEnd(int income) => RoundEndLocal(income);

    // Mijoz: xost holatini qabul qilish
    public void NetApply(int round, bool inCombat, float prep, int remaining, bool exfil, float exfilLeft)
    {
        if (round > Round)
        {
            Round = round;
            RoundStartFx();
        }
        if (exfil && !ExfilActive) ExfilStartFx();
        InCombat = inCombat;
        PrepTimeLeft = prep;
        netRemaining = remaining;
        ExfilActive = exfil;
        ExfilTimeLeft = exfilLeft;
    }

    // ---------- Evakuatsiya ----------

    public bool CanStartExfil => Round >= ExfilMinRound && !InCombat && !ExfilActive;

    public void StartExfil()
    {
        if (!CanStartExfil) return;
        if (Net.IsClient)
        {
            NetGame.I?.SendExfil();
            return;
        }
        ExfilActive = true;
        InCombat = true;
        ExfilTimeLeft = ExfilDuration;
        toSpawn = 9999;
        spawnTimer = 0.5f;
        ExfilStartFx();
    }

    void ExfilStartFx()
    {
        HUD.Announce("EVAKUATSIYA BOSHLANDI!", new Color(1f, 0.6f, 0.1f));
        StoryManager.I?.Radio("Uchuvchi", "Qal'a-7, men 90 soniyada yetib boraman! Shimoliy qo'nish maydoniga (qizil tutun) boring va chidang!");
        Sfx.Play2D(Sound.RoundStart, 1f, 1.2f);
        if (landingZone != null) Helicopter.Spawn(landingZone.position, ExfilDuration);
    }

    void UpdateExfil()
    {
        ExfilTimeLeft -= Time.deltaTime;
        TickSpawning();
        if (ExfilTimeLeft > 0f) return;

        ExfilActive = false;
        foreach (var z in Alive.ToArray()) z.KillSilently();

        // Har bir o'yinchi uchun: qo'nish maydonida bo'lsa — g'alaba
        var gm = GameManager.I;
        if (Net.IsHost)
        {
            foreach (var p in NetGame.I.Players)
            {
                bool alive, inLz;
                if (p.id == Net.LocalId) { alive = !gm.LocalDead; inLz = PlayerInLZ; }
                else { alive = !p.Dead; inLz = InLZ(p.pos); }
                NetGame.I.HostExfilResult(p.id, alive && inLz);
            }
        }
        else if (PlayerInLZ) gm.Victory();
        else gm.GameOver("Vertolyot sizsiz uchib ketdi!");
    }

    // ---------- Zombi chiqarish ----------

    void SpawnOne()
    {
        ZombieKind kind;
        if (bossesLeft > 0 && (spawnedThisRound >= 3 || toSpawn <= bossesLeft))
        {
            kind = ZombieKind.Boss;
            bossesLeft--;
        }
        else kind = PickKind();

        var sp = spawnPoints[Random.Range(0, spawnPoints.Length)];
        Vector2 off = Random.insideUnitCircle * 3f;
        Vector3 pos = sp.position + new Vector3(off.x, 0f, off.y);
        if (!NavMesh.SamplePosition(pos, out var hit, 6f, NavMesh.AllAreas)) return;

        toSpawn--;
        spawnedThisRound++;
        var z = ZombieFactory.Create(kind, hit.position, Round);
        NetGame.I?.RegisterZombie(z);
        Alive.Add(z);
    }

    ZombieKind PickKind()
    {
        float brute = Round >= 6 ? Mathf.Min(0.2f, (Round - 5) * 0.03f) : 0f;
        float exploder = Round >= 8 ? 0.1f : 0f;
        float spitter = Round >= 8 ? 0.08f : 0f;
        float runner = Mathf.Clamp((Round - 2) * 0.07f, 0f, 0.45f);
        float r = Random.value;
        if (r < brute) return ZombieKind.Brute;
        r -= brute;
        if (r < exploder) return ZombieKind.Exploder;
        r -= exploder;
        if (r < spitter) return ZombieKind.Spitter;
        r -= spitter;
        return r < runner ? ZombieKind.Runner : ZombieKind.Walker;
    }

    public void OnZombieDied(Zombie z) => Alive.Remove(z);

    public void SkipPrep()
    {
        if (!InCombat) PrepTimeLeft = 0f;
    }

    public void TryDropPowerUp(Vector3 pos)
    {
        if (Net.IsClient) return;
        float chance = StoryManager.I != null && StoryManager.I.BloodMoon ? 0.06f : 0.03f;
        if (powerUpsThisRound >= 4 || Random.value > chance) return;
        powerUpsThisRound++;
        var p = PowerUp.Spawn((PowerUpType)Random.Range(0, 5), pos);
        NetGame.I?.RegisterPowerUp(p);
    }
}
