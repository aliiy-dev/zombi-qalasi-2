using UnityEngine;
using UnityEngine.AI;

// Qurilmalarning ko'rinishini yasaydi va kerakli komponentlarni qo'shadi.
public static class BuildFactory
{
    public static GameObject Create(BuildKind kind, Vector3 pos, Quaternion rot, bool ghost = false)
    {
        var def = BuildDB.Get(kind);
        var root = new GameObject(ghost ? "Ghost" : def.name);
        root.transform.SetPositionAndRotation(pos, rot);
        var t = root.transform;
        Transform head = null, muzzle = null, tube = null, wheel = null;

        var dark = GameAssets.Metal(new Color(0.12f, 0.12f, 0.13f));
        var metal = GameAssets.Metal(new Color(0.35f, 0.36f, 0.38f));
        var accentDefault = GameAssets.Lit(new Color(0.6f, 0.6f, 0.6f), 1.5f);

        switch (kind)
        {
            case BuildKind.WoodWall:
            {
                var wood = GameAssets.Lit(new Color(0.42f, 0.28f, 0.15f), 0f, 0.1f);
                var woodDark = GameAssets.Lit(new Color(0.28f, 0.18f, 0.1f), 0f, 0.1f);
                Box(t, new Vector3(-1.4f, 1f, 0f), new Vector3(0.25f, 2f, 0.35f), woodDark);
                Box(t, new Vector3(1.4f, 1f, 0f), new Vector3(0.25f, 2f, 0.35f), woodDark);
                for (int i = 0; i < 4; i++)
                    Box(t, new Vector3(0f, 0.3f + i * 0.47f, 0f), new Vector3(3f, 0.38f, 0.2f), wood, new Vector3(0f, 0f, Random.Range(-2f, 2f)));
                Box(t, new Vector3(0f, 1f, -0.12f), new Vector3(0.18f, 2.2f, 0.06f), woodDark, new Vector3(0f, 0f, 50f));
                Box(t, new Vector3(0f, 1.95f, 0f), new Vector3(2.6f, 0.06f, 0.24f), accentDefault, null, "Accent");
                break;
            }
            case BuildKind.StoneWall:
            {
                var concrete = GameAssets.Lit(new Color(0.5f, 0.5f, 0.48f), 0f, 0.05f);
                Box(t, new Vector3(0f, 1.1f, 0f), new Vector3(3f, 2.2f, 0.8f), concrete);
                Box(t, new Vector3(0f, 2.3f, 0f), new Vector3(3.1f, 0.2f, 0.9f), dark);
                Box(t, new Vector3(0f, 2.41f, 0f), new Vector3(2.8f, 0.04f, 0.7f), accentDefault, null, "Accent");
                break;
            }
            case BuildKind.Turret:
            {
                Cyl(t, new Vector3(0f, 0.3f, 0f), new Vector3(1.2f, 0.3f, 1.2f), dark);
                Cyl(t, new Vector3(0f, 0.9f, 0f), new Vector3(0.3f, 0.35f, 0.3f), metal);
                head = Shapes.Pivot(t, new Vector3(0f, 1.45f, 0f), "Head");
                Box(head, Vector3.zero, new Vector3(0.7f, 0.5f, 0.8f), metal);
                Cyl(head, new Vector3(-0.12f, 0f, 0.6f), new Vector3(0.1f, 0.35f, 0.1f), dark, new Vector3(90f, 0f, 0f));
                Cyl(head, new Vector3(0.12f, 0f, 0.6f), new Vector3(0.1f, 0.35f, 0.1f), dark, new Vector3(90f, 0f, 0f));
                Box(head, new Vector3(0f, 0.1f, 0.41f), new Vector3(0.22f, 0.08f, 0.02f), GameAssets.Lit(Color.red, 5f));
                Box(head, new Vector3(0f, 0.27f, 0f), new Vector3(0.72f, 0.05f, 0.82f), accentDefault, null, "Accent");
                muzzle = Shapes.Pivot(head, new Vector3(0f, 0f, 0.98f), "Muzzle");
                break;
            }
            case BuildKind.SpikeTrap:
            {
                Box(t, new Vector3(0f, 0.05f, 0f), new Vector3(3f, 0.1f, 3f), dark);
                for (int x = -2; x <= 2; x++)
                for (int z = -2; z <= 2; z++)
                    Box(t, new Vector3(x * 0.55f, 0.22f, z * 0.55f), new Vector3(0.07f, 0.3f, 0.07f), metal, new Vector3(0f, 45f, 0f));
                Box(t, new Vector3(0f, 0.11f, 1.45f), new Vector3(3f, 0.03f, 0.1f), accentDefault, null, "Accent");
                Box(t, new Vector3(0f, 0.11f, -1.45f), new Vector3(3f, 0.03f, 0.1f), accentDefault, null, "Accent");
                break;
            }
            case BuildKind.Mine:
            {
                Cyl(t, new Vector3(0f, 0.06f, 0f), new Vector3(0.7f, 0.06f, 0.7f), GameAssets.Metal(new Color(0.22f, 0.26f, 0.15f)));
                Box(t, new Vector3(0f, 0.14f, 0f), new Vector3(0.12f, 0.04f, 0.12f), GameAssets.Lit(Color.red, 5f));
                break;
            }
            case BuildKind.GoldMine:
            {
                var stone = GameAssets.Lit(new Color(0.35f, 0.33f, 0.3f), 0f, 0.05f);
                Box(t, new Vector3(0f, 0.8f, 0f), new Vector3(2f, 1.6f, 2f), stone);
                Box(t, new Vector3(0f, 1.7f, 0f), new Vector3(1.3f, 0.25f, 1.3f), GameAssets.Metal(new Color(1f, 0.75f, 0.2f), 0.8f));
                wheel = Shapes.Pivot(t, new Vector3(0f, 1.1f, 1.05f), "Wheel");
                for (int i = 0; i < 4; i++)
                    Box(wheel, Vector3.zero, new Vector3(1.2f, 0.12f, 0.08f), GameAssets.Lit(new Color(0.3f, 0.2f, 0.1f)), new Vector3(0f, 0f, i * 45f));
                Box(t, new Vector3(0f, 1.62f, 0f), new Vector3(2.05f, 0.05f, 2.05f), accentDefault, null, "Accent");
                break;
            }
            case BuildKind.Mortar:
            {
                Box(t, new Vector3(0f, 0.3f, 0f), new Vector3(2f, 0.6f, 2f), dark);
                tube = Shapes.Pivot(t, new Vector3(0f, 0.8f, 0f), "Tube");
                tube.localRotation = Quaternion.Euler(-55f, 0f, 0f);
                Cyl(tube, new Vector3(0f, 0f, 0.4f), new Vector3(0.38f, 0.55f, 0.38f), metal, new Vector3(90f, 0f, 0f));
                Box(t, new Vector3(0f, 0.62f, 0f), new Vector3(2.05f, 0.06f, 2.05f), accentDefault, null, "Accent");
                break;
            }
        }

        if (ghost)
        {
            SetGhost(root, true);
            return root;
        }

        root.layer = def.trap ? Layers.Default : Layers.Building;
        var col = root.AddComponent<BoxCollider>();
        col.size = def.size;
        col.center = new Vector3(0f, def.size.y * 0.5f, 0f);
        col.isTrigger = def.trap;

        if (def.blocks)
        {
            var obs = root.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box;
            obs.size = def.size;
            obs.center = col.center;
            obs.carving = true;
            obs.carveOnlyStationary = true;
        }

        Buildable b;
        switch (kind)
        {
            case BuildKind.Turret: var tu = root.AddComponent<Turret>(); tu.head = head; tu.muzzle = muzzle; b = tu; break;
            case BuildKind.Mortar: var mo = root.AddComponent<Mortar>(); mo.tube = tube; b = mo; break;
            case BuildKind.SpikeTrap: b = root.AddComponent<SpikeTrap>(); break;
            case BuildKind.Mine: b = root.AddComponent<Mine>(); break;
            case BuildKind.GoldMine: var gmn = root.AddComponent<GoldMine>(); gmn.wheel = wheel; b = gmn; break;
            default: b = root.AddComponent<Buildable>(); break;
        }
        b.Setup(def);
        return root;
    }

    public static void SetGhost(GameObject ghost, bool valid)
    {
        var m = GameAssets.Unlit(valid ? new Color(0.3f, 1f, 0.4f, 0.4f) : new Color(1f, 0.2f, 0.2f, 0.4f), true);
        foreach (var r in ghost.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterial = m;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    static void Box(Transform p, Vector3 pos, Vector3 size, Material m, Vector3? euler = null, string name = null) =>
        Shapes.Make(PrimitiveType.Cube, p, pos, size, m, false, euler, name);

    static void Cyl(Transform p, Vector3 pos, Vector3 size, Material m, Vector3? euler = null) =>
        Shapes.Make(PrimitiveType.Cylinder, p, pos, size, m, false, euler);
}
