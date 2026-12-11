using UnityEngine;

public static class ArenaMap
{
    public static int Selection = 2;
    public static readonly string[] Names = { "Baza hovlisi", "Aloqa markazi", "Qumtepa (cho'l)" };
    public static void Cycle() => Selection = (Selection + 1) % Names.Length;
    public static int Current;          // hozir qurilgan xarita (Prepare belgilaydi)
    public static bool Desert => Current == 2;

    // Bomba nuqtalari: 0 = A, 1 = B
    public static Vector3[] Sites => Desert
        ? new[] { new Vector3(31, 0, 31), new Vector3(-31, 0, 33) }
        : new[] { new Vector3(12, 0, 7), new Vector3(-12, 0, 7) };

    // Hujumchi (T) janubda, himoyachi (CT) shimolda paydo bo'ladi
    public static Vector3 Spawn(bool attacker, int slot)
    {
        float x = (slot - 2) * (Desert ? 3f : 2.2f);
        float z = Desert ? (attacker ? -47f : 42f) : (attacker ? -9f : 9f);
        return OfflineMatch.Ground(new Vector3(x, 0, z));
    }

    // Botlar uchun himoya nuqtalari (CT): A, B va o'rta yo'lak
    public static Vector3 Hold(int slot)
    {
        var sites = Sites;
        if (slot == 4) return Desert ? new Vector3(0, 0, 30) : Vector3.zero;
        return sites[slot % 2] + new Vector3(slot < 2 ? -2 : 2, 0, slot < 2 ? 2 : -2);
    }

    public static void Prepare(GameManager gm)
    {
        Current = Selection;
        if (Selection == 0) return;
        var root = gm.navSurface.transform;
        for (int i = 0; i < root.childCount; i++) root.GetChild(i).gameObject.SetActive(false);
        foreach (var render in gm.HQ.GetComponentsInChildren<Renderer>()) render.enabled = false;
        foreach (var collider in gm.HQ.GetComponentsInChildren<Collider>()) collider.enabled = false;
        if (Selection == 2) BuildDesert(root);
        else BuildOffice(root);
        gm.navSurface.BuildNavMesh();
    }

    static void Box(Transform root, float x, float y, float z, float sx, float sy, float sz, Material m)
    {
        Shapes.Make(PrimitiveType.Cube, root, new Vector3(x, y, z), new Vector3(sx, sy, sz), m, true);
    }

