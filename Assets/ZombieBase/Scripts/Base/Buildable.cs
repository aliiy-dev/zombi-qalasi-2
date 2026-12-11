using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Barcha qurilmalarning asosi: jon, ta'mirlash, kuchaytirish (daraja), vayron bo'lish.
public class Buildable : Interactable, IDamageable
{
    public static readonly List<Buildable> All = new List<Buildable>();

    public BuildDef Def { get; private set; }
    public int Level { get; private set; } = 1;
    public float HP { get; protected set; }
    public float MaxHP { get; protected set; }
    public int Invested { get; private set; }
    public bool IsAlive => HP > 0f;
    public float LastHitTime { get; private set; } = -10f;
    public int NetId { get; set; }

    protected Collider mainCollider;
    readonly List<Renderer> accents = new List<Renderer>();

    protected virtual void OnEnable() => All.Add(this);
    protected virtual void OnDisable() => All.Remove(this);

    public void Setup(BuildDef def)
    {
        Def = def;
        Invested = def.cost;
        MaxHP = def.hp;
        HP = MaxHP;
        mainCollider = GetComponent<Collider>();
        accents.Clear();
        foreach (var r in GetComponentsInChildren<Renderer>())
            if (r.name.StartsWith("Accent")) accents.Add(r);
        RefreshAccents();
    }

    public virtual void TakeDamage(float amount)
    {
        if (!IsAlive || Def.trap || Net.IsClient) return;
        HP -= amount;
        LastHitTime = Time.time;
        if (HP <= 0f)
        {
            HP = 0f;
            OnDestroyed();
        }
    }

    public Vector3 ClosestPoint(Vector3 from) => mainCollider != null ? mainCollider.ClosestPoint(from) : transform.position;

    protected virtual void OnDestroyed()
    {
        FX.Burst(transform.position + Vector3.up, Vector3.up, new Color(0.4f, 0.35f, 0.3f), 30, 5f, 0.3f, 1f, 1.5f, 70f);
        Sfx.PlayAt(Sound.Build, transform.position, 1f, 0.6f);
        HUD.Message($"{Def.name} vayron bo'ldi!");
        Destroy(gameObject);
    }

    public bool NeedsRepair => !Def.trap && HP < MaxHP - 0.5f;
    public int RepairCost => Mathf.Max(10, Mathf.CeilToInt((1f - HP / MaxHP) * Mathf.Max(Def.cost, 1000) * 0.4f * Level));
    public int UpgradeCost => Level < Def.maxLevel ? Def.upgradeCosts[Level - 1] : -1;

    // Oddiy binolar baza yadrosidan yuqori darajaga ko'tarila olmaydi (Clash of Clans qoidasi)
    public virtual string UpgradeBlockReason =>
        Level >= GameManager.I.HQ.Level ? $"avval Baza yadrosini Lv{Level + 1} ga ko'taring" : null;

    public override string GetPrompt()
    {
        if (NeedsRepair) return $"[{Controls.Interact}] {Def.name} ta'mirlash — ${RepairCost}   ({HP:0}/{MaxHP:0})";
        if (UpgradeCost > 0)
        {
            string block = UpgradeBlockReason;
            if (block != null) return $"{Def.name} Lv{Level} — {block}";
            return $"[{Controls.Interact}] {Def.name} Lv{Level} → Lv{Level + 1} kuchaytirish — ${UpgradeCost}";
        }
        return $"{Def.name} Lv{Level} (maksimal)";
    }

    public override void Interact()
    {
        if (NeedsRepair)
        {
            if (!Economy.I.Spend(RepairCost)) return;
            Sfx.Play2D(Sound.Build, 0.8f);
            if (Net.IsClient) { NetGame.I?.SendBuildAct(NetId, 0); return; }
            HP = MaxHP;
            return;
        }
        if (UpgradeCost <= 0 || UpgradeBlockReason != null) return;
        int cost = UpgradeCost;
        if (!Economy.I.Spend(cost)) return;
        if (Net.IsClient)
        {
            // Xost kuchaytiradi; yangi daraja keyingi holat paketida keladi
            NetGame.I?.SendBuildAct(NetId, 1);
            Sfx.Play2D(Sound.LevelUp, 0.7f);
            HUD.Message($"{Def.name} Lv{Level + 1}!");
            return;
        }
        ApplyUpgrade();
    }

