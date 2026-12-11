using System.Collections.Generic;
using UnityEngine;

// O'yinchining qurollari: otish, qayta o'qlash, nishonga olish, almashtirish, pichoq zarbasi.
public class WeaponController : MonoBehaviour
{
    public Transform cam;
    public Transform viewRoot;

    public readonly List<WeaponInstance> Slots = new List<WeaponInstance>();
    public int CurrentIndex { get; private set; }
    public WeaponInstance Current => Slots.Count > 0 ? Slots[Mathf.Clamp(CurrentIndex, 0, Slots.Count - 1)] : null;
    public bool IsReloading { get; private set; }
    public bool IsAiming { get; private set; }
    public float Spread { get; private set; }
    public float ReloadProgress => IsReloading ? Mathf.InverseLerp(reloadStart, reloadEnd, Time.time) : 0f;
    public bool ScopeActive => IsAiming && Current != null && Current.def.cls == WeaponClass.Sniper && aimBlend > 0.9f;
    public int MaxSlots => GameManager.I.Perks.Has(PerkType.ThirdHand) ? 3 : 2;

    static readonly Vector3 HipPos = new Vector3(0.12f, -0.12f, 0.33f);
    static readonly Vector3 AimPos = new Vector3(0.0f, -0.105f, 0.28f);

    // Chibi qahramonning boshi katta: 1.8 m bo'yning 1.25 m dan yuqorisi bosh
    public const float HeadLine = 1.25f;
    PlayerMotor motor;
    GameObject model;
    Transform muzzle;
    Light muzzleLight;
    GameObject muzzleFlash;
    Transform knifeRoot;
    FPRig rig;                 // Infima low-poly qo'llari (shooter grafikasi)
    ParticleSystem flashFx;
    public FPRig Rig => rig;
    float nextFire, reloadStart, reloadEnd, switchEnd, meleeEnd, nextScroll, kick, bloom, aimBlend, muzzleTimer, bobPhase;

    void Awake()
    {
        motor = GetComponent<PlayerMotor>();
        var lightGo = new GameObject("MuzzleLight");
        lightGo.transform.SetParent(cam, false);
        lightGo.transform.localPosition = new Vector3(0.1f, -0.1f, 1f);
        muzzleLight = lightGo.AddComponent<Light>();
        muzzleLight.type = LightType.Point;
        muzzleLight.range = 10f;
        muzzleLight.color = new Color(1f, 0.75f, 0.4f);
        muzzleLight.intensity = 0f;
        muzzleLight.shadows = LightShadows.None;
        var rigPrefab = Resources.Load<GameObject>("FPRig");
        if (rigPrefab != null)
        {
            rig = Instantiate(rigPrefab, transform).GetComponent<FPRig>();
            rig.name = "FPRig";
            rig.Init(cam);
            // Low-poly pichoq: Infima qo'llari kamuflyaji bilan kubik qo'l
            knifeRoot = KnifeView.Build(cam, rig.ArmMaterial);
            knifeRoot.gameObject.SetActive(false);
        }
        else BuildKnife();
    }

    // Pichoq: V bosilganda qurol o'rniga qo'lda ko'rinadi
    void BuildKnife()
    {
        knifeRoot = new GameObject("Knife").transform;
        knifeRoot.SetParent(cam, false);
        var holder = new GameObject("Blade").transform;
        holder.SetParent(knifeRoot, false);
        var e = WeaponModels.Get("knife");
        if (e != null)
        {
            var inst = Instantiate(e.prefab, holder);
            inst.transform.localRotation = Quaternion.Euler(e.euler);
            foreach (var c in inst.GetComponentsInChildren<Collider>()) DestroyImmediate(c);
            var rends = inst.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                float size = Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                float s = size > 0.0001f ? e.length / size : 1f;
                Vector3 localCenter = holder.InverseTransformPoint(b.center);
                holder.localScale = Vector3.one * s;
                holder.localPosition = -localCenter * s + new Vector3(0f, e.length * 0.3f, e.length * 0.15f);
            }
        }
        else
        {
            Shapes.Make(PrimitiveType.Cube, holder, new Vector3(0f, 0f, 0.14f), new Vector3(0.012f, 0.035f, 0.2f), GameAssets.Metal(new Color(0.75f, 0.75f, 0.78f)));
            Shapes.Make(PrimitiveType.Cube, holder, new Vector3(0f, 0f, 0f), new Vector3(0.03f, 0.035f, 0.1f), GameAssets.Lit(new Color(0.1f, 0.08f, 0.06f)));
        }
        var glove = GameAssets.Lit(new Color(0.06f, 0.06f, 0.06f), 0f, 0.3f);
        var sleeve = GameAssets.Lit(new Color(0.2f, 0.23f, 0.16f), 0f, 0.1f);
        Shapes.Make(PrimitiveType.Cube, knifeRoot, new Vector3(0f, -0.01f, -0.01f), new Vector3(0.07f, 0.08f, 0.1f), glove);
        Shapes.Limb(knifeRoot, new Vector3(0f, -0.02f, -0.04f), new Vector3(0.1f, -0.25f, -0.35f), 0.08f, sleeve);
        foreach (var r in knifeRoot.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        knifeRoot.gameObject.SetActive(false);
    }

