using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum GameState { MainMenu, Playing, Paused, GameOver, Victory }

// O'yinning "miyasi": holatlar (menyu, o'yin, pauza, tugash) va asosiy havolalar.
[DefaultExecutionOrder(-100)]
public class GameManager : MonoBehaviour
{
    public static GameManager I { get; private set; }
    static bool skipMenuOnLoad, skipIntroOnce;
    bool webLocked;
    public static bool NeedsClickToLock => I != null && I.State == GameState.Playing && Cursor.lockState != CursorLockMode.Locked && !I.HeroPanelOpen;

    public Transform player;
    public HQCore hq;
    public NavMeshSurface navSurface;

    public GameState State { get; private set; }
    public bool LocalDead { get; private set; }
    public bool HeroPanelOpen { get; private set; }
    public string GameOverReason { get; private set; }
    public int BestRound { get; private set; }

    public PlayerMotor Motor { get; private set; }
    public PlayerHealth Health { get; private set; }
    public WeaponController Weapons { get; private set; }
    public PlayerPerks Perks { get; private set; }
    public PlayerInteractor Interactor { get; private set; }
    public Hero Hero { get; private set; }
    public BuildSystem Build { get; private set; }
    public HQCore HQ => hq;

    // Dunyo (zombilar, raundlar) ishlayaptimi: onlayn o'yinda pauza dunyoni to'xtatmaydi
    public static bool WorldRunning => I != null && (I.State == GameState.Playing || (Net.Online && I.State == GameState.Paused));

    // O'yinchi boshqaruvi ishlayaptimi (menyu yoki panel ochiq emas)
    public static bool InputActive => I != null && I.State == GameState.Playing && !I.HeroPanelOpen && !I.LocalDead && !BombRound.ShopOpen && (StoryManager.I == null || !StoryManager.I.IntroActive);

    void Awake()
    {
        I = this;
        Time.timeScale = 1f;
        PowerUp.InstaKillUntil = 0f;

        Motor = player.GetComponent<PlayerMotor>();
        Health = player.GetComponent<PlayerHealth>();
        Weapons = player.GetComponent<WeaponController>();
        Perks = player.GetComponent<PlayerPerks>();
        Interactor = player.GetComponent<PlayerInteractor>();
        Hero = player.GetComponent<Hero>();
        Build = player.GetComponent<BuildSystem>();

        // Zombilar yurishi uchun navigatsiya to'rini (NavMesh) o'yin boshida quramiz
        navSurface.BuildNavMesh();
        Physics.IgnoreLayerCollision(Layers.Player, Layers.IgnoreRaycast, true);

        BestRound = PlayerPrefs.GetInt("BestRound", 0);
        State = GameState.MainMenu;
        BombRound.Active = null; BombRound.ShopOpen = false; BombRound.BuyHandler = null;
        if (GetComponent<BombVisual>() == null) gameObject.AddComponent<BombVisual>();

        // Grafika sozlamalari — telefon va kompyuter uchun alohida
        if (Application.isMobilePlatform)
        {
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            QualitySettings.vSyncCount = 0;
            QualitySettings.lodBias = 0.7f;              // tezroq soddaroq LOD
            QualitySettings.skinWeights = SkinWeights.TwoBones;
            QualitySettings.shadowDistance = 18f;
            Application.targetFrameRate = 60;
        }
        else
        {
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable;
            QualitySettings.vSyncCount = 0;
            QualitySettings.lodBias = 2f;
        }
        GameOptions.Apply();
        AudioListener.volume = PlayerPrefs.GetFloat("MasterVolume", 1f);
    }

    static int OperationRestart=-2;
    System.Collections.IEnumerator RestartOperation(int mission){yield return null;Operation.Begin(this,mission,mission>=0);}
    void Start()
    {
        if(OperationRestart!=-2){int mission=OperationRestart;OperationRestart=-2;StartCoroutine(RestartOperation(mission));return;}
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-arena-check") >= 0)
        {
            StartCoroutine(CheckOfflineMatch());
            return;
        }
        if (skipMenuOnLoad)
        {
            skipMenuOnLoad = false;
            if (OfflineMatch.Replay) { OfflineMatch.Replay = false; StartCoroutine(ReplayOfflineMatch()); }
            else StartGame();
        }
    }

    System.Collections.IEnumerator ReplayOfflineMatch()
    {
        yield return null;
        OfflineMatch.Begin(this);
    }

