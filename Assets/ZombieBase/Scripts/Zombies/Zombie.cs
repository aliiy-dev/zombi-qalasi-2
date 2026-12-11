using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Zombi sun'iy intellekti: bazaga yoki eng yaqin o'yinchiga yuradi, yo'lni to'sgan devorlarni buzadi, hujum qiladi.
// Multiplayerda AI faqat xostda ishlaydi; mijozlarda zombi "qo'g'irchoq" (puppet) — xost holatini ko'rsatadi.
[RequireComponent(typeof(NavMeshAgent))]
public class Zombie : MonoBehaviour
{
    public ZombieDef Def { get; private set; }
    public float MaxHP { get; private set; }
    public float HP { get; private set; }
    public bool Dead { get; private set; }
    public int NetId { get; set; }
    public bool Puppet { get; private set; }
    public byte NetAnim { get; private set; }     // 0 turish, 1 yurish, 3 hujum, 4 hushsiz
    public float NetSpeed { get; private set; }

    public Vector3 AimPoint => head != null && rig != null
        ? Vector3.Lerp(transform.position, head.position, 0.7f)
        : transform.position + Vector3.up * 1.1f * transform.localScale.y;

    NavMeshAgent agent;
    ZombieRig rig;
    Transform head, chest, armL, armR, legL, legR;
    Light glow;
    CapsuleCollider body;
    float baseSpeed, damage;
    bool huntsPlayer, exploded, gold;
    IDamageable attackTarget;
    Transform playerTarget;
    float attackCd = 0.5f, spitCd = 2f, thinkTimer, stuckTime, stunUntil, slowUntil, groanTimer, walkPhase, swing;

    // Qo'g'irchoq holati
    Vector3 puppetPos;
    float puppetYaw;
    Vector3 lastPos;

    public void Init(ZombieDef def, int round, Transform head, Transform chest, Transform armL, Transform armR, Transform legL, Transform legR, Light glow)
    {
        Def = def;
        this.head = head; this.chest = chest; this.armL = armL; this.armR = armR; this.legL = legL; this.legR = legR; this.glow = glow;
        agent = GetComponent<NavMeshAgent>();
        MaxHP = RoundManager.ZombieHealth(round) * def.hpMult;
        HP = MaxHP;
        damage = def.damage * (1f + 0.03f * round);
        baseSpeed = Mathf.Min(def.baseSpeed + def.speedPerRound * (round - 1), def.maxSpeed) * Random.Range(0.85f, 1.15f);
        if (StoryManager.I != null && StoryManager.I.BloodMoon) baseSpeed *= 1.25f;
        agent.speed = baseSpeed;
        huntsPlayer = def.kind == ZombieKind.Runner || def.kind == ZombieKind.Exploder || def.kind == ZombieKind.Spitter || Random.value < 0.4f;
        groanTimer = Random.Range(0.5f, 5f);
        thinkTimer = Random.Range(0f, 0.25f);
        lastPos = transform.position;
    }

    public void InitRigged(ZombieDef def, int round, ZombieRig rig, Light glow)
    {
        Init(def, round, rig.head, rig.chest, null, null, null, null, glow);
        this.rig = rig;
    }

    // SURPRISE: kam uchraydigan "Oltin zombi" — oltin tusli, tezroq, o'lsa katta pul va bonus beradi
    public void MakeGold()
    {
        gold = true;
        var goldCol = new Color(1f, 0.78f, 0.12f);
        foreach (var r in GetComponentsInChildren<Renderer>())
        {
            if (r.GetComponentInParent<Zombie>() != this) continue;
            var mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", new Color(1f, 0.85f, 0.3f));
            mpb.SetColor("_EmissionColor", goldCol * 2.2f);   // kuchli oltin porlash
            r.SetPropertyBlock(mpb);
        }
        var gl = new GameObject("GoldGlow").AddComponent<Light>();
        gl.transform.SetParent(transform, false);
        gl.transform.localPosition = Vector3.up * 1.2f;
        gl.color = goldCol; gl.range = 9f; gl.intensity = 5f; gl.shadows = LightShadows.None;
        baseSpeed *= 1.12f;
        if (agent != null) agent.speed = baseSpeed;
    }

