using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Barcha qurol modellarini bitta rasmga chizadi (qaysi model qaysi qurolga mosligini tanlash uchun).
public static class GunGallery
{
    public static void Render()
    {
        var paths = new List<string>();
        foreach (var g in AssetDatabase.FindAssets("t:Model", new[] { "Assets/ZombieBase/Models/Weapons" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.Contains("/Accessories/")) continue;
            paths.Add(p);
        }
        paths.Sort();
        const int cols = 6, cw = 320, ch = 180;
        int rows = Mathf.CeilToInt(paths.Count / (float)cols);
        var sheet = new Texture2D(cols * cw, rows * ch, TextureFormat.RGB24, false);
        var rt = new RenderTexture(cw, ch, 24);

        var camGo = new GameObject("GalleryCam");
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.58f, 0.62f);
        cam.orthographic = true;
        cam.targetTexture = rt;
        var lightGo = new GameObject("GalleryLight");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        lightGo.transform.rotation = Quaternion.Euler(40f, -60f, 0f);

        var log = new System.Text.StringBuilder();
        for (int i = 0; i < paths.Count; i++)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(paths[i]);
            var go = (GameObject)Object.Instantiate(prefab);
            go.transform.position = new Vector3(0f, 0f, 0f);
            var b = new Bounds();
            bool first = true;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (first) { b = r.bounds; first = false; }
                else b.Encapsulate(r.bounds);
            }
            // Eng uzun o'qni kameraga yon tomondan ko'rsatamiz
            Vector3 s = b.size;
            Vector3 viewDir = s.x >= s.z ? Vector3.forward : Vector3.right;
            cam.transform.position = b.center - viewDir * (b.extents.magnitude * 4f + 1f);
            cam.transform.rotation = Quaternion.LookRotation(viewDir);
            float longest = Mathf.Max(s.x, s.z);
            cam.orthographicSize = Mathf.Max(longest * 0.32f, s.y * 0.6f, 0.01f);
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = b.extents.magnitude * 10f + 10f;
            cam.Render();
            RenderTexture.active = rt;
            int col = i % cols, row = rows - 1 - i / cols;
            sheet.ReadPixels(new Rect(0, 0, cw, ch), col * cw, row * ch);
            RenderTexture.active = null;
            Object.DestroyImmediate(go);
            log.AppendLine($"{i}: {paths[i]}  size={s}");
        }
        sheet.Apply();
        Directory.CreateDirectory("Build");
        File.WriteAllBytes("Build/GunGallery.png", sheet.EncodeToPNG());
        File.WriteAllText("Build/GunGallery.txt", log.ToString());
        Debug.Log("[Gallery] " + paths.Count + " ta model chizildi");
        EditorApplication.Exit(0);
    }
}
