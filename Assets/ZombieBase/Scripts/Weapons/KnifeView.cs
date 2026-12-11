using UnityEngine;

// Birinchi shaxs pichoq: low-poly pichoq (Quaternius) kubik qo'lda — Infima qo'llari uslubida (kamuflyaj yeng, qora qo'lqop).
public static class KnifeView
{
    public const float BladeFlip = 0f;   // pichoq modeli teskari chiqsa 180

    public static Transform Build(Transform parent, Material sleeve)
    {
        var root = new GameObject("Knife").transform;
        root.SetParent(parent, false);
        var glove = GameAssets.Lit(new Color(0.08f, 0.08f, 0.08f), 0f, 0.25f);
        if (sleeve == null) sleeve = GameAssets.Lit(new Color(0.24f, 0.27f, 0.2f), 0f, 0.1f);

        // Musht (dasta atrofida) + bosh barmoq + bilak va yeng — hammasi to'rtburchak, low-poly
        Box(root, new Vector3(0f, -0.005f, -0.005f), new Vector3(0.075f, 0.085f, 0.095f), glove);
        Box(root, new Vector3(-0.04f, 0.02f, 0.02f), new Vector3(0.03f, 0.03f, 0.06f), glove);
        Box(root, new Vector3(0.005f, -0.01f, -0.09f), new Vector3(0.065f, 0.07f, 0.1f), glove);
        var arm = Box(root, new Vector3(0.03f, -0.08f, -0.26f), new Vector3(0.1f, 0.1f, 0.3f), sleeve);
        arm.localRotation = Quaternion.Euler(-20f, 12f, 0f);

        var holder = new GameObject("Blade").transform;
        holder.SetParent(root, false);
        var prefab = Resources.Load<GameObject>("LP/Gun_Knife");
        if (prefab != null)
        {
            var inst = Object.Instantiate(prefab, holder);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            foreach (var c in inst.GetComponentsInChildren<Collider>()) Kill(c);
            var rends = inst.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0)
            {
                var b = Local(rends, holder);
                var s = b.size;
                // eng uzun o'q pichoq bo'yi — uni +Z (oldinga) ga buramiz
                Quaternion fix = s.x >= s.y && s.x >= s.z ? Quaternion.Euler(0f, -90f, 0f)
                               : s.y >= s.x && s.y >= s.z ? Quaternion.Euler(90f, 0f, 0f)
                               : Quaternion.identity;
                inst.transform.localRotation = Quaternion.Euler(0f, BladeFlip, 0f) * fix;
                b = Local(rends, holder);
                float len = Mathf.Max(0.001f, b.size.z);
                holder.localScale = Vector3.one * (0.3f / len);
                b = Local(rends, root);
                // dasta (orqa 35%) mushtda, tig' oldinga chiqadi
                holder.localPosition = new Vector3(-b.center.x, -b.center.y, -(b.min.z + b.size.z * 0.17f));
            }
        }
        else
        {
            Box(holder, new Vector3(0f, 0f, 0.14f), new Vector3(0.012f, 0.035f, 0.2f), GameAssets.Metal(new Color(0.75f, 0.75f, 0.78f)));
            Box(holder, new Vector3(0f, 0f, 0f), new Vector3(0.03f, 0.035f, 0.1f), GameAssets.Lit(new Color(0.1f, 0.08f, 0.06f)));
        }
        foreach (var r in root.GetComponentsInChildren<Renderer>())
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        return root;
    }

    static Transform Box(Transform parent, Vector3 pos, Vector3 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Kill(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go.transform;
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

    static void Kill(Object o) { if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o); }
}
