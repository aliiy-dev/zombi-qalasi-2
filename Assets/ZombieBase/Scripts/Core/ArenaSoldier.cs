using UnityEngine;
using UnityEngine.AI;

public sealed class ArenaSoldier : MonoBehaviour
{
    public int Team { get; private set; }
    public int Tier;
    public bool Alive => hp > 0;
    public bool WantsUse { get; private set; }
    public int Pistol = -1, Primary = -1;
    public bool Armor;
    int slot, rounds = 12;
    float hp = 100, nextShot, nextThink, respawn, seenSince = -1;
    OfflineMatch match;
    NavMeshAgent agent;
    CapsuleCollider body;
    RemoteAvatar visual;
    public RemoteAvatar Visual => visual;
    Transform target;
    ArenaSoldier enemy;

    // Botning qo'lidagi qurol: CS rejimida sotib olingan, aks holda qoidaga qarab
    WeaponDef Gun => BombMatch.Current != null || DeathMatch.Current != null
        ? WeaponDB.All[Primary >= 0 ? Primary : Mathf.Max(0, Pistol)]
        : OfflineMatch.Rule == ArenaRule.GunGame ? WeaponDB.All[Tier] : WeaponDB.Get("m4a4");
    int GunIndex => System.Array.IndexOf(WeaponDB.All, Gun);

    public static ArenaSoldier Create(OfflineMatch match, int team, int slot)
    {
        var go = new GameObject(team == 0 ? "Ittifoqchi" : "Raqib");
        go.transform.position = match.Spawn(team, slot);
        var bot = go.AddComponent<ArenaSoldier>();
        bot.match = match;
        bot.Team = team;
        bot.slot = slot;
        bot.body = go.AddComponent<CapsuleCollider>();
        bot.body.center = Vector3.up * 0.9f;
        bot.body.height = 1.8f;
        bot.body.radius = 0.35f;
        bot.agent = go.AddComponent<NavMeshAgent>();
        bot.agent.speed = 3.8f;
        bot.agent.radius = 0.38f;
        bot.agent.stoppingDistance = 1f;
        bot.visual = RemoteAvatar.Create(team, go.name);
        bot.visual.Snap = true;
        bot.visual.SetState(go.transform.position, team * 180, 0, 7, 0, 100);
        bot.nextThink = Time.time + slot * 0.1f;
        return bot;
    }

    public void ReturnToSpawn()
    {
        agent.Warp(match.Spawn(Team,slot));agent.isStopped=false;
        hp=100;rounds=Gun.magSize;body.enabled=true;nextThink=Time.time;seenSince=-1;enemy=null;target=null;nextShot=Time.time+0.7f;
    }

    // CS raundi boshida: joyiga qaytadi; o'lgan bo'lsa yoki tomon almashsa qurollari to'pponchaga tushadi
    public void ResetForRound(bool strip, bool attacker)
    {
        if (strip) { Pistol = BombRound.DefaultPistol(attacker); Primary = -1; Armor = false; }
        ReturnToSpawn();
        transform.rotation = Quaternion.Euler(0, attacker ? 0 : 180, 0);
        rounds = Gun.magSize; seenSince = -1; WantsUse = false;
    }

    public void SetLoadout(int pistol, int primary, bool armor)
    {
        Pistol = pistol; Primary = primary; Armor = armor; rounds = Gun.magSize;
    }

    void OnDestroy() { if (visual != null) Destroy(visual.gameObject); }

