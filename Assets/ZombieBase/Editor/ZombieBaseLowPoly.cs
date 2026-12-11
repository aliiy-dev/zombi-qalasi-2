using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Zombi Qal'asi 2: xaritani shooter (low-poly, kunduzgi) uslubiga o'tkazish.
// Quaternius CC0 GLB modellari (Models/LowPoly/*.glb) bilan ko'cha muhiti.
public static partial class ZombieBaseBuilder
{
    // true — tekis ranglar, Quaternius GLB'lar; false — eski realistik (PolyHaven) ko'rinish
    static readonly bool FlatStyle = true;
    const string LowPolyDir = Root + "/Models/LowPoly";

    static bool HasGlb(string id) => File.Exists($"{LowPolyDir}/{id}.glb");

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static float TopOf(GameObject go) => go == null ? 0.9f : BoundsOf(go).max.y;

    // GLB modelini joylashtiradi. size — gorizontal eng katta o'lcham (byHeight bo'lsa balandlik), metrda.
    // Model yerga (pos.y) tushiriladi; collider — butun modelni o'rab turuvchi BoxCollider (NavMesh va o'qlar uchun).
    static GameObject Prop(string id, Transform parent, Vector3 pos, float rotY, float size, bool byHeight = false, bool collider = true)
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{LowPolyDir}/{id}.glb");
        if (src == null)
        {
            Debug.LogWarning("[LowPoly] GLB yo'q: " + id);
            return null;
        }
        var go = (GameObject)Object.Instantiate(src);
        go.name = id;
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        var b = BoundsOf(go);
        float ext = byHeight ? b.size.y : Mathf.Max(b.size.x, b.size.z);
        if (size > 0f && ext > 0.001f) go.transform.localScale *= size / ext;
        b = BoundsOf(go);

