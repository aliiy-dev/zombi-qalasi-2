using System.Collections.Generic;
using UnityEngine;

// Syujet: kirish hikoyasi, radio xabarlari, maxfiy hujjatlar, raund topshiriqlari, ketma-ket o'ldirishlar, Qonli Oy.
[DefaultExecutionOrder(-70)]
public class StoryManager : MonoBehaviour
{
    public static StoryManager I { get; private set; }

    // ---------- Kirish hikoyasi ----------
    public static readonly string[] IntroLines =
    {
        "2031-yil. \"Qora Tuman\" nomli virus bir kechada butun vodiyni qamrab oldi.",
        "Odamlar uyg'onmadi. Ular... boshqacha uyg'ondi.",
        "Siz — \"Qal'a-7\" harbiy radio stansiyasini qo'riqlayotgan so'nggi askarsiz.",
        "Stansiya yadrosi o'chsa, shimoliy lagerdagi omon qolganlar bilan aloqa yo'qoladi.",
        "Buyruq oddiy: yadroni himoya qiling, omon qoling va evakuatsiyani kuting.",
        "Zombilar kelmoqda...",
    };

    public bool IntroActive { get; private set; }
    public float IntroTime { get; private set; }
    public const float IntroLineTime = 3.2f;

    // ---------- Radio ----------
    public struct RadioMsg { public string speaker, text; }
    readonly Queue<RadioMsg> radioQueue = new Queue<RadioMsg>();
    public RadioMsg? CurrentRadio { get; private set; }
    float radioUntil;

    // ---------- Hujjatlar ----------
    public const int IntelTotal = 6;
    public int IntelFound { get; private set; }
    public string ReadingTitle { get; private set; }
    public string ReadingText { get; private set; }
    public float ReadingUntil { get; private set; }

    // ---------- Topshiriqlar ----------
    enum ChallengeType { Headshots, MeleeKills, ExplosiveKills, NoDamage, Kills, BruteKills }
    ChallengeType challenge;
    int challengeGoal, challengeProgress;
    bool challengeActive, challengeFailed;
    public string ChallengeText
    {
        get
        {
            if (!challengeActive) return null;
            string status = challengeFailed ? "  (bajarilmadi)" : $"  {Mathf.Min(challengeProgress, challengeGoal)}/{challengeGoal}";
            switch (challenge)
            {
                case ChallengeType.Headshots: return $"Topshiriq: {challengeGoal} ta boshga otish{status}";
                case ChallengeType.MeleeKills: return $"Topshiriq: pichoq bilan {challengeGoal} ta o'ldirish{status}";
                case ChallengeType.ExplosiveKills: return $"Topshiriq: portlash bilan {challengeGoal} ta o'ldirish{status}";
                case ChallengeType.NoDamage: return $"Topshiriq: bu raundda zarba olmaslik{(challengeFailed ? "  (bajarilmadi)" : "")}";
                case ChallengeType.BruteKills: return $"Topshiriq: {challengeGoal} ta Bahaybatni o'ldirish{status}";
                default: return $"Topshiriq: {challengeGoal} ta zombi o'ldirish{status}";
            }
        }
    }
    public int ChallengeReward => 400 + 60 * RoundManager.I.Round;

    // ---------- Ketma-ket o'ldirish ----------
    public int Streak { get; private set; }
    float lastKillTime = -10f;

    // ---------- Qonli Oy ----------
    public bool BloodMoon { get; private set; }
    Light sun;
    Color sunNormal, fogNormal;
    float bloodBlend;

    void Awake()
    {
        I = this;
        sun = RenderSettings.sun;
        if (sun != null) sunNormal = sun.color;
        fogNormal = RenderSettings.fogColor;
    }

    public void BeginIntro()
    {
        IntroActive = true;
        IntroTime = 0f;
    }

    public void SkipIntro() => IntroTime = 999f;