    void Update()
    {
        if (match.Finished || GameManager.I.State != GameState.Playing) return;
        var bomb = BombMatch.Current;
        if (!Alive)
        {
            WantsUse = false;
            if (OfflineMatch.RoundBased || Time.time < respawn) return;
            DeathMatch.Current?.BotRespawned(this);
            agent.Warp(match.Spawn(Team, slot));
            hp = 100; rounds = Gun.magSize; body.enabled = true;
            nextThink = Time.time; target = null; enemy = null; seenSince = -1;
        }
        var dm = DeathMatch.Current;
        bool cs = bomb != null || dm != null;   // CS qoidalari: qiyinlik darajasi, sotib olingan/tanlangan qurol
        if (bomb != null && bomb.R.Frozen)
        {
            if (agent.isOnNavMesh) agent.isStopped = true;
            visual.SetState(transform.position, transform.eulerAngles.y, 0, GunIndex, 0, hp);
            return;
        }
        if (Time.time >= nextThink)
        {
            nextThink = Time.time + 0.32f;
            var previous = target;
            ChooseTarget();
            if (target != previous) seenSince = target != null && Visible(target) ? Time.time : -1;
            else if (target != null && seenSince < 0 && Visible(target)) seenSince = Time.time;
            Vector3 destination = target != null ? target.position : NearestEnemyPos();
            if (OfflineMatch.Rule == ArenaRule.Hardpoint) destination = match.Objective + Quaternion.Euler(0, slot * 72, 0) * Vector3.forward * 2;
            if(ObjectiveMatch.Current!=null && !OfflineMatch.FFA)
                destination=ObjectiveMatch.Current.Goal+Quaternion.Euler(0,slot*72,0)*Vector3.forward;
            if (bomb != null) destination = BombGoal(bomb);
            if (agent.isOnNavMesh)
            {
                if (target != null && Visible(target) && !WantsUse)
                {
                    float side = ((Time.frameCount / 30 + slot) % 2 == 0) ? 1f : -1f;
                    Vector3 right = Vector3.Cross(Vector3.up, (target.position - transform.position).normalized);
                    destination = transform.position + right * side * 3.5f;
                }
                agent.SetDestination(destination);
            }
        }
        bool canFire = target != null && (enemy != null ? enemy.Alive : !GameManager.I.LocalDead) &&
            Vector3.Distance(transform.position, target.position) < (cs ? 55 : 38) && Visible(target);
        if (bomb != null) UpdateBombUse(bomb, canFire);
        if (agent.isOnNavMesh)
        {
            bool hold = (ObjectiveMatch.Current==null || OfflineMatch.FFA || Vector3.Distance(transform.position,ObjectiveMatch.Current.Goal)<2) && canFire && Vector3.Distance(transform.position, target.position) < 9f && (OfflineMatch.Rule != ArenaRule.Hardpoint || Vector3.Distance(transform.position, match.Objective) < 3.4f);
            if (bomb != null) hold = WantsUse;
            agent.isStopped = hold;
        }
        Vector3 direction = canFire ? target.position - transform.position : agent.velocity;
        float yaw = direction.sqrMagnitude > 0.01f ? Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg : transform.eulerAngles.y;
        transform.rotation = Quaternion.Euler(0, yaw, 0);
        visual.SetState(transform.position, yaw, 0, OfflineMatch.Rule == ArenaRule.GunGame ? Tier : cs ? GunIndex : 7, (byte)(WantsUse ? 16 : 0), hp);
        if (!canFire || Time.time < nextShot) return;
        if (cs && (seenSince < 0 || Time.time - seenSince < BombRound.Reaction)) return;
        var weapon = Gun;
        if (cs) nextShot = Time.time + Mathf.Max(0.12f, BombRound.FireDelay / weapon.fireRate) * Random.Range(0.85f, 1.25f);
        else nextShot = Time.time + Random.Range(0.4f, 0.8f);
        if (--rounds <= 0) { nextShot += weapon.reloadTime; rounds = weapon.magSize; }
        Vector3 end = target.position + Vector3.up;
        float distance = Vector3.Distance(transform.position, target.position);
        float accuracy = cs
            ? Mathf.Clamp01(BombRound.Accuracy * Mathf.Lerp(1.25f, 0.55f, Mathf.InverseLerp(5, 45, distance)) * (weapon.cls == WeaponClass.Sniper ? 1.4f : 1f))
            : Team == 0 ? 0.5f : 0.32f + OfflineMatch.Difficulty * 0.16f;
        bool hit = Random.value < accuracy;
        bool head = hit && cs && Random.value < BombRound.HeadChance;
        FX.Tracer(transform.position + Vector3.up * 1.45f, hit ? end : end + Random.insideUnitSphere * 1.2f, visual.TeamColor);
        Sfx.PlayAt(weapon.sound, transform.position, 0.24f);
        if (!hit) return;
        float damage = weapon.damage * (head ? weapon.headMult : 1f);
        if (enemy != null) enemy.Hit(damage, this, head);
        else
        {
            if (bomb != null) damage = bomb.PlayerDamage(damage, head);
            if (dm != null && dm.Protected(0)) return;
            float before = GameManager.I.Health.HP;
            GameManager.I.Health.TakeDamage(damage);
            dm?.Damage(0, dm.IdOf(this), before - Mathf.Max(0, GameManager.I.Health.HP));
            if (GameManager.I.LocalDead)
            {
                dm?.Killed(0, dm.IdOf(this));
                match.Award(Team, this, GameManager.I.player.position);
            }
        }
    }

    Vector3 NearestEnemyPos()
    {
        float best = float.PositiveInfinity;
        bool ffa = OfflineMatch.FFA;
        Vector3 bestPos = ffa ? transform.position : match.Spawn(1 - Team, slot);
        foreach (var b in match.Soldiers)
        {
            if (b == null || b == this || !b.Alive || (!ffa && b.Team == Team)) continue;
            float d = (b.transform.position - transform.position).sqrMagnitude;
            if (d < best) { best = d; bestPos = b.transform.position; }
        }
        if ((Team == 1 || ffa) && !GameManager.I.LocalDead)
        {
            float d = (GameManager.I.player.position - transform.position).sqrMagnitude;
            if (d < best) bestPos = GameManager.I.player.position;
        }
        return bestPos;
    }

