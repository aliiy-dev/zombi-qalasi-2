using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// Yuklab olingan ovoz va qurol modellarini o'yinga avtomatik ulaydi.
public static partial class ZombieBaseBuilder
{
    const string AudioDir = Root + "/Audio";
    const string WeaponModelDir = Root + "/Models/Weapons";

    // Kalit so'zlar: papka yoki fayl nomida shu so'z bo'lsa — shu ovoz turiga tegishli
    static readonly (Sound sound, string[] keys, string[] require)[] AudioRules =
    {
        (Sound.ZombieGroan, new[] { "groan", "moan", "growl", "idle", "breath", "zombiegroan" }, new[] { "zombi", "monster", "creature", "undead" }),
        (Sound.ZombieAttack, new[] { "attack", "bite", "scream", "roar", "zombieattack" }, new[] { "zombi", "monster", "creature", "undead" }),
        (Sound.ZombieDeath, new[] { "death", "die", "dying", "zombiedeath" }, new[] { "zombi", "monster", "creature", "undead" }),
        (Sound.Sniper, new[] { "sniper", "awp", "bolt", "rifle_heavy" }, null),
        (Sound.Shotgun, new[] { "shotgun" }, null),
        (Sound.Lmg, new[] { "lmg", "machinegun", "machine_gun", "minigun" }, null),
        (Sound.Smg, new[] { "smg", "submachine", "mp5", "uzi" }, null),
        (Sound.Rifle, new[] { "rifle", "assault", "ak47", "m4", "auto" }, null),
        (Sound.Pistol, new[] { "pistol", "handgun", "9mm", "glock", "revolver" }, null),
        (Sound.Reload, new[] { "reload", "magazine", "clip", "cock" }, null),
        (Sound.Empty, new[] { "empty", "dryfire", "dry_fire" }, null),
        (Sound.Explosion, new[] { "explosion", "explode", "boom", "blast", "grenade" }, null),
        (Sound.Step, new[] { "footstep", "step" }, null),
        (Sound.Melee, new[] { "swing", "whoosh", "swoosh", "knife", "melee", "punch" }, null),
        (Sound.Hurt, new[] { "hurt", "pain", "grunt" }, null),
        (Sound.Denied, new[] { "error", "denied", "fail", "negative", "wrong" }, null),
        (Sound.Buy, new[] { "coin", "buy", "purchase", "confirm", "cash", "money" }, null),
        (Sound.Hit, new[] { "impact", "hit", "flesh", "bullet" }, null),
    };

    static void ConfigureAudio(Sfx sfx)
    {
        sfx.banks.Clear();
        if (!AssetDatabase.IsValidFolder(AudioDir)) return;
        var map = new Dictionary<Sound, List<AudioClip>>();
        foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            string lower = path.ToLower().Replace(AudioDir.ToLower(), "");
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null || clip.length > 8f) continue;

            // 1) Papka nomi aynan ovoz turi bo'lsa (masalan Audio/Pistol/...)
            Sound? found = null;
            string folder = Path.GetFileName(Path.GetDirectoryName(path));
            if (System.Enum.TryParse(folder, true, out Sound byFolder)) found = byFolder;