    static void BuildOffice(Transform root)
    {
        var ground = GameAssets.Lit(new Color(0.29f, 0.32f, 0.31f));
        var wall = GameAssets.Lit(new Color(0.35f, 0.41f, 0.44f));
        var crates = GameAssets.Lit(new Color(0.46f, 0.32f, 0.18f));
        void B(float x, float y, float z, float sx, float sy, float sz, Material m) => Box(root, x, y, z, sx, sy, sz, m);
        B(0, -0.25f, 0, 62, 0.5f, 76, ground);
        B(-30, 2, 0, 1, 4, 76, wall); B(30, 2, 0, 1, 4, 76, wall);
        B(0, 2, -37, 60, 4, 1, wall); B(0, 2, 37, 60, 4, 1, wall);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            B(sign * 13, 2, 0, 1, 4, 16, wall); B(sign * 19, 2, 8, 11, 4, 1, wall);
            B(sign * 9, 0.8f, sign * 4, 3, 1.6f, 2, crates);
            B(sign * 18, 0.8f, -14, 3, 1.6f, 3, crates);
            B(sign * 5, 0.6f, sign * 19, 5, 1.2f, 1.5f, wall);
            B(sign * 17, 2.8f, 0, 8, 0.35f, 14, wall);
            B(sign * 20, 1.4f, -6, 1, 2.8f, 1, wall);
        }
        for (int i = 0; i < 3; i++) B(4 + i * 1.2f, 1.4f, 0, 1, 2.8f, 2, wall);
    }

    // "Qumtepa" — o'zimizning cho'l xaritamiz (CS uslubidagi mexanika: 2 nuqta, o'rta yo'lak, uzun va qisqa yo'llar).
    // Janub: hujumchilar bazasi; shimol: himoyachilar. Sharqda A (uzun yo'l + qisqa o'tish), g'arbda B (yopiq tunnel + o'rta eshik).
    static void BuildDesert(Transform root)
    {
        var sand = GameAssets.Lit(new Color(0.84f, 0.71f, 0.49f));
        var stone = GameAssets.Lit(new Color(0.88f, 0.78f, 0.58f));
        var stoneDark = GameAssets.Lit(new Color(0.74f, 0.61f, 0.42f));
        var trim = GameAssets.Lit(new Color(0.62f, 0.5f, 0.33f));
        var wood = GameAssets.Lit(new Color(0.56f, 0.39f, 0.21f));
        var woodDark = GameAssets.Lit(new Color(0.42f, 0.28f, 0.15f));
        var door = GameAssets.Lit(new Color(0.22f, 0.42f, 0.56f));
        var paint = GameAssets.Lit(new Color(0.85f, 0.32f, 0.12f), 0.15f);
        var tunnel = GameAssets.Lit(new Color(0.55f, 0.46f, 0.34f));
        var window = GameAssets.Lit(new Color(0.16f, 0.13f, 0.1f));
        void B(float x, float y, float z, float sx, float sy, float sz, Material m) => Box(root, x, y, z, sx, sy, sz, m);
        // Blok: x0..x1, z0..z1 oralig'idagi bino (balandligi h)
        void Block(float x0, float x1, float z0, float z1, float h, Material m)
        {
            B((x0 + x1) / 2, h / 2, (z0 + z1) / 2, x1 - x0, h, z1 - z0, m);
            B((x0 + x1) / 2, h + 0.15f, (z0 + z1) / 2, x1 - x0 + 0.3f, 0.3f, z1 - z0 + 0.3f, trim);
            // Bezak: pastki belbog' va qorong'i derazalar (kolliderisiz)
            float y = Mathf.Min(h - 1.6f, 3.6f);
            for (float x = x0 + 3.5f; x < x1 - 2f; x += 7f)
            {
                Shapes.Make(PrimitiveType.Cube, root, new Vector3(x, y, z0 - 0.06f), new Vector3(1.3f, 1.6f, 0.14f), window);
                Shapes.Make(PrimitiveType.Cube, root, new Vector3(x, y, z1 + 0.06f), new Vector3(1.3f, 1.6f, 0.14f), window);
            }
            for (float z = z0 + 3.5f; z < z1 - 2f; z += 7f)
            {
                Shapes.Make(PrimitiveType.Cube, root, new Vector3(x0 - 0.06f, y, z), new Vector3(0.14f, 1.6f, 1.3f), window);
                Shapes.Make(PrimitiveType.Cube, root, new Vector3(x1 + 0.06f, y, z), new Vector3(0.14f, 1.6f, 1.3f), window);
            }
            Shapes.Make(PrimitiveType.Cube, root, new Vector3((x0 + x1) / 2, 0.35f, (z0 + z1) / 2), new Vector3(x1 - x0 + 0.16f, 0.7f, z1 - z0 + 0.16f), trim);
        }
        void Crate(float x, float z, float s, int stack = 1)
        {
            for (int i = 0; i < stack; i++) B(x, s / 2 + i * s, z, s, s, s, i % 2 == 0 ? wood : woodDark);
        }

        // Yer va chegara devorlari
        B(0, -0.25f, -2, 104, 0.5f, 118, sand);
        B(-51.5f, 4, -2, 3, 8, 118, stoneDark); B(51.5f, 4, -2, 3, 8, 118, stoneDark);
        B(0, 4, -59.5f, 104, 8, 3, stoneDark); B(0, 4, 55.5f, 104, 8, 3, stoneDark);

        // Bloklar (yo'laklar orasidagi binolar)
        Block(5, 32, -38, 8, 7, stone);       // o'rta va uzun A orasida
        Block(5, 18, 14, 34, 6.5f, stoneDark);// qisqa A va himoya bazasi orasida
        Block(-32, -5, -38, 22, 7.5f, stone); // o'rta va B tunnel orasida
        Block(-18, -5, 28, 34, 6, stoneDark); // o'rta eshik va himoya bazasi orasida
        Block(18, 50, 44, 54, 8, stone);      // A nuqta orqasi
        Block(-50, -18, 44, 54, 8, stone);    // B nuqta orqasi
        Block(-18, 18, 50, 54, 8, stoneDark); // himoya bazasi orqasi
        Block(44, 50, -38, 44, 8, stoneDark); // uzun A sharqi
        Block(-50, -44, -38, 44, 8, stoneDark);// B tunnel g'arbi
        Block(-50, -40, -58, -38, 6, stone);  // hujum bazasi burchaklari
        Block(40, 50, -58, -38, 6, stone);

        // B tunnel tomi (yopiq yo'lak) va kirish ravog'i
        B(-38, 4.3f, -12, 12, 0.6f, 40, tunnel);
        B(-38, 5.6f, -32.5f, 12, 2, 1, stoneDark);
        B(-38, 5.6f, 8.5f, 12, 2, 1, stoneDark);

        // O'rta yo'lakdagi qo'sh eshik (tor o'tish joyi)
        B(-3.6f, 2, 0, 2.8f, 4, 0.6f, door);
        B(3.6f, 2, 0, 2.8f, 4, 0.6f, door);
        B(0, 4.4f, 0, 10, 0.8f, 0.8f, stoneDark);
        // Uzun A dagi darvoza
        B(34.2f, 2.2f, -6, 4.4f, 4.4f, 0.6f, door);
        B(41.8f, 2.2f, -6, 4.4f, 4.4f, 0.6f, door);
        B(38, 4.8f, -6, 12, 0.8f, 0.8f, stoneDark);

        // Hujum bazasi to'siqlari
        Crate(-12, -44, 1.4f, 2); Crate(10, -42, 1.4f); Crate(26, -46, 1.6f, 2); Crate(-28, -45, 1.4f);
        B(0, 0.7f, -40, 6, 1.4f, 1.2f, stoneDark);
        // O'rta
        Crate(-3, -18, 1.2f); Crate(3.2f, 16, 1.3f, 2); B(-2.5f, 0.6f, 25, 3, 1.2f, 1.2f, stoneDark);
        // Uzun A
        Crate(36, -26, 1.5f, 2); Crate(41, 12, 1.4f); B(38, 0.75f, 24, 6, 1.5f, 1.2f, stoneDark);
        // Qisqa A o'tish joyi
        Crate(12, 11, 1.2f); Crate(27, 9.5f, 1.3f);
        // A nuqta
        Crate(26, 34, 1.6f, 2); Crate(36, 28, 1.6f); Crate(37.6f, 28, 1.6f); Crate(31, 39, 1.4f);
        B(22, 1, 27, 1.2f, 2, 6, stoneDark); B(40, 0.6f, 38, 5, 1.2f, 1.2f, stoneDark);
        // B nuqta
        Crate(-26, 30, 1.6f, 2); Crate(-36, 36, 1.6f); Crate(-37.6f, 36, 1.6f, 2); Crate(-30, 40, 1.4f);
        B(-40, 1, 26, 1.2f, 2, 6, stoneDark); B(-22, 0.7f, 38, 4, 1.4f, 1.2f, stoneDark);
        // B tunnel ichidagi yashik
        Crate(-35, -6, 1.3f); Crate(-41, 4, 1.3f);
        // Himoya bazasi
        Crate(-8, 40, 1.4f); Crate(9, 38, 1.4f, 2); B(0, 0.7f, 36.5f, 5, 1.4f, 1.2f, stoneDark);

        // Nuqtalar: yerga bo'yalgan belgi va devordagi harf
        var sites = Sites;
        string[] letters = { "A", "B" };
        for (int i = 0; i < 2; i++)
        {
            var mark = Shapes.Make(PrimitiveType.Cylinder, root, sites[i] + Vector3.up * 0.02f, new Vector3(5, 0.01f, 5), paint);
            mark.name = "Site" + letters[i];
            var label = new GameObject("Belgi " + letters[i]);
            label.transform.SetParent(root, false);
            label.transform.localPosition = sites[i] + new Vector3(0, 4.2f, 0);
            var text = label.AddComponent<TextMesh>();
            text.text = letters[i];
            text.fontSize = 120; text.characterSize = 0.06f;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = new Color(0.85f, 0.25f, 0.08f);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null) { text.font = font; label.GetComponent<MeshRenderer>().sharedMaterial = font.material; }
            label.AddComponent<Billboard>();
        }
    }
}

// Matn doim kameraga qarab turadi
public sealed class Billboard : MonoBehaviour
{
    void LateUpdate()
    {
        var cam = Camera.main;
        if (cam != null) transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
    }
}
