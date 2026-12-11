using System.Collections.Generic;
using UnityEngine;

// Animatsiyali zombi modellari (Quaternius Zombie Apocalypse Kit, CC0). Editor quruvchi to'ldiradi.
public class ZombieModels : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        public ZombieKind kind;
        public GameObject prefab;
        public Material material;
        public Material[] materials;   // Bir nechta materialli modellar uchun (masalan Ch10 head + clothes)
        public float scale = 1f;       // modelni ~1.8 m bo'yga keltiradigan ko'paytma
        public Color tint = Color.white;
        public float headOffset = 0.17f; // bosh suyagidan ko'rinadigan bosh markazigacha (model birligida)
    }

    public static ZombieModels I { get; private set; }
    public List<Entry> entries = new List<Entry>();

    void Awake() => I = this;

    public static Entry Get(ZombieKind kind)
    {
        if (I == null) return null;
        foreach (var e in I.entries)
            if (e.kind == kind && e.prefab != null) return e;
        return null;
    }
}

// Animatsiyali modelni boshqarish: klip nomlarini topadi va silliq almashtiradi (Legacy Animation).
public class ZombieRig
{
    public Animation anim;
    public Transform head, chest;
    public Transform modelRoot;          // Model nusxasining ildizi (bosh offset/egilish uchun)
    string walk, run, idle, attack, death, hit, crawl;
    string current;

    // Protsessual hit-react, crawl va o'lim-yiqilish (alohida klip zaif/yo'q)
    float hitTimer;
    Vector3 baseLocalPos;
    public bool Crawling;                // o'rmalash holati
    float crawlBlend;                    // 0..1 silliq o'tish
    bool dead;
    float deadBlend;                     // 0..1 yiqilish darajasi
    float deathSign = 1f;                // oldinga (+) yoki orqaga (-) yiqilish

