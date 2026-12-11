using UnityEngine;
using UnityEngine.Rendering;

// Qurol modelini (va uni ushlab turgan qo'llarni) oddiy shakllardan yig'adi.
// Keyinchalik haqiqiy 3D model (FBX) bilan almashtirish oson — faqat shu faylni o'zgartirasiz.
public static class ViewModelBuilder
{
    public static Color UpgradeColor(int level)
    {
        switch (level)
        {
            case 1: return new Color(0.2f, 0.8f, 1f);
            case 2: return new Color(0.3f, 1f, 0.3f);
            case 3: return new Color(0.75f, 0.3f, 1f);
            case 4: return new Color(1f, 0.5f, 0.1f);
            default: return new Color(1f, 0.15f, 0.2f);
        }
    }

    public static GameObject Build(WeaponDef def, int level, Transform parent, out Transform muzzle, bool withArms, Material overrideMat = null)
    {
        var entry = WeaponModels.Get(def.id);
        if (entry != null) return BuildFromModel(entry, def, level, parent, out muzzle, withArms, overrideMat);

        var root = new GameObject(def.name + " model");
        root.transform.SetParent(parent, false);
        var t = root.transform;

        Material main = overrideMat != null ? overrideMat
            : level > 0 ? GameAssets.Metal(Color.Lerp(def.color, UpgradeColor(level), 0.12f))
            : GameAssets.Metal(def.color);
        Material dark = overrideMat != null ? overrideMat : GameAssets.Metal(new Color(0.07f, 0.07f, 0.08f));
        Material accent = overrideMat != null ? overrideMat
            : level > 0 ? GameAssets.Lit(UpgradeColor(level), 1.5f) : GameAssets.Metal(new Color(0.32f, 0.32f, 0.34f));

        Vector3 grip, fore;
        float barrelEnd;
        switch (def.cls)
        {
            case WeaponClass.Pistol:
                Box(t, new Vector3(0, 0, 0.02f), new Vector3(0.045f, 0.06f, 0.2f), main);
                Box(t, new Vector3(0, -0.065f, -0.05f), new Vector3(0.04f, 0.11f, 0.055f), dark, 15f);
                Box(t, new Vector3(0, -0.035f, 0.03f), new Vector3(0.012f, 0.02f, 0.06f), dark);
                Barrel(t, new Vector3(0, 0.005f, 0.135f), 0.03f, 0.012f, dark);
                Box(t, new Vector3(0.024f, 0.01f, 0.02f), new Vector3(0.004f, 0.015f, 0.15f), accent);
                grip = new Vector3(0, -0.08f, -0.05f); fore = new Vector3(-0.03f, -0.09f, -0.03f); barrelEnd = 0.15f;
                break;
            case WeaponClass.SMG:
                Box(t, Vector3.zero, new Vector3(0.055f, 0.08f, 0.3f), main);
                Box(t, new Vector3(0, -0.08f, -0.06f), new Vector3(0.04f, 0.1f, 0.05f), dark, 15f);
                Box(t, new Vector3(0, -0.1f, 0.05f), new Vector3(0.035f, 0.14f, 0.045f), dark);
                Barrel(t, new Vector3(0, 0.01f, 0.2f), 0.1f, 0.014f, dark);
                Box(t, new Vector3(0, 0, -0.2f), new Vector3(0.03f, 0.06f, 0.12f), dark);
                Box(t, new Vector3(0.029f, 0.01f, 0f), new Vector3(0.004f, 0.018f, 0.22f), accent);
                grip = new Vector3(0, -0.1f, -0.07f); fore = new Vector3(0, -0.06f, 0.1f); barrelEnd = 0.25f;
                break;
            case WeaponClass.Sniper:
                Box(t, Vector3.zero, new Vector3(0.06f, 0.08f, 0.55f), main);
                Barrel(t, new Vector3(0, 0.01f, 0.47f), 0.42f, 0.016f, dark);
                Barrel(t, new Vector3(0, 0.085f, 0.02f), 0.28f, 0.03f, dark);
                Box(t, new Vector3(0, 0.085f, 0.165f), new Vector3(0.05f, 0.05f, 0.005f), accent);
                Box(t, new Vector3(0, -0.02f, -0.36f), new Vector3(0.055f, 0.12f, 0.22f), main);
                Box(t, new Vector3(0, -0.08f, 0.02f), new Vector3(0.04f, 0.08f, 0.06f), dark);
                Box(t, new Vector3(0, -0.08f, -0.12f), new Vector3(0.04f, 0.1f, 0.05f), dark, 15f);
                Box(t, new Vector3(0.032f, 0.01f, 0f), new Vector3(0.004f, 0.018f, 0.4f), accent);
                grip = new Vector3(0, -0.11f, -0.13f); fore = new Vector3(0, -0.05f, 0.2f); barrelEnd = 0.68f;
                break;
            case WeaponClass.Shotgun:
                Box(t, new Vector3(0, 0, -0.02f), new Vector3(0.06f, 0.08f, 0.3f), main);
                Barrel(t, new Vector3(0, 0.02f, 0.3f), 0.45f, 0.018f, dark);
                Box(t, new Vector3(0, -0.035f, 0.3f), new Vector3(0.05f, 0.045f, 0.14f), dark);
                Box(t, new Vector3(0, -0.02f, -0.26f), new Vector3(0.05f, 0.1f, 0.22f), main);
                Box(t, new Vector3(0, -0.08f, -0.09f), new Vector3(0.04f, 0.1f, 0.05f), dark, 15f);
                Box(t, new Vector3(0.032f, 0.01f, 0f), new Vector3(0.004f, 0.018f, 0.22f), accent);
                grip = new Vector3(0, -0.1f, -0.1f); fore = new Vector3(0, -0.06f, 0.3f); barrelEnd = 0.53f;
                break;
            case WeaponClass.LMG:
                Box(t, Vector3.zero, new Vector3(0.09f, 0.11f, 0.45f), main);
                Box(t, new Vector3(0.02f, -0.11f, 0.04f), new Vector3(0.11f, 0.12f, 0.12f), dark);
                Barrel(t, new Vector3(0, 0.01f, 0.4f), 0.36f, 0.02f, dark);
                Box(t, new Vector3(0, 0.08f, 0.05f), new Vector3(0.02f, 0.03f, 0.15f), dark);
                Box(t, new Vector3(0, -0.01f, -0.3f), new Vector3(0.06f, 0.1f, 0.18f), main);
                Box(t, new Vector3(0, -0.09f, -0.12f), new Vector3(0.04f, 0.1f, 0.05f), dark, 15f);
                Box(t, new Vector3(0.047f, 0.02f, 0f), new Vector3(0.004f, 0.02f, 0.35f), accent);
                grip = new Vector3(0, -0.12f, -0.13f); fore = new Vector3(0, -0.07f, 0.22f); barrelEnd = 0.58f;
                break;
            default: // Rifle
                Box(t, Vector3.zero, new Vector3(0.06f, 0.085f, 0.42f), main);
                Barrel(t, new Vector3(0, 0.01f, 0.34f), 0.26f, 0.015f, dark);
                Box(t, new Vector3(0, -0.12f, 0.06f), new Vector3(0.045f, 0.17f, 0.07f), dark, def.id == "ak47" ? 18f : 8f);
                Box(t, new Vector3(0, -0.08f, -0.08f), new Vector3(0.04f, 0.1f, 0.05f), dark, 15f);
                Box(t, new Vector3(0, -0.01f, -0.31f), new Vector3(0.05f, 0.1f, 0.2f), main);
                Box(t, new Vector3(0, 0, 0.18f), new Vector3(0.068f, 0.072f, 0.15f), def.id == "ak47" ? GameAssets.Lit(new Color(0.45f, 0.25f, 0.1f)) : dark);
                Box(t, new Vector3(0, 0.055f, 0.02f), new Vector3(0.02f, 0.025f, 0.14f), dark);
                Box(t, new Vector3(0.032f, 0.01f, 0f), new Vector3(0.004f, 0.018f, 0.3f), accent);
                grip = new Vector3(0, -0.1f, -0.09f); fore = new Vector3(0, -0.05f, 0.18f); barrelEnd = 0.47f;
                break;
        }

        if (withArms) BuildArms(t, grip, fore);

        muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(t, false);
        muzzle.localPosition = new Vector3(0f, 0.01f, barrelEnd);

        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return root;
    }

