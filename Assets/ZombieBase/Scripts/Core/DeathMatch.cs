using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// CS2 uslubidagi Deathmatch (offline): hamma hammaga qarshi, 8 daqiqa, istalgan qurol tekin (B),
// o'lgach 2 soniyada xaritaning tasodifiy (raqiblardan uzoq) joyida tirilish.
// Ball: o'ldirish +20, o'ldirishga sherik (kamida 40 zarar, oxirgi 10 s) +10.
// Id: 0 — o'yinchi, i+1 — match.Soldiers[i].
public sealed class DeathMatch : MonoBehaviour
{
    public static DeathMatch Current { get; private set; }
    public const float Duration = 480f, RespawnDelay = 2f, Protection = 1.5f;
    public const int KillPoints = 20, AssistPoints = 10;
    const float AssistDamage = 40f, AssistWindow = 10f;
    static readonly string[] BotNames = { "Bobur", "Jasur", "Sardor", "Aziz", "Temur", "Diyor", "Javlon", "Otabek", "Shoxrux" };

    public float Remaining { get; private set; } = Duration;
    public float RespawnIn { get; private set; }
    public int PlayerPistol, PlayerPrimary;
    public readonly List<(string text, float time, bool mine)> Feed = new List<(string, float, bool)>();
    public int Count => 1 + match.Soldiers.Count;

    int[] points, kills, deaths, assists;
    float[] protectUntil;
    readonly Dictionary<int, Dictionary<int, (float amount, float time)>> damage = new Dictionary<int, Dictionary<int, (float, float)>>();
    readonly List<Vector3> spots = new List<Vector3>();
    OfflineMatch match;
    GameManager gm;
    bool wasDead;

    public static DeathMatch Create(OfflineMatch arena, GameManager game)
    {
        RemoteAvatar.NoTeams = true;
        var dm = arena.gameObject.AddComponent<DeathMatch>();
        Current = dm;
        dm.match = arena; dm.gm = game;
        dm.PlayerPistol = BombRound.Index("usp");
        dm.PlayerPrimary = BombRound.Index("ak47");
        dm.FindSpots();
        return dm;
    }

    // Botlar yaratilgandan keyin
    public void Kickoff()
    {
        int n = Count;
        points = new int[n]; kills = new int[n]; deaths = new int[n]; assists = new int[n];
        protectUntil = new float[n];
        foreach (var bot in match.Soldiers) { RandomLoadout(bot); bot.name = BotNames[(IdOf(bot) - 1) % BotNames.Length]; }
        foreach (var bot in match.Soldiers) bot.ReturnToSpawn();
        match.PlaceLocal(RandomSpawn(0), Random.Range(0f, 360f));
        Equip();
        protectUntil[0] = Time.time + Protection;
    }

    void OnDestroy() { if (Current == this) Current = null; BombRound.ShopOpen = false; RemoteAvatar.NoTeams = false; }

    public int IdOf(ArenaSoldier bot) => bot == null ? 0 : match.Soldiers.IndexOf(bot) + 1;
    public string NameOf(int id) => id == 0 ? "Siz" : id - 1 < match.Soldiers.Count ? match.Soldiers[id - 1].name : "?";
    public int Points(int id) => points[id];
    public int Kills(int id) => kills[id];
    public int Deaths(int id) => deaths[id];
    public int Assists(int id) => assists[id];
    public bool Protected(int id) => Time.time < protectUntil[id];

    // Reyting: ball, keyin o'ldirishlar bo'yicha
    public List<int> Ranking()
    {
        var ids = new List<int>();
        for (int i = 0; i < Count; i++) ids.Add(i);
        ids.Sort((a, b) => points[b] != points[a] ? points[b].CompareTo(points[a]) : kills[b].CompareTo(kills[a]));
        return ids;
    }
    public int PlaceOf(int id) => Ranking().IndexOf(id) + 1;

