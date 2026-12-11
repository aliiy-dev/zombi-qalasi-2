using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

// Chiqarish (release) quvuri: Android APK va Windows o'rnatuvchisi.
// Har bir amal GUI menyusidan ham, buyruq satridan (-executeMethod) ham ishlaydi.
public static class ZombieBasePipeline
{
    const string AppId = "com.example.zombiqalasi2";
    const string ApkPath = "Dist/Android/ZombiQalasi2.apk";

    // ---------------------------------------------------------------- Android APK

    [MenuItem("Tools/Zombi Qal'asi/Android APK yig'ish")]
    public static void BuildAndroid() => BuildAndroidTo(ApkPath);

    public static void BuildAndroidFromCommandLine()
    {
        try
        {
            ZombieBaseBuilder.Build();          // sahnani qayta quradi
            bool ok = BuildAndroidTo(ApkPath);
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[APK] " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    // Telefon uchun teksturalarni kichraytirish: 2K teksturalar mobil xotira/bandwidth ni bo'g'adi.
    // Android platforma uchun alohida override qo'yamiz (kompyuter sifati o'zgarmaydi).
    static void OptimizeTexturesForAndroid()
    {
        var guids = AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/ZombieBase" });
        int changed = 0;
        try
        {
            AssetDatabase.StartAssetEditing();
            foreach (var g in guids)
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                var s = ti.GetPlatformTextureSettings("Android");
                // Zombi teksturalari asosiy dushman — aniqroq (2048), qolganlari 1024
                int cap = p.Contains("RealisticZombie") ? 2048 : 1024;
                if (s.overridden && s.maxTextureSize == cap) continue;
                s.overridden = true;
                s.maxTextureSize = cap;
                s.format = TextureImporterFormat.ASTC_6x6;
                s.compressionQuality = 50;
                ti.SetPlatformTextureSettings(s);
                ti.SaveAndReimport();
                changed++;
            }
        }
        finally { AssetDatabase.StopAssetEditing(); }
        Debug.Log($"[APK] Android teksturalari optimallashtirildi: {changed} ta (max 1024, ASTC)");
    }

    static bool BuildAndroidTo(string output)
    {
        OptimizeTexturesForAndroid();
        ConfigureAndroid();
        Directory.CreateDirectory(Path.GetDirectoryName(output));

        var opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/ZombieBase/Scenes/Main.unity" },
            locationPathName = output,
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.CompressWithLz4HC
        };
        var report = BuildPipeline.BuildPlayer(opts);
        bool ok = report.summary.result == BuildResult.Succeeded;
        Debug.Log(ok
            ? $"[APK] Tayyor: {output}  ({report.summary.totalSize / 1048576f:0.0} MB)"
            : $"[APK] XATO: {report.summary.result}");
        return ok;
    }

    static void ConfigureAndroid()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(android, AppId);
        PlayerSettings.companyName = "ZombiQalasi";
        PlayerSettings.productName = "Zombi Qal'asi 2";

        // ARM64 + IL2CPP — Google Play talabi
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        // Uzun (19:9, 20:9) ekranlarda letterbox bo'lmasin — to'liq ekrandan foydalanadi
        PlayerSettings.Android.maxAspectRatio = 2.6f;
        PlayerSettings.Android.renderOutsideSafeArea = true;
        // "Yarim ekran" xatosi: Unity 6 GameActivity Samsung'da yuzani noto'g'ri o'lchaydi.
        // Sinalgan eski Activity kirish nuqtasidan foydalanamiz va blit'ni Auto qilamiz.
        PlayerSettings.Android.applicationEntry = AndroidApplicationEntry.Activity;
        PlayerSettings.Android.blitType = AndroidBlitType.Auto;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;

        // APK (AAB emas) — telefonga to'g'ridan-to'g'ri o'rnatish uchun
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

        // Telefon uchun: yotiq ekran, ekran o'chmasin
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        // Faqat OpenGLES3 — Samsung Exynos (Note 10 kabi) qurilmalarida Vulkan yarim ekran / qora ekran berishi mumkin
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Medium);
    }

    // ---------------------------------------------------------------- Windows o'rnatuvchisi

    [MenuItem("Tools/Zombi Qal'asi/Windows installer yaratish")]
    public static void BuildInstaller()
    {
        if (!MakeInstaller()) EditorUtility.DisplayDialog("Zombi Qal'asi",
            "O'rnatuvchi yig'ilmadi. Konsolni tekshiring (Inno Setup 6 o'rnatilganmi?).", "OK");
    }

    public static void BuildInstallerFromCommandLine()
    {
        bool ok = MakeInstaller();
        if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
    }

    // To'liq Windows release: .exe + o'rnatuvchi
    [MenuItem("Tools/Zombi Qal'asi/To'liq Windows release (exe + installer)")]
    public static void BuildWindowsRelease()
    {
        ZombieBaseBuilder.BuildRelease();
        MakeInstaller();
    }

    public static void BuildWindowsReleaseFromCommandLine()
    {
        try
        {
            ZombieBaseBuilder.BuildRelease();
            bool ok = MakeInstaller();
            if (Application.isBatchMode) EditorApplication.Exit(ok ? 0 : 1);
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Release] " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    static bool MakeInstaller()
    {
        string root = Directory.GetCurrentDirectory();
        string iss = Path.Combine(root, "Installer", "ZombiQalasi.iss");
        if (!File.Exists(iss)) { Debug.LogError("[Installer] topilmadi: " + iss); return false; }
        if (!Directory.Exists(Path.Combine(root, "Dist", "ZombiQalasi")))
        {
            Debug.LogError("[Installer] Dist/ZombiQalasi yo'q — avval release .exe ni yig'ing.");
            return false;
        }

        string iscc = Path.Combine(
            System.Environment.GetFolderPath(System.Environment.SpecialFolder.LocalApplicationData),
            "Programs", "Inno Setup 6", "ISCC.exe");
        if (!File.Exists(iscc))
            iscc = @"C:\Program Files (x86)\Inno Setup 6\ISCC.exe";
        if (!File.Exists(iscc)) { Debug.LogError("[Installer] Inno Setup 6 topilmadi: " + iscc); return false; }

        var p = Process.Start(new ProcessStartInfo(iscc, $"\"{iss}\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = root
        });
        string so = p.StandardOutput.ReadToEnd();
        string se = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode == 0)
        {
            Debug.Log("[Installer] Tayyor: Dist/Installer/\n" + Tail(so));
            return true;
        }
        Debug.LogError($"[Installer] XATO ({p.ExitCode})\n{Tail(so)}\n{se}");
        return false;
    }

    static string Tail(string s, int lines = 12)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var a = s.TrimEnd().Split('\n');
        int start = Mathf.Max(0, a.Length - lines);
        return string.Join("\n", a, start, a.Length - start);
    }
}