    void Update()
    {
        var gm = GameManager.I;
        if (IntroActive)
        {
            IntroTime += Time.unscaledDeltaTime;
            bool skip = Controls.Pressed(Controls.Jump) || Controls.Pressed(Controls.StartRound) || Controls.Pressed(Controls.Pause);
            if (skip || IntroTime > IntroLines.Length * IntroLineTime + 1.5f)
            {
                IntroActive = false;
                Radio("Qo'mondon", $"Qal'a-7, eshityapsizmi? Devordagi qurollardan foydalaning va bazani mustahkamlang. [{Controls.BuildMode}] — qurilish.");
                Radio("Qo'mondon", "Yadro yonidagi radio orqali 10-raunddan keyin evakuatsiya vertolyotini chaqira olasiz.");
            }
            return;
        }

        // Radio navbati
        if (Time.unscaledTime > radioUntil)
        {
            if (radioQueue.Count > 0)
            {
                CurrentRadio = radioQueue.Dequeue();
                radioUntil = Time.unscaledTime + 7f;
                Sfx.Play2D(Sound.Radio, 0.6f);
            }
            else CurrentRadio = null;
        }

        // Ketma-ketlik 4 soniyada uziladi
        if (Streak > 0 && Time.time - lastKillTime > 4f) Streak = 0;

        // Qonli Oy yoritishi
        bloodBlend = Mathf.MoveTowards(bloodBlend, BloodMoon ? 1f : 0f, Time.deltaTime * 0.4f);
        if (sun != null) sun.color = Color.Lerp(sunNormal, new Color(1f, 0.25f, 0.2f), bloodBlend);
        RenderSettings.fogColor = Color.Lerp(fogNormal, new Color(0.22f, 0.04f, 0.04f), bloodBlend);
    }

    public void Radio(string speaker, string text) => radioQueue.Enqueue(new RadioMsg { speaker = speaker, text = text });

    // ---------- Raund voqealari ----------

    public void OnRoundStart(int round)
    {
        BloodMoon = round % 7 == 0;
        if (BloodMoon)
        {
            HUD.Announce("QONLI OY!", new Color(1f, 0.15f, 0.1f));
            Radio("Qo'mondon", "Osmonga qarang... Qonli oy. Ular bu kecha odatdagidan tezroq va g'azabliroq!");
        }

        // Tasodifiy topshiriq
        challengeActive = true;
        challengeFailed = false;
        challengeProgress = 0;
        var options = new List<ChallengeType> { ChallengeType.Headshots, ChallengeType.Kills, ChallengeType.MeleeKills, ChallengeType.NoDamage };
        if (round >= 3) options.Add(ChallengeType.ExplosiveKills);
        if (round >= 7) options.Add(ChallengeType.BruteKills);
        challenge = options[Random.Range(0, options.Count)];
        switch (challenge)
        {
            case ChallengeType.Headshots: challengeGoal = 4 + round; break;
            case ChallengeType.MeleeKills: challengeGoal = 2 + round / 3; break;
            case ChallengeType.ExplosiveKills: challengeGoal = 3 + round / 2; break;
            case ChallengeType.BruteKills: challengeGoal = 2; break;
            case ChallengeType.NoDamage: challengeGoal = 1; break;
            default: challengeGoal = Mathf.Max(5, RoundManager.ZombieCount(round) * 2 / 3); break;
        }

        switch (round)
        {
            case 2: Radio("Qo'mondon", "Yaxshi ish, askar. Zombilardan tushgan bonuslarni yig'ing — ular hayotingizni saqlab qoladi."); break;
            case 3: Radio("Dr. Karimova", "Men lagerdanman. Xaritada virus haqidagi hujjatlarim qolib ketgan. Topsangiz — mukofot beramiz!"); break;
            case 5: Radio("Qo'mondon", "Katta signal! Qo'mondon zombi yaqinlashmoqda. Qurolingizni kuchaytiring!"); break;
            case 8: Radio("Dr. Karimova", "Tupuruvchilar paydo bo'ldi — ular kislota otadi. Yashil ko'lmaklardan uzoqroq turing!"); break;
            case 10: Radio("Qo'mondon", "Vertolyot tayyor! Raund tugagach, yadro yonidagi radiodan evakuatsiyani chaqiring."); break;
            case 15: Radio("Qo'mondon", "Siz hali ham tirikmisiz?! Afsonasiz, askar. Lekin evakuatsiya haqida o'ylang."); break;
        }
    }

    public void OnRoundEnd(int round)
    {
        if (!challengeActive) return;
        challengeActive = false;
        bool done = challenge == ChallengeType.NoDamage ? !challengeFailed : challengeProgress >= challengeGoal;
        if (done) CompleteChallenge();
    }

    void CompleteChallenge()
    {
        int reward = ChallengeReward;
        Economy.I.Add(reward, false);
        GameManager.I.Hero.AddXP(80);
        HUD.Message($"Topshiriq bajarildi! +${reward}, +80 XP");
        Sfx.Play2D(Sound.LevelUp, 0.7f);
    }