    System.Collections.IEnumerator CheckOfflineMatch()
    {
        yield return null;
        var args = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(args, "-hardpoint") >= 0) OfflineMatch.Rule = ArenaRule.Hardpoint;
        if (System.Array.IndexOf(args, "-gungame") >= 0) OfflineMatch.Rule = ArenaRule.GunGame;
        int ruleArg=System.Array.IndexOf(args,"-rule");
        if(ruleArg>=0)OfflineMatch.Rule=(ArenaRule)int.Parse(args[ruleArg+1]);
        if(System.Array.IndexOf(args,"-map2")>=0)ArenaMap.Selection=1;
        int mapArg=System.Array.IndexOf(args,"-map");
        if(mapArg>=0)ArenaMap.Selection=int.Parse(args[mapArg+1]);
        int skillArg=System.Array.IndexOf(args,"-skill");
        if(skillArg>=0)BombRound.SkillOverride=int.Parse(args[skillArg+1]);
        OfflineMatch.Begin(this);
        Time.timeScale = ruleArg>=0?12:4;
        var match = OfflineMatch.Current;
        int capture = System.Array.IndexOf(args, "-arena-shot");
        if (capture >= 0 && capture + 1 < args.Length)
        {
            yield return new WaitForSeconds(3);
            ScreenCapture.CaptureScreenshot(args[capture + 1]);
        }
        while (!match.Finished) yield return null;
        bool ok = match.Soldiers.Count == 9 && match.Score[0] + match.Score[1] > 0;
        Debug.Log("[ArenaCheck] completed=" + ok + " score=" + match.Score[0] + "-" + match.Score[1]);
        Application.Quit(ok ? 0 : 2);
    }

    public void StartGame()
    {
        State = GameState.Playing;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        ResetAdRewards();
        TeleportToSpawn();
        RoundManager.I.BeginGame();
        // Kirishdagi hikoya (intro) olib tashlandi — o'yin darhol boshlanadi
        skipIntroOnce = false;
    }

    public static void ToggleFullscreen()
    {
#if UNITY_WEBGL
        Screen.fullScreen = !Screen.fullScreen;
        return;
#endif
        if (Screen.fullScreenMode == FullScreenMode.Windowed)
        {
            var r = Screen.currentResolution;
            Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
        }
        else Screen.SetResolution(1600, 900, FullScreenMode.Windowed);
    }

    void Update()
    {
        if ((OfflineMatch.Current != null && OfflineMatch.Current.Finished) || (NetGame.I != null && NetGame.I.SessionOver)) return;
        if (HUD.IsRebinding) return;   // tugma belgilanayotganda Esc pauzani yopmasin
        if (Controls.Pressed(Controls.Fullscreen)) ToggleFullscreen();

        if (State == GameState.Playing && Controls.Pressed(Controls.Pause))
        {
            if (BombRound.ShopOpen) BombRound.ShopOpen = false;
            else if (HeroPanelOpen) ToggleHeroPanel();
            else if (Build.Active) Build.SetActive(false);
            else Pause();
        }
        else if (State == GameState.Paused && Controls.Pressed(Controls.Pause))
        {
            Resume();
        }
        else if (OfflineMatch.Current == null && !NetGame.I.Versus && State == GameState.Playing && Controls.Pressed(Controls.HeroPanel))
        {
            ToggleHeroPanel();
        }

        bool locked = State == GameState.Playing && !HeroPanelOpen && !BombRound.ShopOpen;
#if UNITY_WEBGL && !UNITY_EDITOR
        // Brauzer: sichqonchani faqat bosilgandan keyin qulflash mumkin; Esc qulfni ochsa — pauza
        if (locked)
        {
            if (Cursor.lockState == CursorLockMode.Locked) webLocked = true;
            else if (webLocked) { webLocked = false; Pause(); }
            else if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame)
                Cursor.lockState = CursorLockMode.Locked;
        }
        else
        {
            webLocked = false;
            if (Cursor.lockState == CursorLockMode.Locked) Cursor.lockState = CursorLockMode.None;
        }
        Cursor.visible = Cursor.lockState != CursorLockMode.Locked;
