using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Xaritaning katta qismi: 180x180 m maydon, so'qmoqli yo'llar, qishloq uylari, vertolyot maydoni, hujjatlar.
public static partial class ZombieBaseBuilder
{
    const float MapHalf = 90f;
    const float SpawnRadius = 54f;
    static readonly List<Vector3> trailPoints = new List<Vector3>();
    static readonly List<(Vector3 pos, float radius)> clearings = new List<(Vector3, float)>();
    static Vector3 lzPos;

    // Yo'l, baza yoki bo'sh maydonga tegib qolsa — true
    static bool Blocked(Vector3 p, float trailMargin)
    {
        if (Mathf.Abs(p.x) < 17f && Mathf.Abs(p.z) < 17f) return true;
        if (Mathf.Abs(p.x) > MapHalf - 3f || Mathf.Abs(p.z) > MapHalf - 3f) return true;
        foreach (var t in trailPoints)
            if ((t - p).sqrMagnitude < trailMargin * trailMargin) return true;
        foreach (var c in clearings)
            if ((c.pos - p).sqrMagnitude < c.radius * c.radius) return true;
        return false;
    }

    static Transform[] BuildSpawnPoints()
    {
        trailPoints.Clear();
        clearings.Clear();
        var root = new GameObject("SpawnPoints").transform;
        var list = new Transform[8];
        for (int i = 0; i < 8; i++)
        {
            // 4 tasi yo'llar oxirida (asosiy yo'nalishlar), 4 tasi diagonal o'rmon ichida
            float ang = i < 4 ? i * 90f : 45f + (i - 4) * 90f;
            float rad = i < 4 ? SpawnRadius + 8f : SpawnRadius;
            float a = ang * Mathf.Deg2Rad;
            var sp = new GameObject("Spawn " + (i + 1)).transform;
            sp.SetParent(root, false);
            sp.position = new Vector3(Mathf.Sin(a) * rad, 0f, Mathf.Cos(a) * rad);
            list[i] = sp;
            clearings.Add((sp.position, 7f));
        }
        return list;
    }

    static void BuildTerrain(Transform level)
    {
        float size = MapHalf * 2f;
        var groundMat = FlatStyle
            ? Mat("Ground", new Color(0.42f, 0.55f, 0.27f), 0f, 0.05f)
            : Mat("Ground", new Color(0.55f, 0.55f, 0.5f), 0f, 0.1f, texture: "ground", tiling: new Vector2(60f, 60f));
        if (!FlatStyle && !AssetDatabase.IsValidFolder(TexDir + "/ground")) groundMat = Mat("Ground", new Color(0.14f, 0.17f, 0.1f), 0f, 0.1f);
        Shapes.Make(PrimitiveType.Plane, level, Vector3.zero, new Vector3(size / 10f, 1f, size / 10f), groundMat, true, null, "Ground");

        // Chegara: baland tosh devor va uning orqasida qalin o'rmon
        var boundary = Mat("Boundary", new Color(0.2f, 0.19f, 0.18f), 0f, 0.05f);
        Box(level, new Vector3(0f, 3f, MapHalf + 0.5f), new Vector3(size + 2f, 6f, 1f), boundary);
        Box(level, new Vector3(0f, 3f, -MapHalf - 0.5f), new Vector3(size + 2f, 6f, 1f), boundary);
        Box(level, new Vector3(MapHalf + 0.5f, 3f, 0f), new Vector3(1f, 6f, size + 2f), boundary);
        Box(level, new Vector3(-MapHalf - 0.5f, 3f, 0f), new Vector3(1f, 6f, size + 2f), boundary);
        // Devor ko'rinmaydi — faqat to'siq; chegarani zich o'rmon yashiradi
        foreach (Transform ch in level)
            if (ch.GetComponent<Renderer>() != null && ch.GetComponent<Renderer>().sharedMaterial == boundary) ch.GetComponent<Renderer>().enabled = false;

        // So'qmoqli yo'llar: har bir darvozadan tashqariga egri-bugri yo'l
        var trailMat = FlatStyle
            ? Mat("Trail", new Color(0.6f, 0.49f, 0.35f), 0f, 0.05f)
            : Mat("Trail", new Color(0.95f, 0.78f, 0.6f), 0f, 0.05f, texture: "ground", tiling: new Vector2(1f, 3f));
        if (!FlatStyle && !AssetDatabase.IsValidFolder(TexDir + "/ground")) trailMat = Mat("Trail", new Color(0.3f, 0.24f, 0.18f), 0f, 0.05f);
        var trails = new GameObject("Trails").transform;
        trails.SetParent(level, false);
        Vector3[] dirs = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
        for (int i = 0; i < 4; i++)
            Trail(trails, dirs[i] * 13.5f, dirs[i], SpawnRadius + 8f - 13.5f, R(4f, 7f), R(0.06f, 0.1f), R(0f, 6f), trailMat, 3.4f);

        // Baza atrofidagi aylana yo'l (tebranib turadi)
        var ring = new List<Vector3>();
        for (int k = 0; k <= 72; k++)
        {
            float a = k / 72f * Mathf.PI * 2f;
            float r = 32f + Mathf.Sin(a * 3f) * 3f + Mathf.Sin(a * 7f) * 1.2f;
            ring.Add(new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r));
        }
        DrawPath(trails, ring, trailMat, 2.8f);

