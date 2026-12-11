using UnityEngine;

// Birinchi shaxs qo'llari (Infima Low Poly Shooter Pack qo'llari va animatsiyalari).
// Prefab editorda yig'iladi (LowPolyBuild.BuildFPRig): Infima'ning o'z boshqaruv kodi olib tashlangan,
// faqat Animator, IK (CharacterKinematics) va qurollar qolgan. Bu komponent ularni o'yin qurol tizimiga ulaydi.
public class FPRig : MonoBehaviour
{
    [System.Serializable]
    public class Gun
    {
        public string kind;                       // "rifle" yoki "pistol"
        public GameObject root;                   // Infima qurol obyekti (P_LPSP_WEP_*)
        public Animator animator;                 // qurolning o'z animatori (zatvor, magazin)
        public RuntimeAnimatorController arms;    // qo'llar uchun override controller
        public Transform muzzle;
        public Renderer[] bodyRenderers;          // asl Infima korpusi (boshqa model qo'yilganda yashiriladi)
        public AudioClip holster, unholster, reload, reloadEmpty, fireEmpty;
    }

    public Animator arms;
    public InfimaGames.LowPolyShooterPack.CharacterKinematics kinematics;
    public Transform cameraSocket;                // Infima'da kamera turgan joy (bosh suyagi ichida)
    public Transform gunSocket;                   // ik_hand_gun — qurol shu yerga biriktiriladi
    public Gun[] guns;

    public Gun Current { get; private set; }

    // Qo'llar materiali (kamuflyaj) — pichoq qo'li ham shu uslubda bo'lsin
    public Material ArmMaterial
    {
        get
        {
            foreach (var r in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.name.StartsWith("SK_FP_CH") && r.sharedMaterial != null) return r.sharedMaterial;
            return null;
        }
    }
    public Transform Muzzle => skin != null && skinMuzzle != null ? skinMuzzle : Current?.muzzle;

    static readonly int HashMovement = Animator.StringToHash("Movement");
    static readonly int HashAiming = Animator.StringToHash("Aiming");
    static readonly int HashAim = Animator.StringToHash("Aim");
    static readonly int HashRunning = Animator.StringToHash("Running");
    static readonly int HashHolstered = Animator.StringToHash("Holstered");
    int layerOverlay, layerActions, layerHolster;
    Transform cam;
    AudioSource audio;
    GameObject skin;
    Transform skinMuzzle;
    float hide;                                   // 0..1: qurol pastga tushirilgan (pichoq/qurilish)