#else
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
#endif
    }

    // Har bir o'yinchi o'z joyida paydo bo'ladi
    void TeleportToSpawn()
    {
        var cc = player.GetComponent<CharacterController>();
        cc.enabled = false;
        player.position = new Vector3(-3f + 2f * (Net.LocalId % 4), 0.15f, -6f);
        cc.enabled = true;
    }

    // Multiplayerda o'yinchi yiqiladi, raund oxirida tiriladi; yakka o'yinda — o'yin tugaydi
    public void SetArenaHealth(float hp)
    {
        LocalDead = hp <= 0;
        Health.SetArenaHealth(hp);
    }

    public void OnLocalDeath()
    {
        if (OfflineMatch.Current != null) { LocalDead = true; OfflineMatch.Current.PlayerDown(); return; }
        if (!Net.Online)
        {
            GameOver("Siz halok bo'ldingiz!");
            return;
        }
        LocalDead = true;
        Build.SetActive(false);
        HUD.Announce("SIZ YIQILDINGIZ", new Color(0.9f, 0.1f, 0.1f));
        HUD.Message("Raund oxirida qaytasiz — jamoangiz chidashi kerak!");
    }

    public void RespawnIfDead()
    {
        if (!LocalDead) return;
        LocalDead = false;
        Health.HealFull();
        TeleportToSpawn();
        HUD.Message("Siz qaytdingiz!");
    }

    // ---- Reklama mukofotlari ----
    // Tirilish: o'yin davomida bir marta. O'qlarni to'ldirish: har raundda bir marta.
    public bool AdReviveUsed { get; private set; }
    public int AdRefillRound { get; private set; } = -1;

    public bool CanAdRevive => !AdReviveUsed;
    public bool CanAdRefill => RoundManager.I != null && AdRefillRound != RoundManager.I.Round;

    public void ReviveFromAd()
    {
        AdReviveUsed = true;
        LocalDead = false;
        State = GameState.Playing;
        Cursor.lockState = CursorLockMode.Locked;
        Time.timeScale = 1f;
        Health.HealFull();
        TeleportToSpawn();
        HUD.Announce("TIRILDINGIZ!", new Color(1f, 0.82f, 0.25f));
    }

    public void MarkAdRefillUsed()
    {
        if (RoundManager.I != null) AdRefillRound = RoundManager.I.Round;
    }

    public void ResetAdRewards()
    {
        AdReviveUsed = false;
        AdRefillRound = -1;
    }

    public void Pause()
    {
        State = GameState.Paused;
        if (!Net.Online) Time.timeScale = 0f;
    }

    public void Resume()
    {
        State = GameState.Playing;
        Cursor.lockState = CursorLockMode.Locked;
        Time.timeScale = 1f;
    }

    public void ToggleHeroPanel()
    {
        HeroPanelOpen = !HeroPanelOpen;
        if (!Net.Online) Time.timeScale = HeroPanelOpen ? 0f : 1f;
    }

    public void GameOver(string reason)
    {
        if (State == GameState.GameOver) return;
        GameOverReason = reason;
        State = GameState.GameOver;
        HeroPanelOpen = false;
        int round = RoundManager.I.Round;
        if (round > BestRound)
        {
            BestRound = round;
            PlayerPrefs.SetInt("BestRound", round);
        }
        if (!Net.Online) Time.timeScale = 0f;
        // O'lganda avtomatik reklama; keyin "DAVOM ETISH" tugmasi (HUD) mukofotli reklama orqali tiriltiradi
        if (!Net.Online && AdManager.Instance != null) AdManager.Instance.ShowInterstitial(null);
    }

    public void Victory()
    {
        if (State != GameState.Playing) return;
        State = GameState.Victory;
        HeroPanelOpen = false;
        PlayerPrefs.SetInt("Evacuations", PlayerPrefs.GetInt("Evacuations", 0) + 1);
        int round = RoundManager.I.Round;
        if (round > BestRound)
        {
            BestRound = round;
            PlayerPrefs.SetInt("BestRound", round);
        }
        if (!Net.Online) Time.timeScale = 0f;
    }

    public void Restart(bool toMenu)
    {
        // Multiplayerda qayta boshlash = lobbidan chiqib, bosh menyuga qaytish
        if (Net.Online)
        {
            Time.timeScale = 1f;
            NetGame.I.Leave();
            return;
        }
        // Reklama o'lim paytida allaqachon ko'rsatilgan (GameOver) — qayta boshlashda takror ko'rsatilmaydi
        if(Operation.Current!=null && !toMenu){OperationRestart=Operation.Mission;toMenu=true;}
        OfflineMatch.Replay = OfflineMatch.Current != null && !toMenu;
        LoadGameScene(toMenu);
    }

    void LoadGameScene(bool toMenu)
    {
        skipMenuOnLoad = !toMenu;
        skipIntroOnce = !toMenu;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