    public static ZombieRig Build(Transform root, ZombieModels.Entry e, ZombieKind kind)
    {
        var inst = Object.Instantiate(e.prefab, root);
        inst.name = "Model";
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one * e.scale;
        foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.Destroy(c);

        Color eyeGlow;
        switch (kind)
        {
            case ZombieKind.Spitter: eyeGlow = new Color(0.2f, 1f, 0.2f); break;
            case ZombieKind.Exploder: eyeGlow = new Color(1f, 0.65f, 0.1f); break;
            case ZombieKind.Runner: eyeGlow = new Color(1f, 0.3f, 0.05f); break;
            case ZombieKind.Boss: eyeGlow = new Color(1f, 0.05f, 0.5f); break;
            default: eyeGlow = new Color(1f, 0.1f, 0.1f); break;
        }

        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            bool isEye = r.name.ToLower().Contains("eye");
            if (isEye)
            {
                var eyeMat = GameAssets.Lit(eyeGlow, 4.5f);
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = eyeMat;
                r.sharedMaterials = mats;
            }
            else
            {
                if (e.materials != null && e.materials.Length > 0)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = i < e.materials.Length ? e.materials[i] : e.materials[0];
                    r.sharedMaterials = mats;
                }
                else if (e.material != null)
                {
                    var mats = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = e.material;
                    r.sharedMaterials = mats;
                }
                if (e.tint != Color.white)
                {
                    var mpb = new MaterialPropertyBlock();
                    mpb.SetColor("_BaseColor", e.tint);
                    r.SetPropertyBlock(mpb);
                }
            }
            // MUHIM: true bo'lishi shart — aks holda chegaralar noto'g'ri hisoblanib zombilar ko'rinmay qoladi
            if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;
        }

        var rig = new ZombieRig { anim = inst.GetComponentInChildren<Animation>(), modelRoot = inst.transform, baseLocalPos = inst.transform.localPosition };
        foreach (var t in inst.GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLower();
            if (rig.head == null && n == "head") rig.head = t;
            if (rig.chest == null && (n == "chest" || n.Contains("spine"))) rig.chest = t;
        }
        if (rig.head == null)
            foreach (var t in inst.GetComponentsInChildren<Transform>())
                if (t.name.ToLower().Contains("head")) { rig.head = t; break; }

        if (rig.anim != null)
        {
            rig.anim.cullingType = AnimationCullingType.AlwaysAnimate;
            foreach (AnimationState s in rig.anim)
            {
                string n = s.name;
                string tail = n.Contains("|") ? n.Substring(n.LastIndexOf('|') + 1) : n;
                s.wrapMode = tail == "Death" || tail == "HitReact" ? WrapMode.ClampForever : WrapMode.Loop;
                switch (tail)
                {
                    case "Walk": rig.walk = n; break;
                    case "Crawl": rig.crawl = n; break;
                    case "Run": if (rig.run == null) rig.run = n; break;
                    case "Run_Arms": if (kind == ZombieKind.Runner) rig.run = n; break;
                    case "Idle": rig.idle = n; break;
                    case "Death": rig.death = n; break;
                    case "HitReact": rig.hit = n; break;
                    case "Punch": rig.attack = n; break;
                    case "Idle_Attack": if (rig.attack == null) rig.attack = n; break;
                    case "Run_Attack": if (rig.attack == null) rig.attack = n; break;
                }
            }
            rig.walk ??= rig.run;
            rig.run ??= rig.walk;
            rig.idle ??= rig.walk;
            rig.attack ??= rig.idle;
            rig.Play(rig.idle, 0f);
        }
        return rig;
    }

    void Play(string clip, float fade, float speed = 1f)
    {
        if (anim == null || clip == null) return;
        var st = anim[clip];
        if (st != null) st.speed = speed;
        if (current == clip) return;
        current = clip;
        if (fade <= 0f) anim.Play(clip);
        else anim.CrossFade(clip, fade);
    }

    public void Tick(float speed, bool attacking, bool stunned, float scale)
    {
        // Klip tanlash
        if (!dead)
        {
            if (Crawling && crawl != null) Play(crawl, 0.2f, Mathf.Clamp(speed / (0.8f * scale), 0.6f, 1.6f));
            else if (Crawling) Play(walk, 0.2f, Mathf.Clamp(speed / (1.0f * scale), 0.5f, 1.4f));
            else if (stunned) Play(hit ?? idle, 0.1f);
            else if (attacking) Play(attack, 0.15f, 1.2f);
            else if (speed > 2.6f) Play(run, 0.2f, Mathf.Clamp(speed / (4.5f * scale), 0.7f, 1.6f));
            else if (speed > 0.15f) Play(walk, 0.2f, Mathf.Clamp(speed / (1.4f * scale), 0.6f, 2.2f));
            else Play(idle, 0.25f);
        }

        // Protsessual qatlam: o'lim-yiqilish / crawl egilishi / hit silkinishi (legacy animatsiya ustidan)
        if (modelRoot == null) return;
        float dt = Time.deltaTime;

        // O'lim: oyoq ildizidan ~88° yiqiladi (klip zaif bo'lsa ham ko'rinarli o'lim)
        if (dead)
        {
            deadBlend = Mathf.MoveTowards(deadBlend, 1f, dt / 0.55f);
            float e = deadBlend * deadBlend * (3f - 2f * deadBlend);
            modelRoot.localRotation = Quaternion.Euler(88f * deathSign * e, 0f, 0f);
            modelRoot.localPosition = baseLocalPos + Vector3.down * 0.12f * e;
            return;
        }

        // o'z "Crawl" klipi bo'lsa protsessual egilish kerak emas
        crawlBlend = Mathf.MoveTowards(crawlBlend, Crawling && crawl == null ? 1f : 0f, dt * 3.5f);

        // crawl: oldinga ~75° egiladi va yerga tushadi (walk klipi sekin ijro etilib sudralgandek ko'rinadi)
        Quaternion crawlRot = Quaternion.Euler(78f * crawlBlend, 0f, 0f);
        Vector3 crawlOff = Vector3.down * 0.55f * crawlBlend;

        // hit: qisqa orqaga/pastga chayqalish
        Vector3 hitOff = Vector3.zero;
        if (hitTimer > 0f)
        {
            hitTimer -= dt;
            float k = Mathf.Clamp01(hitTimer / 0.18f);
            hitOff = new Vector3(0f, -0.05f, -0.10f) * k;
        }

        modelRoot.localRotation = crawlRot;
        modelRoot.localPosition = baseLocalPos + crawlOff + hitOff;
    }

    // O'q tekkanda tashqi chaqiriladi — qisqa silkinish
    public void Hit()
    {
        hitTimer = 0.18f;
    }

    public void Die()
    {
        dead = true;
        Crawling = false;
        deathSign = Random.value < 0.5f ? 1f : -1f;   // oldinga yoki orqaga yiqiladi
        if (death != null) Play(death, 0.1f);
        else if (anim != null) anim.Stop();
    }
}
