using System.Collections;
using System.IO;
using UnityEngine;

// Avtomatik test: o'yinni "-zbtest" parametri bilan ishga tushirsangiz, u o'zi o'ynab, skrinshotlar oladi.
// Oddiy o'yinda bu skript hech narsa qilmaydi.
public class AutoTest : MonoBehaviour
{
    string dir;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zbtest") >= 0)
            new GameObject("AutoTest").AddComponent<AutoTest>();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void BootNet()
    {
        var args = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(args, "-zbhost") >= 0 || System.Array.IndexOf(args, "-zbjoin") >= 0)
            new GameObject("AutoTestNet").AddComponent<AutoTestNet>();
    }

    IEnumerator Start()
    {
        dir = Path.Combine(Application.dataPath, "..", "TestShots");
        Directory.CreateDirectory(dir);
        var gm = GameManager.I;
        yield return new WaitForSecondsRealtime(2f);
        Shot("01_menu");
        yield return new WaitForSecondsRealtime(0.5f);

        gm.StartGame();
        yield return new WaitForSecondsRealtime(4f);
        Shot("01b_intro");
        StoryManager.I.SkipIntro();
        gm.Motor.SetLook(0f, 5f);
        yield return new WaitForSecondsRealtime(1.5f);
        Shot("02_start");

        // Xarita: so'qmoq yo'l va vertolyot maydoni
        Teleport(gm, new Vector3(-3f, 0.2f, 24f));
        gm.Motor.SetLook(10f, 4f);
        yield return new WaitForSecondsRealtime(1f);
        Shot("02b_trail");
        Teleport(gm, new Vector3(-20f, 0.2f, 30f));
        gm.Motor.SetLook(70f, 6f);
        yield return new WaitForSecondsRealtime(1f);
        Shot("02c_lz");
        Teleport(gm, new Vector3(0f, 0.2f, -6f));

        gm.Motor.SetLook(0f, 70f);
        yield return new WaitForSecondsRealtime(1f);
        Shot("03_legs");

        gm.Motor.SetLook(-60f, 8f);
        yield return new WaitForSecondsRealtime(1f);
        Shot("04_stations");

        gm.Weapons.Give(WeaponDB.Get("ak47"), 2);
        gm.Motor.SetLook(150f, 3f);
        yield return new WaitForSecondsRealtime(1f);
        Shot("05_ak47");

        // Har bir qurolni ko'rsatish (model yo'nalishini tekshirish uchun)
        gm.Motor.SetLook(20f, 2f);
        foreach (var def in WeaponDB.All)
        {
            gm.Weapons.Give(def);
            yield return new WaitForSecondsRealtime(0.6f);
            Shot("w_" + def.id);
        }

        gm.Weapons.DebugMelee();
        yield return new WaitForSecondsRealtime(0.22f);
        Shot("knife");
        yield return new WaitForSecondsRealtime(0.6f);

        gm.Build.SetActive(true);
        gm.Motor.SetLook(0f, 20f);
        yield return new WaitForSecondsRealtime(1f);
        Shot("06_build");
        gm.Build.SetActive(false);

        // Zombini yaqindan ko'rish
        gm.Motor.SetLook(0f, 8f);
        Vector3 zp = gm.player.position + Vector3.forward * 3.5f;
        if (UnityEngine.AI.NavMesh.SamplePosition(zp, out var nh, 3f, UnityEngine.AI.NavMesh.AllAreas))
        {
            var z = ZombieFactory.Create(ZombieKind.Walker, nh.position, 1);
            z.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            RoundManager.I.Alive.Add(z);
            var rn = ZombieFactory.Create(ZombieKind.Runner, nh.position + new Vector3(-2.2f, 0f, 1.5f), 1);
            rn.MakeGold();   // SURPRISE testi: oltin zombi
            RoundManager.I.Alive.Add(rn);
            var b = ZombieFactory.Create(ZombieKind.Brute, nh.position + new Vector3(2.2f, 0f, 1.5f), 6);
            b.transform.rotation = Quaternion.Euler(0f, 200f, 0f);
            RoundManager.I.Alive.Add(b);
        }
        yield return new WaitForSecondsRealtime(0.4f);
        Shot("06b_zombie_close");

        // O'lim testi: biri tanaga, biri kallaga otiladi — yiqilish ko'rinadimi?
        {
            var victims = new System.Collections.Generic.List<Zombie>(RoundManager.I.Alive);
            if (victims.Count >= 1) victims[0].ApplyDamage(99999f, victims[0].transform.position + Vector3.up, Vector3.forward, DamageSource.Bullet, false); // tanaga
            if (victims.Count >= 2) victims[1].ApplyDamage(99999f, victims[1].AimPoint, Vector3.forward, DamageSource.Bullet, true);                        // kallaga
        }
        yield return new WaitForSecondsRealtime(0.3f);
        Shot("09_death_mid");
        yield return new WaitForSecondsRealtime(0.6f);
        Shot("09b_death_end");

        // Diagnostika: hitbox va ko'rinadigan model bir joydami?
        foreach (var z in RoundManager.I.Alive)
        {
            var rend = z.GetComponentInChildren<SkinnedMeshRenderer>();
            Debug.Log($"[Diag] {z.name} pos={z.transform.position} scale={z.transform.localScale.y:0.00} layer={z.gameObject.layer}");
            if (rend != null) Debug.Log($"[Diag]   model bounds center={rend.bounds.center} size={rend.bounds.size}");
            foreach (var c in z.GetComponentsInChildren<Collider>())
                Debug.Log($"[Diag]   collider {c.name} {c.GetType().Name} layer={c.gameObject.layer} enabled={c.enabled} bounds center={c.bounds.center} size={c.bounds.size}");
            Vector3 cam = gm.Motor.cam.position;
            var hits = Physics.RaycastAll(cam, (z.AimPoint - cam).normalized, 50f, Layers.ShootMask, QueryTriggerInteraction.Ignore);
            foreach (var h in hits) Debug.Log($"[Diag]   ray -> {h.collider.name} layer={h.collider.gameObject.layer} dist={h.distance:0.00}");
            Debug.Log($"[Diag]   overlap zombieMask = {Physics.OverlapSphere(z.AimPoint, 0.5f, Layers.ZombieMask, QueryTriggerInteraction.Ignore).Length}");
        }

        RoundManager.I.SkipPrep();
        yield return new WaitForSecondsRealtime(14f);
        LookAtNearestZombie(gm);
        yield return new WaitForSecondsRealtime(0.3f);
        Shot("07_zombies");
        yield return new WaitForSecondsRealtime(8f);
        LookAtNearestZombie(gm);
        yield return new WaitForSecondsRealtime(0.3f);
        Shot("08_close");

        Debug.Log($"[AutoTest] Raund={RoundManager.I.Round} Tirik={RoundManager.I.Alive.Count} Qolgan={RoundManager.I.Remaining} HP={gm.Health.HP:0} HQ={gm.HQ.HP:0} FPS={1f / Time.smoothDeltaTime:0}");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    static void Teleport(GameManager gm, Vector3 pos)
    {
        var cc = gm.player.GetComponent<CharacterController>();
        cc.enabled = false;
        gm.player.position = pos;
        cc.enabled = true;
    }

    void LookAtNearestZombie(GameManager gm)
    {
        Zombie best = null;
        float bestD = float.MaxValue;
        foreach (var z in RoundManager.I.Alive)
        {
            float d = Vector3.Distance(z.transform.position, gm.player.position);
            if (d < bestD) { bestD = d; best = z; }
        }
        if (best == null) return;
        Vector3 dir = best.AimPoint - gm.Motor.cam.position;
        float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
        gm.Motor.SetLook(yaw, pitch);
    }

    void Shot(string name)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
        Debug.Log("[AutoTest] " + name);
    }
}