    void Start() => Give(WeaponDB.Get("glock"));

    public void Give(WeaponDef def, int level = 0)
    {
        var inst = new WeaponInstance(def, level);
        if (Slots.Count < MaxSlots)
        {
            Slots.Add(inst);
            CurrentIndex = Slots.Count - 1;
        }
        else Slots[CurrentIndex] = inst;
        Equip();
    }

    public WeaponInstance Find(string id) => Slots.Find(s => s.def.id == id);

    public void SelectSlot(int index)
    {
        if (Slots.Count == 0) return;
        CurrentIndex = Mathf.Clamp(index, 0, Slots.Count - 1);
        Equip();
    }

    public void RefillAll()
    {
        foreach (var s in Slots) s.Refill();
    }

    public void Equip()
    {
        IsReloading = false;
        IsAiming = false;
        aimBlend = 0f;
        kick = 0f;
        bloom = 0f;
        muzzleTimer = 0f;
        if (muzzleLight != null) muzzleLight.intensity = 0f;
        switchEnd = Time.time + 0.3f;
        if (model != null) { model.SetActive(false); Destroy(model); }
        var w = Current;
        if (w == null) return;
        CurrentIndex = Mathf.Clamp(CurrentIndex, 0, Slots.Count - 1);
        if (rig != null)
        {
            rig.Equip(w.def.id, w.def.cls == WeaponClass.Pistol);
            model = new GameObject("RigProxy");
            model.transform.SetParent(viewRoot, false);
            muzzle = rig.Muzzle != null ? rig.Muzzle : cam;
            if (flashFx != null) { flashFx.gameObject.SetActive(false); Destroy(flashFx.gameObject); }
            var flashPrefab = Resources.Load<GameObject>("LP/MuzzleFlash");
            if (flashPrefab != null && muzzle != null)
            {
                flashFx = Instantiate(flashPrefab, muzzle).GetComponent<ParticleSystem>();
                flashFx.transform.localPosition = Vector3.zero;
                flashFx.transform.localRotation = Quaternion.identity;
            }
            muzzleFlash = null;
            return;
        }
        model = ViewModelBuilder.Build(w.def, w.level, viewRoot, out muzzle, true);
        model.transform.localScale = Vector3.one * 0.65f;

        // Og'iz olovi (muzzle flash) — yorqin yulduzcha
        muzzleFlash = new GameObject("Flash");
        muzzleFlash.transform.SetParent(muzzle, false);
        var flashMat = GameAssets.Lit(new Color(1f, 0.7f, 0.3f), 6f);
        for (int i = 0; i < 3; i++)
        {
            var q = Shapes.Make(PrimitiveType.Quad, muzzleFlash.transform, new Vector3(0, 0, 0.04f), new Vector3(0.09f, 0.09f, 1f), flashMat, false, new Vector3(0, 0, i * 60f));
            q.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        muzzleFlash.SetActive(false);
    }

    void Update()
    {
        var gm = GameManager.I;
        float dt = Time.deltaTime;
        bool building = gm.Build.Active;
        bool hideView = building || gm.LocalDead;
        viewRoot.gameObject.SetActive(!hideView);
        if (rig != null && hideView && rig.gameObject.activeSelf) rig.gameObject.SetActive(false);
        var w = Current;

        if (!GameManager.InputActive || building || w == null)
        {
            IsAiming = false;
            motor.TargetFov = 75f;
            return;
        }

        int slot = Controls.WeaponSlotPressed();
        if (slot >= 0 && slot < Slots.Count && slot != CurrentIndex)
        {
            CurrentIndex = slot;
            Equip();
            w = Current;
        }
        float sc = Controls.Scroll;
        if (Mathf.Abs(sc) > 0.1f && Time.time >= nextScroll && Slots.Count > 1)
        {
            nextScroll = Time.time + 0.12f;
            CurrentIndex = (CurrentIndex + (sc > 0 ? -1 : 1) + Slots.Count) % Slots.Count;
            Equip();
            w = Current;
        }

        IsAiming = Controls.AimHeld && !IsReloading && !motor.IsSprinting && Time.time >= meleeEnd;
        aimBlend = Mathf.MoveTowards(aimBlend, IsAiming ? 1f : 0f, dt * 7f);
        motor.TargetFov = Mathf.Lerp(75f, w.def.zoomFov*(Operation.Custom && Operation.Attachment==1?0.75f:1), aimBlend);

        if (IsReloading && Time.time >= reloadEnd) FinishReload();
        if (Controls.Pressed(Controls.Reload)) StartReload();
        if (Controls.Pressed(Controls.Melee) && Time.time >= meleeEnd) DoMelee();

        bool ready = (BombRound.Active == null || (!BombRound.Active.Frozen && !BombRound.FireDefuse)) && Time.time >= nextFire && Time.time >= switchEnd && Time.time >= meleeEnd && !IsReloading;
        bool trigger = w.def.mode == FireMode.Auto ? Controls.FireHeld : Controls.FirePressed;
        if (trigger && ready)
        {
            if (w.mag > 0) Fire();
            else if (w.reserve > 0) StartReload();
            else if (Controls.FirePressed) Sfx.Play2D(Sound.Empty, 0.6f);
        }
        if (w.mag == 0 && w.reserve > 0 && !IsReloading && Time.time >= nextFire) StartReload();

        float target = IsAiming ? w.def.aimSpread : w.def.spread * 0.7f;
        bool scoped = ScopeActive;
        if (!motor.Grounded) target = Mathf.Max(target, 1f) * 2.5f;
        else if (motor.Moving) target = scoped ? target + 0.5f : target * 1.4f;
        // Optika ichida tarqalish darhol kamayadi — aks holda nishonga olgan zahoti otilgan o'q chetga ketardi
        Spread = scoped ? target : Mathf.Lerp(Spread, target, dt * 12f);
        bloom = Mathf.MoveTowards(bloom, 0f, dt * 6f);

        UpdateViewModel(dt);
    }

    void Fire()
    {
        var gm = GameManager.I;
        var w = Current;
        w.mag--;
        nextFire = Time.time + 1f / (w.FireRate * gm.Perks.FireRateMult);
        float dmg = w.Damage * gm.Perks.DamageMult * gm.Hero.DamageMult;
        Color tracerColor = w.level > 0 ? ViewModelBuilder.UpgradeColor(w.level) : new Color(1f, 0.85f, 0.5f);

        for (int p = 0; p < w.def.pellets; p++)
        {
            Vector3 dir = SpreadDir(Spread + bloom);
            Vector3 end = cam.position + dir * w.def.range;
            if (NetGame.I.Versus)
            {
                if (p == 0) NetGame.I.RequestShot(dir);
                FX.Tracer(muzzle.position, end, tracerColor);
                continue;
            }
            var hits = Physics.RaycastAll(cam.position, dir, w.def.range, Layers.ShootMask, QueryTriggerInteraction.Ignore);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            int pierced = 0;
            Zombie last = null;
            foreach (var hit in hits)
            {
                if (Operation.Range && hit.collider.TryGetComponent<RangePlate>(out var plate)) {plate.Hit();end=hit.point;break;}
                if (OfflineMatch.Current != null && hit.collider.TryGetComponent<ArenaSoldier>(out var soldier))
                {
                    bool head = hit.point.y > soldier.transform.position.y + HeadLine;
                    soldier.Hit(dmg * (head ? w.def.headMult : 1f), null, head);
                    end = hit.point;
                    break;
                }
                var hb = hit.collider.GetComponent<ZombieHitbox>();
                if (hb == null)
                {
                    FX.Impact(hit.point, hit.normal);
                    end = hit.point;
                    break;
                }
                if (hb.Owner == last || hb.Owner.Dead) continue;
                last = hb.Owner;
                float falloff = Mathf.Pow(0.7f, pierced);
                hb.Owner.ApplyDamage(dmg * falloff * (hb.IsHead ? w.def.headMult : 1f), hit.point, dir, DamageSource.Bullet, hb.IsHead);
                end = hit.point;
                if (++pierced >= w.def.penetration) break;
            }
            if (p < 3) FX.Tracer(muzzle.position, end, tracerColor);
            if (p == 0) NetGame.I?.SendShotFx(muzzle.position, end, System.Array.IndexOf(WeaponDB.All, w.def));
        }

        bloom = Mathf.Min(bloom + w.def.recoil * 0.35f, 6f);
        motor.AddRecoil(w.def.recoil * (Operation.Custom && Operation.Attachment==2?0.7f:1) * (IsAiming ? 0.6f : 1f), Random.Range(-0.5f, 0.5f) * w.def.recoil * 0.5f);
        kick = 1f;
        muzzleTimer = 0.05f;
        if (muzzleFlash != null) muzzleFlash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));
        Sfx.Play2D(w.def.sound, 0.85f, Random.Range(0.94f, 1.06f));
        if (rig != null)
        {
            rig.Fire(IsAiming, w.mag == 0);
            if (flashFx != null) flashFx.Play(true);
        }
    }

    Vector3 SpreadDir(float deg)
    {
        Vector2 r = Random.insideUnitCircle * deg;
        return Quaternion.AngleAxis(r.x, cam.up) * Quaternion.AngleAxis(r.y, cam.right) * cam.forward;
    }

    void StartReload()
    {
        var w = Current;
        if (IsReloading || w.mag >= w.MagSize || w.reserve <= 0) return;
        if (NetGame.I.Versus) NetGame.I.RequestReload();
        IsReloading = true;
        reloadStart = Time.time;
        reloadEnd = Time.time + w.def.reloadTime * GameManager.I.Perks.ReloadMult;
        if (rig != null) rig.Reload(w.mag == 0, reloadEnd - reloadStart);
        else Sfx.Play2D(Sound.Reload, 0.8f);
    }

    void FinishReload()
    {
        var w = Current;
        int take = Mathf.Min(w.MagSize - w.mag, w.reserve);
        w.mag += take;
        w.reserve -= take;
        IsReloading = false;
        if (rig != null) rig.StopReload();
    }

    public void DebugMelee() => DoMelee();

    void DoMelee()
    {
        if (IsReloading && rig != null) rig.StopReload();
        IsReloading = false;
        meleeEnd = Time.time + 0.5f;
        Sfx.Play2D(Sound.Melee, 0.6f);
        if (OfflineMatch.Current != null)
        {
            if (Physics.Raycast(cam.position, cam.forward, out var hit, 2.4f, Layers.ShootMask) &&
                hit.collider.TryGetComponent<ArenaSoldier>(out var soldier)) soldier.Hit(150f, null);
            return;
        }
        if (NetGame.I.Versus) { NetGame.I.RequestShot(cam.forward,true); return; }
        Zombie best = null;
        float bestD = float.MaxValue;
        Vector3 bestPoint = Vector3.zero;
        foreach (var col in Physics.OverlapSphere(cam.position + cam.forward * 1.3f, 1.15f, Layers.ZombieMask, QueryTriggerInteraction.Ignore))
        {
            var hb = col.GetComponent<ZombieHitbox>();
            if (hb == null || hb.Owner.Dead) continue;
            float d = (col.transform.position - cam.position).sqrMagnitude;
            if (d < bestD)
            {
                bestD = d;
                best = hb.Owner;
                bestPoint = col.ClosestPoint(cam.position);
            }
        }
        if (best == null) return;
        best.ApplyDamage(150f * GameManager.I.Hero.DamageMult, bestPoint, cam.forward, DamageSource.Melee, false);
        if (!best.Dead) best.Knockback(Shapes.Flat(cam.forward) * 0.8f);
    }

    void UpdateViewModel(float dt)
    {
        if (model == null) return;
        if (rig != null) { UpdateRig(dt); return; }
        kick = Mathf.MoveTowards(kick, 0f, dt * 10f);
        bobPhase += dt * motor.HorizontalSpeed * 1.5f;
        Vector3 bob = new Vector3(Mathf.Sin(bobPhase) * 0.005f, Mathf.Abs(Mathf.Cos(bobPhase)) * 0.005f, 0f) * (1f - aimBlend * 0.9f);
        Vector3 pos = Vector3.Lerp(HipPos, AimPos, aimBlend) + bob + new Vector3(0f, 0f, -0.035f * kick);
        
        // Qurol stvoli to'ppa-to'g'ri (parallel) nishonga qaratilgan, otganda tekis orqaga qaytadi
        Quaternion rot = Quaternion.Euler(-3.2f * kick, 0f, 0f);

        if (IsReloading)
        {
            float k = Mathf.Sin(ReloadProgress * Mathf.PI);
            pos += new Vector3(0f, -0.06f, -0.02f) * k;
            rot *= Quaternion.Euler(14f * k, 0f, 8f * k);
        }
        pos += Vector3.down * 0.25f * Mathf.Clamp01((switchEnd - Time.time) / 0.35f);
        if (motor.IsSprinting)
        {
            pos += new Vector3(0.015f, -0.035f, -0.02f);
            rot *= Quaternion.Euler(6f, -14f, 0f);
        }
        // Pichoq zarbasi: qurol yashiriladi, pichoq o'ngdan chapga kesadi
        float melee = Mathf.Clamp01((meleeEnd - Time.time) / 0.5f);
        bool meleeActive = melee > 0f;
        knifeRoot.gameObject.SetActive(meleeActive);
        if (meleeActive)
        {
            float k = 1f - melee;
            Vector3 a = new Vector3(0.3f, -0.2f, 0.28f), b = new Vector3(0.04f, -0.1f, 0.5f), c = new Vector3(-0.2f, -0.22f, 0.32f);
            knifeRoot.localPosition = k < 0.5f ? Vector3.Lerp(a, b, k * 2f) : Vector3.Lerp(b, c, (k - 0.5f) * 2f);
            knifeRoot.localRotation = Quaternion.Euler(15f - 10f * k, -35f + 80f * k, -60f + 110f * k);
            pos += Vector3.down * 0.35f;
        }

        viewRoot.localPosition = Vector3.Lerp(viewRoot.localPosition, pos, dt * 18f);
        viewRoot.localRotation = Quaternion.Slerp(viewRoot.localRotation, rot, dt * 18f);
        model.SetActive(!ScopeActive && !meleeActive);

        muzzleTimer -= dt;
        bool flash = muzzleTimer > 0f;
        muzzleLight.intensity = flash ? 8f : 0f;
        if (muzzleFlash != null) muzzleFlash.SetActive(flash && !ScopeActive);
    }

    // Low-poly qo'llar: animator parametrlari, pichoq zarbasi, snayper durbini
    void UpdateRig(float dt)
    {
        float melee = Mathf.Clamp01((meleeEnd - Time.time) / 0.5f);
        bool meleeActive = melee > 0f;
        knifeRoot.gameObject.SetActive(meleeActive);
        if (meleeActive)
        {
            float k = 1f - melee;
            Vector3 a = new Vector3(0.3f, -0.2f, 0.28f), b = new Vector3(0.04f, -0.1f, 0.5f), c = new Vector3(-0.2f, -0.22f, 0.32f);
            knifeRoot.localPosition = k < 0.5f ? Vector3.Lerp(a, b, k * 2f) : Vector3.Lerp(b, c, (k - 0.5f) * 2f);
            knifeRoot.localRotation = Quaternion.Euler(15f - 10f * k, -35f + 80f * k, -60f + 110f * k);
        }
        float movement = Mathf.Clamp01(motor.HorizontalSpeed / Mathf.Max(0.1f, motor.walkSpeed));
        rig.Tick(movement, IsAiming, motor.IsSprinting, meleeActive, dt);
        rig.gameObject.SetActive(!ScopeActive && viewRoot.gameObject.activeSelf);
        muzzleTimer -= dt;
        muzzleLight.intensity = muzzleTimer > 0f ? 8f : 0f;
    }

    public void ShowRig(bool on)
    {
        if (rig != null) rig.gameObject.SetActive(on);
    }
}