    public void Init(Transform camera)
    {
        cam = camera;
        layerOverlay = arms.GetLayerIndex("Layer Overlay");
        layerActions = arms.GetLayerIndex("Layer Actions");
        layerHolster = arms.GetLayerIndex("Layer Holster");
        arms.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        audio = gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        // Infima animator holatlari ovoz chaqiradi (qayta o'qlash, qurol olish) — o'yin ovoziga yo'naltiramiz
        InfimaGames.LowPolyShooterPack.PlaySoundCharacterBehaviour.Hook = (type, delay) =>
        {
            if (this == null || Current == null) return;
            AudioClip c = type switch { 0 => Current.holster, 1 => Current.unholster, 2 => Current.reload, 3 => Current.reloadEmpty, 5 => Current.fireEmpty, _ => null };
            if (c == null) return;
            audio.clip = c;
            audio.volume = 0.8f;
            audio.PlayDelayed(delay);
        };
        InfimaGames.LowPolyShooterPack.PlaySoundBehaviour.Hook = clip =>
        {
            if (this != null && clip != null) audio.PlayOneShot(clip, 0.6f);
        };
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
        }
    }

    [System.Serializable]
    public class Skin
    {
        public string id;                         // WeaponDef.id
        public string kind = "rifle";             // qaysi Infima qo'l animatsiyasi
        public GameObject prefab;                 // null = asl Infima qurol
        public Vector3 euler;                     // modelni stvoli +Z ga qaraydigan qilib burish
        public float length = 0.7f;               // umumiy uzunlik (m)
        public Vector3 offset;                    // qo'shimcha surish (host lokal)
        public float grip = 0.3f;                 // dasta joyi: orqadan uzunlikning qancha qismida (0..1)
        public Color tint = Color.white;
    }
    public Skin[] skins;

    public Skin SkinFor(string id)
    {
        if (skins != null) foreach (var s in skins) if (s.id == id) return s;
        return null;
    }

    // Qurolni tanlash: Infima qo'l animatsiyasi (avtomat/pistolet) + kerak bo'lsa boshqa low-poly korpus
    public void Equip(string id, bool pistolFallback)
    {
        var sk = SkinFor(id);
        string kind = sk != null ? sk.kind : pistolFallback ? "pistol" : "rifle";
        Current = null;
        foreach (var g in guns)
        {
            bool on = g.kind == kind;
            g.root.SetActive(on);
            if (on) Current = g;
        }
        if (Current == null) return;
        arms.speed = 1f;
        hide = 0f;
        arms.SetBool(HashHolstered, false);
        arms.SetBool(HashAim, false);
        arms.SetFloat(HashAiming, 0f);
        arms.runtimeAnimatorController = Current.arms;
        arms.Rebind();
        if (Current.animator != null) Current.animator.Rebind();
        if (skin != null) { skin.SetActive(false); Kill(skin); }
        skin = null;
        skinMuzzle = null;
        bool custom = sk != null && sk.prefab != null;
        foreach (var r in Current.bodyRenderers) r.enabled = true;
        Bounds body = Local(Current.bodyRenderers, Current.root.transform);
        foreach (var r in Current.bodyRenderers) r.enabled = !custom;
        if (custom) skin = BuildSkin(sk, body);
        Tint(sk != null ? sk.tint : Color.white);
        arms.Play("Unholster", layerHolster, 0f);
    }

    const float RearGap = 0.28f;  // qo'ndoq Infima qurolining orqa uchidan shuncha oldinda tugaydi (kamerani to'smasin)

    GameObject BuildSkin(Skin sk, Bounds body)
    {
        var host = Current.root.transform;
        var holder = new GameObject("Skin").transform;
        holder.SetParent(host, false);
        var inst = Instantiate(sk.prefab, holder);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.Euler(sk.euler);
        foreach (var c in inst.GetComponentsInChildren<Collider>()) Kill(c);
        foreach (var a in inst.GetComponentsInChildren<Animator>()) Kill(a);
        foreach (var a in inst.GetComponentsInChildren<Animation>()) Kill(a);
        var rends = inst.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return holder.gameObject;
        Bounds b = Local(rends, holder);
        float s = b.size.z > 0.0001f ? sk.length / b.size.z : 1f;
        holder.localScale = Vector3.one * s;
        b = Local(rends, host);
        // Dasta qo'l turgan joyga (host boshi), korpus tepasi Infima qurol tepasiga to'g'ri keladi
        float gripZ = b.min.z + b.size.z * sk.grip;
        // Infima korpusi optika bilan baland: avtomat korpusini biroz pastroq qo'yamiz (aks holda ko'zni to'sadi)
        float drop = sk.kind == "rifle" ? 0.05f : 0f;
        holder.localPosition += new Vector3(-b.center.x, body.max.y - drop - b.max.y, -gripZ) + sk.offset;
        b = Local(rends, host);
        // Qo'ndoq kameraga kirib ketmasin: orqa qismi Infima qurolidan ko'p chiqsa, dasta atrofida kichraytiramiz
        if (sk.kind == "rifle" && b.min.z < body.min.z + RearGap && b.min.z < 0f)
        {
            float f = Mathf.Clamp((body.min.z + RearGap) / b.min.z, 0.8f, 1f);
            holder.localScale *= f;
            holder.localPosition *= f;
            b = Local(rends, host);
            // hali ham orqaga chiqsa — korpusni oldinga suramiz (qo'l dastaning orqaroq qismini ushlaydi)
            float back = (body.min.z + RearGap) - b.min.z;
            if (back > 0f) { holder.localPosition += Vector3.forward * back; b = Local(rends, host); }
        }
        skinMuzzle = new GameObject("SkinMuzzle").transform;
        skinMuzzle.SetParent(host, false);
        skinMuzzle.localPosition = new Vector3(b.center.x, b.max.y - Mathf.Min(0.04f, b.size.y * 0.2f), b.max.z);
        skinMuzzle.rotation = Current.muzzle.rotation;
        foreach (var r in rends)
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return holder.gameObject;
    }

    static Bounds Local(Renderer[] rends, Transform space)
    {
        bool first = true;
        Bounds b = default;
        foreach (var r in rends)
        {
            Bounds wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = wb.center + Vector3.Scale(wb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = space.InverseTransformPoint(c);
                if (first) { b = new Bounds(p, Vector3.zero); first = false; } else b.Encapsulate(p);
            }
        }
        return b;
    }

    void Tint(Color tint)
    {
        if (Current == null) return;
        var mpb = new MaterialPropertyBlock();
        foreach (var r in Current.bodyRenderers)
        {
            r.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", Color.Lerp(Color.white, tint, 0.55f));
            r.SetPropertyBlock(mpb);
        }
    }

    public void Fire(bool aiming, bool last)
    {
        if (Current == null) return;
        arms.CrossFade(last ? "Fire Empty" : "Fire", 0.05f, layerOverlay, 0f);
        Current.animator.Play(last ? "Fire Empty" : "Fire", 0, 0f);
    }

    public void Reload(bool empty, float duration)
    {
        if (Current == null) return;
        string state = empty ? "Reload Empty" : "Reload";
        arms.Play(state, layerActions, 0f);
        Current.animator.Play(state, 0, 0f);
        // Animatsiyani o'yindagi qayta o'qlash vaqtiga moslaymiz
        float len = 0f;
        foreach (var c in Current.arms.animationClips)
            if (c.name.EndsWith(empty ? "Reload_Empty" : "Reload")) { len = c.length; break; }
        if (len > 0f && duration > 0.1f) arms.speed = Mathf.Clamp(len / duration, 0.6f, 2.2f);
    }

    public void StopReload()
    {
        arms.speed = 1f;
        if (Current == null) return;
        arms.Play("Default", layerActions, 0f);
    }

    public void Inspect()
    {
        if (Current != null) arms.CrossFade("Inspect", 0f, layerActions, 0f);
    }

    // Har kadr: harakat parametrlari va qo'llarni kameraga joylash
    public void Tick(float movement, bool aiming, bool running, bool lowered, float dt)
    {
        if (Current == null) return;
        arms.SetFloat(HashMovement, movement, 0.12f, dt);
        arms.SetFloat(HashAiming, aiming ? 1f : 0f, 0.1f, dt);
        arms.SetBool(HashAim, aiming);
        arms.SetBool(HashRunning, running);
        arms.SetBool(HashHolstered, false);
        hide = Mathf.MoveTowards(hide, lowered ? 1f : 0f, dt * 6f);
        if (arms.speed != 1f && !arms.GetCurrentAnimatorStateInfo(layerActions).IsName("Reload") &&
            !arms.GetCurrentAnimatorStateInfo(layerActions).IsName("Reload Empty")) arms.speed = 1f;
    }

    static void Kill(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

    void LateUpdate() => Place();

    public void Place()
    {
        if (cam == null) return;
        // Infima'da kamera bosh suyagiga ulangan: o'yin kamerasi turgan joyga bosh suyagini "olib kelamiz"
        Quaternion rel = Quaternion.Inverse(transform.rotation) * cameraSocket.rotation;
        transform.rotation = cam.rotation * Quaternion.Inverse(rel);
        transform.position += cam.position - cameraSocket.position + cam.rotation * (Vector3.down * 0.45f * hide);
        if (kinematics != null && Current != null) kinematics.Compute();
    }
}