    // ================= Qo'g'irchoq (mijoz) =================

    public void MakePuppet(int id, float yaw)
    {
        Puppet = true;
        NetId = id;
        agent.enabled = false;
        puppetPos = transform.position;
        puppetYaw = yaw;
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    public void PuppetTarget(Vector3 pos, float yaw, byte anim, float speed)
    {
        puppetPos = pos;
        puppetYaw = yaw;
        if (anim == 3 && NetAnim != 3) Sfx.PlayAt(Sound.ZombieAttack, transform.position + Vector3.up, 1f, Random.Range(0.8f, 1.1f));
        NetAnim = anim;
        NetSpeed = speed;
    }

    public void PuppetDie(Vector3 dir, bool headshot)
    {
        if (Dead) return;
        Dead = true;
        Sfx.PlayAt(Sound.ZombieDeath, transform.position + Vector3.up, 1f, Random.Range(0.8f, 1.2f) / Mathf.Sqrt(Def.scale));
        if (headshot && head != null)
        {
            FX.Blood(head.position, Vector3.up, 30);
            if (rig != null) head.localScale = Vector3.zero;
            else head.gameObject.SetActive(false);
        }
        BecomeCorpse(dir);
    }

    void PuppetUpdate(float dt)
    {
        transform.position = Vector3.Lerp(transform.position, puppetPos, dt * 12f);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, puppetYaw, 0f), dt * 12f);
        Animate(NetAnim == 3, NetAnim == 4, dt, NetSpeed);
        Groan(dt);
        if (glow != null) glow.intensity = 1.5f + Mathf.Sin(Time.time * 8f) * 0.8f;
    }

    // ================= Asosiy sikl =================

    void Update()
    {
        if (Dead || !GameManager.WorldRunning) return;
        float dt = Time.deltaTime;
        if (Puppet)
        {
            PuppetUpdate(dt);
            return;
        }

        bool stunned = Time.time < stunUntil;
        agent.speed = baseSpeed * (Time.time < slowUntil ? 0.45f : 1f);

        thinkTimer -= dt;
        if (thinkTimer <= 0f)
        {
            thinkTimer = 0.25f;
            Think();
            FitBodyCollider();
        }

        bool attacking = false;
        if (Def.kind == ZombieKind.Spitter && !stunned && TrySpit(dt)) attacking = true;
        else if (!stunned && attackTarget != null && attackTarget.IsAlive && InRange(attackTarget))
        {
            attacking = true;
            Face(attackTarget.ClosestPoint(transform.position), dt);
            attackCd -= dt;
            if (attackCd <= 0f)
            {
                attackCd = 1f / Def.attackRate;
                DoAttack();
                if (Dead) return;
            }
        }
        else attackCd = Mathf.Max(attackCd, 0.35f);

        if (agent.isOnNavMesh) agent.isStopped = stunned || attacking;
        float speed = agent.enabled ? agent.velocity.magnitude : 0f;
        NetSpeed = speed;
        NetAnim = (byte)(stunned ? 4 : attacking ? 3 : speed > 0.15f ? 1 : 0);
        Animate(attacking, stunned, dt, speed);
        Groan(dt);
        if (glow != null) glow.intensity = 1.5f + Mathf.Sin(Time.time * 8f) * 0.8f;
    }

    void Groan(float dt)
    {
        groanTimer -= dt;
        if (groanTimer > 0f) return;
        groanTimer = Random.Range(2.5f, 6f);
        Sfx.PlayAt(Sound.ZombieGroan, transform.position + Vector3.up, 0.9f, Random.Range(0.8f, 1.2f) / Mathf.Sqrt(Def.scale));
    }

    void Think()
    {
        var gm = GameManager.I;
        Vector3 pos = transform.position;
        var hq = gm.HQ;
        bool hasPlayer = NetGame.NearestPlayer(pos, out playerTarget, out var playerDmg);
        float dPlayer = hasPlayer ? Vector3.Distance(pos, playerTarget.position) : float.MaxValue;
        bool chasePlayer = hasPlayer && (huntsPlayer || dPlayer < 10f || hq == null || !hq.IsAlive);

        IDamageable target;
        Vector3 dest;
        if (chasePlayer)
        {
            target = playerDmg;
            dest = playerTarget.position;
        }
        else if (hq != null && hq.IsAlive)
        {
            target = hq;
            Vector3 cp = hq.ClosestPoint(pos);
            dest = cp + Shapes.Flat(pos - cp) * 0.9f;
        }
        else
        {
            attackTarget = null;
            return;
        }

        if (agent.isOnNavMesh && !agent.isStopped && agent.velocity.sqrMagnitude < 0.04f) stuckTime += 0.25f;
        else if (agent.velocity.sqrMagnitude > 0.2f) stuckTime = 0f;

        if (InRange(target)) attackTarget = target;
        else if (agent.isOnNavMesh && (agent.pathStatus != NavMeshPathStatus.PathComplete || stuckTime > 0.75f)) attackTarget = FindBlocker();
        else attackTarget = null;

        if (agent.isOnNavMesh) agent.SetDestination(dest);
    }

    // Animatsiyali modelda tana hitbox'ini bosh suyagi balandligiga moslash (engashganda pasayadi)
    void FitBodyCollider()
    {
        if (rig == null || head == null) return;
        if (body == null) body = GetComponent<CapsuleCollider>();
        float s = Mathf.Max(0.01f, transform.localScale.y);
        float h = Mathf.Clamp((head.position.y - transform.position.y) / s, 0.6f, 2.2f);
        body.height = h;
        body.center = new Vector3(0f, h * 0.5f, 0.05f);
    }

    // Tupuruvchi: 5-16 m masofada, ko'rinib tursa, o'yinchiga kislota otadi
    bool TrySpit(float dt)
    {
        spitCd -= dt;
        if (playerTarget == null) return false;
        Vector3 target = playerTarget.position;
        float d = Vector3.Distance(transform.position, target);
        if (d < 5f || d > 16f) return false;
        Vector3 mouth = transform.position + Vector3.up * 1.7f * transform.localScale.y;
        if (Physics.Linecast(mouth, target + Vector3.up * 1.2f, Layers.WorldMask | Layers.BuildingMask, QueryTriggerInteraction.Ignore)) return false;
        Face(target, dt);
        if (spitCd > 0f) return spitCd < 0.6f;
        spitCd = 3.5f;
        swing = 1f;
        AcidBall.Launch(mouth + transform.forward * 0.4f, target, damage);
        Sfx.PlayAt(Sound.Spit, mouth, 1f, Random.Range(0.9f, 1.1f));
        return true;
    }

    IDamageable FindBlocker()
    {
        float radius = 1.6f + Def.scale * 0.8f;
        Buildable best = null;
        float bestD = float.MaxValue;
        foreach (var col in Physics.OverlapSphere(transform.position + Vector3.up, radius, Layers.BuildingMask, QueryTriggerInteraction.Ignore))
        {
            var b = col.GetComponentInParent<Buildable>();
            if (b == null || !b.IsAlive || b.Def.trap) continue;
            float d = (b.ClosestPoint(transform.position) - transform.position).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = b;
            }
        }
        return best;
    }

    bool InRange(IDamageable target)
    {
        if (target == null || !target.IsAlive) return false;
        Vector3 pos = transform.position;
        Vector3 p = target.ClosestPoint(pos);
        if (Mathf.Abs(p.y - pos.y) > 2.5f * Def.scale) return false;
        p.y = pos.y;
        float reach = (target is Buildable ? 1f : 1.3f) + 0.35f * Def.scale;
        return Vector3.Distance(p, pos) <= reach;
    }

    void Face(Vector3 point, float dt)
    {
        Vector3 dir = point - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), dt * 10f);
    }

    void DoAttack()
    {
        if (Def.kind == ZombieKind.Exploder)
        {
            SelfDestruct();
            return;
        }
        float dmg = damage * (attackTarget is Buildable ? Def.buildingMult : 1f);
        attackTarget.TakeDamage(dmg);
        swing = 1f;
        Sfx.PlayAt(Sound.ZombieAttack, transform.position + Vector3.up, 1f, Random.Range(0.8f, 1.1f));
    }

    // attacker: zarba bergan o'yinchi id si (-1 = shu kompyuterdagi o'yinchi)
    public void ApplyDamage(float amount, Vector3 point, Vector3 dir, DamageSource source, bool headshot, int attacker = -1)
    {
        if (Dead) return;
        if (attacker < 0) attacker = Net.LocalId;
        bool byPlayer = source == DamageSource.Bullet || source == DamageSource.Melee;
        bool local = attacker == Net.LocalId;

        // Mijoz: zararni xostga yuboradi, o'zida faqat effekt ko'rsatadi
        if (Puppet)
        {
            if (local)
            {
                HUD.DamageNumber(point, amount, headshot);
                if (byPlayer)
                {
                    HUD.Hitmarker(false);
                    Sfx.Play2D(headshot ? Sound.HeadHit : Sound.Hit, 0.35f);
                }
                FX.Blood(point, dir, source == DamageSource.Bullet ? 6 : 12);
                if (byPlayer) rig?.Hit();
                NetGame.I?.SendHit(this, amount, point, dir, source, headshot);
            }
            return;
        }

        if (PowerUp.InstaKill) amount = Def.kind == ZombieKind.Boss ? Mathf.Max(amount * 3f, MaxHP * 0.05f) : HP + 1f;
        HP -= amount;
        if (local)
        {
            HUD.DamageNumber(point, amount, headshot);
            if (byPlayer)
            {
                HUD.Hitmarker(HP <= 0f);
                Sfx.Play2D(headshot ? Sound.HeadHit : Sound.Hit, 0.35f);
            }
        }
        FX.Blood(point, dir, source == DamageSource.Bullet ? 6 : 12);
        if (HP > 0f && byPlayer) rig?.Hit();
        if (HP <= 0f) Die(source, headshot, dir, attacker);
        else if (byPlayer) NetGame.Reward(attacker, 10, 0, false, false, Def.kind, source);
    }

    void Die(DamageSource source, bool headshot, Vector3 dir, int attacker)
    {
        Dead = true;
        RoundManager.I.OnZombieDied(this);
        NetGame.I?.HostZombieDied(this, dir, headshot);
        int points = source == DamageSource.Melee ? 130 : headshot ? 100 : source == DamageSource.Bullet ? 60 : 50;
        NetGame.Reward(attacker, points + Def.bonusPoints, Def.xp, true, headshot, Def.kind, source);
        RoundManager.I.TryDropPowerUp(transform.position);
        Sfx.PlayAt(Sound.ZombieDeath, transform.position + Vector3.up, 1f, Random.Range(0.8f, 1.2f) / Mathf.Sqrt(Def.scale));

        if (gold)
        {
            NetGame.Reward(attacker, 500, 60, false, false, Def.kind, source);   // katta pul bonusi
            RoundManager.I.TryDropPowerUp(transform.position);                    // qo'shimcha bonus imkoni
            FX.Burst(transform.position + Vector3.up, Vector3.up, new Color(1f, 0.85f, 0.2f), 45, 4.5f, 0.3f, 0.8f, 0.4f, 90f);
        }

        if (headshot && head != null)
        {
            FX.Blood(head.position, Vector3.up, 30);
            if (rig != null) head.localScale = Vector3.zero;   // bosh suyagini yo'qotish
            else head.gameObject.SetActive(false);
        }
        BecomeCorpse(dir);

        if (Def.kind == ZombieKind.Exploder && !exploded)
        {
            exploded = true;
            Combat.Explode(transform.position + Vector3.up, 4.5f, damage * 1.5f, DamageSource.Explosion, true, true, true);
        }
    }

    void SelfDestruct()
    {
        exploded = true;
        Dead = true;
        RoundManager.I.OnZombieDied(this);
        NetGame.I?.HostZombieDied(this, Vector3.up, false);
        gameObject.SetActive(false);
        Combat.Explode(transform.position + Vector3.up, 4.5f, damage * 1.5f, DamageSource.Explosion, true, true, false);
        Destroy(gameObject);
    }

    // "Yadro bombasi" bonusi uchun: ochkosiz o'ldirish
    public void KillSilently()
    {
        if (Dead) return;
        Dead = true;
        RoundManager.I.OnZombieDied(this);
        NetGame.I?.HostZombieDied(this, Vector3.up, false);
        FX.Burst(AimPoint, Vector3.up, new Color(1f, 0.5f, 0.1f), 20, 3f, 0.2f, 0.8f, -0.5f, 60f);
        BecomeCorpse(Random.onUnitSphere);
    }

    void BecomeCorpse(Vector3 dir)
    {
        agent.enabled = false;
        foreach (var c in GetComponentsInChildren<Collider>()) c.gameObject.layer = Layers.IgnoreRaycast;
        gameObject.layer = Layers.IgnoreRaycast;
        if (glow != null) glow.enabled = false;
        if (rig != null)
        {
            // Animatsiyali o'lim: yiqilish animatsiyasi, keyin yo'qoladi.
            // Update() Dead bo'lgach to'xtaydi, shuning uchun yiqilishni coroutine haydaydi.
            rig.Die();
            StartCoroutine(DeathAnimate());
            Destroy(gameObject, 6f);
            return;
        }
        var rb = gameObject.AddComponent<Rigidbody>();
        rb.mass = 50f * Def.scale;
        rb.AddForce(Shapes.Flat(dir) * 3f + Vector3.up * 1.5f, ForceMode.VelocityChange);
        rb.AddTorque(new Vector3(Random.Range(-4f, 4f), 0f, Random.Range(-4f, 4f)), ForceMode.VelocityChange);
        Destroy(gameObject, 5f);
    }

    // O'limdan keyin rigni harakatlantiradi (Update Dead da to'xtagani uchun)
    System.Collections.IEnumerator DeathAnimate()
    {
        float t = 0f;
        while (t < 1f)
        {
            if (rig != null) rig.Tick(0f, false, false, 1f);
            t += Time.deltaTime;
            yield return null;
        }
    }

    public void Stun(float seconds)
    {
        if (Def.kind == ZombieKind.Boss) seconds *= 0.3f;
        stunUntil = Mathf.Max(stunUntil, Time.time + seconds);
    }

    public void Slow(float seconds) => slowUntil = Mathf.Max(slowUntil, Time.time + seconds);

    public void Knockback(Vector3 offset)
    {
        if (!Dead && !Puppet && agent.isOnNavMesh) agent.Move(offset / Mathf.Max(1f, Def.scale));
    }

    void Animate(bool attacking, bool stunned, float dt, float speed)
    {
        if (rig != null)
        {
            rig.Tick(speed / Mathf.Max(0.5f, transform.localScale.y), attacking, stunned, 1f);
            return;
        }
        if (legL == null) return;
        walkPhase += dt * (2f + speed * 2.2f) / Def.scale;
        float legSwing = Mathf.Sin(walkPhase) * Mathf.Clamp01(speed / 1.5f) * 35f;
        legL.localRotation = Quaternion.Euler(-legSwing, 0f, 0f);
        legR.localRotation = Quaternion.Euler(legSwing, 0f, 0f);

        swing = Mathf.MoveTowards(swing, 0f, dt * 3f);
        float armBase = stunned ? -15f : -75f;
        float armWave = attacking ? Mathf.Sin(Time.time * 14f) * 35f : Mathf.Sin(walkPhase * 0.5f) * 8f;
        armL.localRotation = Quaternion.Euler(armBase + armWave - swing * 40f, 0f, 8f);
        armR.localRotation = Quaternion.Euler(armBase - armWave - swing * 40f, 0f, -8f);
        chest.localRotation = Quaternion.Euler(12f + Mathf.Sin(walkPhase * 2f) * 3f, Mathf.Sin(walkPhase) * 6f, 0f);
        if (head != null && head.gameObject.activeSelf)
            head.localRotation = Quaternion.Euler(Mathf.Sin(walkPhase * 0.5f) * 10f, 0f, Mathf.Sin(walkPhase * 0.7f) * 14f);
    }
}

// Nur (o'q) qaysi zombining qaysi joyiga tekkanini aniqlaydi.
public class ZombieHitbox : MonoBehaviour
{
    public Zombie Owner { get; private set; }
    public bool IsHead { get; private set; }

    public void Set(Zombie owner, bool isHead)
    {
        Owner = owner;
        IsHead = isHead;
    }
}
