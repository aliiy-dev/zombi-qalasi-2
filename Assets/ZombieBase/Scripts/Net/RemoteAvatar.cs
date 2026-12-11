using UnityEngine;

// Boshqa o'yinchining ko'rinishi (tarmoq orqali). Xostda u zombilar uchun nishon ham bo'ladi (IDamageable).
public class RemoteAvatar : MonoBehaviour, IDamageable
{
    public int PeerId { get; private set; }
    public string PlayerName { get; private set; }
    public float Hp { get; private set; } = 100f;
    public bool Dead { get; private set; }
    public bool IsAlive => !Dead && Hp > 0f;

    static readonly Color[] TeamColors =
    {
        new Color(0.2f, 0.45f, 0.9f), new Color(0.85f, 0.25f, 0.2f), new Color(0.2f, 0.75f, 0.3f), new Color(0.9f, 0.7f, 0.15f)
    };
    public Color TeamColor => TeamColors[PeerId % TeamColors.Length];

    Vector3 targetPos;
    public bool Snap;   // offline bot: ko'rinish to'qnashuv tanasidan orqada qolmasin (aks holda o'q tegmaydi)
    float targetYaw, pitch, speed, phase;
    int weapon = -1;
    bool crouch;
    Transform body, torso, thighL, thighR, shinL, shinR, gunHolder;
    GameObject gun;
    public GameObject Gun => gun;
    Vector3 lastPos;
    bool firstState = true;

    // Low-poly qahramon (Resources/LP/Characters_*.prefab, LowPolyBuild.BuildCharacters)
    static readonly string[] LpCharacters = { "Characters_Matt", "Characters_Sam", "Characters_Shaun", "Characters_Lis" };
    // Quaternius *_Gun animatsiyalarida qurolni ".L" nomli qo'l ko'taradi (Middle1.L — kaft)
    static readonly string[] HandBones = { "Middle1.L", "Middle1.R", "Fist.R", "Hand.R", "Wrist.R", "LowerArm.R", "Hand_R", "RightHand" };
    const float LpHeight = 1.8f;
    Animator lpAnim;
    Transform lpHand;
    Quaternion gunFix = Quaternion.identity;
    float gunForward;
    Vector3 gunCenter;
    string lpState;

    public static bool NoTeams;   // Deathmatch: jamoa belgisi yo'q, har kim har xil ko'rinishda
    static int ffaCounter;
    readonly System.Collections.Generic.List<Transform> fingers = new System.Collections.Generic.List<Transform>();

    public static RemoteAvatar Create(int peerId, string name)
    {
        var go = new GameObject("Player " + name);
        go.layer = Layers.Player;
        var a = go.AddComponent<RemoteAvatar>();
        a.PeerId = peerId;
        a.PlayerName = name;
        if (!a.BuildLowPoly()) a.Build();
        return a;
    }