        if (collider)
        {
            var bc = go.AddComponent<BoxCollider>();
            var ls = go.transform.lossyScale;
            bc.center = go.transform.InverseTransformPoint(b.center);
            bc.size = new Vector3(b.size.x / ls.x, b.size.y / ls.y, b.size.z / ls.z);
        }
        foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>()) smr.updateWhenOffscreen = true;

        // Model pivoti markazda bo'lmasa ham, bounds markazi (XZ) aynan pos'ga, pasti yerga tushadi
        var rot = Quaternion.Euler(0f, rotY, 0f);
        go.transform.SetParent(parent, false);
        go.transform.localRotation = rot;
        go.transform.localPosition = pos - rot * new Vector3(b.center.x, b.min.y, b.center.z);
        return go;
    }

    // Tashqi hudud: tashlab ketilgan shahar chekkasi
    static void BuildLowPolyProps(Transform root, Transform[] spawns)
    {
        bool Free(Vector3 p, float margin, float minSpawnDist)
        {
            if (Blocked(p, margin)) return false;
            foreach (var s in spawns) if (Vector3.Distance(s.position, p) < minSpawnDist) return false;
            return true;
        }
        Vector3 RandomSpot(float minD, float maxD)
        {
            float a = R(0f, Mathf.PI * 2f), d = R(minD, maxD);
            return new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
        }

        // Mashinalar
        string[] cars = { "Vehicle_Pickup", "Vehicle_Sports", "Vehicle_Truck", "Vehicle_Pickup_Armored", "Vehicle_Sports_Armored", "Vehicle_Truck_Armored" };
        for (int i = 0, n = 0; i < 600 && n < 14; i++)
        {
            var p = RandomSpot(20f, 82f);
            if (!Free(p, 4f, 9f)) continue;
            string id = cars[n % cars.Length];
            Prop(id, root, p, R(0f, 360f), id.StartsWith("Vehicle_Truck") ? 6.5f : 4.6f);
            n++;
        }

        // Konteynerlar
        for (int i = 0, n = 0; i < 400 && n < 6; i++)
        {
            var p = RandomSpot(26f, 82f);
            if (!Free(p, 5f, 10f)) continue;
            Prop(n % 2 == 0 ? "Container_Green" : "Container_Red", root, p, R(0f, 360f), 6.1f);
            n++;
        }

        // Suv minorasi — uzoqdan ko'rinadigan mo'ljal
        for (int i = 0; i < 200; i++)
        {
            var p = RandomSpot(42f, 75f);
            if (!Free(p, 6f, 12f)) continue;
            Prop("Water_Tower", root, p, R(0f, 360f), 11f, byHeight: true);
            break;
        }

        // Mayda narsalar: (id, o'lcham, balandlik bo'yicha?, collider?)
        (string id, float size, bool byH, bool col)[] small =
        {
            ("Barrel", 0.95f, true, true), ("Barrel", 0.95f, true, true),
            ("Traffic_Barrier_1", 2.2f, false, true), ("Traffic_Barrier_2", 2.2f, false, true),
            ("Plastic_Barrier", 1.6f, false, true), ("Wheels_Stack", 1.0f, true, true),
            ("Pipes", 3f, false, true), ("Couch", 2f, false, true), ("Chest", 1.1f, false, true),
            ("Fire_Hydrant", 0.8f, true, false), ("Traffic_Cone_1", 0.6f, true, false), ("Traffic_Cone_2", 0.6f, true, false),
            ("Trash_Bag_1", 0.8f, false, false), ("Trash_Bag_2", 0.8f, false, false),
            ("Pallet", 1.3f, false, false), ("Pallet_Broken", 1.3f, false, false), ("Cinder_Block", 0.45f, false, false),
        };
        for (int i = 0, n = 0; i < 2500 && n < 90; i++)
        {
            var p = RandomSpot(17f, 86f);
            if (!Free(p, 2.6f, 6f)) continue;
            var s = small[rng.Next(small.Length)];
            Prop(s.id, root, p, R(0f, 360f), s.size, s.byH, s.col);
            n++;
        }

        // Aylana yo'l bo'ylab ko'cha chiroqlari (markazga qaragan)
        for (int k = 0; k < 10; k++)
        {
            float a = (k + 0.5f) / 10f * Mathf.PI * 2f;
            float r = 32f + Mathf.Sin(a * 3f) * 3f + Mathf.Sin(a * 7f) * 1.2f + 3.2f;
            var p = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
            if (!Free(p, 2.2f, 6f)) continue;
            Prop("Street_Lights", root, p, a * Mathf.Rad2Deg + 180f, 5.5f, byHeight: true);
        }

        // Shimoliy darvoza oldida shahar belgisi
        foreach (var p in new[] { new Vector3(7f, 0f, 21f), new Vector3(-7f, 0f, 21f), new Vector3(8f, 0f, 25f) })
        {
            if (!Free(p, 2.5f, 6f)) continue;
            Prop("Town_Sign", root, p, 180f, 2.6f, byHeight: true);
            break;
        }
    }
}

