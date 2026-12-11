using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Vaqtinchalik: prefab ierarxiyasi va komponentlarini faylga yozadi (Infima/GLB tuzilishini o'rganish uchun).
public static class LowPolyInspect
{
    public static void Dump()
    {
        var sb = new StringBuilder();
        foreach (var path in new[]
        {
            "Assets/Infima Games/Low Poly Shooter Pack - Free Sample/Prefabs/P_LPSP_FP_CH.prefab",
            "Assets/Infima Games/Low Poly Shooter Pack - Free Sample/Prefabs/Weapons/P_LPSP_WEP_AR_01.prefab",
            "Assets/Infima Games/Low Poly Shooter Pack - Free Sample/Prefabs/Weapons/P_LPSP_WEP_Handgun_03.prefab",
            "Assets/ZombieBase/Models/LowPoly/Characters_Matt.glb",
            "Assets/ZombieBase/Models/LowPoly/Zombie_Ribcage.glb",
        })
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            sb.AppendLine("=== " + path + (go == null ? " (YO'Q)" : ""));
            if (go != null) Walk(go.transform, 0, sb);
            foreach (var a in AssetDatabase.LoadAllAssetsAtPath(path))
                if (a is AnimationClip c) sb.AppendLine($"  clip {c.name} legacy={c.legacy} len={c.length:F2}");
        }
        File.WriteAllText("inspect.txt", sb.ToString());
        Debug.Log("[Inspect] yozildi");
    }

    static void Walk(Transform t, int depth, StringBuilder sb)
    {
        sb.Append(new string(' ', depth * 2)).Append(t.name).Append(" p=").Append(t.localPosition.ToString("F3"))
          .Append(" r=").Append(t.localEulerAngles.ToString("F1")).Append(" s=").Append(t.localScale.ToString("F2")).Append(" [");
        foreach (var c in t.GetComponents<Component>())
        {
            if (c == null) { sb.Append("MISSING,"); continue; }
            if (c is Transform) continue;
            sb.Append(c.GetType().Name);
            if (c is Animator an && an.runtimeAnimatorController != null) sb.Append("(" + an.runtimeAnimatorController.name + ")");
            if (c is Animation am) sb.Append("(" + am.GetClipCount() + " klip)");
            sb.Append(',');
        }
        sb.AppendLine("]");
        bool bones = t.name.Contains("_l") || t.name.Contains("_r") || t.name.StartsWith("thumb") || t.name.StartsWith("index");
        if (depth > 14) return;
        foreach (Transform ch in t) Walk(ch, depth + 1, sb);
    }
}