    public void OnKill(ZombieKind kind, DamageSource source, bool headshot)
    {
        // Ketma-ketlik
        Streak = Time.time - lastKillTime <= 4f ? Streak + 1 : 1;
        lastKillTime = Time.time;
        switch (Streak)
        {
            case 5: StreakReward("KETMA-KET 5!", 100); break;
            case 10: StreakReward("QIRG'IN!", 250); break;
            case 20: StreakReward("TO'XTATIB BO'LMAS!", 600); break;
            case 35: StreakReward("AFSONA!", 1200); break;
        }

        if (!challengeActive || challengeFailed) return;
        bool count = false;
        switch (challenge)
        {
            case ChallengeType.Headshots: count = headshot; break;
            case ChallengeType.MeleeKills: count = source == DamageSource.Melee; break;
            case ChallengeType.ExplosiveKills: count = source == DamageSource.Explosion || source == DamageSource.Ability; break;
            case ChallengeType.BruteKills: count = kind == ZombieKind.Brute; break;
            case ChallengeType.Kills: count = true; break;
        }
        if (!count) return;
        challengeProgress++;
        if (challengeProgress == challengeGoal)
        {
            challengeActive = false;
            CompleteChallenge();
        }
    }

    void StreakReward(string title, int points)
    {
        HUD.Announce(title, new Color(1f, 0.55f, 0.1f));
        Economy.I.Add(points, false);
        Sfx.Play2D(Sound.PowerUp, 0.6f, 1.3f);
    }

    public void OnPlayerDamaged()
    {
        if (challengeActive && challenge == ChallengeType.NoDamage) challengeFailed = true;
    }

    // ---------- Hujjatlar ----------

    public static readonly string[] IntelTitles =
    {
        "1-hujjat: Laboratoriya jurnali",
        "2-hujjat: Harbiy buyruq",
        "3-hujjat: Qo'mondon haqida",
        "4-hujjat: Tupuruvchilar",
        "5-hujjat: Yadro sirli",
        "6-hujjat: Dr. Karimovaning so'nggi yozuvi",
    };

    public static readonly string[] IntelTexts =
    {
        "\"14-mart. QT-9 namunasi kalamushlarda 100% natija berdi. Ular o'lmaydi — faqat to'xtamaydi. Rahbariyat odamlarda sinashni buyurdi. Men qarshiman.\"",
        "\"Qal'a-7 stansiyasi har qanday holatda ishlashi shart. Radio yadrosi o'chsa, shimoliy lager bilan aloqa uziladi. Yadro — oxirgi umid.\"",
        "\"Katta zombilar — dastlabki sinov ishtirokchilari. Ular boshqalarni boshqaradi. Har besh tunda ular to'dani o'zi boshlab keladi.\"",
        "\"Virus ba'zi tanalarda kislotali bezlar hosil qildi. Ular uzoqdan hujum qiladi. Asosiy zaif joyi — bosh.\"",
        "\"Radio yadrosi zombilarni o'ziga tortadi — ular signalni eshitadi. Shuning uchun ular har doim bazaga keladi. Biz ularni ataylab shu yerga yig'yapmiz...\"",
        "\"Agar buni o'qiyotgan bo'lsangiz — antidot formulasi lager serverida. Yadroni saqlang, signal lagerga yetib borsin. Insoniyat sizga bog'liq.\"",
    };

    public void ReadIntel(int index)
    {
        IntelFound++;
        ReadingTitle = IntelTitles[index % IntelTitles.Length];
        ReadingText = IntelTexts[index % IntelTexts.Length];
        ReadingUntil = Time.unscaledTime + 12f;
        Economy.I.Add(250, false);
        GameManager.I.Hero.AddXP(50);
        Sfx.Play2D(Sound.Buy, 0.7f, 0.8f);
        HUD.Message($"Hujjat topildi ({IntelFound}/{IntelTotal}): +$250, +50 XP");
        if (IntelFound == IntelTotal)
        {
            HUD.Announce("BARCHA HUJJATLAR TOPILDI!", new Color(0.4f, 1f, 0.6f));
            Economy.I.Add(2500, false);
            Radio("Dr. Karimova", "Barcha hujjatlar sizda! Bu antidot formulasi... Rahmat, askar. +$2500 mukofot!");
        }
    }

    public void CloseReading() => ReadingUntil = 0f;
}
