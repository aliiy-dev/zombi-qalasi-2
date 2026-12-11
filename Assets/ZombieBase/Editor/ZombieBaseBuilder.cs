using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Butun o'yin sahnasini kod orqali quradi: Tools > Zombi Qal'asi > Sahnani qayta qurish
// Agar Assets/ZombieBase/Textures ichida teksturalar bo'lsa, ular avtomatik ishlatiladi.
public static partial class ZombieBaseBuilder
{
    public const string Root = "Assets/ZombieBase";
    public const string ScenePath = Root + "/Scenes/Main.unity";
    const string MatDir = Root + "/Materials";
    const string TexDir = Root + "/Textures";

    static System.Random rng;

    [MenuItem("Tools/Zombi Qal'asi/Sahnani qayta qurish")]
    public static void BuildMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Build();
    }

    public static void BuildFromCommandLine()
    {
        try
        {
            Build();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    // Sahnani quradi va Windows uchun .exe yig'adi: Build/ZombiQalasi.exe
    [MenuItem("Tools/Zombi Qal'asi/Windows uchun .exe yig'ish")]
    public static void BuildWindowsPlayer() => BuildWindowsPlayerTo("Build/ZombiQalasi.exe");

    // Ulashish uchun alohida papkaga: Release/ZombiQalasi.exe
    // Editorni yopmaydigan variant (GUI menyusi uchun)
    public static void BuildRelease()
    {
        Build();
        BuildWindowsPlayerTo("Dist/ZombiQalasi2/ZombiQalasi2.exe");
    }

    public static void BuildReleaseFromCommandLine()
    {
        try
        {
            BuildRelease();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    // Test nusxasi: Dist/Test/ — muallif ochib o'ynayotgan Dist/ZombiQalasi2 ga tegmaydi
    public static void BuildTestFromCommandLine()
    {
        try { Build(); BuildWindowsPlayerTo("Dist/Test/ZombiQalasi2.exe"); EditorApplication.Exit(0); }
        catch (System.Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
    }

    static void BuildWindowsPlayerTo(string output)
    {
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultIsNativeResolution = true;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
        // Faqat DirectX 11: DirectX 12 va DirectStorage fayllari o'yinga qo'shilmaydi (~6 MB tejaladi)
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.Standalone, ManagedStrippingLevel.Medium);
        OptimizeAssets();
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.CompressWithLz4HC,
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log($"[ZombieBase] Build natijasi: {report.summary.result}, xatolar: {report.summary.totalErrors}");
    }

    // Web (brauzer) versiyasi: WebBuild/ZombiQalasi/index.html. Ishga tushirish: Unity ... -buildTarget WebGL -executeMethod ZombieBaseBuilder.BuildWebGLFromCommandLine
    [MenuItem("Tools/Zombi Qal'asi/Web (WebGL) versiyani yig'ish")]
    public static void BuildWebGL()
    {
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Brotli;
        PlayerSettings.WebGL.decompressionFallback = true;   // server sozlamasiz har qanday saytda ishlaydi
        PlayerSettings.WebGL.template = "PROJECT:ZombiQalasi";
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.SetManagedStrippingLevel(UnityEditor.Build.NamedBuildTarget.WebGL, ManagedStrippingLevel.Medium);
        OptimizeAssets();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "WebBuild/ZombiQalasi",
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });
        Debug.Log($"[ZombieBase] WebGL natijasi: {report.summary.result}, xatolar: {report.summary.totalErrors}, hajm: {report.summary.totalSize / 1048576f:0.0} MB");
    }

    public static void BuildWebGLFromCommandLine()
    {
        try
        {
            Build();
            BuildWebGL();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    // Hajmni kamaytirish: teksturalar 1024 px + Crunch siqish, ovozlar Vorbis mono
    static void OptimizeAssets()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture", new[] { Root }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
            // Normal xaritalar (.exr bo'lsa ham) siqiladi; faqat HDRI osmon siqilmaydi
            bool hdr = p.EndsWith(".hdr") || (p.EndsWith(".exr") && ti.textureType != TextureImporterType.NormalMap);
            int max = 1024;
            if (ti.maxTextureSize == max && ti.crunchedCompression == !hdr && ti.textureCompression == TextureImporterCompression.Compressed && ti.compressionQuality == 40) continue;
            ti.maxTextureSize = max;
            ti.textureCompression = TextureImporterCompression.Compressed;
            ti.crunchedCompression = !hdr;
            ti.compressionQuality = 40;
            ti.SaveAndReimport();
        }
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { Root }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(p) is AudioImporter ai)) continue;
            var s = ai.defaultSampleSettings;
            if (ai.forceToMono && s.compressionFormat == AudioCompressionFormat.Vorbis) continue;
            ai.forceToMono = true;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.5f;
            s.sampleRateSetting = AudioSampleRateSetting.OptimizeSampleRate;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            ai.defaultSampleSettings = s;
            ai.SaveAndReimport();
        }
    }

    public static void BuildAllFromCommandLine()
    {
        try
        {
            Build();
            BuildWindowsPlayer();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    public static void Build()
    {
        rng = new System.Random(42);
        EnsureLayer(Layers.Player, "Player");
        EnsureLayer(Layers.Zombie, "Zombie");
        EnsureLayer(Layers.Building, "Building");
        EnsureFolder(Root, "Scenes");
        EnsureFolder(Root, "Materials");
        EnsureFolder(Root, "Settings");
        PrepareTextures();
        PrepareModels();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        SetupLighting();

        var level = new GameObject("Level").transform;
        var surface = level.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = ~((1 << Layers.Player) | (1 << Layers.Zombie) | (1 << Layers.Building) | (1 << Layers.IgnoreRaycast));

        var spawns = BuildSpawnPoints();
        BuildTerrain(level);
        BuildBase(level);
        BuildStations(level);
        BuildLandmarks(level, out var landingZone);
        BuildOutskirts(level, spawns);
        BuildRadio(level);
        var hq = BuildHQ();
        var player = BuildPlayer();
        BuildManagers(player, hq, surface, spawns);
        Object.FindAnyObjectByType<RoundManager>().landingZone = landingZone;
        BuildPostProcessing();

        // Eslatma: static batching o'chirildi — u o'yin hajmini ~200 MB ga oshirardi (SRP Batcher yetarli)

        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[ZombieBase] Sahna tayyor: " + ScenePath);
    }

    // ---------------- Materiallar ----------------

    static Material Mat(string name, Color c, float emission = 0f, float smoothness = 0.2f, string shader = "Universal Render Pipeline/Lit",
        string texture = null, Vector2? tiling = null, float metallic = 0f)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(m, path);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (FlatStyle)
        {
            // Low-poly uslub: tekis rang, tekstura va normal map yo'q (eski asset'lardan ham tozalanadi)
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", null);
            if (m.HasProperty("_BumpMap")) m.SetTexture("_BumpMap", null);
            m.DisableKeyword("_NORMALMAP");
        }
        else if (texture != null) ApplyTextures(m, texture, tiling ?? Vector2.one);
        EditorUtility.SetDirty(m);
        return m;
    }

    // Poly Haven uslubidagi teksturalar: *_diff*, *_nor_gl* (normal), *_rough* fayllar
    static void ApplyTextures(Material m, string folder, Vector2 tiling)
    {
        string dir = $"{TexDir}/{folder}";
        if (!AssetDatabase.IsValidFolder(dir)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { dir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string f = Path.GetFileNameWithoutExtension(p).ToLower();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (f.Contains("_diff") || f.Contains("_col"))
            {
                m.SetTexture("_BaseMap", tex);
                m.SetTextureScale("_BaseMap", tiling);
            }
            else if (f.Contains("_nor"))
            {
                m.SetTexture("_BumpMap", tex);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
        }
    }

    static void PrepareTextures()
    {
        if (!AssetDatabase.IsValidFolder(TexDir)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(p) as TextureImporter;
            if (imp == null) continue;
            string f = Path.GetFileNameWithoutExtension(p).ToLower();
            bool changed = false;
            if (f.Contains("_nor") && imp.textureType != TextureImporterType.NormalMap)
            {
                imp.textureType = TextureImporterType.NormalMap;
                changed = true;
            }
            if (imp.anisoLevel < 8)
            {
                imp.anisoLevel = 8;
                changed = true;
            }
            if (changed) imp.SaveAndReimport();
        }
    }

    // ---------------- Yoritish ----------------

    // Shooter (Infima Low Poly) uslubi: kunduzgi quyosh, procedural osmon, yorqin ambient, ingichka tuman
    static void SetupLighting()
    {
        var sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetFloat("_SunSize", 0.035f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetFloat("_AtmosphereThickness", 0.85f);
        sky.SetColor("_SkyTint", new Color(0.52f, 0.6f, 0.72f));
        sky.SetColor("_GroundColor", new Color(0.42f, 0.44f, 0.42f));
        sky.SetFloat("_Exposure", 1.25f);
        string skyPath = MatDir + "/DaySky.mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(skyPath) != null) AssetDatabase.DeleteAsset(skyPath);
        AssetDatabase.CreateAsset(sky, skyPath);
        RenderSettings.skybox = sky;

        bool mobileLight = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.66f, 0.74f, 0.88f);
        RenderSettings.ambientEquatorColor = new Color(0.58f, 0.6f, 0.6f);
        RenderSettings.ambientGroundColor = new Color(0.36f, 0.34f, 0.3f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0045f;
        RenderSettings.fogColor = new Color(0.7f, 0.78f, 0.86f);

        var sunGo = new GameObject("Sun");
        var l = sunGo.AddComponent<Light>();
        l.type = LightType.Directional;
        l.color = new Color(1f, 0.95f, 0.86f);
        l.intensity = 1.3f;
        l.shadows = mobileLight ? LightShadows.None : LightShadows.Soft;
        l.shadowStrength = 0.75f;
        sunGo.transform.rotation = Quaternion.Euler(50f, -35f, 0f);
        RenderSettings.sun = l;
    }

    static void BuildPostProcessing()
    {
        string path = Root + "/Settings/PostProcess.asset";
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);
        
        // Telefonda og'ir post-effektlarni kamaytiramiz (Android build)
        bool mobile = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android;

        // Kunduzgi toza shooter ko'rinishi: yengil bloom, film grain/chromatic yo'q. Bloom telefonda o'chiriladi.
        if (!mobile)
        {
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.value = 0.35f;
            bloom.threshold.value = 1.1f;
            bloom.scatter.value = 0.6f;
            bloom.highQualityFiltering.value = false;
        }

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.value = 0.14f;
        vignette.smoothness.value = 0.5f;
        vignette.color.value = Color.black;

        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.value = mobile ? 0.45f : 0.3f;
        color.contrast.value = 10f;
        color.saturation.value = 10f;
        color.colorFilter.value = Color.white;

        var tone = profile.Add<Tonemapping>(true);
        tone.mode.value = TonemappingMode.ACES;

        foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        EditorUtility.SetDirty(profile);
        var go = new GameObject("PostProcess");
        var v = go.AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = profile;
    }

    // ---------------- Xarita ----------------

    static GameObject Box(Transform parent, Vector3 pos, Vector3 size, Material m, bool collider = true, float rotY = 0f, string name = null) =>
        Shapes.Make(PrimitiveType.Cube, parent, pos, size, m, collider, new Vector3(0f, rotY, 0f), name);

    static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

    static void BuildBase(Transform level)
    {
        var baseRoot = new GameObject("Base").transform;
        baseRoot.SetParent(level, false);

        var floor = Mat("Concrete", new Color(0.55f, 0.55f, 0.53f), 0f, 0.15f, texture: "concrete", tiling: new Vector2(8f, 8f));
        if (!AssetDatabase.IsValidFolder(TexDir + "/concrete")) floor = Mat("Concrete", new Color(0.32f, 0.32f, 0.31f), 0f, 0.15f);
        Box(baseRoot, new Vector3(0f, 0.04f, 0f), new Vector3(26f, 0.08f, 26f), floor, true, 0f, "Floor");

        var wall = Mat("BaseWall", new Color(0.6f, 0.58f, 0.55f), 0f, 0.1f, texture: "brick", tiling: new Vector2(4f, 1f));
        if (!AssetDatabase.IsValidFolder(TexDir + "/brick")) wall = Mat("BaseWall", new Color(0.36f, 0.33f, 0.3f), 0f, 0.1f);
        var trim = Mat("WallTrim", new Color(0.18f, 0.18f, 0.19f), 0f, 0.3f);
        foreach (float s in new[] { -1f, 1f })
        {
            foreach (float side in new[] { -8f, 8f })
            {
                Box(baseRoot, new Vector3(side, 1.3f, 13f * s), new Vector3(10f, 2.6f, 0.6f), wall);
                Box(baseRoot, new Vector3(13f * s, 1.3f, side), new Vector3(0.6f, 2.6f, 10f), wall);
                Box(baseRoot, new Vector3(side, 2.65f, 13f * s), new Vector3(10.1f, 0.12f, 0.7f), trim, false);
                Box(baseRoot, new Vector3(13f * s, 2.65f, side), new Vector3(0.7f, 0.12f, 10.1f), trim, false);
            }
            foreach (float s2 in new[] { -1f, 1f })
                Box(baseRoot, new Vector3(13f * s, 1.6f, 13f * s2), new Vector3(1.2f, 3.2f, 1.2f), trim);
            // Darvoza ustunlari
            foreach (float g in new[] { -3.2f, 3.2f })
            {
                Box(baseRoot, new Vector3(g, 1.6f, 13f * s), new Vector3(0.7f, 3.2f, 0.9f), trim);
                Box(baseRoot, new Vector3(13f * s, 1.6f, g), new Vector3(0.9f, 3.2f, 0.7f), trim);
            }
        }

        // Realistik 3D panohlar: harbiy yashiklar, bochkalar va beton to'siqlar
        if (HasModel("old_military_crate"))
        {
            PlaceModel("old_military_crate", baseRoot, new Vector3(-5.5f, 0.08f, -8.5f), 12f, 1.1f);
            PlaceModel("wooden_crate_01", baseRoot, new Vector3(5.5f, 0.08f, -8.5f), -8f, 1.2f);
            PlaceModel("wooden_crate_01", baseRoot, new Vector3(5.2f, 0.95f, -8.4f), 30f, 0.85f);
            PlaceModel("Barrel_01", baseRoot, new Vector3(-8.5f, 0.08f, -4f), 0f, 1.1f);
            PlaceModel("Barrel_01", baseRoot, new Vector3(-7.7f, 0.08f, -4.2f), 45f, 1.0f);
            PlaceModel("Barrel_01", baseRoot, new Vector3(8.2f, 0.08f, 3.5f), 15f, 1.05f);
            PlaceModel("concrete_road_barrier", baseRoot, new Vector3(-8f, 0.08f, 4.2f), 85f, 1.0f);
        }
        else if (FlatStyle && HasGlb("Chest"))
        {
            Prop("Chest", baseRoot, new Vector3(-5.5f, 0.08f, -8.5f), 12f, 1.1f);
            Prop("Wheels_Stack", baseRoot, new Vector3(5.5f, 0.08f, -8.5f), -8f, 1.0f, byHeight: true);
            Prop("Pallet", baseRoot, new Vector3(6.6f, 0.08f, -7.2f), 30f, 1.3f, collider: false);
            Prop("Barrel", baseRoot, new Vector3(-8.5f, 0.08f, -4f), 0f, 0.95f, byHeight: true);
            Prop("Barrel", baseRoot, new Vector3(-7.7f, 0.08f, -4.3f), 45f, 0.95f, byHeight: true);
            Prop("Barrel", baseRoot, new Vector3(8.2f, 0.08f, 3.5f), 15f, 0.95f, byHeight: true);
            Prop("Traffic_Barrier_1", baseRoot, new Vector3(-8f, 0.08f, 4.2f), 85f, 2.2f);
            Prop("Cinder_Block", baseRoot, new Vector3(-10.5f, 0.08f, -10.5f), 20f, 0.45f, collider: false);
            Prop("Cinder_Block", baseRoot, new Vector3(-10f, 0.08f, -10.9f), 70f, 0.45f, collider: false);
            Prop("Trash_Bag_1", baseRoot, new Vector3(10.2f, 0.08f, -11.2f), 0f, 0.8f, collider: false);
        }
        else
        {
            var crate = Mat("Crate", new Color(0.55f, 0.45f, 0.35f), 0f, 0.1f, texture: "wood", tiling: Vector2.one);
            if (!AssetDatabase.IsValidFolder(TexDir + "/wood")) crate = Mat("Crate", new Color(0.35f, 0.25f, 0.15f), 0f, 0.1f);
            var sand = Mat("Sandbag", new Color(0.4f, 0.36f, 0.27f), 0f, 0.05f);
            Box(baseRoot, new Vector3(-5.5f, 0.55f, -8.5f), new Vector3(1.1f, 1.1f, 1.1f), crate, true, 12f);
            Box(baseRoot, new Vector3(5.5f, 0.55f, -8.5f), new Vector3(1.1f, 1.1f, 1.1f), crate, true, -8f);
            Box(baseRoot, new Vector3(5.2f, 1.4f, -8.4f), new Vector3(0.7f, 0.6f, 0.7f), crate, true, 30f);
            for (int i = 0; i < 3; i++)
            {
                Shapes.Make(PrimitiveType.Capsule, baseRoot, new Vector3(-9f + i * 0.9f, 0.3f, -4f), new Vector3(0.5f, 0.45f, 0.5f), sand, false, new Vector3(0f, 0f, 90f));
                Shapes.Make(PrimitiveType.Capsule, baseRoot, new Vector3(8f + i * 0.9f, 0.3f, 3.5f), new Vector3(0.5f, 0.45f, 0.5f), sand, false, new Vector3(0f, 0f, 90f));
            }
        }

        // Baza ichidagi chiroqlar
        foreach (var p in new[] { new Vector3(-11f, 2.9f, 0f), new Vector3(11f, 2.9f, -1f), new Vector3(0f, 2.9f, 11f), new Vector3(0f, 2.9f, -11f) })
            Lamp(baseRoot, p, new Color(1f, 0.8f, 0.55f), 16f, 5f, false);
    }

    static void Lamp(Transform parent, Vector3 pos, Color color, float range, float intensity, bool pole, bool shadows = false)
    {
        if (pole) Box(parent, new Vector3(pos.x, pos.y * 0.5f, pos.z), new Vector3(0.15f, pos.y, 0.15f), Mat("Pole", new Color(0.1f, 0.1f, 0.1f), 0f, 0.4f));
        Box(parent, pos + Vector3.up * 0.1f, new Vector3(0.4f, 0.15f, 0.4f), Mat("LampGlow", new Color(1f, 0.8f, 0.55f), 4f), false);
        var go = new GameObject("Light");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.range = range;
        l.intensity = intensity;
        l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
    }

    static void BuildStations(Transform level)
    {
        var stations = new GameObject("Stations").transform;
        stations.SetParent(level, false);
        var board = Mat("Chalkboard", new Color(0.1f, 0.12f, 0.1f), 0f, 0.05f);
        var frame = Mat("BoardFrame", new Color(0.25f, 0.17f, 0.1f), 0f, 0.1f);

        void WallBuyAt(string id, Vector3 pos, float rotY)
        {
            var go = new GameObject("WallBuy " + id);
            go.transform.SetParent(stations, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            Box(go.transform, new Vector3(0f, 1.45f, 0f), new Vector3(1.9f, 1.15f, 0.1f), board);
            Box(go.transform, new Vector3(0f, 1.45f, 0.02f), new Vector3(2.05f, 1.3f, 0.08f), frame, false);
            go.AddComponent<WallBuy>().weaponId = id;
        }
        WallBuyAt("mp9", new Vector3(-8f, 0f, 12.62f), 0f);
        WallBuyAt("m4a4", new Vector3(8f, 0f, 12.62f), 0f);
        WallBuyAt("usp", new Vector3(-8f, 0f, -12.62f), 180f);
        WallBuyAt("nova", new Vector3(8f, 0f, -12.62f), 180f);
        WallBuyAt("deagle", new Vector3(-12.62f, 0f, -8f), -90f);
        WallBuyAt("ak47", new Vector3(-12.62f, 0f, 8f), -90f);

        void PerkAt(PerkType perk, Vector3 pos, float rotY)
        {
            var d = PerkDB.Get(perk);
            var go = new GameObject("Perk " + d.name);
            go.transform.SetParent(stations, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f);
            var body = Mat("Perk_" + perk, d.color * 0.7f, 0f, 0.5f);
            var glow = Mat("PerkGlow_" + perk, d.color, 1.6f);
            var metalDark = Mat("StationMetal", new Color(0.11f, 0.11f, 0.13f), 0f, 0.45f, metallic: 0.55f);
            var slotDark = Mat("PerkSlot", new Color(0.04f, 0.04f, 0.05f), 0f, 0.2f);
            // Asos plinth + oyoqlar
            Box(go.transform, new Vector3(0f, 0.1f, 0f), new Vector3(1.25f, 0.2f, 1.0f), metalDark);
            foreach (float lx in new[] { -0.48f, 0.48f })
                foreach (float lz in new[] { -0.38f, 0.38f })
                    Box(go.transform, new Vector3(lx, 0.02f, lz), new Vector3(0.14f, 0.04f, 0.14f), metalDark);
            // Tana (ingichkaroq, chekkalari trim)
            Box(go.transform, new Vector3(0f, 1.2f, 0f), new Vector3(1.02f, 1.95f, 0.78f), body);
            Box(go.transform, new Vector3(-0.52f, 1.2f, 0f), new Vector3(0.08f, 1.98f, 0.82f), metalDark);
            Box(go.transform, new Vector3(0.52f, 1.2f, 0f), new Vector3(0.08f, 1.98f, 0.82f), metalDark);
            // Yon glow chiziqlar
            Box(go.transform, new Vector3(-0.47f, 1.2f, -0.4f), new Vector3(0.05f, 1.7f, 0.03f), glow, false);
            Box(go.transform, new Vector3(0.47f, 1.2f, -0.4f), new Vector3(0.05f, 1.7f, 0.03f), glow, false);
            // Ekran + dispenser slot
            Box(go.transform, new Vector3(0f, 1.6f, -0.4f), new Vector3(0.72f, 0.62f, 0.02f), glow, false);
            Box(go.transform, new Vector3(0f, 0.55f, -0.4f), new Vector3(0.55f, 0.22f, 0.04f), slotDark, false);
            // Qiya tepa kozirek (canopy)
            var canopy = Box(go.transform, new Vector3(0f, 2.28f, -0.18f), new Vector3(1.3f, 0.12f, 1.05f), glow, false);
            canopy.transform.localRotation = Quaternion.Euler(-20f, 0f, 0f);
            Box(go.transform, new Vector3(0f, 2.18f, 0f), new Vector3(1.22f, 0.18f, 0.9f), metalDark);
            go.AddComponent<PerkMachine>().perk = perk;
        }
        PerkAt(PerkType.IronSkin, new Vector3(12.1f, 0f, -9f), 90f);
        PerkAt(PerkType.FastHands, new Vector3(12.1f, 0f, -5.5f), 90f);
        PerkAt(PerkType.DoubleTap, new Vector3(12.1f, 0f, 5.5f), 90f);
        PerkAt(PerkType.WindRunner, new Vector3(12.1f, 0f, 9f), 90f);
        PerkAt(PerkType.ThirdHand, new Vector3(-12.1f, 0f, -4.5f), -90f);

        // Qurol kuchaytirish stansiyasi
        var up = new GameObject("Upgrade Station");
        up.transform.SetParent(stations, false);
        up.transform.localPosition = new Vector3(-9f, 0f, 9f);
        up.transform.localRotation = Quaternion.Euler(0f, -45f, 0f);
        var purple = Mat("UpgradeBody", new Color(0.16f, 0.1f, 0.22f), 0f, 0.6f, metallic: 0.6f);
        var purpleGlow = Mat("UpgradeGlow", new Color(0.7f, 0.3f, 1f), 1.5f);
        var upMetal = Mat("StationMetal", new Color(0.11f, 0.11f, 0.13f), 0f, 0.45f, metallic: 0.55f);
        // Asos + oyoqlar
        Box(up.transform, new Vector3(0f, 0.12f, 0f), new Vector3(2.4f, 0.24f, 1.6f), upMetal);
        foreach (float lx in new[] { -1f, 1f })
            foreach (float lz in new[] { -0.6f, 0.6f })
                Box(up.transform, new Vector3(lx, 0.03f, lz), new Vector3(0.18f, 0.06f, 0.18f), upMetal);
        // Tana + burchak postlar
        Box(up.transform, new Vector3(0f, 0.9f, 0f), new Vector3(2.0f, 1.45f, 1.25f), purple);
        foreach (float cx in new[] { -1f, 1f })
            foreach (float cz in new[] { -0.62f, 0.62f })
                Box(up.transform, new Vector3(cx, 0.9f, cz), new Vector3(0.1f, 1.5f, 0.1f), upMetal);
        // Old panel glow + runalar
        Box(up.transform, new Vector3(0f, 1.0f, -0.64f), new Vector3(1.4f, 0.9f, 0.02f), purpleGlow, false);
        Box(up.transform, new Vector3(-0.85f, 1.0f, -0.64f), new Vector3(0.1f, 1.0f, 0.02f), purpleGlow, false);
        Box(up.transform, new Vector3(0.85f, 1.0f, -0.64f), new Vector3(0.1f, 1.0f, 0.02f), purpleGlow, false);
        // Qiya tepa kozirek + chiroq
        var upCanopy = Box(up.transform, new Vector3(0f, 1.78f, -0.2f), new Vector3(2.1f, 0.14f, 1.3f), purpleGlow, false);
        upCanopy.transform.localRotation = Quaternion.Euler(-16f, 0f, 0f);
        Box(up.transform, new Vector3(0f, 1.68f, 0f), new Vector3(2.15f, 0.2f, 1.3f), upMetal);
        Lamp(up.transform, new Vector3(0f, 2.6f, 0f), new Color(0.7f, 0.35f, 1f), 7f, 3f, false);
        up.AddComponent<UpgradeStation>();

        // Sirli quti
        var box = new GameObject("Mystery Box");
        box.transform.SetParent(stations, false);
        box.transform.localPosition = new Vector3(8.5f, 0f, 8.5f);
        box.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
        var woodBox = Mat("BoxWood", new Color(0.3f, 0.2f, 0.12f), 0f, 0.15f);
        var cyan = Mat("BoxGlow", new Color(0.2f, 0.8f, 1f), 1.6f);
        var boxMetal = Mat("StationMetal", new Color(0.11f, 0.11f, 0.13f), 0f, 0.45f, metallic: 0.55f);
        // Tana + oyoqchalar
        Box(box.transform, new Vector3(0f, 0.5f, 0f), new Vector3(1.8f, 0.9f, 0.9f), woodBox);
        foreach (float lx in new[] { -0.8f, 0.8f })
            foreach (float lz in new[] { -0.38f, 0.38f })
            {
                Box(box.transform, new Vector3(lx, 0.07f, lz), new Vector3(0.12f, 0.14f, 0.12f), boxMetal);
                Box(box.transform, new Vector3(lx, 0.5f, lz), new Vector3(0.08f, 0.9f, 0.08f), boxMetal);   // metal burchak brace
            }
        // Qiya ochiladigan qopqoq
        var lid = Box(box.transform, new Vector3(0f, 1.0f, -0.12f), new Vector3(1.88f, 0.12f, 1.0f), woodBox);
        lid.transform.localRotation = Quaternion.Euler(-24f, 0f, 0f);
        Box(box.transform, new Vector3(0f, 0.97f, 0f), new Vector3(1.85f, 0.1f, 0.95f), cyan, false);
        // Old panel savol belgisi (glow)
        Box(box.transform, new Vector3(0f, 0.55f, -0.46f), new Vector3(0.35f, 0.5f, 0.02f), cyan, false);
        Box(box.transform, new Vector3(0f, 0.5f, -0.465f), new Vector3(0.9f, 0.06f, 0.02f), cyan, false);
        var bl = new GameObject("Light");
        bl.transform.SetParent(box.transform, false);
        bl.transform.localPosition = new Vector3(0f, 1.6f, 0f);
        var boxLight = bl.AddComponent<Light>();
        boxLight.type = LightType.Point;
        boxLight.color = new Color(0.3f, 0.8f, 1f);
        boxLight.range = 5f;
        boxLight.intensity = 2.5f;
        box.AddComponent<MysteryBox>();
    }

    static void BuildOutskirts(Transform level, Transform[] spawns)
    {
        var root = new GameObject("Outskirts").transform;
        root.SetParent(level, false);
        var bark = Mat("Bark", new Color(0.4f, 0.28f, 0.18f), 0f, 0.05f);
        var leaves = Mat("Leaves", new Color(0.3f, 0.5f, 0.2f), 0f, 0.05f);
        var stone = Mat("Stone", new Color(0.3f, 0.3f, 0.3f), 0f, 0.1f);
        var rust = Mat("Rust", new Color(0.3f, 0.15f, 0.08f), 0f, 0.3f, metallic: 0.4f);
        var rust2 = Mat("Rust2", new Color(0.18f, 0.2f, 0.22f), 0f, 0.4f, metallic: 0.5f);
        var glass = Mat("Glass", new Color(0.05f, 0.07f, 0.08f), 0f, 0.9f);
        var tomb = Mat("Tomb", new Color(0.38f, 0.38f, 0.4f), 0f, 0.1f);
        var fire = Mat("Fire", new Color(1f, 0.45f, 0.1f), 5f);
        var barrel = Mat("Barrel", new Color(0.15f, 0.15f, 0.14f), 0f, 0.3f, metallic: 0.5f);

        bool Free(Vector3 p, float minSpawnDist)
        {
            if (Blocked(p, 3.2f)) return false;
            foreach (var s in spawns) if (Vector3.Distance(s.position, p) < minSpawnDist) return false;
            return true;
        }

        // Haqiqiy 3D modellar (Poly Haven) bo'lsa â€” ular ishlatiladi
        if (HasModel("dead_tree_trunk"))
        {
            string[] treeIds = { "dead_tree_trunk", "dead_tree_trunk_02", "dead_tree_trunk", "tree_stump_01" };
            int placed = 0;
            for (int attempt = 0; attempt < 3000 && placed < 45; attempt++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(19f, 88f);
                var p = new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
                if (!Free(p, 6f)) continue;
                placed++;
                PlaceModel(treeIds[placed % treeIds.Length], root, p, R(0f, 360f), R(0.85f, 1.3f));
            }
            for (int i = 0, n = 0; i < 1500 && n < 80; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(16f, 87f);
                var p = new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
                if (!Free(p, 7f)) continue;
                n++;
                double k = rng.NextDouble();
                string id = k < 0.35 ? "rock_moss_set_01" : k < 0.55 ? "concrete_road_barrier" : k < 0.7 ? "Barrel_01" : k < 0.85 ? "wooden_crate_01" : "old_military_crate";
                PlaceModel(id, root, p, R(0f, 360f), id == "rock_moss_set_01" ? R(1f, 2.2f) : 1f);
            }
            for (int i = 0, n = 0; i < 400 && n < 12; i++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(20f, 80f);
                var p = new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
                if (!Free(p, 9f)) continue;
                n++;
                PlaceModel("covered_car", root, p, R(0f, 360f), 1f);
            }
            // Baza ichidagi bezaklar
            PlaceModel("wooden_crate_01", level, new Vector3(-10.5f, 0.08f, -10.5f), 20f, 1f);
            PlaceModel("old_military_crate", level, new Vector3(10f, 0.08f, -11.2f), 0f, 1f);
            PlaceModel("Barrel_01", level, new Vector3(-10.8f, 0.08f, 4f), 0f, 1f);
            PlaceModel("Barrel_01", level, new Vector3(-10.2f, 0.08f, 4.9f), 60f, 1f);
            PlaceModel("concrete_road_barrier", root, new Vector3(-5.5f, 0f, 16f), 15f, 1f);
            PlaceModel("concrete_road_barrier", root, new Vector3(16f, 0f, 5.5f), 80f, 1f);
            PlaceModel("concrete_road_barrier", root, new Vector3(5.5f, 0f, -16f), -10f, 1f);
            PlaceModel("concrete_road_barrier", root, new Vector3(-16f, 0f, -5.5f), 95f, 1f);
        }

        // Qurigan daraxtlar (modellar bo'lmasa, oddiy shakllardan)
        int trees = 0;
        for (int attempt = 0; attempt < 6000 && trees < 320; attempt++)
        {
            // Chekkaga yaqin joylarda zichroq (chegara devorini yashiradi)
            float a = R(0f, Mathf.PI * 2f), d = trees < 110 ? R(74f, 88f) : R(19f, 88f);
            var p = new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
            if (!Free(p, 6f)) continue;
            trees++;
            float h = R(6f, 12f);
            float thick = R(0.35f, 0.6f) * (h / 9f);
            var tree = new GameObject("Tree").transform;
            tree.SetParent(root, false);
            tree.localPosition = p;
            tree.localRotation = Quaternion.Euler(R(-3f, 3f), R(0f, 360f), R(-3f, 3f));
            // Tanasi: pastdan yuqoriga ingichkalashadi
            Shapes.Make(PrimitiveType.Cylinder, tree, new Vector3(0f, h * 0.3f, 0f), new Vector3(thick, h * 0.3f, thick), bark, true);
            Shapes.Make(PrimitiveType.Cylinder, tree, new Vector3(0f, h * 0.75f, 0f), new Vector3(thick * 0.65f, h * 0.2f, thick * 0.65f), bark, false);
            // Ildizlar
            for (int r = 0; r < 3; r++)
                Shapes.Make(PrimitiveType.Capsule, tree, new Vector3(0f, 0.15f, 0f), new Vector3(thick * 0.5f, 0.6f, thick * 0.5f), bark, false, new Vector3(75f, r * 120f + R(0f, 40f), 0f));
            // Shoxlar
            int branches = rng.Next(4, 8);
            for (int b = 0; b < branches; b++)
            {
                float by = h * R(0.45f, 0.95f);
                float yaw = R(0f, 360f) * Mathf.Deg2Rad;
                float len = R(1.2f, 3f) * (h / 9f);
                var from = new Vector3(0f, by, 0f);
                var to = from + new Vector3(Mathf.Sin(yaw) * len, len * R(0.3f, 0.9f), Mathf.Cos(yaw) * len);
                Shapes.Limb(tree, from, to, thick * R(0.25f, 0.4f), bark);
                if (rng.NextDouble() < (FlatStyle ? 0.8 : 0.45))
                    Shapes.Make(PrimitiveType.Sphere, tree, to, new Vector3(R(1.4f, 2.4f), R(1f, 1.7f), R(1.4f, 2.4f)), leaves, false);
            }
            if (rng.NextDouble() < (FlatStyle ? 0.85 : 0.4))
                Shapes.Make(PrimitiveType.Sphere, tree, new Vector3(0f, h + 0.4f, 0f), new Vector3(R(2.5f, 4f), R(2f, 3f), R(2.5f, 4f)), leaves, false);
        }

        // Low-poly ko'cha muhiti (Quaternius GLB): mashinalar, konteynerlar, to'siqlar, bochkalar...
        if (FlatStyle && HasGlb("Barrel")) BuildLowPolyProps(root, spawns);

        // Vayronalar: toshlar, beton to'siqlar va harbiy yashiklar (to'rtburchak kublar o'rniga realistik 3D)
        for (int i = 0; i < (FlatStyle && HasGlb("Barrel") ? 0 : 35); i++)
        {
            float a = R(0f, Mathf.PI * 2f), d = R(17f, 86f);
            var p = new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
            if (!Free(p, 7f)) continue;
            double k = rng.NextDouble();
            if (HasModel("rock_moss_set_01") && k < 0.45)
            {
                PlaceModel("rock_moss_set_01", root, p, R(0f, 360f), R(1.4f, 2.5f));
            }
            else if (HasModel("concrete_road_barrier") && k < 0.75)
            {
                PlaceModel("concrete_road_barrier", root, p, R(0f, 360f), 1f);
            }
            else if (HasModel("old_military_crate"))
            {
                PlaceModel(k < 0.88 ? "old_military_crate" : "wooden_crate_01", root, p, R(0f, 360f), 1f);
            }
            else
            {
                var size = new Vector3(R(1.5f, 4f), R(0.8f, 2.6f), R(0.4f, 0.8f));
                Box(root, p + Vector3.up * size.y * 0.5f, size, stone, true, R(0f, 360f), "Ruin");
            }
        }

        // Tashlab ketilgan mashinalar
        for (int i = 0; i < (FlatStyle && HasGlb("Vehicle_Pickup") ? 0 : HasModel("covered_car") ? 4 : 8); i++)
        {
            float a = R(0f, Mathf.PI * 2f), d = R(20f, 80f);
            var p = new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
            if (!Free(p, 8f)) continue;
            var car = new GameObject("Wrecked Car").transform;
            car.SetParent(root, false);
            car.localPosition = p;
            car.localRotation = Quaternion.Euler(0f, R(0f, 360f), R(-6f, 6f));
            var body = rng.NextDouble() < 0.5 ? rust : rust2;
            Box(car, new Vector3(0f, 0.7f, 0f), new Vector3(1.9f, 0.8f, 4.2f), body, true);
            Box(car, new Vector3(0f, 1.35f, -0.3f), new Vector3(1.7f, 0.6f, 2f), body, false);
            Box(car, new Vector3(0f, 1.35f, 0.72f), new Vector3(1.6f, 0.5f, 0.05f), glass, false);
            foreach (float wx in new[] { -0.9f, 0.9f })
            foreach (float wz in new[] { -1.3f, 1.3f })
                Shapes.Make(PrimitiveType.Cylinder, car, new Vector3(wx, 0.35f, wz), new Vector3(0.65f, 0.12f, 0.65f), barrel, false, new Vector3(0f, 0f, 90f));
        }

        // Qabristonlar va gulxanlar (zombilar chiqadigan joylar)
        foreach (var sp in spawns)
        {
            for (int g = 0; g < 5; g++)
            {
                float a = R(0f, Mathf.PI * 2f), d = R(3.5f, 6.5f);
                var p = sp.position + new Vector3(Mathf.Sin(a) * d, 0f, Mathf.Cos(a) * d);
                var t = Box(root, p + Vector3.up * 0.45f, new Vector3(0.6f, 0.9f, 0.15f), tomb, true, R(0f, 360f), "Tombstone");
                t.transform.localRotation *= Quaternion.Euler(R(-10f, 10f), 0f, R(-8f, 8f));
            }
            Vector3 fp = sp.position + Shapes.Flat(-sp.position) * 3f;
            float top = 0.9f;
            if (HasModel("Barrel_01")) top = PlaceModel("Barrel_01", root, fp, R(0f, 360f), 1f).y;
            else if (FlatStyle && HasGlb("Barrel")) top = TopOf(Prop("Barrel", root, fp, R(0f, 360f), 0.95f, byHeight: true));
            else Shapes.Make(PrimitiveType.Cylinder, root, fp + Vector3.up * 0.45f, new Vector3(0.6f, 0.45f, 0.6f), barrel, true);
            Box(root, new Vector3(fp.x, top + 0.1f, fp.z), new Vector3(0.35f, 0.3f, 0.35f), fire, false, 45f);
            var lg = new GameObject("Fire Light");
            lg.transform.SetParent(root, false);
            lg.transform.localPosition = fp + Vector3.up * 1.5f;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.45f, 0.15f);
            l.range = 12f;
            l.intensity = 5f;
        }

        // Darvozalar oldidagi chiroq ustunlari
        foreach (var p in new[] { new Vector3(3.5f, 4.2f, 17f), new Vector3(-3.5f, 4.2f, -17f), new Vector3(17f, 4.2f, -3.5f), new Vector3(-17f, 4.2f, 3.5f) })
            Lamp(root, p, new Color(1f, 0.78f, 0.5f), 20f, 7f, true, true);
    }

    // ---------------- 3D modellar ----------------

    const string ModelDir = Root + "/Models";

    // Poly Haven (realistik) modellari low-poly uslubga mos emas — FlatStyle'da Quaternius GLB'lar ishlatiladi
    static bool HasModel(string id) => !FlatStyle && File.Exists($"{ModelDir}/{id}/{id}.fbx");

    // Poly Haven modeli uchun URP material (rang + normal xaritasi)
    static Material ModelMaterial(string id)
    {
        string path = $"{MatDir}/M_{id}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Smoothness", 0.25f);
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{ModelDir}/{id}" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string f = Path.GetFileNameWithoutExtension(p).ToLower();
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (f.Contains("_diff")) m.SetTexture("_BaseMap", tex);
            else if (f.Contains("_nor_gl"))
            {
                m.SetTexture("_BumpMap", tex);
                m.EnableKeyword("_NORMALMAP");
            }
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static void PrepareModels()
    {
        if (!AssetDatabase.IsValidFolder(ModelDir)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ModelDir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (!(AssetImporter.GetAtPath(p) is TextureImporter imp)) continue;
            string f = Path.GetFileNameWithoutExtension(p).ToLower();
            if (f.Contains("_nor_gl") && imp.textureType != TextureImporterType.NormalMap)
            {
                imp.textureType = TextureImporterType.NormalMap;
                imp.SaveAndReimport();
            }
        }
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { ModelDir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            if (p.Contains("/Weapons/") || p.Contains("/Zombies/")) continue;
            if (!(AssetImporter.GetAtPath(p) is ModelImporter mi)) continue;
            // isReadable: runtime NavMesh bake prop meshlarini o'qiy olishi uchun shart.
            // Bo'lmasa yashik/bochka NavMesh'ga kirmaydi va zombilar ularga tiqilib qoladi.
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None || !mi.isReadable)
            {
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.isReadable = true;
                mi.SaveAndReimport();
            }
        }
    }

    // Modelni joylashtiradi, material va to'qnashuv (collider) qo'shadi. Model tepasining nuqtasini qaytaradi.
    static Vector3 PlaceModel(string id, Transform parent, Vector3 pos, float rotY, float scale)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelDir}/{id}/{id}.fbx");
        if (prefab == null) return pos;
        var go = (GameObject)Object.Instantiate(prefab);
        go.name = id;
        go.transform.SetParent(parent, false);

        // "set" modellarida bir nechta obyekt bor â€” bittasini tasodifiy tanlaymiz
        var filters = go.GetComponentsInChildren<MeshFilter>();
        if (id.Contains("_set") && filters.Length > 1)
        {
            int keep = rng.Next(filters.Length);
            for (int i = 0; i < filters.Length; i++)
            {
                if (i == keep) filters[i].transform.localPosition = Vector3.zero;
                else Object.DestroyImmediate(filters[i].gameObject);
            }
        }

        go.transform.localScale *= scale;
        go.transform.localRotation = Quaternion.Euler(0f, rotY, 0f) * go.transform.localRotation;
        go.transform.localPosition = pos;

        var mat = ModelMaterial(id);
        var bounds = new Bounds(pos, Vector3.zero);
        bool first = true;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
            if (first) { bounds = r.bounds; first = false; }
            else bounds.Encapsulate(r.bounds);
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) r.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        }
        // Model yerga tegib turishi uchun
        go.transform.position += Vector3.up * (pos.y - bounds.min.y);
        return new Vector3(pos.x, bounds.max.y + (pos.y - bounds.min.y), pos.z);
    }

    static HQCore BuildHQ()
    {
        var go = new GameObject("HQ");
        go.layer = Layers.Building;
        var col = go.AddComponent<BoxCollider>();
        col.size = new Vector3(3f, 3f, 3f);
        col.center = new Vector3(0f, 1.5f, 0f);
        var obs = go.AddComponent<UnityEngine.AI.NavMeshObstacle>();
        obs.shape = UnityEngine.AI.NavMeshObstacleShape.Box;
        obs.size = col.size;
        obs.center = col.center;
        obs.carving = true;

        var t = go.transform;
        var dark = Mat("HQDark", new Color(0.1f, 0.11f, 0.13f), 0f, 0.5f, metallic: 0.7f);
        var metal = Mat("HQMetal", new Color(0.3f, 0.33f, 0.36f), 0f, 0.55f, metallic: 0.8f);
        var core = Mat("HQCore", new Color(0.2f, 0.75f, 1f), 4f);
        Box(t, new Vector3(0f, 0.4f, 0f), new Vector3(3.4f, 0.8f, 3.4f), dark, false);
        Box(t, new Vector3(0f, 1.8f, 0f), new Vector3(2.4f, 2.2f, 2.4f), metal, false);
        Box(t, new Vector3(0f, 1.8f, 0f), new Vector3(2.5f, 0.15f, 2.5f), core, false);
        Box(t, new Vector3(0f, 2.96f, 0f), new Vector3(2.6f, 0.12f, 2.6f), Mat("HQAccent", Color.gray, 1.5f), false, 0f, "Accent");
        Shapes.Make(PrimitiveType.Sphere, t, new Vector3(0f, 3.5f, 0f), Vector3.one * 1.1f, core, false);
        Box(t, new Vector3(0.9f, 3.8f, 0.9f), new Vector3(0.08f, 1.6f, 0.08f), dark, false);
        var lg = new GameObject("Core Light");
        lg.transform.SetParent(t, false);
        lg.transform.localPosition = new Vector3(0f, 3.5f, 0f);
        var l = lg.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(0.3f, 0.8f, 1f);
        l.range = 14f;
        l.intensity = 3f;
        l.shadows = LightShadows.Soft;
        return go.AddComponent<HQCore>();
    }

    static GameObject BuildPlayer()
    {
        var player = new GameObject("Player");
        player.layer = Layers.Player;
        player.tag = "Player";
        player.transform.position = new Vector3(0f, 0.15f, -6f);
        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.stepOffset = 0.4f;

        var camGo = new GameObject("PlayerCamera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 90f;
        cam.nearClipPlane = 0.03f;
        cam.farClipPlane = 300f;
        cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        cam.backgroundColor = RenderSettings.fogColor;
        camGo.AddComponent<AudioListener>();
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        data.renderShadows = true;

        // Kunduzgi xarita — qo'l chirog'i (Flashlight) kerak emas
        var view = new GameObject("ViewModel").transform;
        view.SetParent(camGo.transform, false);
        view.localPosition = new Vector3(0.20f, -0.19f, 0.48f);

        var motor = player.AddComponent<PlayerMotor>();
        motor.cam = camGo.transform;
        player.AddComponent<PlayerHealth>();
        player.AddComponent<PlayerPerks>();
        var wc = player.AddComponent<WeaponController>();
        wc.cam = camGo.transform;
        wc.viewRoot = view;
        player.AddComponent<PlayerInteractor>().cam = camGo.transform;
        player.AddComponent<Hero>().cam = camGo.transform;
        player.AddComponent<BuildSystem>().cam = camGo.transform;
        player.AddComponent<PlayerBody>();
        return player;
    }

    static void BuildManagers(GameObject player, HQCore hq, NavMeshSurface surface, Transform[] spawns)
    {
        var go = new GameObject("Game");
        var assets = go.AddComponent<GameAssets>();
        assets.litTemplate = Mat("LitTemplate", Color.white, 0f, 0.25f);
        assets.metalTemplate = Mat("MetalTemplate", Color.white, 0f, 0.6f, metallic: 0.8f);
        assets.skinTemplate = Mat("SkinTemplate", Color.white, 0f, 0.35f, texture: "skin", tiling: new Vector2(2f, 2f));
        assets.unlitTemplate = Mat("UnlitTemplate", Color.white, 0f, 0f, "Universal Render Pipeline/Unlit");
        assets.particleTemplate = Mat("ParticleTemplate", Color.white, 0f, 0f, "Universal Render Pipeline/Particles/Unlit");
        ConfigureAudio(go.AddComponent<Sfx>());
        ConfigureWeaponModels(go.AddComponent<WeaponModels>());
        ConfigureZombieModels(go.AddComponent<ZombieModels>());
        go.AddComponent<Economy>();
        go.AddComponent<RoundManager>().spawnPoints = spawns;
        go.AddComponent<StoryManager>();
        go.AddComponent<Weather>();
        go.AddComponent<NetGame>();
        var gm = go.AddComponent<GameManager>();
        gm.player = player.transform;
        gm.hq = hq;
        gm.navSurface = surface;
        go.AddComponent<HUD>();
    }

    // ---------------- Yordamchilar ----------------

    static void EnsureLayer(int index, string name)
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return;
        var so = new SerializedObject(assets[0]);
        var el = so.FindProperty("layers").GetArrayElementAtIndex(index);
        if (el.stringValue == name) return;
        el.stringValue = name;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent))
        {
            int slash = parent.LastIndexOf('/');
            EnsureFolder(parent.Substring(0, slash), parent.Substring(slash + 1));
        }
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }
}

// Loyiha ochilganda o'yin sahnasini avtomatik ochadi.
[InitializeOnLoad]
static class ZombieBaseAutoOpen
{
    static ZombieBaseAutoOpen()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isBatchMode || SessionState.GetBool("ZB.AutoOpened", false)) return;
            SessionState.SetBool("ZB.AutoOpened", true);
            var active = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty && File.Exists(ZombieBaseBuilder.ScenePath))
                EditorSceneManager.OpenScene(ZombieBaseBuilder.ScenePath);
        };
    }
}
