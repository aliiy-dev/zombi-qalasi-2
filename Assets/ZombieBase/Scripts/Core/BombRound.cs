using System.Collections.Generic;
using UnityEngine;

// CS uslubidagi raund qoidalari (offline botlar va LAN uchun umumiy):
// muzlash/sotib olish vaqti, bitta bomba (tashuvchi), A/B nuqtada qo'yish, zararsizlantirish,
// pul iqtisodi, MR12 (7 g'alabagacha), 6-raunddan keyin tomon almashish.
// Jamoa 0 = KO'K, 1 = QIZIL. Birinchi yarimda QIZIL hujum qiladi (T), KO'K himoya qiladi (CT).
public sealed class BombRound
{
    public enum Phase : byte { Freeze, Live, Planted, Ended, MatchOver }
    public const int Half = 6, WinTarget = 7;
    public const float FreezeTime = 6f, BuyTime = 45f, RoundTime = 115f, BombTime = 40f,
        PlantTime = 3.2f, DefuseTime = 6f, EndTime = 5f, SiteRadius = 6.5f, BlastRadius = 16f;
    public const int StartMoney = 800, MaxMoney = 16000, KillReward = 300, WinReward = 3250,
        LossReward = 1400, LossStep = 500, PlantReward = 300;

    // Hozir faol raund (offline BombMatch yoki LAN NetGame belgilaydi)
    public static BombRound Active;
    public static int LocalId, LocalTeam;
    public static bool ShopOpen;
    public static System.Func<int, bool> BuyHandler;   // offline: BombMatch.Buy, LAN: NetGame.RequestBuy

    // Bomba ishi mumkin bo'lgan joy: bomba egasi A/B nuqtada (qo'yish) yoki himoyachi bomba yonida (yechish).
    // Shu holatda sichqoncha tugmasi otmaydi — bomba bilan ishlaydi (CS 1.6 dagidek).
    public static bool FireDefuse
    {
        get
        {
            var r = Active; var gm = GameManager.I;
            if (r == null || gm == null || gm.LocalDead) return false;
            if (r.State == Phase.Planted)
                return r.Defenders == LocalTeam && (gm.player.position - r.BombPos).sqrMagnitude < 2.2f * 2.2f;
            return r.State == Phase.Live && !r.Dropped && r.Carrier == LocalId && SiteAt(gm.player.position, ArenaMap.Sites) >= 0;
        }
    }
    // Lokal o'yinchi bomba tugmasini bosib turibdi: E, G yoki sichqoncha (FireDefuse holatida)
    static bool eLatch;
    public static bool LocalUseHeld()
    {
        if (!GameManager.InputActive) return false;
        // E — oldinga yurish ham: faqat nuqtada/bomba yonida QAYTA bosilsa ishlaydi (yurib kirganda o'zidan qotib qolmasin)
        var e = UnityEngine.InputSystem.Key.E;
        bool fd = FireDefuse;
        if (!fd || !Controls.Held(e)) eLatch = false;
        else if (Controls.Pressed(e)) eLatch = true;
        return Controls.Held(Controls.Interact) || (fd && (Controls.FireHeld || eLatch));
    }

    public Phase State = Phase.Freeze;
    public float Clock = FreezeTime, Elapsed;
    public int Round;
    public readonly int[] Wins = new int[2];
    public int Site = -1, Worker = -1, Carrier = -1, LastWinner = -1;
    public float Progress;
    public bool Dropped;
    public Vector3 BombPos;
    public string LastReason = "";
    public readonly Dictionary<int, int> Money = new Dictionary<int, int>();
    readonly int[] lossStreak = new int[2];

    public int Attackers => Round < Half ? 1 : 0;
    public int Defenders => 1 - Attackers;
    public bool CanBuy => State == Phase.Freeze || (State == Phase.Live && Elapsed < BuyTime);
    public bool Frozen => State == Phase.Freeze;
    public bool HalfStart => Round == Half && State == Phase.Freeze;
    public float WorkTime => State == Phase.Planted ? DefuseTime : PlantTime;

    public struct Actor { public int id, team; public bool alive, use; public Vector3 pos; }

    // ---------------- Pul ----------------
    public int GetMoney(int id)
    {
        if (!Money.TryGetValue(id, out var m)) Money[id] = m = StartMoney;
        return m;
    }
    public void AddMoney(int id, int amount) => Money[id] = Mathf.Clamp(GetMoney(id) + amount, 0, MaxMoney);
    public void OnKill(int killer) { if (killer >= 0) AddMoney(killer, KillReward); }

