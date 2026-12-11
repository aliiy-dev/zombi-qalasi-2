using System.Collections;
using System.IO;
using UnityEngine;

// Multiplayer avtomatik testi: "-zbhost" (xost) yoki "-zbjoin 127.0.0.1" (mijoz) parametrlari bilan ishga tushiriladi.
public class AutoTestNet : MonoBehaviour
{
    string dir, tag;

    IEnumerator Start()
    {
        var args = System.Environment.GetCommandLineArgs();
        bool host = System.Array.IndexOf(args, "-zbhost") >= 0;
        int ji = System.Array.IndexOf(args, "-zbjoin");
        string ip = ji >= 0 && ji + 1 < args.Length ? args[ji + 1] : "127.0.0.1";
        tag = host ? "host" : "client";
        dir = Path.Combine(Application.dataPath, "..", "TestShots");
        Directory.CreateDirectory(dir);
        var gm = GameManager.I;
        var net = NetGame.I;
        NetGame.LocalName = host ? "Xost" : "Mehmon";
        yield return new WaitForSecondsRealtime(2f);
        if (System.Array.IndexOf(args, "-zbversus") >= 0) { yield return Versus(host, ip); Application.Quit(); yield break; }

        if (host)
        {
            net.Host();
            Log($"xost ochildi, status={NetGame.Status}");
            float t = 0f;
            while (net.Players.Count < 2 && t < 40f) { t += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            Log($"lobbida {net.Players.Count} o'yinchi");
            yield return new WaitForSecondsRealtime(1f);
            Shot("lobby");
            net.HostStartGame();
            yield return new WaitForSecondsRealtime(1f);
            StoryManager.I.SkipIntro();
            yield return new WaitForSecondsRealtime(1f);
            RoundManager.I.SkipPrep();
            yield return new WaitForSecondsRealtime(16f);
            LookAtAvatarOrZombie(gm);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("game");
            yield return new WaitForSecondsRealtime(12f);
            Log($"YAKUN: raund={RoundManager.I.Round} tirik zombi={RoundManager.I.Alive.Count} o'yinchilar={net.Players.Count} pul=${Economy.I.Points}");
        }
        else
        {
            yield return new WaitForSecondsRealtime(3f);
            net.StartSearch();
            yield return new WaitForSecondsRealtime(3f);
            Log($"topilgan o'yinlar: {net.FoundGames().Count}");
            foreach (var g in net.FoundGames()) Log($"  server: {g.name} | xarita={g.map} | rejim={g.mode} | {g.count}/{g.capacity} | ping={g.ping} ms | {g.ip}");
            net.Join(ip);
            float t = 0f;
            while (!net.InLobby && t < 10f) { t += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            Log($"lobby={net.InLobby} id={Net.LocalId} status={NetGame.Status}");
            Shot("lobby");
            t = 0f;
            while (gm.State != GameState.Playing && t < 30f) { t += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            Log($"o'yin boshlandi: {gm.State == GameState.Playing}");
            yield return new WaitForSecondsRealtime(1f);
            StoryManager.I.SkipIntro();
            yield return new WaitForSecondsRealtime(16f);
            LookAtAvatarOrZombie(gm);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("game");
            LogAvatars();
            Log($"mijoz ko'rgan: zombilar={net.Zombies.Count} o'yinchilar={net.Players.Count} raund={RoundManager.I.Round}");

            // Zarba sinovi: eng yaqin zombiga katta zarar -> xost o'ldirishi va pul yuborishi kerak
            int before = Economy.I.Points;
            Zombie target = null;
            foreach (var z in net.Zombies.Values) if (z != null && !z.Dead) { target = z; break; }
            if (target != null)
            {
                target.ApplyDamage(99999f, target.AimPoint, Vector3.forward, DamageSource.Bullet, true);
                yield return new WaitForSecondsRealtime(1.5f);
                Log($"ZARBA SINOVI: zombi o'ldi={target == null || target.Dead} pul {before} -> {Economy.I.Points}");
            }
            else Log("ZARBA SINOVI: zombi topilmadi");
            yield return new WaitForSecondsRealtime(8f);
        }
        Application.Quit();
    }

    // CS rejimi (Qumtepa) LAN testi: sotib olish, o'q uzish, bomba qo'yish va zararsizlantirish
    IEnumerator Versus(bool host, string ip)
    {
        var gm = GameManager.I;
        var net = NetGame.I;
        ArenaMap.Selection = 2;
        float t = 0f;
        if (host)
        {
            net.Host(SessionKind.Versus);
            while (net.Players.Count < 2 && t < 40f) { t += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
            Log($"lobbida {net.Players.Count} o'yinchi, qoida={net.LanRule}, xarita={net.MapName}");
            net.HostStartGame();
        }
        else
        {
            yield return new WaitForSecondsRealtime(2f);
            net.StartSearch();
            yield return new WaitForSecondsRealtime(3f);
            foreach (var g in net.FoundGames()) Log($"  server: {g.name} | xarita={g.map} | rejim={g.mode} | {g.count}/{g.capacity}");
            net.Join(ip);
            while (gm.State != GameState.Playing && t < 40f) { t += 0.5f; yield return new WaitForSecondsRealtime(0.5f); }
        }
        yield return new WaitForSecondsRealtime(1.5f);
        var b = net.Bomb;
        var me = net.Players.Find(p => p.id == Net.LocalId);
        Log($"boshlandi: bomba={(b != null)} xarita={ArenaMap.Names[ArenaMap.Current]} jamoa={me.team} hujum={(b != null && b.Attackers == me.team)} holat={b?.State} pul={b?.GetMoney(Net.LocalId)} pos={gm.player.position}");
        Log($"sotib olish: {net.RequestBuy(host ? 5 : 0)}");
        yield return new WaitForSecondsRealtime(1f);
        Log($"xariddan keyin: pul={b.GetMoney(Net.LocalId)} qurol={gm.Weapons.Current?.def.name} zirh={net.LocalArmor} slotlar={gm.Weapons.Slots.Count}");
        Shot("qumtepa_spawn");
        while (b.State == BombRound.Phase.Freeze) yield return null;
        Log($"raund jonli: {b.State} vaqt={b.Clock:0}");

        // 1-raund: xost (himoyachi) mijozning yoniga borib uni otadi
        if (host)
        {
            var enemy = net.Players.Find(p => p.id != Net.LocalId);
            Teleport(gm, enemy.pos + new Vector3(0, 0, 4));
            for (int i = 0; i < 12 && enemy.hp > 0; i++)
            {
                yield return new WaitForSecondsRealtime(0.35f);
                Vector3 from = gm.player.position + Vector3.up * 1.5f;
                net.RequestShot((enemy.pos + Vector3.up * 1.05f - from).normalized);
            }
            Log($"raqib hp={enemy.hp} o'ldirishlar={me.kills}");
        }
        t = 0f;
        while (b.State != BombRound.Phase.Ended && t < 20f) { t += Time.unscaledDeltaTime; yield return null; }
        Log($"1-raund: g'olib={b.LastWinner} sabab={b.LastReason} hisob={b.Wins[0]}-{b.Wins[1]} o'ldim={gm.LocalDead}");
        while (b.State != BombRound.Phase.Freeze) yield return null;
        yield return new WaitForSecondsRealtime(0.5f);
        Log($"2-raund: pul={b.GetMoney(Net.LocalId)} qurol={gm.Weapons.Current?.def.name} hp={gm.Health.HP} tashuvchi={b.Carrier}");
        while (b.State == BombRound.Phase.Freeze) yield return null;

        // 2-raund: mijoz (hujumchi) A nuqtaga bomba qo'yadi, xost zararsizlantiradi
        if (!host)
        {
            Teleport(gm, ArenaMap.Sites[0]);
            NetGame.TestUse = true;
            t = 0f;
            while (b.State == BombRound.Phase.Live && t < 18f) { t += Time.unscaledDeltaTime; yield return null; }
            NetGame.TestUse = false;
            Log($"bomba: holat={b.State} nuqta={b.Site} pos={b.BombPos}");
            Teleport(gm, ArenaMap.Sites[1] + new Vector3(0, 0, -6));
            gm.Motor.SetLook(0, 10);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("qumtepa_B");
        }
        else
        {
            t = 0f;
            while (b.State != BombRound.Phase.Planted && t < 15f) { t += Time.unscaledDeltaTime; yield return null; }
            Log($"xost ko'rdi: holat={b.State} nuqta={b.Site}");
            Teleport(gm, b.BombPos + new Vector3(1, 0, 0));
            yield return new WaitForSecondsRealtime(0.5f);
            NetGame.TestUse = true;
            t = 0f;
            while (b.State == BombRound.Phase.Planted && t < 12f) { t += Time.unscaledDeltaTime; yield return null; }
            NetGame.TestUse = false;
            gm.Motor.SetLook(200, 5);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("qumtepa_A");
        }
        t = 0f;
        while (b.State != BombRound.Phase.Ended && t < 10f) { t += Time.unscaledDeltaTime; yield return null; }
        Log($"2-raund: g'olib={b.LastWinner} sabab={b.LastReason} hisob={b.Wins[0]}-{b.Wins[1]} pul={b.GetMoney(Net.LocalId)}");
        if (host)
        {
            Teleport(gm, new Vector3(0, 0, -30)); gm.Motor.SetLook(0, 0);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("qumtepa_mid");
            Teleport(gm, new Vector3(38, 0, -30)); gm.Motor.SetLook(0, 0);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("qumtepa_longA");
            Teleport(gm, new Vector3(-38, 0, -30)); gm.Motor.SetLook(0, 0);
            yield return new WaitForSecondsRealtime(0.3f);
            Shot("qumtepa_tunnelB");
            var cam = gm.Motor.cam;
            var parent = cam.parent; var lp = cam.localPosition; var lr = cam.localRotation;
            cam.SetParent(null);
            cam.position = new Vector3(0, 95, -40); cam.rotation = Quaternion.Euler(62, 0, 0);
            Shot("qumtepa_overview");
            cam.SetParent(parent); cam.localPosition = lp; cam.localRotation = lr;
        }
        yield return new WaitForSecondsRealtime(3f);
    }

    static void Teleport(GameManager gm, Vector3 pos)
    {
        var cc = gm.player.GetComponent<CharacterController>();
        cc.enabled = false; gm.player.position = OfflineMatch.Ground(pos) + Vector3.up * 0.1f; cc.enabled = true;
    }

    void LookAtAvatarOrZombie(GameManager gm)
    {
        Vector3? target = null;
        foreach (var p in NetGame.I.Players)
            if (p.avatar != null) { target = p.avatar.transform.position + Vector3.up; break; }
        if (target == null)
            foreach (var z in NetGame.I.Zombies.Values)
                if (z != null) { target = z.AimPoint; break; }
        if (target == null) return;
        Vector3 d = target.Value - gm.Motor.cam.position;
        gm.Motor.SetLook(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg);
    }

    void LogAvatars()
    {
        foreach (var p in NetGame.I.Players)
        {
            if (p.avatar == null) continue;
            var g = p.avatar.Gun;
            string gi = g == null ? "yo'q" : $"{g.name} act={g.activeInHierarchy} pos={g.transform.position} r={g.GetComponentsInChildren<Renderer>().Length} b={(g.GetComponentInChildren<Renderer>() != null ? g.GetComponentInChildren<Renderer>().bounds.size.ToString() : "-")}";
            Log($"avatar {p.name} pos={p.avatar.transform.position} qurol: {gi}");
        }
    }

    void Log(string s) => Debug.Log($"[NetTest:{tag}] {s}");
    // Oyna yashirin bo'lsa ham ishlaydi: kamera to'g'ridan-to'g'ri RenderTexture'ga chiziladi (HUD'siz)
    void Shot(string name)
    {
        var cam = Camera.main;
        if (cam == null) { ScreenCapture.CaptureScreenshot(Path.Combine(dir, $"mp_{tag}_{name}.png")); return; }
        var rt = RenderTexture.GetTemporary(1280, 720, 24);
        var old = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = old;
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);
        File.WriteAllBytes(Path.Combine(dir, $"mp_{tag}_{name}.png"), tex.EncodeToPNG());
        Destroy(tex);
        Log("skrinshot " + name);
    }
}
