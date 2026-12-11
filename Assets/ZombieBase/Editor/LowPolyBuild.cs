using System.Collections.Generic;
using System.IO;
using System.Linq;
using InfimaGames.LowPolyShooterPack;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Zombi Qal'asi 2: shooter (Infima Low Poly) grafikasini o'yinga tayyorlash.
//  1) Infima materiallarini URP'ga o'tkazish
//  2) Birinchi shaxs qo'llari prefabini yig'ish (Resources/FPRig.prefab)
//  3) Quaternius odam modellari uchun animator va prefablar (Resources/LP/Char_*.prefab)
public static class LowPolyBuild
{
    const string Infima = "Assets/Infima Games/Low Poly Shooter Pack - Free Sample";
    const string LowPolyDir = "Assets/ZombieBase/Models/LowPoly";
    const string ResDir = "Assets/ZombieBase/Resources";
    public static readonly string[] Characters = { "Characters_Matt", "Characters_Sam", "Characters_Shaun", "Characters_Lis" };

    [MenuItem("Tools/Zombi Qal'asi/Low-poly grafikani tayyorlash")]
    public static void All()
    {
        if (!AssetDatabase.IsValidFolder(ResDir)) AssetDatabase.CreateFolder("Assets/ZombieBase", "Resources");
        if (!AssetDatabase.IsValidFolder(ResDir + "/LP")) AssetDatabase.CreateFolder(ResDir, "LP");
        ConvertInfimaMaterials();
        BuildFPRig();
        BuildMuzzleFlash();
        BuildCharacters();
        AssetDatabase.SaveAssets();
        Debug.Log("[LowPoly] tayyor");
    }

    // ---------------- 1. Materiallar ----------------