    bool BuildLowPoly()
    {
        int charIdx = NoTeams ? ffaCounter++ % LpCharacters.Length
            : (PeerId & 1) == 0 ? (Random.value < 0.5f ? 0 : 1) : (Random.value < 0.5f ? 2 : 3);
        var prefab = Resources.Load<GameObject>("LP/" + LpCharacters[charIdx]);
        if (prefab == null) return false;
        var model = Instantiate(prefab, transform);
        model.name = "Body";
        model.transform.localPosition = Vector3.zero;
        model.transform.localRotation = Quaternion.identity;
        lpAnim = model.GetComponent<Animator>();
        if (lpAnim == null || lpAnim.runtimeAnimatorController == null)
        {
            lpAnim = null;
            model.SetActive(false);   // Destroy kadr oxirida — primitiv tana bilan birga ko'rinmasin
            Destroy(model);
            return false;
        }
        lpAnim.applyRootMotion = false;
        lpAnim.keepAnimatorStateOnDisable = true;

        // Bo'yini 1.8 m ga keltiramiz (model o'lchami noma'lum bo'lishi mumkin)
        var rs = model.GetComponentsInChildren<Renderer>();
        if (rs.Length > 0)
        {
            // SkinnedMeshRenderer.bounds shishgan bo'ladi — haqiqiy bo'yni vertekslardan o'lchaymiz
            float h = MeshHeight(model);
            if (h > 0.1f) model.transform.localScale *= LpHeight / h;
            foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

        foreach (var bone in HandBones)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>())
                if (t.name == bone) { lpHand = t; break; }
            if (lpHand != null) break;
        }
        body = model.transform;
        if (!NoTeams) AttachTeamGear(model.transform, (PeerId & 1) == 0);
        // Chibi qo'llar juda katta — barmoqlar kichraytiriladi (LateUpdate'da, animatsiyadan keyin)
        foreach (var t in model.GetComponentsInChildren<Transform>())
            if (t.name.StartsWith("Thumb1") || t.name.StartsWith("Index1") || t.name.StartsWith("Middle1") || t.name.StartsWith("Pinky1")) fingers.Add(t);
        Play("Idle");
        return true;
    }

    // Jamoa belgisi: butun qahramon yengil KO'K / QIZIL tusga bo'yaladi (uzoqdan ham ajralib turadi).
    // Avval suyaklarga kub yopishtirilardi — suyak masshtabi tufayli boshda/orqada katta bloklar chiqardi.
    static void AttachTeamGear(Transform root, bool blueTeam)
    {
        Color tint = blueTeam ? new Color(0.55f, 0.72f, 1f) : new Color(1f, 0.58f, 0.52f);
        var mpb = new MaterialPropertyBlock();
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            r.GetPropertyBlock(mpb);
            mpb.SetColor("baseColorFactor", tint);   // glTFast shaderi
            mpb.SetColor("_BaseColor", tint);        // URP Lit
            r.SetPropertyBlock(mpb);
        }
    }

    static float MeshHeight(GameObject model)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        var baked = new Mesh();
        foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            smr.BakeMesh(baked, true);
            foreach (var v in baked.vertices)
            {
                float y = smr.transform.TransformPoint(v).y;
                if (y < lo) lo = y;
                if (y > hi) hi = y;
            }
        }
        if (Application.isPlaying) Destroy(baked); else DestroyImmediate(baked);
        return hi > lo ? hi - lo : 0f;
    }

    // SetActive(false→true) dan keyin (NetGame.Session "away") animatsiya qayta tanlanadi
    void OnEnable() => lpState = null;

    // Test uchun: animatsiya holati va oyoq suyagi
    public string AnimDebug
    {
        get
        {
            if (lpAnim == null) return "animator yo'q";
            var info = lpAnim.GetCurrentAnimatorClipInfo(0);
            string clip = info.Length > 0 ? info[0].clip.name : "-";
            Transform foot = null;
            foreach (var t in GetComponentsInChildren<Transform>()) if (t.name.ToLower().Contains("foot") || t.name.ToLower().Contains("leg")) { foot = t; break; }
            string g = gun == null ? "qurol=YO'Q" : $"qurol={gun.name} faol={gun.activeInHierarchy} qo'ldan={(lpHand != null ? Vector3.Distance(gun.transform.position, lpHand.position).ToString("0.00") : "qo'l?")} o'lcham={gun.transform.lossyScale.x:0.000} rend={gun.GetComponentsInChildren<Renderer>().Length}";
            return $"holat={lpState} tezlik={speed:0.0} klip={clip} {g} weapon={weapon}";
        }
    }

    void Play(string state)
    {
        if (lpAnim == null || lpState == state) return;
        lpState = state;
        lpAnim.CrossFadeInFixedTime(state, 0.15f);
    }

    static string GunPrefab(WeaponClass cls) => cls switch
    {
        WeaponClass.Pistol => "LP/Gun_Pistol",
        WeaponClass.SMG => "LP/Gun_SMG",
        WeaponClass.Shotgun => "LP/Gun_Shotgun",
        _ => "LP/Gun_Rifle",
    };

    // Chibi qahramonning qo'li katta — qurol 1.4 marta yirikroq bo'lmasa ko'rinmay qoladi
    static float GunLength(WeaponClass cls) => 1.4f * cls switch
    {
        WeaponClass.Pistol => 0.36f,   // kichikroq bo'lsa katta qo'l ichida yo'qolib qoladi
        WeaponClass.SMG => 0.5f,
        WeaponClass.Shotgun => 0.95f,
        WeaponClass.Sniper => 1.05f,
        WeaponClass.LMG => 0.95f,
        _ => 0.85f,
    };

    // Low-poly qurol: eng uzun o'qi oldinga (+Z) buriladi, uzunligi qurol sinfiga mos
    GameObject BuildLowPolyGun(WeaponDef def)
    {
        var prefab = Resources.Load<GameObject>(GunPrefab(def.cls)) ?? Resources.Load<GameObject>("LP/Gun_Rifle");
        if (prefab == null) return null;
        var g = Instantiate(prefab);
        g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) { Destroy(g); return null; }
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var s = b.size;
        gunFix = s.x >= s.y && s.x >= s.z ? Quaternion.Euler(0f, -90f, 0f)
               : s.y >= s.x && s.y >= s.z ? Quaternion.Euler(90f, 0f, 0f)
               : Quaternion.identity;
        float len = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
        if (len > 0.001f) g.transform.localScale *= GunLength(def.cls) / len;
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        gunCenter = b.center;   // pivot markazda bo'lmasa ham qurol qo'lga to'g'ri tushsin
        gunForward = GunLength(def.cls) * (def.cls == WeaponClass.Pistol ? 0.45f : 0.3f);
        foreach (var r in rs) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        g.transform.SetParent(transform, true);
        return g;
    }

    void Build()
    {
        var pants = GameAssets.Lit(new Color(0.2f, 0.21f, 0.17f), 0f, 0.1f);
        var boots = GameAssets.Lit(new Color(0.06f, 0.05f, 0.05f), 0f, 0.35f);
        var vest = GameAssets.Lit(TeamColor * 0.8f, 0f, 0.2f);
        var shirt = GameAssets.Lit(new Color(0.22f, 0.25f, 0.18f), 0f, 0.1f);
        var skin = GameAssets.Skin(new Color(0.78f, 0.6f, 0.48f));
        var helmet = GameAssets.Metal(new Color(0.18f, 0.2f, 0.15f));

        body = Shapes.Pivot(transform, Vector3.zero, "Body");
        thighL = Leg(body, -0.11f, pants, boots, out shinL);
        thighR = Leg(body, 0.11f, pants, boots, out shinR);
        Shapes.Make(PrimitiveType.Sphere, body, new Vector3(0f, 0.95f, 0f), new Vector3(0.4f, 0.22f, 0.24f), pants);

        torso = Shapes.Pivot(body, new Vector3(0f, 1.02f, 0f), "Torso");
        Shapes.Make(PrimitiveType.Capsule, torso, new Vector3(0f, 0.3f, 0f), new Vector3(0.42f, 0.32f, 0.26f), shirt);
        Shapes.Make(PrimitiveType.Cube, torso, new Vector3(0f, 0.32f, 0f), new Vector3(0.44f, 0.4f, 0.3f), vest);
        Shapes.Make(PrimitiveType.Sphere, torso, new Vector3(0f, 0.68f, 0.02f), Vector3.one * 0.24f, skin);
        Shapes.Make(PrimitiveType.Sphere, torso, new Vector3(0f, 0.74f, 0f), new Vector3(0.28f, 0.18f, 0.3f), helmet);
        Shapes.Limb(torso, new Vector3(-0.23f, 0.5f, 0f), new Vector3(-0.1f, 0.32f, 0.3f), 0.1f, shirt);
        Shapes.Limb(torso, new Vector3(-0.1f, 0.32f, 0.3f), new Vector3(0.02f, 0.4f, 0.5f), 0.08f, skin);
        Shapes.Limb(torso, new Vector3(0.23f, 0.5f, 0f), new Vector3(0.17f, 0.28f, 0.22f), 0.1f, shirt);
        Shapes.Limb(torso, new Vector3(0.17f, 0.28f, 0.22f), new Vector3(0.07f, 0.35f, 0.34f), 0.08f, skin);
        gunHolder = Shapes.Pivot(torso, new Vector3(0.05f, 0.4f, 0.35f), "Gun");
    }

    Transform Leg(Transform root, float x, Material pants, Material boots, out Transform shin)
    {
        var thigh = Shapes.Pivot(root, new Vector3(x, 0.92f, 0f), "Thigh");
        Shapes.Limb(thigh, Vector3.zero, new Vector3(0f, -0.45f, 0f), 0.16f, pants);
        shin = Shapes.Pivot(thigh, new Vector3(0f, -0.45f, 0f), "Shin");
        Shapes.Limb(shin, Vector3.zero, new Vector3(0f, -0.4f, 0f), 0.13f, pants);
        Shapes.Make(PrimitiveType.Cube, shin, new Vector3(0f, -0.42f, 0.05f), new Vector3(0.12f, 0.1f, 0.26f), boots);
        return thigh;
    }

    public void SetState(Vector3 pos, float yaw, float p, int weaponIndex, byte flags, float hp)
    {
        targetPos = pos;
        targetYaw = yaw;
        pitch = p;
        Hp = hp;
        Dead = (flags & 1) != 0;
        crouch = (flags & (4 | 16)) != 0;   // 16 — o'tirish/bomba bilan ishlash (Session va ArenaSoldier shuni yuboradi)
        if (firstState || (pos - transform.position).sqrMagnitude > 25f)
        {
            firstState = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            lastPos = pos;
            speed = 0f;
        }
        if (weaponIndex != weapon)
        {
            weapon = weaponIndex;
            if (gun != null) Destroy(gun);
            if (weaponIndex >= 0 && weaponIndex < WeaponDB.All.Length && lpAnim != null)
                gun = BuildLowPolyGun(WeaponDB.All[weaponIndex]);
            else if (weaponIndex >= 0 && weaponIndex < WeaponDB.All.Length)
            {
                gun = ViewModelBuilder.Build(WeaponDB.All[weaponIndex], 0, gunHolder, out _, false);
                foreach (var r in gun.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        transform.position = Snap ? targetPos : Vector3.Lerp(transform.position, targetPos, dt * 14f);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0f, targetYaw, 0f), dt * 14f);
        Vector3 v = (transform.position - lastPos) / Mathf.Max(dt, 0.0001f);
        v.y = 0f;
        lastPos = transform.position;
        speed = Mathf.Lerp(speed, v.magnitude, dt * 8f);

        if (lpAnim != null)
        {
            if (Dead)
            {
                if (body.gameObject.activeSelf) body.gameObject.SetActive(false);
                if (gun != null && gun.activeSelf) gun.SetActive(false);
                return;
            }
            if (!body.gameObject.activeSelf) body.gameObject.SetActive(true);
            bool armed = gun != null;
            if (crouch) Play("Duck");
            else if (speed > 4.6f) Play(armed ? "Run_Gun" : "Run");
            else if (speed > 0.4f) Play(armed ? "Walk_Gun" : "Walk");
            else Play(armed ? "Idle_Gun" : "Idle");
            return;
        }
        if (Dead)
        {
            if (body.gameObject.activeSelf) body.gameObject.SetActive(false);
            if (gun != null && gun.activeSelf) gun.SetActive(false);
            return;
        }
        if (!body.gameObject.activeSelf) body.gameObject.SetActive(true);

        // Yiqilgan bo'lsa — yerda yotadi
        body.localRotation = Quaternion.Slerp(body.localRotation, Dead ? Quaternion.Euler(-80f, 0f, 0f) : Quaternion.identity, dt * 5f);
        body.localPosition = Vector3.Lerp(body.localPosition, Dead ? new Vector3(0f, 0.25f, 0f) : Vector3.zero, dt * 5f);

        float amount = Mathf.Clamp01(speed / 4f);
        phase += dt * (3f + speed * 1.6f);
        float swing = Mathf.Sin(phase) * 35f * amount;
        thighL.localRotation = Quaternion.Euler(-swing, 0f, 0f);
        thighR.localRotation = Quaternion.Euler(swing, 0f, 0f);
        shinL.localRotation = Quaternion.Euler(Mathf.Max(0f, Mathf.Sin(phase + 1f)) * 45f * amount, 0f, 0f);
        shinR.localRotation = Quaternion.Euler(Mathf.Max(0f, -Mathf.Sin(phase + 1f)) * 45f * amount, 0f, 0f);
        torso.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -40f, 40f) * 0.6f, 0f, 0f);
    }

    // Qurol animatsiyadan keyin o'ng qo'lga yopishtiriladi, stvol qarash yo'nalishiga (pitch bilan)
    void LateUpdate()
    {
        foreach (var f in fingers) f.localScale = Vector3.one * 0.68f;
        if (lpAnim == null || gun == null) return;
        if (Dead) { gun.SetActive(false); return; }
        gun.SetActive(true);
        var look = Quaternion.Euler(Mathf.Clamp(pitch, -60f, 60f), transform.eulerAngles.y, 0f);
        Vector3 hand = lpHand != null ? lpHand.position : transform.position + transform.rotation * new Vector3(0.22f, 1.25f, 0.3f);
        var rot = look * gunFix;
        gun.transform.SetPositionAndRotation(hand + look * Vector3.forward * gunForward - rot * gunCenter, rot);
    }

    // Xostda: zombi bu o'yinchiga zarba bersa — zarar egasiga yuboriladi
    public void TakeDamage(float amount)
    {
        if (!IsAlive) return;
        NetGame.I?.SendDamage(PeerId, amount);
    }

    public Vector3 ClosestPoint(Vector3 from) => transform.position;
}
