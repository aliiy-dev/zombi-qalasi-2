using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// "-zbinput": CS rejimini virtual klaviatura/sichqoncha bilan tekshiradi (oyna yashirin bo'lsa ham).
// Yurish, sotib olish (B, 6), qurol olish (G), bombani sichqoncha bilan zararsizlantirish.
public class InputCheck : MonoBehaviour
{
    Keyboard kb;
    Mouse mouse;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zbinput") >= 0)
            new GameObject("InputCheck").AddComponent<InputCheck>();
    }

    void Log(string s) => Debug.Log("[InputCheck] " + s);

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
        OfflineMatch.Rule = ArenaRule.Bomb;
        OfflineMatch.Begin(gm);
        var bm = BombMatch.Current;
        var r = bm.R;
        yield return new WaitForSecondsRealtime(1f);
        Log($"boshlandi: holat={r.State} pul={r.GetMoney(0)} tugmalar: oldinga={Controls.Forward} ishlatish={Controls.Interact}");

        yield return Press(Key.B);
        Log($"B bosildi: do'kon ochiq={BombRound.ShopOpen}");
        yield return Press(Key.Digit6);
        Log($"6 bosildi: pul={r.GetMoney(0)} zirh={bm.PlayerArmor}");
        yield return Press(Key.B);
        Log($"B qayta: do'kon ochiq={BombRound.ShopOpen}");

        while (r.Frozen) yield return null;
        yield return new WaitForSecondsRealtime(1.5f);
        var om = bm.GetComponent<OfflineMatch>();
        foreach (var b in om.Soldiers)
        {
            Log($"bot {b.name}: {b.Visual.AnimDebug}");
            yield return new WaitForSecondsRealtime(0.15f);
            Log($"   0.15 s keyin: {b.Visual.AnimDebug}");
        }
        var cam = Camera.main;
        var mate = om.Soldiers[0];
        foreach (var b in om.Soldiers) if (b.Team == 0) { mate = b; break; }
        for (int k = 0; k < 4; k++)
        {
            if (k == 2) { mate.SetLoadout(mate.Pistol, BombRound.Index("ak47"), false); yield return null; }
            var mt = mate.transform;
            cam.transform.position = mt.position + mt.right * 2.6f + Vector3.up * 1.4f;
            cam.transform.LookAt(mt.position + Vector3.up * 0.9f);
            Shot($"walk{k}");
            yield return new WaitForSecondsRealtime(0.2f);
        }
        Vector3 start = gm.player.position;
        InputSystem.QueueStateEvent(kb, new KeyboardState(Controls.Forward));
        yield return new WaitForSecondsRealtime(1.5f);
        InputSystem.QueueStateEvent(kb, new KeyboardState());
        yield return null;
        Log($"{Controls.Forward} 1.5 s: siljish={Vector3.Distance(start, gm.player.position):0.00} m");
        InputSystem.QueueStateEvent(kb, new KeyboardState(Controls.Left));
        yield return new WaitForSecondsRealtime(0.8f);
        InputSystem.QueueStateEvent(kb, new KeyboardState());
        yield return null;
        Log($"{Controls.Left} 0.8 s: jami siljish={Vector3.Distance(start, gm.player.position):0.00} m");

        // Qurol tushishi: raqib botni o'ldiramiz -> qurol yerda; uni E bilan olamiz
        ArenaSoldier victim = null;
        foreach (var b in bm.GetComponent<OfflineMatch>().Soldiers) if (b.Team == 1 && b.Alive) { victim = b; break; }
        string had = WeaponDB.All[victim.Primary >= 0 ? victim.Primary : victim.Pistol].name;
        victim.Kill();
        yield return null;
        Log($"bot o'ldi ({had}), yerdagi qurollar={GunDrop.All.Count}");
        var drop = GunDrop.All[0];
        Teleport(gm, drop.transform.position);
        yield return null; yield return null;
        string before = gm.Weapons.Current?.def.name;
        if (GunDrop.All.Contains(drop)) yield return Press(Controls.Interact);
        yield return null;
        Log($"qurol olish: oldin={before} keyin={gm.Weapons.Current?.def.name} slotlar={gm.Weapons.Slots.Count} yerda={GunDrop.All.Count}");

        // Bomba: qo'yilishini kutamiz, hujumchilarni yo'qotib, sichqoncha bilan zararsizlantiramiz
        gm.Health.HealFull();
        Teleport(gm, new Vector3(0, 0, 44));
        Time.timeScale = 3f;
        float t = 0;
        while (r.State == BombRound.Phase.Live && t < 120f) { t += Time.unscaledDeltaTime; if (gm.LocalDead) break; yield return null; }
        Time.timeScale = 1f;
        yield return null; yield return null;
        if (r.State == BombRound.Phase.Planted)
        {

            cam.transform.position = r.BombPos + new Vector3(1.1f, 0.9f, -1.1f);
            cam.transform.LookAt(r.BombPos);
            Shot("c4");
        }
        Log($"holat={r.State} nuqta={r.Site} C4 ko'rinadi={GameObject.Find("C4") != null && GameObject.Find("C4").activeSelf} o'ldim={gm.LocalDead}");
        if (r.State == BombRound.Phase.Planted && !gm.LocalDead)
        {
            foreach (var b in bm.GetComponent<OfflineMatch>().Soldiers) if (b.Team == r.Attackers) b.Kill();
            Teleport(gm, r.BombPos + Vector3.right * 0.8f);
            yield return null; yield return null;
            Log($"bomba yonida: FireDefuse={BombRound.FireDefuse} qurol o'qi={gm.Weapons.Current?.mag}");
            int ammo = gm.Weapons.Current != null ? gm.Weapons.Current.mag : 0;
            InputSystem.QueueStateEvent(mouse, new MouseState().WithButton(MouseButton.Left));
            t = 0;
            while (r.State == BombRound.Phase.Planted && t < 9f) { t += Time.unscaledDeltaTime; yield return null; }
            InputSystem.QueueStateEvent(mouse, new MouseState());
            Log($"sichqoncha bilan: holat={r.State} sabab={r.LastReason} o'q sarflandi={ammo - (gm.Weapons.Current != null ? gm.Weapons.Current.mag : 0)}");
        }
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }

    void Shot(string name)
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
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, "input_" + name + ".png"), tex.EncodeToPNG());
    }

    static void Teleport(GameManager gm, Vector3 pos)
    {
        var cc = gm.player.GetComponent<CharacterController>();
        cc.enabled = false; gm.player.position = OfflineMatch.Ground(pos) + Vector3.up * 0.1f; cc.enabled = true;
    }
}