    // Haqiqiy 3D modeldan qurol: o'lchamni moslaydi, stvolni +Z ga qaratadi, dasta va stvol uchini topadi
    static GameObject BuildFromModel(WeaponModels.Entry e, WeaponDef def, int level, Transform parent, out Transform muzzle, bool withArms, Material overrideMat)
    {
        var root = new GameObject(def.name + " model");
        root.transform.SetParent(parent, false);
        var t = root.transform;

        var holder = new GameObject("Mesh").transform;
        holder.SetParent(t, false);
        var inst = Object.Instantiate(e.prefab, holder);
        inst.transform.localPosition = Vector3.zero;
        Quaternion naturalRot = inst.transform.localRotation;   // FBX ning o'ziga xos (baked) burilishi — saqlaymiz
        foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
        foreach (var a in inst.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);

        var rends = inst.GetComponentsInChildren<Renderer>();
        foreach (var r in rends) if (r is SkinnedMeshRenderer s2) s2.updateWhenOffscreen = true;

        // Chegaralarni root fazosida o'lchash (holder scale=1, inst berilgan burilishda)
        Bounds Measure()
        {
            Bounds bb = default; bool fst = true;
            foreach (var r in rends)
            {
                Mesh mesh = r is SkinnedMeshRenderer smr ? smr.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null) continue;
                var mb = mesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = t.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (fst) { bb = new Bounds(p, Vector3.zero); fst = false; }
                    else bb.Encapsulate(p);
                }
            }
            return bb;
        }

        // AVTOMATIK YO'NALTIRISH: eng uzun o'q = stvol -> +Z, balandlik o'qi -> +Y.
        // Shunda model qanday eksport qilinganidan qat'i nazar qurol to'g'ri (tekis, oldinga) turadi.
        Bounds nb = Measure();
        Vector3 sz = nb.size;
        int barrelAx = (sz.x >= sz.y && sz.x >= sz.z) ? 0 : (sz.y >= sz.z ? 1 : 2);
        int upAx;
        {
            int a1 = (barrelAx + 1) % 3, a2 = (barrelAx + 2) % 3;
            float s1 = a1 == 0 ? sz.x : a1 == 1 ? sz.y : sz.z;
            float s2 = a2 == 0 ? sz.x : a2 == 1 ? sz.y : sz.z;
            upAx = s1 >= s2 ? a1 : a2;   // qolgan ikkitadan kattarog'i = balandlik
        }
        // Muzzle (o'q chiqadigan uch) oldinga (+Z) qarashi kerak. Model oilasida muzzle eng uzun o'qning MANFIY uchida,
        // shuning uchun -eng_uzun_o'q ni +Z ga yo'naltiramiz (aks holda qurol teskari turadi).
        Vector3 barrelDir = -(barrelAx == 0 ? Vector3.right : barrelAx == 1 ? Vector3.up : Vector3.forward);
        Vector3 upDir = upAx == 0 ? Vector3.right : upAx == 1 ? Vector3.up : Vector3.forward;
        Quaternion autoRot = Quaternion.Inverse(Quaternion.LookRotation(barrelDir, upDir));
        // autoRot holder fazosida; tabiiy burilish ustiga qo'yamiz. e.euler — qo'lda mayda tuzatish.
        inst.transform.localRotation = Quaternion.Euler(e.euler) * autoRot * naturalRot;

        Bounds b = Measure();
        float scale = b.size.z > 0.0001f ? e.length / b.size.z : 1f;
        holder.localScale = Vector3.one * scale;
        // Stvol o'qini x=0 ga, y=0 ga, orqa uchini z=-0.35*len ga to'g'ri keltiramiz.
        // Eslatma: b t (root) fazosida o'lchangan (holder localScale hali 1 paytida).
        // Shuning uchun holder.localPosition ga -b markazini scale ga ko'paytirib berish kerak:
        float barrelY = Mathf.Lerp(b.min.y, b.max.y, 0.72f);
        holder.localPosition = new Vector3(-b.center.x * scale, -barrelY * scale, (-b.min.z * scale) - (e.length * 0.35f));

        float bottom = (b.min.y - barrelY) * scale;
        float len = e.length;
        // Qo'llar: o'ng qo'l dastada, chap qo'l old qismda (to'pponchada — o'ng qo'lni pastdan quchoqlaydi)
        float back = -len * 0.35f;
        Vector3 grip = new Vector3(0f, bottom * 0.6f, back + len * e.gripZ);
        Vector3 fore = new Vector3(0f, bottom * 0.3f, back + len * e.foreZ);
        if (def.cls == WeaponClass.Pistol)
        {
            grip = new Vector3(0f, bottom * 0.65f, back + len * e.gripZ);
            fore = grip + new Vector3(-0.035f, -0.015f, 0.012f);
        }

        var tint = level > 0 ? Color.Lerp(Color.white, UpgradeColor(level), 0.35f) : Color.white;
        foreach (var r in rends)
        {
            if (overrideMat != null)
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = overrideMat;
                r.sharedMaterials = mats;
            }
            else if (e.material != null)
            {
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = e.material;
                r.sharedMaterials = mats;
            }
            if (level > 0 && overrideMat == null)
            {
                var mpb = new MaterialPropertyBlock();
                r.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", tint);
                mpb.SetColor("_EmissionColor", UpgradeColor(level) * 0.35f);
                r.SetPropertyBlock(mpb);
            }
        }

        if (withArms) BuildArms(t, grip, fore);

        muzzle = new GameObject("Muzzle").transform;
        muzzle.SetParent(t, false);
        muzzle.localPosition = new Vector3(0f, 0f, len * 0.65f);

        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return root;
    }

    // CS2 m0NESY uslubidagi uzaytirilgan qo'llar: qo'lqop, yeng va bilak
    static void BuildArms(Transform t, Vector3 grip, Vector3 fore)
    {
        var sleeve = GameAssets.Lit(new Color(0.18f, 0.20f, 0.16f), 0f, 0.1f);
        var glove = GameAssets.Lit(new Color(0.05f, 0.05f, 0.05f), 0f, 0.25f);
        var skin = GameAssets.Skin(new Color(0.72f, 0.56f, 0.44f));

        // O'ng qo'l (dastani ushlaydi). Uzaytirilgan bilak va tirsak ekran chetiga ketadi.
        Vector3 rWrist = grip + new Vector3(0.02f, -0.06f, -0.08f);
        Vector3 rElbow = grip + new Vector3(0.08f, -0.18f, -0.28f);
        Vector3 rShoulder = grip + new Vector3(0.18f, -0.38f, -0.55f);
        Box(t, grip + new Vector3(0.005f, 0f, 0f), new Vector3(0.06f, 0.07f, 0.09f), glove);
        Shapes.Limb(t, grip, rWrist, 0.052f, skin);
        Shapes.Limb(t, rWrist, rElbow, 0.07f, sleeve);
        Shapes.Limb(t, rElbow, rShoulder, 0.09f, sleeve);

        // Chap qo'l (qurolning old qismini ushlaydi)
        Vector3 lWrist = fore + new Vector3(-0.03f, -0.06f, -0.08f);
        Vector3 lElbow = fore + new Vector3(-0.10f, -0.18f, -0.28f);
        Vector3 lShoulder = fore + new Vector3(-0.20f, -0.38f, -0.55f);
        Box(t, fore + new Vector3(-0.008f, -0.005f, 0f), new Vector3(0.06f, 0.065f, 0.09f), glove);
        Shapes.Limb(t, fore, lWrist, 0.052f, skin);
        Shapes.Limb(t, lWrist, lElbow, 0.07f, sleeve);
        Shapes.Limb(t, lElbow, lShoulder, 0.09f, sleeve);
    }

    static void Box(Transform p, Vector3 pos, Vector3 size, Material m, float rotX = 0f) =>
        Shapes.Make(PrimitiveType.Cube, p, pos, size, m, false, new Vector3(rotX, 0f, 0f));

    static void Barrel(Transform p, Vector3 center, float length, float radius, Material m) =>
        Shapes.Make(PrimitiveType.Cylinder, p, center, new Vector3(radius * 2f, length * 0.5f, radius * 2f), m, false, new Vector3(90f, 0f, 0f));
}