    // Kuchaytirish (pul allaqachon to'langan): xostda yoki yakka o'yinda
    public void ApplyUpgrade()
    {
        if (Level >= Def.maxLevel) return;
        int cost = UpgradeCost;
        Invested += cost;
        Level++;
        MaxHP = Def.hp * Mathf.Pow(1.7f, Level - 1);
        HP = MaxHP;
        RefreshAccents();
        OnUpgraded();
        Sfx.Play2D(Sound.LevelUp, 0.7f);
        FX.Flash(transform.position + Vector3.up * 2f, LevelColor(Level), 8f, 8f, 0.5f);
        HUD.Message($"{Def.name} Lv{Level}!");
    }

    protected virtual void OnUpgraded() { }

    public void RepairFull()
    {
        if (!Def.trap) HP = MaxHP;
    }

    // Mijoz: xostdan kelgan daraja va jonni qo'llash
    public void NetSet(int level, float hp, float maxHp)
    {
        if (level != Level)
        {
            Level = level;
            Invested = Def.cost;
            for (int i = 0; i < level - 1 && i < Def.upgradeCosts.Length; i++) Invested += Def.upgradeCosts[i];
            RefreshAccents();
            OnUpgraded();
        }
        MaxHP = maxHp > 0f ? maxHp : Def.hp * Mathf.Pow(1.7f, Level - 1);
        if (hp < HP - 0.5f) LastHitTime = Time.time;
        HP = Mathf.Max(hp, 0.01f);
    }

    void RefreshAccents()
    {
        if (accents.Count == 0) return;
        var m = GameAssets.Lit(LevelColor(Level), 1.5f);
        foreach (var r in accents) if (r != null) r.sharedMaterial = m;
    }

    public static Color LevelColor(int level)
    {
        switch (level)
        {
            case 1: return new Color(0.6f, 0.6f, 0.6f);
            case 2: return new Color(0.3f, 1f, 0.3f);
            case 3: return new Color(0.3f, 0.6f, 1f);
            case 4: return new Color(0.8f, 0.3f, 1f);
            default: return new Color(1f, 0.75f, 0.1f);
        }
    }

    protected static bool Playing => GameManager.WorldRunning;
}

public class Turret : Buildable
{
    public Transform head, muzzle;
    Zombie target;
    float retarget, nextShot;

    float Range => 16f + 1.5f * (Level - 1);
    float Damage => 22f * Mathf.Pow(1.6f, Level - 1);
    float FireRate => 4f + 0.5f * (Level - 1);

    void Update()
    {
        if (!Playing || Net.IsClient) return;
        float dt = Time.deltaTime;
        retarget -= dt;
        if (retarget <= 0f || target == null || target.Dead)
        {
            retarget = 0.3f;
            target = FindTarget();
        }
        if (target == null)
        {
            head.Rotate(0f, 20f * dt, 0f);
            return;
        }
        Vector3 aim = target.AimPoint;
        Vector3 flat = Shapes.Flat(aim - head.position);
        head.rotation = Quaternion.Slerp(head.rotation, Quaternion.LookRotation(flat), dt * 10f);
        if (Time.time >= nextShot && Vector3.Angle(head.forward, flat) < 12f)
        {
            nextShot = Time.time + 1f / FireRate;
            target.ApplyDamage(Damage, aim, (aim - muzzle.position).normalized, DamageSource.Turret, false);
            FX.Tracer(muzzle.position, aim, new Color(1f, 0.45f, 0.2f), 0.035f);
            NetGame.I?.SendShotFx(muzzle.position, aim, 254);
            FX.Flash(muzzle.position, new Color(1f, 0.6f, 0.3f), 3f, 4f, 0.05f);
            Sfx.PlayAt(Sound.Turret, muzzle.position, 0.35f, Random.Range(0.9f, 1.1f));
        }
    }

    Zombie FindTarget()
    {
        Zombie best = null;
        float bestD = Range * Range;
        foreach (var z in RoundManager.I.Alive)
        {
            if (z.Dead) continue;
            float d = (z.transform.position - transform.position).sqrMagnitude;
            if (d >= bestD) continue;
            if (Physics.Linecast(muzzle.position, z.AimPoint, Layers.WorldMask, QueryTriggerInteraction.Ignore)) continue;
            bestD = d;
            best = z;
        }
        return best;
    }
}

public class Mortar : Buildable
{
    public Transform tube;
    float nextShot;
    float Damage => 220f * Mathf.Pow(1.7f, Level - 1);