    // CS taktikasi: hujumchilar rejalashtirilgan nuqtaga boradi (tushgan bombani oladi), himoyachilar nuqtalarni ushlaydi va kerak bo'lsa bosadi,
    // bomba qo'yilgach himoyachilar bombaga, hujumchilar uni qo'riqlashga yuguradi.
    Vector3 BombGoal(BombMatch bomb)
    {
        var r = bomb.R;
        bool attacker = r.Attackers == Team;
        var sites = ArenaMap.Sites;
        Vector3 spread = Quaternion.Euler(0, slot * 72, 0) * Vector3.forward * 2.5f;
        if (r.State == BombRound.Phase.Planted)
        {
            if (!attacker && (r.Worker < 0 || r.Worker == bomb.IdOf(this))) return r.BombPos;
            return r.BombPos + spread * (attacker ? 2f : 1.6f);
        }
        if (attacker)
        {
            if (r.Dropped) return r.BombPos;
            if (bomb.IsCarrier(this)) return sites[bomb.Plan];
            if (target != null) return target.position;
            if (slot == 4 || r.Elapsed > 25f) return NearestEnemyPos();
            return sites[bomb.Plan] + spread;
        }
        if (target != null) return target.position;
        if (slot == 3 || slot == 4 || r.Elapsed > 16f) return NearestEnemyPos();
        return ArenaMap.Hold(slot);
    }

    void UpdateBombUse(BombMatch bomb, bool threatened)
    {
        var r = bomb.R;
        WantsUse = false;
        if (threatened && r.Worker != bomb.IdOf(this)) return;
        if (r.State == BombRound.Phase.Live && bomb.IsCarrier(this))
        {
            int site = BombRound.SiteAt(transform.position, ArenaMap.Sites);
            if (site >= 0)
            {
                Vector3 d = transform.position - ArenaMap.Sites[site]; d.y = 0;
                WantsUse = d.sqrMagnitude < 3.5f * 3.5f || r.Clock < 15f;
            }
        }
        else if (r.State == BombRound.Phase.Planted && r.Defenders == Team)
            WantsUse = (transform.position - r.BombPos).sqrMagnitude < 2f * 2f;
    }

    bool Visible(Transform candidate)
    {
        Vector3 start = transform.position + Vector3.up * 1.45f;
        if (!Physics.Linecast(start, candidate.position + Vector3.up * 1.1f, out var hit,
            Layers.WorldMask | Layers.BuildingMask, QueryTriggerInteraction.Ignore)) return true;
        return hit.transform == candidate;
    }

    void ChooseTarget()
    {
        target = null; enemy = null;
        float best = float.PositiveInfinity;
        foreach (var bot in match.Soldiers)
            if (bot!=this && (bot.Team != Team || OfflineMatch.FFA) && bot.Alive) Consider(bot.transform, bot, ref best);
        if ((Team == 1 || OfflineMatch.FFA) && !GameManager.I.LocalDead) Consider(GameManager.I.player, null, ref best);
        // CS rejimida ko'rinmaydigan uzoqdagi raqibni "nishon" qilib quvmaydi
        if (BombMatch.Current != null && target != null && best >= 10000) { target = null; enemy = null; }
    }

    void Consider(Transform candidate, ArenaSoldier bot, ref float best)
    {
        float distance = (candidate.position - transform.position).sqrMagnitude;
        if (!Visible(candidate)) distance += 10000;
        if (distance >= best) return;
        best = distance; target = candidate; enemy = bot;
    }

    public void Kill()
    {
        if (!Alive) return;
        hp = 0; Die(null, false);
    }

    public void TestFullHp() { if (Alive) hp = 100; }   // faqat avtotest uchun

    public void Hit(float amount, ArenaSoldier attacker, bool head = false)
    {
        if (!Alive || match.Finished || (!OfflineMatch.FFA && Team == (attacker != null ? attacker.Team : 0))) return;
        var dm = DeathMatch.Current;
        if (dm != null)
        {
            if (dm.Protected(dm.IdOf(this))) return;
            dm.Damage(dm.IdOf(this), dm.IdOf(attacker), Mathf.Min(amount, hp));
        }
        if (Armor && !head && BombMatch.Current != null) amount *= 0.65f;
        hp -= amount;
        if (attacker == null) HUD.Hitmarker(!Alive);
        if (Alive) return;
        Die(attacker, true);
    }

    void Die(ArenaSoldier attacker, bool award)
    {
        hp = 0; WantsUse = false;
        body.enabled = false;
        BombMatch.Current?.OnBotDown(this);
        if (agent.isOnNavMesh) agent.isStopped = true;
        respawn = Time.time + (DeathMatch.Current != null ? DeathMatch.RespawnDelay : 3);
        if (award && DeathMatch.Current != null) DeathMatch.Current.Killed(DeathMatch.Current.IdOf(this), DeathMatch.Current.IdOf(attacker));
        visual.SetState(transform.position, transform.eulerAngles.y, 0, GunIndex, 1, 0);
        if (award) match.Award(attacker!=null?attacker.Team:0, attacker,transform.position);
    }
}