    public static void ConvertInfimaMaterials()
    {
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        var particle = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Infima }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null || m.shader == null) continue;
            string sh = m.shader.name;
            if (sh.StartsWith("Universal Render Pipeline") || sh.StartsWith("TextMeshPro") || sh.StartsWith("UI/")) continue;
            Texture main = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
            Color col = m.HasProperty("_Color") ? m.GetColor("_Color") : m.HasProperty("_TintColor") ? m.GetColor("_TintColor") * 2f : Color.white;
            Texture bump = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
            Texture emiTex = m.HasProperty("_EmissionMap") ? m.GetTexture("_EmissionMap") : null;
            Color emi = m.HasProperty("_EmissionColor") ? m.GetColor("_EmissionColor") : Color.black;
            bool emissive = m.IsKeywordEnabled("_EMISSION");
            float metal = m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0f;
            float gloss = m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.3f;
            Vector2 tiling = m.HasProperty("_MainTex") ? m.GetTextureScale("_MainTex") : Vector2.one;
            bool isParticle = sh.Contains("Particle") || sh.StartsWith("Legacy Shaders/Particles");
            if (isParticle)
            {
                m.shader = particle;
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", sh.Contains("Additive") ? 2f : 0f);
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = 3000;
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else m.shader = lit;
            if (main != null) { m.SetTexture("_BaseMap", main); m.SetTextureScale("_BaseMap", tiling); }
            m.SetColor("_BaseColor", col);
            if (!isParticle)
            {
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", Mathf.Min(gloss, 0.6f));
                if (bump != null) { m.SetTexture("_BumpMap", bump); m.EnableKeyword("_NORMALMAP"); }
                if (emissive)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", emi);
                    if (emiTex != null) m.SetTexture("_EmissionMap", emiTex);
                }
            }
            EditorUtility.SetDirty(m);
            n++;
        }
        Debug.Log($"[LowPoly] Infima materiallari URP'ga o'tkazildi: {n}");
    }

    // ---------------- 2. Birinchi shaxs qo'llari ----------------

    public static void BuildFPRig()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{Infima}/Prefabs/P_LPSP_FP_CH.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(src);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = "FPRig";

        // Qurollar haqida ma'lumotni Infima komponentlari o'chirilishidan OLDIN yig'amiz
        var guns = new List<FPRig.Gun>();
        foreach (var w in go.GetComponentsInChildren<Weapon>(true))
        {
            var g = new FPRig.Gun
            {
                kind = w.name.Contains("Handgun") ? "pistol" : "rifle",
                root = w.gameObject,
                animator = w.GetComponent<Animator>(),
                arms = w.GetAnimatorController(),
                holster = w.GetAudioClipHolster(),
                unholster = w.GetAudioClipUnholster(),
                reload = w.GetAudioClipReload(),
                reloadEmpty = w.GetAudioClipReloadEmpty(),
                fireEmpty = w.GetAudioClipFireEmpty(),
                bodyRenderers = w.GetComponentsInChildren<Renderer>(true).Where(r => !(r is ParticleSystemRenderer)).ToArray(),
            };
            // Eng ichki SOCKET_Muzzle (muzzle attachment ichidagisi)
            foreach (var t in w.GetComponentsInChildren<Transform>(true))
                if (t.name == "SOCKET_Muzzle") g.muzzle = t;
            guns.Add(g);
        }

        // Infima'ning o'z boshqaruv kodi kerak emas — o'yinda bizning harakat/qurol tizimimiz ishlaydi
        void Kill<T>() where T : Component
        {
            foreach (var c in go.GetComponentsInChildren<T>(true)) Object.DestroyImmediate(c);
        }
        Kill<Character>();
        Kill<Movement>();
        Kill<InfimaGames.LowPolyShooterPack.Interface.CanvasSpawner>();
        Kill<TimeHandler>();
        Kill<UnityEngine.InputSystem.PlayerInput>();
        Kill<CameraLook>();
        Kill<CharacterAnimationEventHandler>();
        Kill<WeaponAnimationEventHandler>();
        Kill<Inventory>();
        Kill<Weapon>();
        Kill<WeaponAttachmentManager>();
        Kill<Magazine>();
        Kill<Scope>();
        Kill<Muzzle>();
        Kill<Rigidbody>();
        Kill<CapsuleCollider>();
        Kill<AudioSource>();
        foreach (var c in go.GetComponentsInChildren<Camera>(true).ToArray())
            if (c != null && c.gameObject.name == "Camera") Object.DestroyImmediate(c.gameObject);
        foreach (var c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        // Animatsiya voqealari uchun qabul qiluvchi
        foreach (var a in go.GetComponentsInChildren<Animator>(true))
            if (a.GetComponent<FPAnimEvents>() == null) a.gameObject.AddComponent<FPAnimEvents>();

        var rig = go.AddComponent<FPRig>();
        rig.kinematics = go.GetComponent<CharacterKinematics>();
        rig.arms = go.transform.Find("SK_FP_CH_Default_Root").GetComponent<Animator>();
        foreach (var t in go.GetComponentsInChildren<Transform>(true))
        {
            if (t.name == "SOCKET_Camera") rig.cameraSocket = t;
            if (t.name == "ik_hand_gun") rig.gunSocket = t;
        }
        rig.guns = guns.ToArray();
        rig.skins = Skins();
        foreach (var g in guns) g.root.SetActive(false);

        string path = $"{ResDir}/FPRig.prefab";
        PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        Debug.Log($"[LowPoly] FPRig prefab: {path} (qurollar: {string.Join(",", guns.Select(g => g.kind))})");
    }

    // Har bir o'yin quroli uchun low-poly korpus (Infima'da faqat avtomat va pistolet bor).
    // Muallif qarori (2026-12-09): faqat AK-47 skinli, qolganlari asl Infima qurolida, bo'yoqsiz.
    // euler — modelning stvolini +Z ga burish; LowPolyPreview skrinshotlari bilan tekshirilgan.
    const string Guns = "Assets/ZombieBase/Models/Weapons";
    public static FPRig.Skin[] Skins()
    {
        FPRig.Skin S(string id, string kind, string path, Vector3 euler, float len, Color tint, Vector3 off = default, float grip = 0.3f)
        {
            GameObject prefab = null;
            if (path != null)
            {
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Guns}/{path}");
                if (prefab == null) Debug.LogWarning("[LowPoly] qurol modeli yo'q: " + path);
            }
            return new FPRig.Skin { id = id, kind = kind, prefab = prefab, euler = euler, length = len, tint = tint, offset = off, grip = grip };
        }
        var y = SkinEuler;
        return new[]
        {
            S("glock", "pistol", null, Vector3.zero, 0f, Color.white),
            S("usp", "pistol", null, Vector3.zero, 0f, Color.white),
            S("deagle", "pistol", null, Vector3.zero, 0f, Color.white),
            S("mp9", "rifle", null, Vector3.zero, 0f, Color.white),
            S("p90", "rifle", null, Vector3.zero, 0f, Color.white),
            S("nova", "rifle", null, Vector3.zero, 0f, Color.white),
            S("ak47", "rifle", "_Quaternius_UltimateGunPack/AssaultRifle_1.fbx", y, 1.02f, Color.white, new Vector3(0f, 0.01f, 0.03f), grip: 0.33f),
            S("m4a4", "rifle", null, Vector3.zero, 0f, Color.white),
            S("awp", "rifle", null, Vector3.zero, 0f, Color.white),
            S("negev", "rifle", null, Vector3.zero, 0f, Color.white),
        };
    }
    public static Vector3 SkinEuler = new Vector3(-90f, 90f, 0f);

    public static void BuildMuzzleFlash()
    {
        var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{Infima}/Prefabs/Effects/Particles/P_LPSP_WEP_Flash.prefab");
        if (src == null) return;
        var go = (GameObject)Object.Instantiate(src);
        go.name = "MuzzleFlash";
        foreach (var ps in go.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
        }
        PrefabUtility.SaveAsPrefabAsset(go, $"{ResDir}/LP/MuzzleFlash.prefab");
        Object.DestroyImmediate(go);
    }

    // ---------------- 3. Odam modellari (boshqa o'yinchilar, botlar) ----------------

    public static readonly string[] CharStates =
    {
        "Idle", "Walk", "Run", "Duck", "Jump", "Jump_Idle", "Jump_Land", "Punch", "Death", "HitReact",
        "Idle_Gun", "Walk_Gun", "Run_Gun", "Run_Slash", "Run_Stab", "Slash", "Stab", "Wave"
    };

    public static void BuildCharacters()
    {
        // Bitta animator controller: barcha 4 qahramon suyaklari bir xil nomlangan
        string ctrlPath = $"{ResDir}/LP/AC_Character.controller";
        AssetDatabase.DeleteAsset(ctrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        var sm = ctrl.layers[0].stateMachine;
        var clips = AssetDatabase.LoadAllAssetsAtPath($"{LowPolyDir}/Characters_Matt.glb").OfType<AnimationClip>().ToList();
        foreach (var name in CharStates)
        {
            var clip = clips.FirstOrDefault(c => c.name == name);
            if (clip == null) { Debug.LogWarning("[LowPoly] klip yo'q: " + name); continue; }
            var st = sm.AddState(name);
            st.motion = clip;
            if (name == "Idle_Gun") sm.defaultState = st;
        }

        foreach (var ch in Characters)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{LowPolyDir}/{ch}.glb");
            if (src == null) { Debug.LogWarning("[LowPoly] model yo'q: " + ch); continue; }
            var go = (GameObject)Object.Instantiate(src);
            go.name = ch;
            var an = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl;
            an.applyRootMotion = false;
            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var s in go.GetComponentsInChildren<SkinnedMeshRenderer>()) s.updateWhenOffscreen = true;
            PrefabUtility.SaveAsPrefabAsset(go, $"{ResDir}/LP/{ch}.prefab");
            Object.DestroyImmediate(go);
        }

        // Qo'lda ushlanadigan low-poly qurollar (boshqa o'yinchilar va botlar uchun)
        foreach (var w in new[] { "Pistol", "Rifle", "SMG", "Shotgun", "Knife" })
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>($"{LowPolyDir}/{w}.glb");
            if (src == null) continue;
            var go = (GameObject)Object.Instantiate(src);
            go.name = "Gun_" + w;
            PrefabUtility.SaveAsPrefabAsset(go, $"{ResDir}/LP/Gun_{w}.prefab");
            Object.DestroyImmediate(go);
        }
        Debug.Log("[LowPoly] qahramon prefablari tayyor");
    }
}