    public void Damage(int victim, int attacker, float amount)
    {
        if (victim == attacker || amount <= 0) return;
        if (!damage.TryGetValue(victim, out var log)) damage[victim] = log = new Dictionary<int, (float, float)>();
        log.TryGetValue(attacker, out var old);
        float total = Time.time - old.time > AssistWindow ? amount : old.amount + amount;
        log[attacker] = (total, Time.time);
    }

    public void Killed(int victim, int killer)
    {
        if (match.Finished) return;
        deaths[victim]++;
        if (killer != victim)
        {
            kills[killer]++;
            points[killer] += KillPoints;
        }
        var helpers = new List<string>();
        if (damage.TryGetValue(victim, out var log))
        {
            foreach (var kv in log)
            {
                if (kv.Key == killer || kv.Key == victim) continue;
                if (kv.Value.amount < AssistDamage || Time.time - kv.Value.time > AssistWindow) continue;
                assists[kv.Key]++;
                points[kv.Key] += AssistPoints;
                helpers.Add(NameOf(kv.Key));
                if (kv.Key == 0) HUD.Message($"+{AssistPoints} — sherik ({NameOf(victim)})");
            }
            log.Clear();
        }
        string text = $"{NameOf(killer)}  ›  {NameOf(victim)}" + (helpers.Count > 0 ? $"   (+ {string.Join(", ", helpers)})" : "");
        Feed.Add((text, Time.time, killer == 0 || victim == 0 || helpers.Contains("Siz")));
        if (Feed.Count > 6) Feed.RemoveAt(0);
        if (killer == 0 && victim != 0) Sfx.Play2D(Sound.Buy, 0.5f, 1.3f);
        Debug.Log($"[DM] {text}  ball: {NameOf(killer)}={points[killer]}");
    }

    void Update()
    {
        if (gm.State != GameState.Playing || match.Finished) { BombRound.ShopOpen = false; return; }
        float dt = Time.deltaTime;
        Remaining = Mathf.Max(0, Remaining - dt);
        if (Remaining <= 0) { Finish(); return; }

        // O'yinchining tirilishi
        if (gm.LocalDead)
        {
            if (!wasDead) RespawnIn = RespawnDelay;
            RespawnIn = Mathf.Max(0, RespawnIn - dt);
            if (RespawnIn <= 0)
            {
                gm.RespawnIfDead();
                match.PlaceLocal(RandomSpawn(0), Random.Range(0f, 360f));
                Equip();
                protectUntil[0] = Time.time + Protection;
            }
        }
        wasDead = gm.LocalDead;
        HandleKeys();
    }

    // B — qurol menyusi (tekin), 1–9, 0 — qurol tanlash. Tanlov keyingi tirilishlarda ham saqlanadi.
    void HandleKeys()
    {
        if (gm.LocalDead && !BombRound.ShopOpen) { if (Controls.Pressed(Controls.BuildMode)) BombRound.ShopOpen = true; return; }
        if (Controls.Pressed(Controls.BuildMode)) BombRound.ShopOpen = !BombRound.ShopOpen;
        if (!BombRound.ShopOpen) return;
        for (int i = 0; i < WeaponDB.All.Length && i < 10; i++)
            if (Controls.Pressed(i == 9 ? UnityEngine.InputSystem.Key.Digit0 : UnityEngine.InputSystem.Key.Digit1 + i)) Choose(i);
    }

    public bool Choose(int weapon)
    {
        if (weapon < 0 || weapon >= WeaponDB.All.Length) return false;
        if (WeaponDB.All[weapon].cls == WeaponClass.Pistol) PlayerPistol = weapon; else PlayerPrimary = weapon;
        Sfx.Play2D(Sound.Buy, 0.6f);
        if (!gm.LocalDead) Equip();
        HUD.Message(WeaponDB.All[weapon].name + " tanlandi");
        BombRound.ShopOpen = false;
        return true;
    }