// Sahna skrinshotlari (oyna ochmasdan): -executeMethod ScenePreview.Shots → Preview/scene_*.png
public static class ScenePreview
{
    static float MaxY(GameObject g) { float m = -99f; foreach (var r in g.GetComponentsInChildren<Renderer>()) m = Mathf.Max(m, r.bounds.max.y); return m; }
    public static void Shots()
    {
        try
        {
            Directory.CreateDirectory("Preview");
            ZombieBaseBuilder.Build();
            var cam = new GameObject("PreviewCam").AddComponent<Camera>();
            cam.fieldOfView = 75f;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            cam.clearFlags = CameraClearFlags.Skybox;
            var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
            data.renderPostProcessing = true;

            void Shot(string name, Vector3 pos, Vector3 look)
            {
                cam.transform.position = pos;
                cam.transform.LookAt(look);
                LowPolyPreview.Save(cam, $"Preview/scene_{name}.png");
            }
            Shot("warmup", new Vector3(0f, 1.62f, -6f), new Vector3(0f, 1.4f, 4f));   // birinchi kadrda ambient hali tayyor emas
            Shot("base", new Vector3(0f, 1.62f, -6f), new Vector3(0f, 1.4f, 4f));
            Shot("base2", new Vector3(-9f, 7f, -11f), new Vector3(0f, 0f, 0f));
            Shot("gate", new Vector3(0f, 1.62f, -10f), new Vector3(0f, 1.2f, -40f));
            Shot("outside", new Vector3(18f, 1.7f, 18f), new Vector3(50f, 1f, 45f));
            Shot("overview", new Vector3(38f, 28f, -52f), Vector3.zero);
            Shot("top", new Vector3(0.1f, 150f, 0f), Vector3.zero);
            // Boshqa o'yinchilar (RemoteAvatar) har xil qurol bilan: yon va old tomondan
            var late = typeof(RemoteAvatar).GetMethod("LateUpdate", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            string[] ids = { "glock", "mp9", "nova", "ak47", "awp" };
            for (int i = 0; i < ids.Length; i++)
            {
                int wi = System.Array.FindIndex(WeaponDB.All, w => w.id == ids[i]);
                var av = RemoteAvatar.Create(i, "Test" + i);
                var pos = new Vector3(-4f + i * 2f, 0.08f, -8f);
                av.SetState(pos, 0f, 0f, wi, (byte)(i == 4 ? 4 : 0), 100f);
                var an = av.GetComponentInChildren<Animator>();
                if (an != null) { an.Rebind(); an.Play(i == 4 ? "Duck" : "Idle_Gun", 0, 0.3f); an.Update(0f); an.Update(0.05f); }
                late.Invoke(av, null);
                var gunGo = (GameObject)typeof(RemoteAvatar).GetField("gun", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(av);
                var hand = (Transform)typeof(RemoteAvatar).GetField("lpHand", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(av);
                Debug.Log($"[AV] {ids[i]} wi={wi} gun={(gunGo == null ? "null" : gunGo.name + " act=" + gunGo.activeInHierarchy + " pos=" + gunGo.transform.position + " r=" + gunGo.GetComponentsInChildren<Renderer>().Length + " s=" + gunGo.transform.lossyScale)} hand={(hand == null ? "null" : hand.name + " " + hand.position)} body={av.transform.Find("Body").localScale} posed={typeof(RemoteAvatar).GetMethod("MeshHeight", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { av.transform.Find("Body").gameObject })} head={av.transform.Find("Body").GetComponentsInChildren<Transform>().First(t => t.name == "Head").position.y} top={MaxY(av.gameObject)}");
            }
            Shot("avatars", new Vector3(0f, 1.5f, -3.5f), new Vector3(0f, 1.0f, -8f));
            Shot("avatars_side", new Vector3(6.5f, 1.4f, -7f), new Vector3(1f, 1.0f, -8f));
            Shot("avatar_close", new Vector3(-2.2f, 1.2f, -5.8f), new Vector3(-4f, 0.9f, -8f));
            {
                var av0 = Object.FindObjectsByType<RemoteAvatar>(FindObjectsSortMode.None).First(a => a.PeerId == 0);
                foreach (var t in av0.GetComponentsInChildren<Transform>())
                    if (t.name == "Middle1.R" || t.name == "Middle1.L" || t.name == "LowerArm.R" || t.name == "Head" || t.name == "Hips")
                        Debug.Log($"[BONE] {t.name} {t.position}");
                Debug.Log($"[BONE] state={av0.GetComponentInChildren<Animator>().GetCurrentAnimatorStateInfo(0).IsName("Idle_Gun")} root={av0.transform.position}");
            }
            Object.DestroyImmediate(cam.gameObject);
            Debug.Log("[ScenePreview] tayyor");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
