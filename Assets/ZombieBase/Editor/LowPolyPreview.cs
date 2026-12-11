using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editorda skrinshot: FP qo'llar har bir qurol bilan (oldi va yon tomondan), qahramonlar va zombilar.
// CLI: -executeMethod LowPolyPreview.Shots  → loyiha ildizidagi Preview/ papkasi
public static class LowPolyPreview
{
    const int W = 640, H = 400;

    public static void Shots()
    {
        Directory.CreateDirectory("Preview");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.3f;
        sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.65f);

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 75f;
        cam.nearClipPlane = 0.01f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.45f, 0.62f, 0.85f);
        camGo.transform.position = new Vector3(0f, 1.6f, 0f);

        var side = new GameObject("Side").AddComponent<Camera>();
        side.fieldOfView = 40f;
        side.nearClipPlane = 0.01f;
        side.clearFlags = CameraClearFlags.SolidColor;
        side.backgroundColor = new Color(0.8f, 0.8f, 0.8f);

        var gaGo = new GameObject("GA");
        var ga0 = gaGo.AddComponent<GameAssets>();
        ga0.litTemplate = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        typeof(GameAssets).GetProperty("I").SetValue(null, ga0);
        var rig = Object.Instantiate(Resources.Load<GameObject>("FPRig")).GetComponent<FPRig>();
        rig.Init(camGo.transform);
        foreach (var w in WeaponDB.All)
        {
            rig.Equip(w.id, w.cls == WeaponClass.Pistol);
            Simulate(rig, 1.2f, false);
            Save(cam, $"Preview/fp_{w.id}.png");
            side.transform.position = camGo.transform.position + new Vector3(1.1f, -0.15f, 0.35f);
            side.transform.LookAt(camGo.transform.position + new Vector3(0.1f, -0.2f, 0.35f));
            Save(side, $"Preview/side_{w.id}.png");
            side.transform.position = camGo.transform.position + new Vector3(-1.0f, -0.1f, 0.35f);
            side.transform.LookAt(camGo.transform.position + new Vector3(0.1f, -0.2f, 0.35f));
            Save(side, $"Preview/left_{w.id}.png");
            side.transform.position = camGo.transform.position + new Vector3(0f, 1.2f, 0.3f);
            side.transform.LookAt(camGo.transform.position + new Vector3(0f, -0.2f, 0.35f), Vector3.forward);
            Save(side, $"Preview/top_{w.id}.png");
            if (w.id == "m4a4" || w.id == "glock" || w.id == "awp")
            {
                Simulate(rig, 0.8f, true);
                Save(cam, $"Preview/aim_{w.id}.png");
            }
        }
        // Pichoq: zarbaning o'rtasidagi holat (WeaponController.UpdateRig bilan bir xil)
        var knife = KnifeView.Build(camGo.transform, rig.ArmMaterial);
        rig.gameObject.SetActive(false);
        foreach (float k in new[] { 0f, 0.5f, 0.9f })
        {
            Vector3 a = new Vector3(0.3f, -0.2f, 0.28f), bb = new Vector3(0.04f, -0.1f, 0.5f), c = new Vector3(-0.2f, -0.22f, 0.32f);
            knife.localPosition = k < 0.5f ? Vector3.Lerp(a, bb, k * 2f) : Vector3.Lerp(bb, c, (k - 0.5f) * 2f);
            knife.localRotation = Quaternion.Euler(15f - 10f * k, -35f + 80f * k, -60f + 110f * k);
            Save(cam, $"Preview/knife_{k:0.0}.png");
        }
        knife.localPosition = new Vector3(0f, -0.15f, 0.4f);
        knife.localRotation = Quaternion.identity;
        side.transform.position = camGo.transform.position + new Vector3(0.8f, -0.15f, 0.35f);
        side.transform.LookAt(camGo.transform.position + new Vector3(0f, -0.15f, 0.4f));
        Save(side, "Preview/knife_side.png");
        Object.DestroyImmediate(knife.gameObject);
        Object.DestroyImmediate(rig.gameObject);

        // Qahramonlar va zombilar
        cam.transform.position = new Vector3(0f, 1.2f, -4.2f);
        cam.transform.rotation = Quaternion.Euler(8f, 0f, 0f);
        float x = -3f;
        foreach (var ch in LowPolyBuild.Characters)
        {
            var p = Resources.Load<GameObject>("LP/" + ch);
            if (p == null) continue;
            var go = Object.Instantiate(p, new Vector3(x, 0f, 0f), Quaternion.Euler(0f, 180f, 0f));
            var an = go.GetComponent<Animator>();
            an.Play("Idle_Gun");
            an.Update(0.3f);
            x += 2f;
        }
        Save(cam, "Preview/characters.png");
        foreach (var g in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)) Object.DestroyImmediate(g.gameObject);

        // Zombilar (o'yindagi kabi ZombieModels + ZombieRig orqali)
        var zmGo = new GameObject("ZM");
        var ga = zmGo.AddComponent<GameAssets>();
        ga.litTemplate = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        ga.unlitTemplate = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
        typeof(GameAssets).GetProperty("I").SetValue(null, ga);
        var zm = zmGo.AddComponent<ZombieModels>();
        typeof(ZombieBaseBuilder).GetMethod("ConfigureZombieModels", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, new object[] { zm });
        x = -3.75f;
        foreach (var e in zm.entries)
        {
            var root = new GameObject("Z_" + e.kind).transform;
            root.position = new Vector3(x, 0f, 0f);
            root.rotation = Quaternion.Euler(0f, 180f, 0f);
            var zr = ZombieRig.Build(root, e, e.kind);
            if (zr.anim != null) foreach (AnimationState st in zr.anim) if (st.name.EndsWith("|Walk")) { st.clip.SampleAnimation(zr.anim.gameObject, 0.4f); break; }
            x += 1.5f;
        }
        cam.transform.position = new Vector3(0f, 1.3f, -5.2f);
        Save(cam, "Preview/zombies.png");
        Debug.Log("[Preview] tayyor");
    }

    // Qurol modellarining to'g'ri burchagini topish uchun: bir nechta variantni yon tomondan suratga oladi
    public static void Eulers()
    {
        Directory.CreateDirectory("Preview/eul");
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(45f, -30f, 0f);
        var cam = new GameObject("Cam").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.8f, 0.8f, 0.8f);
        cam.orthographic = true;
        cam.orthographicSize = 0.7f;
        cam.transform.position = new Vector3(3f, 0f, 0f);
        cam.transform.rotation = Quaternion.Euler(0f, -90f, 0f);   // +Z o'ngda ko'rinadi
        var eulers = new[] { new Vector3(0, 90, 0), new Vector3(0, -90, 0), new Vector3(90, 90, 0), new Vector3(0, 90, 90), new Vector3(0, 90, -90), new Vector3(-90, 90, 0), new Vector3(0, 0, 0), new Vector3(0, 180, 0), new Vector3(-90, 0, 0), new Vector3(90, 0, 0) };
        foreach (var path in new[] { "_Quaternius_UltimateGunPack/AssaultRifle_1.fbx", "_Quaternius_UltimateGunPack/Pistol_5.fbx" })
        {
            var p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/ZombieBase/Models/Weapons/" + path);
            for (int i = 0; i < eulers.Length; i++)
            {
                var go = Object.Instantiate(p);
                go.transform.rotation = Quaternion.Euler(eulers[i]);
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                float s = 1f / Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
                go.transform.localScale *= s;
                b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                go.transform.position -= b.center;
                Save(cam, $"Preview/eul/{Path.GetFileNameWithoutExtension(path)}_{i}.png");
                Object.DestroyImmediate(go);
            }
        }
        Debug.Log("[Preview] eulers tayyor");
    }

    static void Simulate(FPRig rig, float seconds, bool aim)
    {
        for (float t = 0f; t < seconds; t += 1f / 30f)
        {
            rig.Tick(0f, aim, false, false, 1f / 30f);
            rig.arms.Update(1f / 30f);
            if (rig.Current != null && rig.Current.animator != null) rig.Current.animator.Update(1f / 30f);
            rig.Place();
        }
    }

    internal static void Save(Camera cam, string path)
    {
        var rt = RenderTexture.GetTemporary(W, H, 24);
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        RenderTexture.ReleaseTemporary(rt);
        Object.DestroyImmediate(tex);
    }
}