    void Update()
    {
        if (!Playing || Net.IsClient || Time.time < nextShot) return;
        var z = PickTarget();
        if (z == null)
        {
            nextShot = Time.time + 0.5f;
            return;
        }
        nextShot = Time.time + 3.2f - 0.4f * (Level - 1);
        Vector3 to = z.transform.position;
        tube.rotation = Quaternion.LookRotation(Shapes.Flat(to - transform.position)) * Quaternion.Euler(-55f, 0f, 0f);
        float dmg = Damage;
        Shell.Fire(tube.position + tube.forward * 0.8f, to, 1.2f, () => Combat.Explode(to + Vector3.up * 0.3f, 4.5f, dmg, DamageSource.Turret, false, false, true));
        FX.Flash(tube.position + tube.forward, new Color(1f, 0.6f, 0.3f), 6f, 6f, 0.1f);
        Sfx.PlayAt(Sound.Shotgun, tube.position, 0.8f, 0.5f);
    }

    // Eng ko'p zombi to'plangan joyni tanlaydi
    Zombie PickTarget()
    {
        Zombie best = null;
        int bestCount = 0;
        var alive = RoundManager.I.Alive;
        foreach (var z in alive)
        {
            float d = Vector3.Distance(z.transform.position, transform.position);
            if (z.Dead || d < 6f || d > 40f) continue;
            int n = 0;
            foreach (var o in alive)
                if ((o.transform.position - z.transform.position).sqrMagnitude < 16f) n++;
            if (n > bestCount)
            {
                bestCount = n;
                best = z;
            }
        }
        return best;
    }
}

public class SpikeTrap : Buildable
{
    float tick;
    float Damage => 35f * Mathf.Pow(1.8f, Level - 1) * (1f + 0.08f * RoundManager.I.Round);

    void Update()
    {
        if (!Playing || Net.IsClient) return;
        tick -= Time.deltaTime;
        if (tick > 0f) return;
        tick = 0.5f;
        var half = new Vector3(Def.size.x * 0.5f, 1f, Def.size.z * 0.5f);
        var done = new HashSet<Zombie>();
        foreach (var col in Physics.OverlapBox(transform.position + Vector3.up, half, transform.rotation, Layers.ZombieMask, QueryTriggerInteraction.Ignore))
        {
            var hb = col.GetComponent<ZombieHitbox>();
            if (hb == null || hb.Owner.Dead || !done.Add(hb.Owner)) continue;
            hb.Owner.Slow(0.7f);
            hb.Owner.ApplyDamage(Damage, hb.Owner.transform.position + Vector3.up * 0.3f, Vector3.up, DamageSource.Trap, false);
        }
    }
}

public class Mine : Buildable
{
    float armTime, check;

    void Start() => armTime = Time.time + 1f;

    void Update()
    {
        if (!Playing || Net.IsClient || Time.time < armTime) return;
        check -= Time.deltaTime;
        if (check > 0f) return;
        check = 0.15f;
        if (!Physics.CheckSphere(transform.position + Vector3.up * 0.5f, 1.3f, Layers.ZombieMask, QueryTriggerInteraction.Ignore)) return;
        Combat.Explode(transform.position + Vector3.up * 0.3f, 5f, 300f + 150f * RoundManager.I.Round, DamageSource.Trap, false, false, true);
        Destroy(gameObject);
    }
}

public class GoldMine : Buildable
{
    public Transform wheel;
    public int Income => 150 * Level;

    void Update()
    {
        if (wheel != null) wheel.Rotate(0f, 0f, 60f * Time.deltaTime, Space.Self);
    }
}

// Minomyot snaryadi: yoy bo'ylab uchadi va yetib borganda portlaydi.
public class Shell : MonoBehaviour
{
    Vector3 from, to;
    float duration, t;
    System.Action onArrive;

    public static void Fire(Vector3 from, Vector3 to, float duration, System.Action onArrive)
    {
        var go = Shapes.Make(PrimitiveType.Sphere, null, from, Vector3.one * 0.25f, GameAssets.Lit(new Color(1f, 0.5f, 0.2f), 3f));
        var s = go.AddComponent<Shell>();
        s.from = from;
        s.to = to;
        s.duration = duration;
        s.onArrive = onArrive;
    }

    void Update()
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / duration);
        transform.position = Vector3.Lerp(from, to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 12f;
        if (k < 1f) return;
        onArrive?.Invoke();
        Destroy(gameObject);
    }
}
