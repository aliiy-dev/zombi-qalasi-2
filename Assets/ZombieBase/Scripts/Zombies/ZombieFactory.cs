using UnityEngine;
using UnityEngine.AI;

// Zombi modelini oddiy shakllardan yig'adi va unga AI, jon va "hitbox"larni qo'shadi.
public static class ZombieFactory
{
    public static Zombie Create(ZombieKind kind, Vector3 pos, int round)
    {
        var entry = ZombieModels.Get(kind);
        if (entry != null) return CreateRigged(kind, entry, pos, round);

        var def = ZombieDB.Get(kind);
        var root = new GameObject(def.name);
        root.layer = Layers.Zombie;
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        root.transform.localScale = Vector3.one * def.scale * Random.Range(0.94f, 1.06f);
        var t = root.transform;

        var skin = GameAssets.Skin(def.skin * Random.Range(0.85f, 1.1f));
        var shirt = GameAssets.Lit(def.shirt * Random.Range(0.8f, 1.2f), 0f, 0.05f);
        var pants = GameAssets.Lit(def.pants, 0f, 0.05f);
        var blood = GameAssets.Lit(new Color(0.25f, 0.02f, 0.02f), 0f, 0.6f);
        var eye = GameAssets.Lit(def.eyes, 5f);

        // Oyoqlar
        var legL = Leg(t, -0.12f, pants, skin);
        var legR = Leg(t, 0.12f, pants, skin);

        // Tana
        Shapes.Make(PrimitiveType.Sphere, t, new Vector3(0f, 0.92f, 0f), new Vector3(0.42f, 0.26f, 0.27f), pants);
        var chest = Shapes.Pivot(t, new Vector3(0f, 1.0f, 0f), "Chest");
        chest.localRotation = Quaternion.Euler(12f, 0f, 0f); // bukchaygan qomat
        Shapes.Make(PrimitiveType.Capsule, chest, new Vector3(0f, 0.3f, 0f), new Vector3(0.5f, 0.34f, 0.3f), shirt);
        Shapes.Make(PrimitiveType.Sphere, chest, new Vector3(0f, 0.5f, 0f), new Vector3(0.62f, 0.2f, 0.3f), shirt);          // yelkalar
        Shapes.Make(PrimitiveType.Sphere, chest, new Vector3(0.1f, 0.22f, 0.135f), new Vector3(0.2f, 0.24f, 0.04f), blood);   // qon dog'i
        Shapes.Make(PrimitiveType.Sphere, chest, new Vector3(-0.12f, 0.1f, 0.13f), new Vector3(0.14f, 0.12f, 0.04f), skin);   // yirtiq kiyim
        Shapes.Limb(chest, new Vector3(0f, 0.55f, 0f), new Vector3(0f, 0.68f, 0.02f), 0.13f, skin);

        // Bosh
        var head = Shapes.Make(PrimitiveType.Sphere, chest, new Vector3(0f, 0.78f, 0.03f), new Vector3(0.3f, 0.34f, 0.32f), skin, true);
        head.layer = Layers.Zombie;
        var ht = head.transform;
        Shapes.Make(PrimitiveType.Cube, ht, new Vector3(-0.22f, 0.08f, 0.44f), new Vector3(0.2f, 0.12f, 0.1f), eye);
        Shapes.Make(PrimitiveType.Cube, ht, new Vector3(0.22f, 0.08f, 0.44f), new Vector3(0.2f, 0.12f, 0.1f), eye);
        Shapes.Make(PrimitiveType.Cube, ht, new Vector3(0f, -0.3f, 0.36f), new Vector3(0.45f, 0.18f, 0.3f), blood, false, new Vector3(20f, 0f, 0f)); // og'iz
        var eyeLight = Shapes.Pivot(ht, new Vector3(0f, 0.1f, 0.6f)).gameObject.AddComponent<Light>();
        eyeLight.color = def.eyes;
        eyeLight.range = 1.5f * def.scale;
        eyeLight.intensity = 1.2f;
        eyeLight.shadows = LightShadows.None;

        // Qo'llar (oldinga cho'zilgan — klassik zombi pozasi)
        var armL = Arm(chest, -0.32f, shirt, skin);
        var armR = Arm(chest, 0.32f, shirt, skin);

        Light glow = null;
        if (kind == ZombieKind.Exploder)
        {
            var pus = GameAssets.Lit(new Color(1f, 0.55f, 0.05f), 4f);
            for (int i = 0; i < 6; i++)
                Shapes.Make(PrimitiveType.Sphere, chest, new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.1f, 0.5f), 0.12f + Random.Range(0f, 0.05f)), Vector3.one * Random.Range(0.1f, 0.18f), pus);
            glow = Shapes.Pivot(chest, new Vector3(0f, 0.3f, 0.4f)).gameObject.AddComponent<Light>();
            glow.color = new Color(1f, 0.5f, 0.1f);
            glow.range = 4f;
        }
        if (kind == ZombieKind.Spitter)
        {
            var sac = GameAssets.Lit(new Color(0.45f, 1f, 0.15f), 3f);
            Shapes.Make(PrimitiveType.Sphere, chest, new Vector3(0f, 0.62f, 0.08f), new Vector3(0.3f, 0.22f, 0.25f), sac);
            Shapes.Make(PrimitiveType.Sphere, chest, new Vector3(0.15f, 0.35f, 0.14f), Vector3.one * 0.14f, sac);
            Shapes.Make(PrimitiveType.Sphere, chest, new Vector3(-0.12f, 0.2f, 0.15f), Vector3.one * 0.11f, sac);
            glow = Shapes.Pivot(chest, new Vector3(0f, 0.6f, 0.4f)).gameObject.AddComponent<Light>();
            glow.color = new Color(0.4f, 1f, 0.2f);
            glow.range = 3.5f;
        }
        if (kind == ZombieKind.Brute || kind == ZombieKind.Boss)
        {
            var armor = GameAssets.Metal(new Color(0.25f, 0.23f, 0.22f));
            Shapes.Make(PrimitiveType.Cube, chest, new Vector3(-0.33f, 0.55f, 0f), new Vector3(0.25f, 0.12f, 0.3f), armor);
            Shapes.Make(PrimitiveType.Cube, chest, new Vector3(0.33f, 0.55f, 0f), new Vector3(0.25f, 0.12f, 0.3f), armor);
        }
        if (kind == ZombieKind.Boss)
        {
            var horn = GameAssets.Lit(new Color(0.15f, 0.12f, 0.1f), 0f, 0.5f);
            Shapes.Make(PrimitiveType.Cube, ht, new Vector3(-0.35f, 0.5f, 0f), new Vector3(0.12f, 0.6f, 0.12f), horn, false, new Vector3(0f, 0f, 25f));
            Shapes.Make(PrimitiveType.Cube, ht, new Vector3(0.35f, 0.5f, 0f), new Vector3(0.12f, 0.6f, 0.12f), horn, false, new Vector3(0f, 0f, -25f));
            for (int i = 0; i < 4; i++)
                Shapes.Make(PrimitiveType.Cube, chest, new Vector3(0f, 0.15f + i * 0.13f, -0.18f), new Vector3(0.06f, 0.06f, 0.2f), horn, false, new Vector3(-30f, 45f, 0f));
        }

        // Tana "hitbox"i (boshdan tashqari)
        var cap = root.AddComponent<CapsuleCollider>();
        cap.center = new Vector3(0f, 0.78f, 0.05f);
        cap.height = 1.56f;
        cap.radius = 0.3f;

        var z = root.AddComponent<Zombie>();
        root.AddComponent<ZombieHitbox>().Set(z, false);
        head.AddComponent<ZombieHitbox>().Set(z, true);

        var agent = root.GetComponent<NavMeshAgent>();
        agent.radius = 0.35f;
        agent.height = 1.9f;
        agent.acceleration = 25f;
        agent.angularSpeed = 600f;
        agent.stoppingDistance = 0.2f;
        agent.autoBraking = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        agent.avoidancePriority = Random.Range(30, 70);

        z.Init(def, round, ht, chest, armL, armR, legL, legR, glow);
        return z;
    }

    // Animatsiyali 3D model asosidagi zombi
    static Zombie CreateRigged(ZombieKind kind, ZombieModels.Entry entry, Vector3 pos, int round)
    {
        var def = ZombieDB.Get(kind);
        var root = new GameObject(def.name);
        root.layer = Layers.Zombie;
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        root.transform.localScale = Vector3.one * def.scale * Random.Range(0.94f, 1.06f);

        var rig = ZombieRig.Build(root.transform, entry, kind);

        // Bosh "hitbox"i bosh suyagiga ulanadi — animatsiya bilan birga harakatlanadi
        var headGo = new GameObject("HeadHitbox");
        headGo.layer = Layers.Zombie;
        if (rig.head != null)
        {
            headGo.transform.SetParent(rig.head, false);
            headGo.transform.position = rig.head.position + Vector3.up * entry.headOffset * entry.scale * root.transform.localScale.y;
        }
        else
        {
            headGo.transform.SetParent(root.transform, false);
            headGo.transform.localPosition = new Vector3(0f, 1.65f, 0.05f);
        }
        var sc = headGo.AddComponent<SphereCollider>();
        sc.radius = (rig.head != null ? 0.15f * entry.scale : 0.2f) * root.transform.localScale.y / Mathf.Max(0.0001f, headGo.transform.lossyScale.x);

        // Telefonda har zombi uchun realtime nur juda og'ir (20+ zombi = 20+ nur). Faqat kompyuterda.
        bool lowSpec = Application.isMobilePlatform;

        // Ko'zlar nuri
        if (!lowSpec)
        {
            var eyeParent = rig.head != null ? rig.head : root.transform;
            var eyeLight = new GameObject("EyeLight").AddComponent<Light>();
            eyeLight.transform.SetParent(eyeParent, false);
            eyeLight.transform.position = headGo.transform.position + root.transform.forward * 0.25f * root.transform.localScale.y;
            eyeLight.color = def.eyes;
            eyeLight.range = 1.6f * def.scale;
            eyeLight.intensity = 1.5f;
            eyeLight.shadows = LightShadows.None;
        }

        Light glow = null;
        if (kind == ZombieKind.Exploder || kind == ZombieKind.Spitter)
        {
            var parent = rig.chest != null ? rig.chest : root.transform;
            Color c = kind == ZombieKind.Exploder ? new Color(1f, 0.55f, 0.05f) : new Color(0.45f, 1f, 0.15f);
            var mat = GameAssets.Lit(c, 3.5f);
            var center = parent.position + root.transform.forward * 0.18f * def.scale;
            for (int i = 0; i < 5; i++)
            {
                var s = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.Destroy(s.GetComponent<Collider>());
                s.GetComponent<Renderer>().sharedMaterial = mat;
                s.transform.SetParent(parent, true);
                s.transform.position = center + Random.insideUnitSphere * 0.18f * def.scale;
                s.transform.localScale = Vector3.one * Random.Range(0.1f, 0.18f) * def.scale / Mathf.Max(0.0001f, parent.lossyScale.x);
            }
            if (!lowSpec)
            {
                glow = new GameObject("Glow").AddComponent<Light>();
                glow.transform.SetParent(parent, false);
                glow.transform.position = center + root.transform.forward * 0.3f;
                glow.color = c;
                glow.range = 4f;
            }
        }

        var cap = root.AddComponent<CapsuleCollider>();
        cap.center = new Vector3(0f, 0.8f, 0f);
        cap.height = 1.6f;
        cap.radius = 0.36f;

        var z = root.AddComponent<Zombie>();
        root.AddComponent<ZombieHitbox>().Set(z, false);
        headGo.AddComponent<ZombieHitbox>().Set(z, true);

        var agent = root.GetComponent<NavMeshAgent>();
        agent.radius = 0.35f;
        agent.height = 1.9f;
        agent.acceleration = 25f;
        agent.angularSpeed = 600f;
        agent.stoppingDistance = 0.2f;
        agent.autoBraking = false;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        agent.avoidancePriority = Random.Range(30, 70);

        z.InitRigged(def, round, rig, glow);
        if (kind != ZombieKind.Boss && Random.value < 0.03f) z.MakeGold();   // SURPRISE: kam uchraydigan oltin zombi
        return z;
    }

    static Transform Leg(Transform t, float x, Material pants, Material skin)
    {
        var hip = Shapes.Pivot(t, new Vector3(x, 0.88f, 0f), "Leg");
        Shapes.Limb(hip, Vector3.zero, new Vector3(0f, -0.45f, 0.02f), 0.17f, pants);
        Shapes.Limb(hip, new Vector3(0f, -0.45f, 0.02f), new Vector3(0f, -0.84f, -0.02f), 0.13f, pants);
        Shapes.Make(PrimitiveType.Cube, hip, new Vector3(0f, -0.85f, 0.06f), new Vector3(0.12f, 0.07f, 0.24f), skin);
        return hip;
    }

    static Transform Arm(Transform chest, float x, Material shirt, Material skin)
    {
        var shoulder = Shapes.Pivot(chest, new Vector3(x, 0.5f, 0f), "Arm");
        Shapes.Limb(shoulder, Vector3.zero, new Vector3(0f, -0.3f, 0f), 0.13f, shirt);
        Shapes.Limb(shoulder, new Vector3(0f, -0.3f, 0f), new Vector3(0f, -0.58f, 0.05f), 0.1f, skin);
        Shapes.Make(PrimitiveType.Cube, shoulder, new Vector3(0f, -0.66f, 0.06f), new Vector3(0.09f, 0.14f, 0.05f), skin);
        return shoulder;
    }
}