            // 2) Kalit so'zlar bo'yicha
            if (found == null)
                foreach (var rule in AudioRules)
                {
                    bool key = false;
                    foreach (var k in rule.keys) if (lower.Contains(k)) { key = true; break; }
                    if (!key) continue;
                    if (rule.require != null)
                    {
                        bool req = false;
                        foreach (var r in rule.require) if (lower.Contains(r)) { req = true; break; }
                        if (!req) continue;
                    }
                    found = rule.sound;
                    break;
                }
            if (found == null) continue;
            if (!map.TryGetValue(found.Value, out var list)) map[found.Value] = list = new List<AudioClip>();
            if (list.Count < 12) list.Add(clip);
        }

        foreach (var kv in map)
        {
            float vol = kv.Key == Sound.Step ? 0.7f : kv.Key == Sound.ZombieGroan ? 0.9f : 1f;
            sfx.banks.Add(new Sfx.Bank { sound = kv.Key, clips = kv.Value.ToArray(), volume = vol });
            Debug.Log($"[ZombieBase] Ovoz: {kv.Key} <- {kv.Value.Count} ta fayl");
        }
        // Ovoz yo'q qurollar uchun o'xshash ovozdan foydalanish
        void Fallback(Sound target, Sound from)
        {
            if (map.ContainsKey(target) || !map.TryGetValue(from, out var l)) return;
            sfx.banks.Add(new Sfx.Bank { sound = target, clips = l.ToArray(), volume = 1f });
        }
        Fallback(Sound.Smg, Sound.Rifle);
        Fallback(Sound.Lmg, Sound.Rifle);
        Fallback(Sound.Rifle, Sound.Smg);
        Fallback(Sound.Sniper, Sound.Shotgun);
        Fallback(Sound.Turret, Sound.Smg);
        Fallback(Sound.Pistol, Sound.Smg);
    }

    // Qurol modellari: Models/Weapons/<papka>/ ichidagi birinchi FBX/OBJ. Papka nomi yoki fayl nomi qurol id siga bog'lanadi.
    static readonly (string id, string[] keys, float length)[] WeaponRules =
    {
        ("glock", new[] { "glock", "pistol", "handgun", "usp" }, 0.19f),
        ("usp", new[] { "usp", "pistol_silenc", "silencer", "pistol" }, 0.24f),
        ("deagle", new[] { "deagle", "desert", "revolver", "magnum", "heavy_pistol" }, 0.26f),
        ("mp9", new[] { "mp9", "smg", "uzi", "mp5", "submachine" }, 0.36f),
        ("p90", new[] { "p90", "smg", "mp5", "submachine" }, 0.5f),
        ("nova", new[] { "nova", "shotgun", "pump" }, 0.9f),
        ("ak47", new[] { "ak47", "ak-47", "ak_47", "kalash", "assault", "rifle" }, 0.85f),
        ("m4a4", new[] { "m4", "m16", "ar15", "assault", "rifle" }, 0.85f),
        ("awp", new[] { "awp", "sniper", "bolt" }, 1.1f),
        ("negev", new[] { "negev", "lmg", "machine", "minigun", "m249" }, 0.95f),
    };

    const string ZombieKitDir = Root + "/Models/Zombies/ZombieApocalypseKit";

    const string RealisticZombieDir = Root + "/Models/Zombies/RealisticZombie";

    // Zombi modellari: Realistic Mixamo 2K PBR zombi modellari va animatsiyalari
    public const bool LowPolyStyle = true;

    static void ConfigureZombieModels(ZombieModels zm)
    {
        zm.entries.Clear();

        // Zombi Qal'asi 2: shooter uslubidagi low-poly zombilar (Quaternius) — realistik Mixamo modeli ishlatilmaydi
        // 1. Realistic Mixamo Zombie FBX larni Legacy animatsiya sifatida import qilish
        if (!LowPolyStyle && AssetDatabase.IsValidFolder(RealisticZombieDir))
        {
            foreach (var name in new[] { "zombie", "zombie_walk", "zombie_run", "zombie_idle", "zombie_attack", "zombie_death" })
            {
                string p = $"{RealisticZombieDir}/{name}.fbx";
                if (!(AssetImporter.GetAtPath(p) is ModelImporter mi)) continue;
                bool changed = false;
                if (mi.animationType != ModelImporterAnimationType.Legacy) { mi.animationType = ModelImporterAnimationType.Legacy; changed = true; }
                if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; changed = true; }
                if (changed) mi.SaveAndReimport();
            }

            // Normal maplarni tekstura sifatida belgilash
            foreach (var n in new[] { "Ch10_1001_Normal", "Ch10_1002_Normal" })
            {
                string np = $"{RealisticZombieDir}/{n}.png";
                if (AssetImporter.GetAtPath(np) is TextureImporter tiZ && tiZ.textureType != TextureImporterType.NormalMap)
                {
                    tiZ.textureType = TextureImporterType.NormalMap;
                    tiZ.SaveAndReimport();
                }
            }

            // Realistic PBR materiallar: Mat 1 (Head & Torso) va Mat 2 (Limbs & Clothes)
            Material CreateZombieMat(string matName, string diffName, string normName)
            {
                string matPath = $"{MatDir}/{matName}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (m == null)
                {
                    m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                    AssetDatabase.CreateAsset(m, matPath);
                }
                var diff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{RealisticZombieDir}/{diffName}.png");
                var norm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{RealisticZombieDir}/{normName}.png");
                if (diff != null) m.SetTexture("_BaseMap", diff);
                if (norm != null)
                {
                    m.SetTexture("_BumpMap", norm);
                    m.SetFloat("_BumpScale", 1.8f);
                    m.EnableKeyword("_NORMALMAP");
                }
                m.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.92f));
                m.SetFloat("_Smoothness", 0.28f);
                EditorUtility.SetDirty(m);
                return m;
            }

            var matBody = CreateZombieMat("M_ZombieRealistic_Body", "Ch10_1001_Diffuse", "Ch10_1001_Normal");
            var matClothes = CreateZombieMat("M_ZombieRealistic_Clothes", "Ch10_1002_Diffuse", "Ch10_1002_Normal");
            var realisticMats = new[] { matBody, matClothes };

            var fbxRoot = AssetDatabase.LoadAssetAtPath<GameObject>($"{RealisticZombieDir}/zombie.fbx");
            if (fbxRoot != null)
            {
                // Animatsiya kliplarini yuklab olish (har biri alohida FBX faylda)
                AnimationClip walkClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{RealisticZombieDir}/zombie_walk.fbx");
                AnimationClip runClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{RealisticZombieDir}/zombie_run.fbx");
                AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{RealisticZombieDir}/zombie_idle.fbx");
                AnimationClip attackClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{RealisticZombieDir}/zombie_attack.fbx");
                AnimationClip deathClip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"{RealisticZombieDir}/zombie_death.fbx");

                // MUHIM: FBX asset'iga qo'shilgan komponent build'ga saqlanmaydi.
                // Shuning uchun FBX dan nusxa olib, Animation + legacy kliplar bilan HAQIQIY .prefab yaratamiz.
                var inst = Object.Instantiate(fbxRoot);
                inst.name = "ZombieRealistic";
                foreach (var a in inst.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);
                var anim = inst.GetComponent<Animation>();
                if (anim == null) anim = inst.AddComponent<Animation>();
                void AddLegacy(AnimationClip c, string clipName, WrapMode wm)
                {
                    if (c == null) return;
                    c.legacy = true;
                    anim.AddClip(c, clipName);
                    var st = anim[clipName]; if (st != null) st.wrapMode = wm;
                }
                AddLegacy(walkClip, "Walk", WrapMode.Loop);
                AddLegacy(runClip, "Run", WrapMode.Loop);
                AddLegacy(idleClip, "Idle", WrapMode.Loop);
                AddLegacy(attackClip, "Punch", WrapMode.Loop);
                AddLegacy(deathClip, "Death", WrapMode.ClampForever);
                anim.clip = idleClip;
                anim.playAutomatically = true;
                anim.cullingType = AnimationCullingType.AlwaysAnimate;

                // Bo'yni o'lchab, modelni ~1.8 m ga keltiradigan ko'paytmani topamiz
                float nativeH = 1.8f;
                var smrs = inst.GetComponentsInChildren<SkinnedMeshRenderer>();
                if (smrs.Length > 0)
                {
                    Bounds bb = new Bounds(inst.transform.position, Vector3.zero);
                    bool firstB = true;
                    foreach (var s in smrs)
                    {
                        var lb = s.localBounds;
                        for (int i = 0; i < 8; i++)
                        {
                            var corner = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                            var p = inst.transform.InverseTransformPoint(s.transform.TransformPoint(corner));
                            if (firstB) { bb = new Bounds(p, Vector3.zero); firstB = false; }
                            else bb.Encapsulate(p);
                        }
                    }
                    if (bb.size.y > 0.01f) nativeH = bb.size.y;
                }
                // Zombi cho'kkan yuradi, shuning uchun T-poza bo'yini 2.1 m ga keltiramiz (cho'kkanda ~odam bo'yi yoki sal baland)
                float rScale = 2.1f / nativeH;

                // Bosh suyagini topib headOffset ni (native birlikda) o'lchaymiz
                float headOff = 0.17f;
                Transform headBone = null;
                foreach (var tr in inst.GetComponentsInChildren<Transform>())
                    if (tr.name.ToLower().Contains("head")) { headBone = tr; break; }
                if (headBone != null)
                {
                    float headY = inst.transform.InverseTransformPoint(headBone.position).y;
                    // Bosh suyagidan kalla markazigacha (~yarim masofa) — hitbox kallani qoplaydi
                    headOff = Mathf.Clamp((nativeH - headY) * 0.5f, 0.06f, 0.2f);
                }

                string prefabPath = $"{RealisticZombieDir}/ZombieRealistic.prefab";
                var savedPrefab = PrefabUtility.SaveAsPrefabAsset(inst, prefabPath);
                Object.DestroyImmediate(inst);
                var usePrefab = savedPrefab != null ? savedPrefab : fbxRoot;

                // Barcha turlar bitta realistik modeldan; o'lcham farqi ZombieDB.def.scale orqali, bu yerda normalizatsiya (rScale)
                void AddReal(ZombieKind kind, Color tint) =>
                    zm.entries.Add(new ZombieModels.Entry { kind = kind, prefab = usePrefab, materials = realisticMats, scale = rScale, tint = tint, headOffset = headOff });
                AddReal(ZombieKind.Walker, Color.white);
                AddReal(ZombieKind.Runner, new Color(0.95f, 0.85f, 0.85f));
                AddReal(ZombieKind.Spitter, new Color(0.80f, 0.98f, 0.80f));
                AddReal(ZombieKind.Brute, new Color(0.75f, 0.70f, 0.70f));
                AddReal(ZombieKind.Exploder, new Color(1.0f, 0.75f, 0.60f));
                AddReal(ZombieKind.Boss, new Color(0.65f, 0.55f, 0.60f));
                Debug.Log($"[ZombieBase] Realistik zombi prefab yaratildi (bo'y={nativeH:F2}m, rScale={rScale:F3}, headOff={headOff:F3})");
                return;
            }
        }

        // Agar RealisticZombie topilmasa zaxira (ZombieApocalypseKit)
        if (!AssetDatabase.IsValidFolder(ZombieKitDir)) return;

        foreach (var name in new[] { "Zombie_Basic", "Zombie_Chubby", "Zombie_Arm", "Zombie_Ribcage" })
        {
            string p = $"{ZombieKitDir}/{name}.fbx";
            if (!(AssetImporter.GetAtPath(p) is ModelImporter mi)) continue;
            bool changed = false;
            if (mi.animationType != ModelImporterAnimationType.Legacy) { mi.animationType = ModelImporterAnimationType.Legacy; changed = true; }
            if (mi.importCameras || mi.importLights) { mi.importCameras = false; mi.importLights = false; changed = true; }
            if (changed) mi.SaveAndReimport();
        }

        string nmPath = $"{Root}/Textures/zombies/Zombie_nm.png";
        if (AssetImporter.GetAtPath(nmPath) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }
        var nmTex = LowPolyStyle ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(nmPath);

        var atlas = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ZombieKitDir}/Zombie_Atlas.png");
        string matPath2 = $"{MatDir}/M_ZombieAtlas.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath2);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath2);
        }
        if (atlas != null) mat.SetTexture("_BaseMap", atlas);
        if (nmTex != null)
        {
            mat.SetTexture("_BumpMap", nmTex);
            mat.SetFloat("_BumpScale", 1.6f);
            mat.EnableKeyword("_NORMALMAP");
        }
        if (nmTex == null) { mat.SetTexture("_BumpMap", null); mat.DisableKeyword("_NORMALMAP"); }
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Smoothness", 0.12f);
        EditorUtility.SetDirty(mat);

        void AddFallback(ZombieKind kind, string file, Color tint, float headOffset)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ZombieKitDir}/{file}.fbx");
            if (prefab == null) return;
            var tmp = (GameObject)Object.Instantiate(prefab);
            var anim = tmp.GetComponentInChildren<Animation>();
            if (anim != null)
                foreach (AnimationState s in anim)
                    if (s.name.EndsWith("|Idle")) { s.clip.SampleAnimation(tmp, 0f); break; }
            float h = 1.5f;
            foreach (var t in tmp.GetComponentsInChildren<Transform>())
                if (t.name.ToLower() == "head") { h = t.position.y - tmp.transform.position.y + 0.4f; break; }
            Object.DestroyImmediate(tmp);
            h = Mathf.Clamp(h, 0.3f, 5f);
            zm.entries.Add(new ZombieModels.Entry { kind = kind, prefab = prefab, material = mat, scale = 1.8f / h, tint = tint, headOffset = headOffset });
        }
        AddFallback(ZombieKind.Walker, "Zombie_Basic", new Color(0.88f, 0.84f, 0.82f), 0.17f);
        AddFallback(ZombieKind.Runner, "Zombie_Arm", new Color(1f, 0.78f, 0.72f), 0.12f);
        AddFallback(ZombieKind.Brute, "Zombie_Chubby", new Color(0.68f, 0.72f, 0.75f), -0.03f);
        AddFallback(ZombieKind.Exploder, "Zombie_Chubby", new Color(1f, 0.58f, 0.25f), -0.03f);
        AddFallback(ZombieKind.Boss, "Zombie_Chubby", new Color(0.42f, 0.32f, 0.38f), -0.03f);
        AddFallback(ZombieKind.Spitter, "Zombie_Arm", new Color(0.6f, 1f, 0.55f), 0.12f);
    }

    static void ConfigureWeaponModels(WeaponModels wm)
    {
        wm.entries.Clear();
        if (!AssetDatabase.IsValidFolder(WeaponModelDir)) return;

        // Qo'lda tanlangan modellar (galereyadan): yo'l, burilish, uzunlik (m), o'ng qo'l va chap qo'l joyi
        var picks = new (string id, string path, Vector3 euler, float length, float grip, float fore)[]
        {
            ("glock", "glock/Glock_Pistol_1.fbx", Vector3.zero, 0.20f, 0.35f, 0.45f),
            ("usp", "usp/USP_Pistol_2.fbx", Vector3.zero, 0.24f, 0.35f, 0.45f),
            ("deagle", "deagle/Deagle_Pistol_3.fbx", Vector3.zero, 0.27f, 0.35f, 0.45f),
            ("mp9", "mp9/MP9_SubmachineGun_2.fbx", Vector3.zero, 0.42f, 0.40f, 0.70f),
            ("p90", "_Quaternius_UltimateGunPack/SubmachineGun_1.fbx", Vector3.zero, 0.50f, 0.45f, 0.72f),
            ("knife", "_Quaternius_ToonShooterGuns/Knife_1.fbx", new Vector3(215f, 0f, 0f), 0.30f, 0f, 0f),
            ("nova", "nova/Nova_Shotgun_1.fbx", Vector3.zero, 0.95f, 0.32f, 0.72f),
            ("ak47", "ak47/AK47_AssaultRifle_2.fbx", Vector3.zero, 0.88f, 0.40f, 0.68f),
            ("m4a4", "m4a4/M4A4_AssaultRifle2_1.fbx", Vector3.zero, 0.85f, 0.40f, 0.68f),
            ("awp", "awp/AWP_SniperRifle_3.fbx", Vector3.zero, 1.12f, 0.33f, 0.62f),
            ("negev", "negev/Negev_Bullpup_1.fbx", Vector3.zero, 0.95f, 0.38f, 0.68f),
        };
        foreach (var pk in picks)
        {
            string path = $"{WeaponModelDir}/{pk.path}";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) continue;
            if (mi.importAnimation || mi.materialImportMode == ModelImporterMaterialImportMode.None)
            {
                mi.importAnimation = false;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.SaveAndReimport();
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;
            wm.entries.Add(new WeaponModels.Entry { id = pk.id, prefab = prefab, euler = pk.euler, length = pk.length, gripZ = pk.grip, foreZ = pk.fore });
            Debug.Log($"[ZombieBase] Qurol modeli: {pk.id} <- {pk.path}");
        }
        // P90 modeli materialsiz keladi — to'q metall beramiz
        foreach (var en in wm.entries)
            if (en.id == "p90") en.material = Mat("P90Metal", new Color(0.12f, 0.13f, 0.12f), 0f, 0.45f, metallic: 0.6f);
        if (wm.entries.Count > 0) return;

        // Zaxira: har bir qurolning o'z papkasi: Models/Weapons/<id>/
        foreach (var rule in WeaponRules)
        {
            string dir = $"{WeaponModelDir}/{rule.id}";
            if (!AssetDatabase.IsValidFolder(dir)) continue;
            var guids = AssetDatabase.FindAssets("t:Model", new[] { dir });
            if (guids.Length == 0) continue;
            string path = AssetDatabase.GUIDToAssetPath(guids[0]);
            if (AssetImporter.GetAtPath(path) is ModelImporter mi &&
                (mi.importAnimation || mi.animationType != ModelImporterAnimationType.None || mi.materialImportMode == ModelImporterMaterialImportMode.None))
            {
                mi.importAnimation = false;
                mi.animationType = ModelImporterAnimationType.None;
                mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                mi.SaveAndReimport();
            }
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            wm.entries.Add(new WeaponModels.Entry { id = rule.id, prefab = prefab, euler = GuessEuler(prefab), length = rule.length });
            Debug.Log($"[ZombieBase] Qurol modeli: {rule.id} <- {path} euler={GuessEuler(prefab)}");
        }
        if (wm.entries.Count > 0) return;

        var models = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { WeaponModelDir }))
            models.Add(AssetDatabase.GUIDToAssetPath(guid));
        var used = new HashSet<string>();
        foreach (var rule in WeaponRules)
        {
            string pick = null;
            foreach (var key in rule.keys)
            {
                foreach (var m in models)
                    if (m.ToLower().Contains(key) && !used.Contains(m)) { pick = m; break; }
                if (pick != null) break;
            }
            if (pick == null) continue;
            used.Add(pick);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(pick);
            wm.entries.Add(new WeaponModels.Entry { id = rule.id, prefab = prefab, euler = GuessEuler(prefab), length = rule.length });
            Debug.Log($"[ZombieBase] Qurol modeli: {rule.id} <- {pick}");
        }
    }

    // Modelning eng uzun o'qini +Z ga qaratish (stvol yo'nalishi keyin test bilan tekshiriladi)
    static Vector3 GuessEuler(GameObject prefab)
    {
        var b = new Bounds();
        bool first = true;
        foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>())
        {
            if (mf.sharedMesh == null) continue;
            var mb = mf.sharedMesh.bounds;
            var c = mf.transform.localToWorldMatrix;
            var bb = new Bounds(c.MultiplyPoint3x4(mb.center), Vector3.zero);
            bb.Encapsulate(c.MultiplyPoint3x4(mb.min));
            bb.Encapsulate(c.MultiplyPoint3x4(mb.max));
            if (first) { b = bb; first = false; }
            else b.Encapsulate(bb);
        }
        // Yo'naltirishni endi ViewModelBuilder avtomatik qiladi; bu yerda tuzatish shart emas.
        return Vector3.zero;
    }
}