    // ---------------- Do'kon ----------------
    public static readonly string[] ShopKeys = { "1", "2", "3", "4", "5", "6" };
    public static string ItemId(int item, bool attacker) => item switch
    {
        0 => "deagle", 1 => "mp9", 2 => "nova", 3 => attacker ? "ak47" : "m4a4", 4 => "awp", _ => "armor"
    };
    public static int Price(string id) => id switch
    {
        "deagle" => 700, "mp9" => 1250, "nova" => 1050, "ak47" => 2700, "m4a4" => 3100, "awp" => 4750, "armor" => 650, _ => 0
    };
    public static string ItemName(int item, bool attacker)
    {
        string id = ItemId(item, attacker);
        return id == "armor" ? "Zirh (kevlar)" : WeaponDB.Get(id).name;
    }
    public static int Index(string id) => System.Array.IndexOf(WeaponDB.All, WeaponDB.Get(id));
    public static int DefaultPistol(bool attacker) => Index(attacker ? "glock" : "usp");

    // Sotib olish: muvaffaqiyatli bo'lsa qurol/zirh o'rnatiladi va pul ayiriladi
    public bool TryBuy(int id, int item, bool attacker, ref int pistol, ref int primary, ref bool armor)
    {
        if (!CanBuy || item < 0 || item > 5) return false;
        string key = ItemId(item, attacker);
        int price = Price(key);
        if (GetMoney(id) < price) return false;
        if (key == "armor") { if (armor) return false; armor = true; }
        else
        {
            int index = Index(key);
            if (WeaponDB.All[index].cls == WeaponClass.Pistol) { if (pistol == index) return false; pistol = index; }
            else { if (primary == index) return false; primary = index; }
        }
        Money[id] = GetMoney(id) - price;
        return true;
    }

    // Lokal o'yinchiga qurollarni berish: 1-uyacha to'pponcha, 2-uyacha asosiy qurol
    public static void ApplyLoadout(WeaponController weapons, int pistol, int primary, bool keepAmmo = false)
    {
        var pistolDef = pistol >= 0 && pistol < WeaponDB.All.Length ? WeaponDB.All[pistol] : null;
        var primaryDef = primary >= 0 && primary < WeaponDB.All.Length ? WeaponDB.All[primary] : null;
        if (keepAmmo && weapons.Slots.Count > 0)
        {
            WeaponInstance oldPistol = null, oldPrimary = null;
            foreach (var s in weapons.Slots)
            {
                if (s.def == pistolDef) oldPistol = s;
                else if (s.def == primaryDef) oldPrimary = s;
            }
            bool samePistol = (pistolDef == null && oldPistol == null) || (pistolDef != null && oldPistol != null);
            bool samePrimary = (primaryDef == null && oldPrimary == null) || (primaryDef != null && oldPrimary != null);
            if (samePistol && samePrimary) return;
            weapons.Slots.Clear();
            if (pistolDef != null) weapons.Slots.Add(oldPistol ?? new WeaponInstance(pistolDef));
            if (primaryDef != null) weapons.Slots.Add(oldPrimary ?? new WeaponInstance(primaryDef));
            if (weapons.Slots.Count == 0) { weapons.ShowRig(false); return; }
            weapons.SelectSlot(!samePrimary && primaryDef != null ? weapons.Slots.Count - 1 : 0);
            return;
        }
        weapons.Slots.Clear();
        if (pistolDef != null) weapons.Give(pistolDef);
        if (primaryDef != null) weapons.Give(primaryDef);
        if (weapons.Slots.Count == 0) weapons.ShowRig(false);
    }

    // ---------------- Raund ----------------
    public void Begin(List<Actor> actors)
    {
        Round = 0; State = Phase.Freeze; Clock = FreezeTime; Elapsed = 0;
        PickCarrier(actors);
    }

    // true qaytarsa — yangi raund boshlandi: hammani joyiga qaytaring
    public bool Tick(float dt, List<Actor> actors, Vector3[] sites)
    {
        if (State == Phase.MatchOver) return false;
        Clock -= dt; Elapsed += dt;
        if (State == Phase.Freeze)
        {
            if (Clock <= 0) { State = Phase.Live; Clock = RoundTime; }
            return false;
        }
        if (State == Phase.Ended)
        {
            if (Clock > 0) return false;
            if (Wins[0] >= WinTarget || Wins[1] >= WinTarget || Round + 1 >= Half * 2) { State = Phase.MatchOver; return false; }
            Round++;
            if (Round == Half) { Money.Clear(); lossStreak[0] = lossStreak[1] = 0; }
            State = Phase.Freeze; Clock = FreezeTime; Elapsed = 0;
            Site = Worker = -1; Progress = 0; Dropped = false;
            PickCarrier(actors);
            return true;
        }
        bool attack = false, defend = false;
        foreach (var a in actors) if (a.alive) { if (a.team == Attackers) attack = true; else defend = true; }
        if (State == Phase.Live)
        {
            TrackBomb(actors);
            if (!attack) { End(Defenders, "Hujumchilar yo'q qilindi", actors); return false; }
            if (!defend) { End(Attackers, "Himoyachilar yo'q qilindi", actors); return false; }
            if (Clock <= 0) { End(Defenders, "Vaqt tugadi — bomba qo'yilmadi", actors); return false; }
            int done = Work(dt, actors, Attackers, a => a.id == Carrier && SiteAt(a.pos, sites) >= 0, PlantTime);
            if (done >= 0)
            {
                foreach (var a in actors) if (a.id == done) { Site = SiteAt(a.pos, sites); BombPos = a.pos; }
                State = Phase.Planted; Clock = BombTime; Carrier = -1; Dropped = false;
                AddMoney(done, PlantReward);
            }
        }
        else
        {
            if (!defend) { End(Attackers, "Himoyachilar yo'q qilindi", actors); return false; }
            if (Clock <= 0) { End(Attackers, "Bomba portladi", actors); return false; }
            int done = Work(dt, actors, Defenders, a => (a.pos - BombPos).sqrMagnitude < 2.2f * 2.2f, DefuseTime);
            if (done >= 0) { AddMoney(done, PlantReward); End(Defenders, "Bomba zararsizlantirildi", actors); }
        }
        return false;
    }