        // Diagonal o'rmon so'qmoqlari (aylana yo'ldan diagonal spawn nuqtalarigacha)
        for (int i = 0; i < 4; i++)
        {
            float a = (45f + i * 90f) * Mathf.Deg2Rad;
            var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            Trail(trails, d * 33f, d, SpawnRadius - 33f, R(2f, 4f), R(0.1f, 0.16f), R(0f, 6f), trailMat, 2.2f);
        }
    }

    // Egri yo'l nuqtalarini hisoblab chizadi
    static void Trail(Transform parent, Vector3 start, Vector3 dir, float length, float amp, float freq, float phase, Material mat, float width)
    {
        var side = Vector3.Cross(Vector3.up, dir);
        var pts = new List<Vector3>();
        for (float d = 0f; d <= length; d += 1.5f)
        {
            float fade = Mathf.Clamp01(d / 8f);
            pts.Add(start + dir * d + side * Mathf.Sin(d * freq + phase) * amp * fade);
        }
        DrawPath(parent, pts, mat, width);
    }

    static void DrawPath(Transform parent, List<Vector3> pts, Material mat, float width)
    {
        for (int i = 0; i < pts.Count - 1; i++)
        {
            Vector3 a = pts[i], b = pts[i + 1];
            Vector3 mid = (a + b) * 0.5f + Vector3.up * 0.012f;
            float len = Vector3.Distance(a, b) + 0.6f;
            var seg = Shapes.Make(PrimitiveType.Cube, parent, mid, new Vector3(width * R(0.9f, 1.1f), 0.02f, len), mat, false);
            seg.transform.localRotation = Quaternion.LookRotation(b - a);
            seg.name = "Trail";
            trailPoints.Add(a);
        }
    }

    // ---------------- Diqqatga sazovor joylar ----------------

    static void BuildLandmarks(Transform level, out Transform landingZone)
    {
        var root = new GameObject("Landmarks").transform;
        root.SetParent(level, false);

        // Vertolyot maydoni (shimoliy yo'lda)
        lzPos = new Vector3(0f, 0f, 44f);
        foreach (var t in trailPoints)
            if (Mathf.Abs(t.z - 44f) < 1f && Mathf.Abs(t.x) < 10f) { lzPos = t; break; }
        clearings.Add((lzPos, 10f));
        var pad = Mat("Helipad", new Color(0.35f, 0.35f, 0.34f), 0f, 0.2f);
        var paint = Mat("HelipadPaint", new Color(0.9f, 0.85f, 0.3f), 0.3f);
        Shapes.Make(PrimitiveType.Cylinder, root, lzPos + Vector3.up * 0.03f, new Vector3(11f, 0.03f, 11f), pad, true);
        Box(root, lzPos + new Vector3(-1.4f, 0.07f, 0f), new Vector3(0.5f, 0.02f, 4f), paint, false);
        Box(root, lzPos + new Vector3(1.4f, 0.07f, 0f), new Vector3(0.5f, 0.02f, 4f), paint, false);
        Box(root, lzPos + new Vector3(0f, 0.07f, 0f), new Vector3(2.8f, 0.02f, 0.5f), paint, false);
        for (int i = 0; i < 8; i++)
        {
            float a = i / 8f * Mathf.PI * 2f;
            var lp = lzPos + new Vector3(Mathf.Sin(a) * 5.8f, 0.1f, Mathf.Cos(a) * 5.8f);
            Box(root, lp, new Vector3(0.25f, 0.12f, 0.25f), Mat("PadLight", new Color(1f, 0.3f, 0.2f), 3f), false);
        }
        var lzGo = new GameObject("LandingZone");
        lzGo.transform.position = lzPos;
        landingZone = lzGo.transform;

        // Kuzatuv minorasi (maydon yonida)
        var towerPos = lzPos + new Vector3(9f, 0f, 3f);
        clearings.Add((towerPos, 4f));
        var wood = Mat("TowerWood", new Color(0.5f, 0.36f, 0.22f), 0f, 0.1f, texture: "wood", tiling: Vector2.one);
        foreach (float x in new[] { -1.3f, 1.3f })
        foreach (float z in new[] { -1.3f, 1.3f })
            Box(root, towerPos + new Vector3(x, 3f, z), new Vector3(0.3f, 6f, 0.3f), wood);
        Box(root, towerPos + new Vector3(0f, 6.1f, 0f), new Vector3(3.6f, 0.2f, 3.6f), wood);
        Box(root, towerPos + new Vector3(0f, 8f, 0f), new Vector3(4f, 0.2f, 4f), wood, false);
        foreach (float s in new[] { -1f, 1f })
        {
            Box(root, towerPos + new Vector3(1.75f * s, 6.7f, 0f), new Vector3(0.1f, 1f, 3.6f), wood, false);
            Box(root, towerPos + new Vector3(0f, 6.7f, 1.75f * s), new Vector3(3.6f, 1f, 0.1f), wood, false);
        }
        Lamp(root, towerPos + new Vector3(0f, 7.6f, 0f), new Color(1f, 0.8f, 0.5f), 18f, 4f, false, true);

        // Vayrona qishloq uylari (so'qmoqlar yonida)
        var houses = new List<Vector3>();
        Vector3[] housePlaces = { new Vector3(-22f, 0f, 40f), new Vector3(38f, 0f, 18f), new Vector3(24f, 0f, -44f), new Vector3(-46f, 0f, -20f), new Vector3(-40f, 0f, 52f) };
        foreach (var hp in housePlaces)
        {
            var p = hp;
            for (int tries = 0; tries < 20 && Blocked(p, 6f); tries++) p += new Vector3(R(-4f, 4f), 0f, R(-4f, 4f));
            float rot = R(0f, 360f);
            House(root, p, rot);
            houses.Add(p);
            clearings.Add((p, 7f));
        }

        // Qabriston (janubi-g'arbda)
        var graveyard = new Vector3(-30f, 0f, -48f);
        clearings.Add((graveyard, 8f));
        var tomb = Mat("Tomb", new Color(0.38f, 0.38f, 0.4f), 0f, 0.1f);
        for (int x = 0; x < 4; x++)
        for (int z = 0; z < 3; z++)
        {
            var gp = graveyard + new Vector3(-4.5f + x * 3f, 0f, -3f + z * 3f);
            var t = Box(root, gp + Vector3.up * 0.5f, new Vector3(0.7f, 1f, 0.18f), tomb, true, R(-10f, 10f), "Tombstone");
            t.transform.localRotation *= Quaternion.Euler(R(-8f, 8f), 0f, R(-6f, 6f));
            Box(root, gp + new Vector3(0f, 0.05f, -0.9f), new Vector3(0.9f, 0.1f, 1.6f), Mat("Dirt", new Color(0.2f, 0.16f, 0.12f), 0f, 0.05f), false);
        }
        var fence = Mat("Fence", new Color(0.12f, 0.12f, 0.12f), 0f, 0.5f, metallic: 0.6f);
        for (int i = 0; i < 12; i++)
        {
            Box(root, graveyard + new Vector3(-7.5f + i * 1.35f, 0.6f, 5f), new Vector3(0.06f, 1.2f, 0.06f), fence, false);
            Box(root, graveyard + new Vector3(-7.5f + i * 1.35f, 0.6f, -5f), new Vector3(0.06f, 1.2f, 0.06f), fence, false);
        }
        Lamp(root, graveyard + Vector3.up * 3f, new Color(0.5f, 0.6f, 1f), 12f, 2.5f, true);

        // Maxfiy hujjatlar (Level ichida emas — NavMesh'ga ta'sir qilmasin)
        var intelRoot = new GameObject("Intel").transform;
        var intelPlaces = new List<Vector3>();
        for (int i = 0; i < 3 && i < houses.Count; i++) intelPlaces.Add(houses[i]);
        intelPlaces.Add(towerPos + new Vector3(-2.5f, 0f, -2.5f));
        intelPlaces.Add(graveyard + new Vector3(0f, 0f, 0f));
        intelPlaces.Add(houses.Count > 3 ? houses[3] : new Vector3(60f, 0f, 60f));
        for (int i = 0; i < intelPlaces.Count; i++)
        {
            var go = new GameObject("Intel " + (i + 1));
            go.transform.SetParent(intelRoot, false);
            go.transform.position = intelPlaces[i] + Vector3.up * 0.05f;
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = new Vector3(0.9f, 1.4f, 0.9f);
            col.center = new Vector3(0f, 0.8f, 0f);
            go.AddComponent<IntelNote>().index = i;
        }
    }

    static void House(Transform parent, Vector3 pos, float rotY)
    {
        var h = new GameObject("Ruined House").transform;
        h.SetParent(parent, false);
        h.localPosition = pos;
        h.localRotation = Quaternion.Euler(0f, rotY, 0f);
        var wall = Mat("HouseWall", new Color(0.62f, 0.55f, 0.48f), 0f, 0.05f, texture: "brick", tiling: new Vector2(2f, 1f));
        var wood = Mat("TowerWood", new Color(0.5f, 0.36f, 0.22f), 0f, 0.1f, texture: "wood", tiling: Vector2.one);
        var roof = Mat("Roof", new Color(0.25f, 0.12f, 0.1f), 0f, 0.2f);
        Box(h, new Vector3(0f, 0.05f, 0f), new Vector3(7f, 0.1f, 6f), wood);
        // Orqa va yon devorlar
        Box(h, new Vector3(0f, 1.5f, 2.85f), new Vector3(7f, 3f, 0.3f), wall);
        Box(h, new Vector3(-3.35f, 1.5f, 0f), new Vector3(0.3f, 3f, 6f), wall);
        Box(h, new Vector3(3.35f, 1f, 0.8f), new Vector3(0.3f, 2f, 4.4f), wall);          // singan devor
        // Old devor: eshik o'rni bilan
        Box(h, new Vector3(-2.3f, 1.5f, -2.85f), new Vector3(2.4f, 3f, 0.3f), wall);
        Box(h, new Vector3(2.3f, 1.5f, -2.85f), new Vector3(2.4f, 3f, 0.3f), wall);
        Box(h, new Vector3(0f, 2.7f, -2.85f), new Vector3(2.2f, 0.6f, 0.3f), wall);
        // Qisman qulagan tom
        var r1 = Box(h, new Vector3(0f, 3.5f, 1.3f), new Vector3(7.6f, 0.15f, 3.6f), roof, false);
        r1.transform.localRotation = Quaternion.Euler(-28f, 0f, 0f);
        var r2 = Box(h, new Vector3(-1.5f, 3.2f, -1.4f), new Vector3(4.2f, 0.15f, 3.4f), roof, false);
        r2.transform.localRotation = Quaternion.Euler(24f, 0f, 8f);
        // Ichida: stol va yashik
        Box(h, new Vector3(1.6f, 0.45f, 1.6f), new Vector3(1.4f, 0.08f, 0.8f), wood, false);
        foreach (float x in new[] { 1.05f, 2.15f })
        foreach (float z in new[] { 1.3f, 1.9f })
            Box(h, new Vector3(x, 0.22f, z), new Vector3(0.06f, 0.44f, 0.06f), wood, false);
        if (HasModel("wooden_crate_01")) PlaceModel("wooden_crate_01", h, new Vector3(-2.3f, 0.1f, 1.8f), 15f, 1f);
        // Ichki chiroq (xira, sariq)
        var lg = new GameObject("House Light");
        lg.transform.SetParent(h, false);
        lg.transform.localPosition = new Vector3(0f, 2.2f, 0.5f);
        var l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(1f, 0.7f, 0.4f);
        l.range = 7f;
        l.intensity = 2.5f;
    }

    static void BuildRadio(Transform level)
    {
        var go = new GameObject("Exfil Radio");
        go.transform.SetParent(level, false);
        go.transform.localPosition = new Vector3(3.6f, 0.08f, -3.2f);
        go.transform.localRotation = Quaternion.Euler(0f, 200f, 0f);
        var wood = Mat("TowerWood", new Color(0.5f, 0.36f, 0.22f), 0f, 0.1f, texture: "wood", tiling: Vector2.one);
        var dark = Mat("HQDark", new Color(0.1f, 0.11f, 0.13f), 0f, 0.5f, metallic: 0.7f);
        Box(go.transform, new Vector3(0f, 0.8f, 0f), new Vector3(1.3f, 0.08f, 0.7f), wood);
        foreach (float x in new[] { -0.55f, 0.55f })
        foreach (float z in new[] { -0.28f, 0.28f })
            Box(go.transform, new Vector3(x, 0.4f, z), new Vector3(0.07f, 0.8f, 0.07f), wood, false);
        Box(go.transform, new Vector3(0f, 1.02f, 0.05f), new Vector3(0.7f, 0.36f, 0.35f), dark, false);
        Box(go.transform, new Vector3(-0.15f, 1.05f, -0.13f), new Vector3(0.25f, 0.15f, 0.01f), Mat("RadioScreen", new Color(0.3f, 1f, 0.4f), 3f), false);
        Box(go.transform, new Vector3(0.25f, 1.5f, 0.1f), new Vector3(0.03f, 0.8f, 0.03f), dark, false);
        go.AddComponent<ExfilRadio>();
    }
}
