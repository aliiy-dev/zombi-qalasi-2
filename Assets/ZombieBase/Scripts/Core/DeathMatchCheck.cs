using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// "-zbdm": Deathmatch va AWP'ni virtual klaviatura/sichqoncha bilan yashirin tekshiradi.
public class DeathMatchCheck : MonoBehaviour
{
    Keyboard kb;
    Mouse mouse;
    int fails;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zbdm") >= 0)
            new GameObject("DeathMatchCheck").AddComponent<DeathMatchCheck>();
    }

    void Log(string s) => Debug.Log("[DMCheck] " + s);
    void Check(bool ok, string what) { if (!ok) fails++; Log((ok ? "OK   " : "XATO ") + what); }

    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(kb, new KeyboardState(key));
        yield return null; yield return null;
        InputSystem.QueueStateEvent(kb, new KeyboardState());
        yield return null; yield return null;
    }

    IEnumerator Start()
    {
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        kb = InputSystem.AddDevice<Keyboard>("TestKeyboard");
        mouse = InputSystem.AddDevice<Mouse>("TestMouse");
        kb.MakeCurrent(); mouse.MakeCurrent();
        var gm = GameManager.I;
        yield return new WaitForSecondsRealtime(2f);
        ArenaMap.Selection = 2;
        OfflineMatch.Rule = ArenaRule.Deathmatch;
        BombRound.SkillOverride = 2;
        OfflineMatch.Begin(gm);
        var match = OfflineMatch.Current;
        var dm = DeathMatch.Current;
        yield return new WaitForSecondsRealtime(0.5f);
        Check(dm != null && dm.Count == 10, $"Deathmatch boshlandi: ishtirokchilar={dm?.Count} tirilish joylari={dm?.SpotCount}");
        Check(dm.SpotCount > 40, "xaritada yetarli tirilish joyi bor");
        Check(Mathf.Abs(dm.Remaining - 480f) < 2f, $"match vaqti {dm.Remaining:0} s (8 daqiqa)");
        Check(gm.Weapons.Slots.Count == 2, $"boshlang'ich qurollar: {gm.Weapons.Slots.Count} ta, qo'lda {gm.Weapons.Current?.def.name}");

        // Qurol menyusi: B, keyin 9 (AWP)
        dm.ProtectPlayer(999f);
        yield return Press(Controls.BuildMode);
        Check(BombRound.ShopOpen, "B — qurol menyusi ochildi");
        int awp = BombRound.Index("awp");
        yield return Press(awp == 9 ? Key.Digit0 : Key.Digit1 + awp);
        Check(!BombRound.ShopOpen && dm.PlayerPrimary == awp, $"AWP tanlandi: asosiy={WeaponDB.All[dm.PlayerPrimary].name}");
        bool hasAwp = false;
        foreach (var w in gm.Weapons.Slots) if (w.def.id == "awp") hasAwp = true;
        Check(hasAwp, "AWP qo'lga berildi");

        // Ball: o'yinchi botni o'ldiradi (+20)
        var a = match.Soldiers[0]; var b = match.Soldiers[1]; var c = match.Soldiers[2];
        a.TestFullHp(); b.TestFullHp();
        int before = dm.Points(0);
        a.Hit(500f, null);
        yield return null;
        Check(dm.Points(0) == before + 20 && dm.Kills(0) == 1, $"o'ldirish +20: ball {before} -> {dm.Points(0)}");

        // Sherik: o'yinchi 60 zarar beradi, boshqa bot o'ldiradi (+10)
        before = dm.Points(0);
        int cBefore = dm.Points(dm.IdOf(c));
        b.TestFullHp();
        b.Hit(60f, null);
        b.Hit(500f, c);
        yield return null;
        Check(dm.Points(0) == before + 10 && dm.Assists(0) == 1, $"sherik +10: ball {before} -> {dm.Points(0)}");
        Check(dm.Points(dm.IdOf(c)) == cBefore + 20, $"bot ham bot o'ldirib +20 oldi ({dm.NameOf(dm.IdOf(c))})");
        Check(dm.Feed.Count >= 2, "o'ldirishlar lentasi: " + (dm.Feed.Count > 0 ? dm.Feed[dm.Feed.Count - 1].text : "-"));

        // Bot o'lgach 2 s da boshqa joyda tiriladi
        Vector3 deadAt = a.transform.position;
        yield return new WaitForSeconds(DeathMatch.RespawnDelay + 0.5f);
        Check(a.Alive, $"bot tirildi, masofa {Vector3.Distance(deadAt, a.transform.position):0} m");

        // AWP: optika bilan yugurayotgan botga 8 marta otamiz
        gm.Weapons.SelectSlot(gm.Weapons.Slots.FindIndex(w => w.def.id == "awp"));
        yield return new WaitForSeconds(0.5f);
        var target = match.Soldiers[3];
        int hits = 0, shots = 0;
        var cam = gm.Weapons.cam;
        for (int k = 0; k < 12; k++)
        {
            if (!target.Alive) yield return new WaitForSeconds(DeathMatch.RespawnDelay + 0.3f);
            // nishondan 25 m narida turamiz
            Vector3 tp = target.transform.position;
            Vector3 from = OfflineMatch.Ground(tp + Quaternion.Euler(0, k * 45, 0) * Vector3.forward * 25f);
            Teleport(gm, from);
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right));
            float t = 0;
            while (t < 0.8f) { t += Time.deltaTime; AimAt(gm, cam, target); yield return null; }
            bool scoped = gm.Weapons.ScopeActive;
            int killsBefore = dm.Kills(0);
            AimAt(gm, cam, target);
            yield return null;
            AimAt(gm, cam, target);
            // Ko'rinadimi: qarash chizig'idagi birinchi narsa — nishonning o'zi
            bool visible = Physics.Raycast(cam.position, cam.forward, out var look, 250f, Layers.ShootMask, QueryTriggerInteraction.Ignore)
                && look.collider.GetComponentInParent<ArenaSoldier>() == target;
            string seen = look.collider != null ? look.collider.name : "-";
            float spread = gm.Weapons.Spread;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Right).WithButton(MouseButton.Left));
            yield return null; yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState());
            yield return new WaitForSeconds(0.2f);
            bool hit = dm.Kills(0) > killsBefore;
            if (visible && scoped) { shots++; if (hit) hits++; }
            Log($"  o'q {k + 1}: ko'rinadi={visible} ({seen}) optika={scoped} tarqoqlik={spread:0.00} tegdi={hit} bot tezligi={target.GetComponent<UnityEngine.AI.NavMeshAgent>().velocity.magnitude:0.0}");
            yield return new WaitForSeconds(1.2f);
        }
        Check(shots > 0 && hits >= shots - 1, $"AWP optika bilan: {hits}/{shots} tegdi");

        // O'yinchi o'lsa 2 s da tiriladi, turli joyda
        dm.ProtectPlayer(0f);
        Vector3 diedAt = gm.player.position;
        gm.Health.TakeDamage(999f);
        yield return null;
        Check(gm.LocalDead, "o'yinchi o'ldi");
        yield return new WaitForSeconds(DeathMatch.RespawnDelay + 0.5f);
        Check(!gm.LocalDead, $"o'yinchi tirildi, masofa {Vector3.Distance(diedAt, gm.player.position):0} m, qurol {gm.Weapons.Current?.def.name}");

        // Botlar o'zaro jang qiladimi (FFA) — 40 s tezlashtirilgan
        dm.ProtectPlayer(999f);
        int feed = 0; foreach (var f in dm.Feed) feed++;
        Time.timeScale = 6f;
        yield return new WaitForSecondsRealtime(10f);
        Time.timeScale = 1f;
        int botKills = 0;
        for (int i = 1; i < dm.Count; i++) botKills += dm.Kills(i);
        Check(botKills >= 3, $"botlar bir-birini o'ldiryapti: jami {botKills} ta, yetakchi {dm.NameOf(dm.Ranking()[0])} {dm.Points(dm.Ranking()[0])} ball");

        // Vaqt tugashi
        dm.SetRemaining(1f);
        yield return new WaitForSecondsRealtime(2f);   // match tugaganda o'yin vaqti to'xtaydi
        Check(match.Finished, $"match tugadi: o'rin {dm.PlaceOf(0)}, ball {dm.Points(0)}");
        Shot(gm, "dm_end");
        Log($"NATIJA: xatolar={fails}");
        yield return new WaitForSecondsRealtime(0.5f);
        Application.Quit(fails == 0 ? 0 : 3);
    }

    static void AimAt(GameManager gm, Transform cam, ArenaSoldier target)
    {
        Vector3 d = target.transform.position + Vector3.up * 1.0f - cam.position;
        float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float pitch = -Mathf.Asin(d.normalized.y) * Mathf.Rad2Deg;
        gm.Motor.SetLook(yaw, pitch);
    }

    static void Teleport(GameManager gm, Vector3 pos)
    {
        var cc = gm.player.GetComponent<CharacterController>();
        cc.enabled = false; gm.player.position = pos + Vector3.up * 0.1f; cc.enabled = true;
    }

    static void Shot(GameManager gm, string name)
    {
        var cam = Camera.main;
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        cam.targetTexture = rt; cam.Render(); cam.targetTexture = null;
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        RenderTexture.active = null; RenderTexture.ReleaseTemporary(rt);
        var dir = System.IO.Path.Combine(Application.dataPath, "..", "TestShots");
        System.IO.Directory.CreateDirectory(dir);
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
    }
}