    public static int SiteAt(Vector3 p, Vector3[] sites)
    {
        for (int i = 0; i < sites.Length; i++)
        {
            Vector3 d = p - sites[i]; d.y = 0;
            if (d.sqrMagnitude < SiteRadius * SiteRadius) return i;
        }
        return -1;
    }

    void PickCarrier(List<Actor> actors)
    {
        var list = actors.FindAll(a => a.team == Attackers);
        Carrier = list.Count > 0 ? list[Random.Range(0, list.Count)].id : -1;
        Dropped = false;
    }

    // Bomba tashuvchisi o'lsa — bomba yerga tushadi, boshqa hujumchi uning ustidan yurib olishi mumkin
    void TrackBomb(List<Actor> actors)
    {
        if (!Dropped)
        {
            foreach (var a in actors)
                if (a.id == Carrier) { if (a.alive) BombPos = a.pos; else { Dropped = true; Carrier = -1; } return; }
            Dropped = true; Carrier = -1; return;
        }
        foreach (var a in actors)
            if (a.alive && a.team == Attackers && (a.pos - BombPos).sqrMagnitude < 1.6f * 1.6f) { Carrier = a.id; Dropped = false; return; }
    }

    int Work(float dt, List<Actor> actors, int team, System.Func<Actor, bool> allowed, float need)
    {
        foreach (var a in actors)
        {
            if (!a.alive || a.team != team || !a.use || !allowed(a)) continue;
            if (Worker == a.id) Progress += dt; else { Worker = a.id; Progress = dt; }
            if (Progress < need) return -1;
            Worker = -1; Progress = 0;
            return a.id;
        }
        Worker = -1; Progress = 0;
        return -1;
    }

    void End(int winner, string reason, List<Actor> actors)
    {
        Wins[winner]++;
        LastWinner = winner; LastReason = reason;
        State = Phase.Ended; Clock = EndTime;
        Worker = -1; Progress = 0;
        lossStreak[winner] = 0;
        int loss = Mathf.Min(LossReward + LossStep * lossStreak[1 - winner], 3400);
        lossStreak[1 - winner] = Mathf.Min(lossStreak[1 - winner] + 1, 4);
        foreach (var a in actors) AddMoney(a.id, a.team == winner ? WinReward : loss);
    }

    // ---------------- Bot qiyinligi (Sozlamalar) ----------------
    public static readonly string[] SkillNames = { "Oson", "O'rta", "Qiyin", "Ekspert" };
    public static int SkillOverride = -1;   // avtotest uchun (saqlanmaydi)
    public static int Skill
    {
        get => Mathf.Clamp(SkillOverride >= 0 ? SkillOverride : PlayerPrefs.GetInt("bots.skill", 1), 0, SkillNames.Length - 1);
        set { PlayerPrefs.SetInt("bots.skill", Mathf.Clamp(value, 0, SkillNames.Length - 1)); PlayerPrefs.Save(); }
    }
    public static void CycleSkill() => Skill = (Skill + 1) % SkillNames.Length;
    // Nishonni ko'rgandan keyin birinchi o'qgacha kutish (soniya)
    public static float Reaction => new[] { 0.95f, 0.6f, 0.38f, 0.22f }[Skill];
    // 15 m masofada tegish ehtimoli
    public static float Accuracy => new[] { 0.2f, 0.33f, 0.48f, 0.64f }[Skill];
    // Tekkan o'qlardan boshga tegishi
    public static float HeadChance => new[] { 0.04f, 0.1f, 0.18f, 0.3f }[Skill];
    // Otish tezligi (qurol tezligiga nisbatan sekinlashtirish)
    public static float FireDelay => new[] { 2.4f, 1.8f, 1.35f, 1.1f }[Skill];
}
