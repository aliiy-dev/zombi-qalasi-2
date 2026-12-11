using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// Video yozish uchun ko'rsatuv: o'yinni "-zbshowcase" parametri bilan ishga tushirsangiz, u o'zi o'ynab,
// o'yindagi MAVJUD holatlarni ketma-ket ko'rsatadi (do'kon, sirli quti, kuchaytirish, qurilish, qobiliyatlar,
// bonuslar, yomg'ir, boss, Qonli Oy, katta raund, o'lim/tirilish, vertolyot evakuatsiyasi).
// O'yin mexanikasini o'zgartirmaydi; oddiy o'yinda bu skript hech narsa qilmaydi.
[DefaultExecutionOrder(-1000)]
public class ShowcaseTour : MonoBehaviour
{
    const BindingFlags NP = BindingFlags.Instance | BindingFlags.NonPublic;

    GameManager gm;
    RoundManager rm;
    bool godMode = true;
    int clearAt = -1;
    float nextHeal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zbshowcase") >= 0)
            new GameObject("ShowcaseTour").AddComponent<ShowcaseTour>();
    }

    // ---------------- yordamchilar ----------------

    void Update()
    {
        // Boshqaruv kanali faqat o'yin mantiqi o'qiyotganda yoqiq (HUD esa oddiy PC ko'rinishida qoladi)
        TouchInput.Active = true;
        if (gm == null || !godMode || gm.State != GameState.Playing) return;
        if (Time.unscaledTime < nextHeal) return;
        nextHeal = Time.unscaledTime + 0.25f;
        gm.Health.HealFull();
        gm.HQ.RepairFull();
    }

    void LateUpdate()
    {
        // TouchControls yo'q (PC) — "shu kadrda bosildi" ro'yxatini o'zimiz tozalaymiz (bir kadr kechikib)
        if (clearAt >= 0 && Time.frameCount > clearAt)
        {
            TouchInput.EndFrame();
            clearAt = -1;
        }
        TouchInput.Active = false;   // OnGUI'dan oldin o'chiriladi: telefon tugmalari va kattalashtirilgan HUD chizilmaydi
    }

    void Tap(Key k)
    {
        TouchInput.Tap(k);
        clearAt = Time.frameCount;
    }

    static WaitForSecondsRealtime Wait(float s) => new WaitForSecondsRealtime(s);

    float Yaw => gm.player.eulerAngles.y;
    float Pitch => gm.Motor.Pitch;

    void Angles(Vector3 target, out float yaw, out float pitch)
    {
        Vector3 d = target - gm.Motor.cam.position;
        yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
    }

    IEnumerator LookTo(float yaw, float pitch, float dur)
    {
        float y0 = Yaw, p0 = Pitch, t = 0f;
        while (t < dur)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / dur));
            gm.Motor.SetLook(Mathf.LerpAngle(y0, yaw, k), Mathf.Lerp(p0, pitch, k));
            yield return null;
        }
    }

    IEnumerator LookAt(Vector3 target, float dur)
    {
        Angles(target, out var y, out var p);
        yield return LookTo(y, p, dur);
    }

    void Teleport(Vector3 pos)
    {
        var cc = gm.player.GetComponent<CharacterController>();
        cc.enabled = false;
        gm.player.position = pos + Vector3.up * 0.15f;
        cc.enabled = true;
    }

    IEnumerator WalkTo(Vector3 target, bool sprint = false, float timeout = 9f)
    {
        float t = 0f;
        TouchInput.SetHeld(Controls.Sprint, sprint);
        while (t < timeout)
        {
            Vector3 d = target - gm.player.position;
            d.y = 0f;
            if (d.magnitude < 0.5f) break;
            float want = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            float y = Mathf.LerpAngle(Yaw, want, 1f - Mathf.Exp(-5f * Time.deltaTime));
            gm.Motor.SetLook(y, Mathf.MoveTowards(Pitch, 4f, 40f * Time.deltaTime));
            float off = Mathf.Abs(Mathf.DeltaAngle(y, want));
            TouchInput.Move = new Vector2(0f, off < 45f ? Mathf.Clamp01(d.magnitude / 2f + 0.25f) : 0.15f);
            t += Time.deltaTime;
            yield return null;
        }
        TouchInput.Move = Vector2.zero;
        TouchInput.SetHeld(Controls.Sprint, false);
        if (t >= timeout) Teleport(target);
    }

    IEnumerator Route(params Vector3[] pts)
    {
        foreach (var p in pts) yield return WalkTo(p);
    }

    Zombie Nearest(float range)
    {
        Zombie best = null;
        float bd = range;
        foreach (var z in rm.Alive)
        {
            if (z == null) continue;
            float d = Vector3.Distance(z.transform.position, gm.player.position);
            if (d < bd) { bd = d; best = z; }
        }
        return best;
    }

    // O'zi nishonga olib otadi (eng yaqin zombiga)
    IEnumerator Fight(float dur, float range = 45f, bool ads = false)
    {
        float t = 0f;
        while (t < dur && gm.State == GameState.Playing)
        {
            var z = Nearest(range);
            if (z != null)
            {
                Angles(z.AimPoint, out var y, out var p);
                float a = 1f - Mathf.Exp(-6f * Time.deltaTime);
                float ny = Mathf.LerpAngle(Yaw, y, a);
                float np = Mathf.Lerp(Pitch, p, a);
                gm.Motor.SetLook(ny, np);
                bool onTarget = Mathf.Abs(Mathf.DeltaAngle(ny, y)) < 3f && Mathf.Abs(np - p) < 3f;
                TouchInput.Fire = onTarget;
                TouchInput.Aim = ads && onTarget;
            }
            else TouchInput.Fire = TouchInput.Aim = false;
            t += Time.deltaTime;
            yield return null;
        }
        TouchInput.Fire = TouchInput.Aim = false;
    }

    void SetAuto(object o, string prop, object v) =>
        o.GetType().GetField($"<{prop}>k__BackingField", NP).SetValue(o, v);

    void SetField(object o, string name, object v) => o.GetType().GetField(name, NP).SetValue(o, v);

    void HoldPrep() => SetAuto(rm, "PrepTimeLeft", 9999f);

    // Raundni boshlash (o'yinning o'z StartRound'i orqali: e'lon, topshiriq, yomg'ir, boss, Qonli Oy)
    IEnumerator StartRoundAt(int r)
    {
        SetAuto(rm, "Round", r - 1);
        rm.SkipPrep();
        yield return null;
        yield return null;
    }

    // Raundni tugatish (o'yinning o'z EndRound'i: daromad, "RAUND TUGADI")
    IEnumerator EndRoundNow()
    {
        SetField(rm, "toSpawn", 0);
        foreach (var z in rm.Alive.ToArray()) if (z != null) z.KillSilently();
        float t = 0f;
        while (rm.InCombat && t < 3f) { t += Time.unscaledDeltaTime; yield return null; }
        HoldPrep();
    }

    Zombie SpawnZ(ZombieKind k, Vector3 pos, int round, bool gold = false)
    {
        if (!NavMesh.SamplePosition(pos, out var h, 4f, NavMesh.AllAreas)) return null;
        var z = ZombieFactory.Create(k, h.position, round);
        if (gold) z.MakeGold();
        rm.Alive.Add(z);
        return z;
    }

    void SpawnGroup(ZombieKind k, Vector3 center, int count, int round, float spread = 3f)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 o = Random.insideUnitCircle * spread;
            SpawnZ(k, center + new Vector3(o.x, 0f, o.y), round);
        }
    }

    static Vector3 Ground(Vector3 p)
    {
        if (Physics.Raycast(p + Vector3.up * 10f, Vector3.down, out var hit, 30f, Layers.WorldMask, QueryTriggerInteraction.Ignore))
            p.y = hit.point.y;
        return p;
    }

    IEnumerator Place(BuildKind kind, Vector3 pos, float rotY)
    {
        var def = BuildDB.Get(kind);
        int idx = System.Array.IndexOf(BuildDB.Placeable, def);
        if (idx >= 0) SetAuto(gm.Build, "Selected", idx);
        pos = Ground(pos);
        yield return LookAt(pos + Vector3.up * 0.3f, 0.45f);
        yield return Wait(0.2f);
        if (!Economy.I.Spend(def.cost)) yield break;
        BuildFactory.Create(kind, pos, Quaternion.Euler(0f, rotY, 0f));
        FX.Burst(pos + Vector3.up * 0.2f, Vector3.up, new Color(0.45f, 0.4f, 0.32f), 20, 3f, 0.25f, 0.8f, 0.5f, 80f);
        Sfx.Play2D(Sound.Build, 0.8f);
        yield return Wait(0.35f);
    }

    IEnumerator UseAt(Interactable it, Vector3 stand, float hold = 1.2f)
    {
        yield return WalkTo(stand);
        yield return LookAt(it.transform.position + Vector3.up * 1.3f, 0.5f);
        yield return Wait(hold);   // HUD'dagi ko'rsatma ([G] ...) ko'rinsin
        it.Interact();
        yield return Wait(1.2f);
    }

    T Find<T>() where T : Object => Object.FindAnyObjectByType<T>();

    T FindWhere<T>(System.Predicate<T> ok) where T : Object
    {
        foreach (var x in Object.FindObjectsByType<T>(FindObjectsSortMode.None)) if (ok(x)) return x;
        return null;
    }

    // ---------------- ssenariy ----------------

    IEnumerator Start()
    {
        gm = GameManager.I;
        rm = RoundManager.I;
        TouchInput.Active = true;

        // 1. Bosh menyu
        yield return Wait(3f);
        gm.StartGame();
        yield return null;
        HoldPrep();
        Economy.I.Add(90000, false);   // ko'rsatuv uchun pul (barcha do'konlarni ko'rsatish uchun)
        gm.Motor.SetLook(0f, 5f);
        yield return Wait(1.5f);

        // 2. Baza bo'ylab qisqa sayr
        yield return LookTo(0f, 8f, 1.5f);          // yadro
        yield return LookTo(-70f, 6f, 3f);
        yield return LookTo(70f, 6f, 4.5f);
        yield return LookTo(0f, 6f, 1.5f);

        // 3. Devordan qurol sotib olish (do'kon)
        yield return Route(new Vector3(-6f, 0f, 2f), new Vector3(-6f, 0f, 7f));
        var ak = FindWhere<WallBuy>(w => w.weaponId == "ak47");
        if (ak != null) yield return UseAt(ak, new Vector3(-10.8f, 0f, 8f));

        // 4. Perklar (doimiy kuchaytirishlar)
        var third = FindWhere<PerkMachine>(p => p.perk == PerkType.ThirdHand);
        if (third != null) yield return UseAt(third, new Vector3(-10.4f, 0f, -4.5f), 0.8f);
        yield return WalkTo(new Vector3(6f, 0f, -2f));
        foreach (var perk in new[] { PerkType.IronSkin, PerkType.FastHands, PerkType.DoubleTap, PerkType.WindRunner })
        {
            var pm = FindWhere<PerkMachine>(p => p.perk == perk);
            if (pm != null) yield return UseAt(pm, new Vector3(10.3f, 0f, pm.transform.position.z), 0.6f);
        }

        // 5. Sirli quti (case ochish)
        var box = Find<MysteryBox>();
        if (box != null)
        {
            yield return UseAt(box, new Vector3(7.1f, 0f, 7.1f), 1f);
            yield return Wait(2.6f);   // aylanish
            box.Interact();            // chiqqan qurolni olish
            yield return Wait(1.5f);
        }

        // 6. Qurolni kuchaytirish stansiyasi (+1, +2, +3)
        var up = Find<UpgradeStation>();
        if (up != null)
        {
            var akSlot = gm.Weapons.Slots.FindIndex(s => s.def.id == "ak47");
            if (akSlot >= 0) Tap(Key.Digit1 + akSlot);
            yield return Wait(0.6f);
            yield return UseAt(up, new Vector3(-7.4f, 0f, 7.4f), 1f);
            for (int i = 0; i < 2; i++) { up.Interact(); yield return Wait(1.6f); }
        }

        // 7. Baza yadrosini kuchaytirish (Lv2, Lv3)
        yield return Route(new Vector3(-4f, 0f, 3f), new Vector3(-4f, 0f, -3.5f), new Vector3(0f, 0f, -3.5f));
        yield return LookAt(new Vector3(0f, 1.6f, 0f), 0.6f);
        yield return Wait(1f);
        gm.HQ.Interact();
        yield return Wait(1.4f);
        gm.HQ.Interact();
        yield return Wait(1.4f);

        // 8. Qurilish: menyu, 3 tomonni beton devor bilan yopish, 4-tomonga to'siq/tikan/mina/avto-minora
        gm.Build.SetActive(true);
        for (int i = 0; i < BuildDB.Placeable.Length; i++) { SetAuto(gm.Build, "Selected", i); yield return Wait(0.7f); }

        yield return WalkTo(new Vector3(0f, 0f, -8f));
        yield return Place(BuildKind.StoneWall, new Vector3(-1.45f, 0f, -13f), 0f);
        yield return Place(BuildKind.StoneWall, new Vector3(1.45f, 0f, -13f), 0f);
        yield return Route(new Vector3(6f, 0f, -6f), new Vector3(8f, 0f, 0f));
        yield return Place(BuildKind.StoneWall, new Vector3(13f, 0f, -1.45f), 90f);
        yield return Place(BuildKind.StoneWall, new Vector3(13f, 0f, 1.45f), 90f);
        yield return Route(new Vector3(4f, 0f, 5f), new Vector3(-4f, 0f, 5f), new Vector3(-7f, 0f, 0f));
        yield return Place(BuildKind.StoneWall, new Vector3(-13f, 0f, -1.45f), 90f);
        yield return Place(BuildKind.StoneWall, new Vector3(-13f, 0f, 1.45f), 90f);

        yield return WalkTo(new Vector3(0f, 0f, 6.5f));
        yield return Place(BuildKind.Turret, new Vector3(-4.5f, 0f, 9.5f), 0f);
        yield return Place(BuildKind.Turret, new Vector3(4.5f, 0f, 9.5f), 0f);
        yield return Place(BuildKind.SpikeTrap, new Vector3(0f, 0f, 10.5f), 0f);
        yield return WalkTo(new Vector3(0f, 0f, 12f));
        yield return Place(BuildKind.WoodWall, new Vector3(-4.5f, 0f, 16f), 90f);
        yield return Place(BuildKind.WoodWall, new Vector3(4.5f, 0f, 16f), 90f);
        yield return Place(BuildKind.SpikeTrap, new Vector3(0f, 0f, 15.5f), 0f);
        yield return Place(BuildKind.Mine, new Vector3(-1.2f, 0f, 19f), 0f);
        yield return Place(BuildKind.Mine, new Vector3(0f, 0f, 20f), 0f);
        yield return Place(BuildKind.Mine, new Vector3(1.2f, 0f, 19f), 0f);
        yield return Route(new Vector3(5f, 0f, 3f), new Vector3(0f, 0f, -5f));
        yield return Place(BuildKind.Turret, new Vector3(0f, 0f, -9.5f), 0f);
        yield return Place(BuildKind.Mortar, new Vector3(-5f, 0f, -3f), 0f);
        yield return Place(BuildKind.GoldMine, new Vector3(6f, 0f, -4.5f), 0f);
        gm.Build.SetActive(false);

        // Avto-minorani kuchaytirish (Lv2, Lv3)
        var tur = FindWhere<Turret>(x => Vector3.Distance(x.transform.position, new Vector3(0f, 0f, -9.5f)) < 1.5f);
        if (tur != null)
        {
            yield return WalkTo(new Vector3(0f, 0f, -7f));
            yield return LookAt(tur.transform.position + Vector3.up, 0.5f);
            yield return Wait(0.8f);
            tur.Interact(); yield return Wait(1.2f);
            tur.Interact(); yield return Wait(1.2f);
        }

        // 9. Qahramon: daraja va qobiliyatlar (Q, C, X)
        gm.Hero.AddXP(200000);
        for (int i = 0; i < 4; i++) gm.Hero.LevelUpAbility(0);
        for (int i = 0; i < 4; i++) gm.Hero.LevelUpAbility(1);
        for (int i = 0; i < 3; i++) gm.Hero.LevelUpAbility(2);
        yield return Wait(1.5f);
        gm.ToggleHeroPanel();
        yield return Wait(4f);
        gm.ToggleHeroPanel();

        // 10. 1-raund: oddiy jang + topshiriq
        yield return Route(new Vector3(-3f, 0f, -6f), new Vector3(-3f, 0f, 4f), new Vector3(0f, 0f, 6.5f));
        yield return LookTo(0f, 3f, 0.6f);
        yield return StartRoundAt(1);
        SpawnGroup(ZombieKind.Walker, Ground(new Vector3(0f, 0f, 24f)), 5, 1, 4f);
        yield return Wait(2f);
        yield return Fight(12f);
        typeof(StoryManager).GetMethod("CompleteChallenge", NP)?.Invoke(StoryManager.I, null);   // topshiriq bajarildi
        yield return Wait(1.5f);

        // 11. Bonuslar: Yadro bombasi (hammani o'ldiradi) va boshqalar
        SpawnGroup(ZombieKind.Walker, Ground(new Vector3(0f, 0f, 20f)), 6, 1, 4f);
        yield return LookTo(0f, 6f, 0.8f);
        yield return Wait(2f);
        var fwd = new Vector3(0f, 0f, 1f);
        PowerUp.Spawn(PowerUpType.Nuke, Ground(gm.player.position + fwd * 2.5f));
        yield return Wait(1f);
        yield return WalkTo(gm.player.position + fwd * 2.6f);
        yield return Wait(2.5f);
        yield return WalkTo(new Vector3(0f, 0f, 4f));
        yield return LookTo(180f, 10f, 0.6f);
        var types = new[] { PowerUpType.MaxAmmo, PowerUpType.InstaKill, PowerUpType.DoublePoints, PowerUpType.Carpenter };
        for (int i = 0; i < types.Length; i++)
            PowerUp.Spawn(types[i], Ground(new Vector3(-3f + i * 2f, 0f, 1.8f)));
        yield return Wait(1.2f);
        // HQ atrofida aylanib bonuslarni yig'ish
        yield return WalkTo(new Vector3(-3f, 0f, 2.6f));
        for (int i = 0; i < types.Length; i++) { yield return WalkTo(new Vector3(-3f + i * 2f, 0f, 2.4f)); yield return Wait(0.8f); }
        yield return EndRoundNow();
        yield return Wait(2.5f);

        // 12. 3-raund: yomg'ir + qobiliyatlar
        yield return WalkTo(new Vector3(0f, 0f, 6.5f));
        yield return LookTo(0f, 3f, 0.6f);
        yield return StartRoundAt(3);
        SpawnGroup(ZombieKind.Walker, Ground(new Vector3(0f, 0f, 22f)), 6, 3, 4f);
        SpawnGroup(ZombieKind.Runner, Ground(new Vector3(3f, 0f, 26f)), 4, 3, 3f);
        yield return Wait(2.5f);
        yield return Fight(5f);
        var group = Nearest(40f);
        if (group != null) { yield return LookAt(group.transform.position, 0.4f); Tap(Controls.Grenade); }
        yield return Wait(2f);
        yield return Fight(4f);
        SpawnGroup(ZombieKind.Walker, Ground(new Vector3(0f, 0f, 11f)), 5, 3, 2f);
        yield return Wait(1.5f);
        Tap(Controls.Shockwave);
        yield return Wait(1.5f);
        yield return Fight(4f);
        Tap(Controls.Melee);
        yield return Wait(0.6f);
        yield return Fight(4f);
        yield return EndRoundNow();
        yield return Wait(2.5f);

        // 13. 5-raund: Qo'mondon (boss) + havo hujumi
        yield return StartRoundAt(5);
        yield return Wait(1f);
        SpawnZ(ZombieKind.Boss, Ground(new Vector3(0f, 0f, 24f)), 5);
        SpawnGroup(ZombieKind.Walker, Ground(new Vector3(0f, 0f, 26f)), 6, 5, 4f);
        yield return LookTo(0f, 0f, 0.8f);
        yield return Wait(3f);
        var boss = Nearest(60f);
        if (boss != null) { yield return LookAt(boss.transform.position, 0.5f); Tap(Controls.Ultimate); }
        yield return Wait(3f);
        yield return Fight(14f, 50f, true);
        yield return EndRoundNow();
        yield return Wait(2.5f);

        // 14. 7-raund: Qonli Oy — mudofaa (avto-minora, tikan, mina) ishlayotganini kuzatish
        yield return WalkTo(new Vector3(0f, 0f, 5.5f));
        yield return StartRoundAt(7);
        SpawnGroup(ZombieKind.Walker, Ground(new Vector3(0f, 0f, 28f)), 8, 7, 5f);
        SpawnGroup(ZombieKind.Runner, Ground(new Vector3(-3f, 0f, 30f)), 5, 7, 4f);
        yield return LookTo(0f, -8f, 2f);   // qizil osmon
        yield return LookTo(0f, 6f, 1.5f);
        yield return Wait(8f);              // minoralar va tuzoqlar ishlaydi
        AdReward.Refill();                  // "REKLAMA +O'Q" mukofoti
        yield return Fight(8f);
        yield return EndRoundNow();
        yield return Wait(2.5f);

        // 15. Katta raund (15): yomg'ir + 3 ta Qo'mondon + barcha zombi turlari
        yield return WalkTo(new Vector3(0f, 0f, 9f));
        yield return LookTo(0f, 4f, 0.6f);
        var kinds = new[] { ZombieKind.Walker, ZombieKind.Runner, ZombieKind.Brute, ZombieKind.Exploder, ZombieKind.Spitter, ZombieKind.Boss, ZombieKind.Walker };
        for (int i = 0; i < kinds.Length; i++)
        {
            var z = SpawnZ(kinds[i], Ground(new Vector3(-7.5f + i * 2.5f, 0f, 21f)), 15, i == kinds.Length - 1);
            if (z != null) z.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        }
        yield return LookTo(-25f, 5f, 0.8f);
        yield return LookTo(25f, 5f, 4f);   // barcha turlar bir qatorda
        yield return StartRoundAt(15);
        yield return WalkTo(new Vector3(0f, 0f, 6f));
        SpawnGroup(ZombieKind.Brute, Ground(new Vector3(0f, 0f, 26f)), 2, 15, 3f);
        SpawnGroup(ZombieKind.Exploder, Ground(new Vector3(2f, 0f, 24f)), 3, 15, 3f);
        SpawnGroup(ZombieKind.Spitter, Ground(new Vector3(-3f, 0f, 25f)), 3, 15, 3f);
        yield return Fight(5f, 45f, true);
        Tap(Controls.Grenade);
        yield return Fight(4f, 45f, true);
        var big = Nearest(45f);
        if (big != null) { yield return LookAt(big.transform.position, 0.4f); Tap(Controls.Ultimate); }
        yield return Wait(2.5f);
        Tap(Controls.Shockwave);
        yield return Fight(12f, 45f, true);
        Tap(Key.Digit1); yield return Wait(0.8f);
        Tap(Key.Digit2); yield return Wait(0.8f);
        Tap(Key.Digit3); yield return Wait(0.8f);
        yield return Fight(6f, 45f, true);

        // 16. Maxfiy hujjat
        StoryManager.I.ReadIntel(0);
        yield return Wait(4.5f);
        StoryManager.I.CloseReading();

        // 17. O'lim -> "DAVOM ETISH (reklama)" -> tirilish
        godMode = false;
        TouchInput.Fire = false;
        gm.Health.TakeDamage(99999f);
        yield return Wait(4.5f);
        AdReward.Revive();
        godMode = true;
        yield return Wait(2.5f);
        yield return EndRoundNow();
        yield return Wait(2f);

        // 18. Evakuatsiya: radio -> vertolyot -> qo'nish maydoni -> G'ALABA
        var radio = Find<ExfilRadio>();
        if (radio != null) yield return UseAt(radio, new Vector3(2.4f, 0f, -1.8f), 1.5f);
        yield return Route(new Vector3(3f, 0f, 3f));
        yield return null;
        var heli = Find<Helicopter>();
        if (heli != null)
        {
            float total = (float)typeof(Helicopter).GetField("total", NP).GetValue(heli);
            SetField(heli, "t", total - 26f);
        }
        SetAuto(rm, "ExfilTimeLeft", 30f);
        Vector3 lz = rm.landingZone != null ? rm.landingZone.position : new Vector3(0f, 0f, 44f);
        yield return WalkTo(new Vector3(0f, 0f, 8f), true);
        yield return WalkTo(new Vector3(0f, 0f, 24f), true);
        yield return WalkTo(lz + new Vector3(0f, 0f, -2f), true, 10f);
        yield return Fight(6f, 30f);
        if (heli != null) yield return LookAt(heli.transform.position, 1f);
        float tl = 0f;
        while (gm.State == GameState.Playing && tl < 25f)
        {
            if (heli != null && tl % 6f < 3f) yield return LookAt(heli.transform.position, 0.3f);
            else yield return Fight(0.5f, 25f);
            tl += 0.5f;
        }
        yield return Wait(6f);   // G'alaba ekrani

        Application.Quit();
    }
}