    void Equip()
    {
        BombRound.ApplyLoadout(gm.Weapons, PlayerPistol, PlayerPrimary);
        gm.Weapons.RefillAll();
    }

    public void RandomLoadout(ArenaSoldier bot)
    {
        var primaries = new List<int>(); var pistols = new List<int>();
        for (int i = 0; i < WeaponDB.All.Length; i++) (WeaponDB.All[i].cls == WeaponClass.Pistol ? pistols : primaries).Add(i);
        bot.SetLoadout(pistols[Random.Range(0, pistols.Count)], primaries[Random.Range(0, primaries.Count)], false);
    }

    public void BotRespawned(ArenaSoldier bot)
    {
        RandomLoadout(bot);
        protectUntil[IdOf(bot)] = Time.time + Protection;
    }

    // Xaritaning yuradigan joylari (NavMesh uchburchaklari), bazadan yo'l bor joylargina
    void FindSpots()
    {
        var tri = NavMesh.CalculateTriangulation();
        Vector3 home = ArenaMap.Spawn(true, 2);
        var path = new NavMeshPath();
        var rng = new System.Random(7);
        for (int i = 0; i + 2 < tri.indices.Length; i += 3)
        {
            Vector3 c = (tri.vertices[tri.indices[i]] + tri.vertices[tri.indices[i + 1]] + tri.vertices[tri.indices[i + 2]]) / 3f;
            if (c.y > 1.2f || c.y < -1f) continue;   // tom va chuqurliklar emas
            spots.Add(c);
        }
        // Juda ko'p bo'lsa siyraklashtiramiz, keyin yo'l borligini tekshiramiz
        while (spots.Count > 260) spots.RemoveAt(rng.Next(spots.Count));
        spots.RemoveAll(p => !NavMesh.CalculatePath(home, p, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete);
        Debug.Log($"[DM] tirilish joylari: {spots.Count}");
    }

    // Tirik raqiblardan eng uzoq va ularga ko'rinmaydigan tasodifiy joy
    public Vector3 RandomSpawn(int forId)
    {
        if (spots.Count == 0) return ArenaMap.Spawn(Random.value < 0.5f, Random.Range(0, 5));
        var others = new List<Vector3>();
        if (forId != 0 && !gm.LocalDead) others.Add(gm.player.position);
        for (int i = 0; i < match.Soldiers.Count; i++)
            if (i + 1 != forId && match.Soldiers[i].Alive) others.Add(match.Soldiers[i].transform.position);
        Vector3 best = spots[Random.Range(0, spots.Count)];
        float bestScore = float.MinValue;
        for (int k = 0; k < 14; k++)
        {
            var p = spots[Random.Range(0, spots.Count)];
            float near = 999f; bool seen = false;
            foreach (var o in others)
            {
                float d = Vector3.Distance(p, o);
                near = Mathf.Min(near, d);
                if (d < 30f && !Physics.Linecast(p + Vector3.up * 1.5f, o + Vector3.up * 1.5f, Layers.WorldMask | Layers.BuildingMask, QueryTriggerInteraction.Ignore)) seen = true;
            }
            float score = Mathf.Min(near, 25f) + Random.value * 4f - (seen ? 30f : 0f);
            if (score > bestScore) { bestScore = score; best = p; }
        }
        return best;
    }

    void Finish()
    {
        var rank = Ranking();
        match.Score[0] = points[0];
        match.Score[1] = rank[0] == 0 ? (rank.Count > 1 ? points[rank[1]] : 0) : points[rank[0]];
        Debug.Log($"[DM] END o'rin={PlaceOf(0)} ball={points[0]} g'olib={NameOf(rank[0])} {points[rank[0]]}");
        BombRound.ShopOpen = false;
        match.FinishBomb();
    }

    // Test uchun: vaqtni qisqartirish
    public void SetRemaining(float seconds) => Remaining = seconds;
    public void ProtectPlayer(float seconds) => protectUntil[0] = Time.time + seconds;
    public int SpotCount => spots.Count;
}
