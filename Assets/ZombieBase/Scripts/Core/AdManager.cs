using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Services.LevelPlay;
#endif

// Reklama boshqaruvi — Unity LevelPlay (qo'llanma bo'yicha).
// O'yin 3 amalni biladi: "mukofotli tayyormi?", "mukofotli ko'rsat", "interstitial ko'rsat".
// Android'da haqiqiy LevelPlay SDK; editor/PC'da stub (mukofot darrov beriladi).
public class AdManager : MonoBehaviour
{
    public static AdManager Instance { get; private set; }

    // LevelPlay saytidan (Apps + Ad Units)
    const string AppKey = "YOUR_LEVELPLAY_APP_KEY";
    const string RewardedAdUnitId = "YOUR_REWARDED_AD_UNIT_ID";
    const string InterstitialAdUnitId = "YOUR_INTERSTITIAL_AD_UNIT_ID";
    const string BannerAdUnitId = "YOUR_BANNER_AD_UNIT_ID";

    public bool Showing { get; private set; }

    Action onRewarded, onRewardFailed, onInterstitialDone;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        if (Instance == null) new GameObject("AdManager").AddComponent<AdManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start() => PlatformInit();

    // ===== O'yin chaqiradigan API =====
    public bool IsRewardedReady() => !Showing && PlatformIsRewardedReady();

    public void ShowRewarded(Action onReward, Action onFail = null)
    {
        if (Showing || !PlatformIsRewardedReady()) { onFail?.Invoke(); return; }
        onRewarded = onReward; onRewardFailed = onFail;
        Showing = true; AudioListener.pause = true;
        PlatformShowRewarded();
    }

    public void ShowInterstitial(Action onDone)
    {
        onInterstitialDone = onDone;
        Showing = true;
        PlatformShowInterstitial();
    }

    void GrantReward()
    {
        Showing = false; AudioListener.pause = false;
        var a = onRewarded; onRewarded = null; onRewardFailed = null; a?.Invoke();
    }

    void FailReward()
    {
        Showing = false; AudioListener.pause = false;
        var a = onRewardFailed; onRewarded = null; onRewardFailed = null; a?.Invoke();
    }

    void FinishInterstitial()
    {
        Showing = false; AudioListener.pause = false;
        var a = onInterstitialDone; onInterstitialDone = null; a?.Invoke();
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    // ===== Android: Unity LevelPlay =====
    LevelPlayRewardedAd rewardedAd;
    LevelPlayInterstitialAd interstitialAd;
    LevelPlayBannerAd bannerAd;
    bool rewardEarned;

    void PlatformInit()
    {
        LevelPlay.OnInitSuccess += OnLevelPlayReady;
        LevelPlay.OnInitFailed += err => Debug.Log("[Ads] Init failed: " + err);
        LevelPlay.Init(AppKey);
    }

    void CreateBanner()
    {
        // LevelPlayBannerAd konstruktori com.unity3d.mediation turlarini kutadi (Unity.Services.LevelPlay emas)
        bannerAd = new LevelPlayBannerAd(BannerAdUnitId,
            com.unity3d.mediation.LevelPlayAdSize.BANNER,
            com.unity3d.mediation.LevelPlayBannerPosition.BottomCenter);
        bannerAd.OnAdLoadFailed += err => Debug.Log("[Ads] Banner load failed: " + err);
        bannerAd.LoadAd();   // displayOnLoad = true: yuklanishi bilan o'zi ko'rinadi va doim turadi
    }

    void OnLevelPlayReady(LevelPlayConfiguration config)
    {
        CreateBanner();
        rewardedAd = new LevelPlayRewardedAd(RewardedAdUnitId);
        rewardedAd.OnAdRewarded += (info, reward) => rewardEarned = true;
        rewardedAd.OnAdClosed += info => OnRewardedClosed();
        rewardedAd.OnAdDisplayFailed += err => OnRewardedClosed();
        rewardedAd.OnAdLoadFailed += err => Debug.Log("[Ads] Rewarded load failed: " + err);
        rewardedAd.LoadAd();

        interstitialAd = new LevelPlayInterstitialAd(InterstitialAdUnitId);
        interstitialAd.OnAdClosed += info => OnInterstitialClosed();
        interstitialAd.OnAdDisplayFailed += err => OnInterstitialClosed();
        interstitialAd.OnAdLoadFailed += err => Debug.Log("[Ads] Interstitial load failed: " + err);
        interstitialAd.LoadAd();
    }

    void OnRewardedClosed()
    {
        if (rewardEarned) GrantReward(); else FailReward();
        rewardEarned = false;
        rewardedAd.LoadAd();
    }

    void OnInterstitialClosed()
    {
        interstitialAd.LoadAd();
        FinishInterstitial();
    }

    bool PlatformIsRewardedReady() => rewardedAd != null && rewardedAd.IsAdReady();
    void PlatformShowRewarded() { rewardEarned = false; rewardedAd.ShowAd(); }

    void PlatformShowInterstitial()
    {
        if (interstitialAd != null && interstitialAd.IsAdReady()) interstitialAd.ShowAd();
        else FinishInterstitial();
    }
#else
    // ===== Editor va PC: stub =====
    void PlatformInit() => Debug.Log("[Ads] Stub: reklama faqat telefonda ko'rsatiladi");
    bool PlatformIsRewardedReady() => true;
    void PlatformShowRewarded() => GrantReward();
    void PlatformShowInterstitial() => FinishInterstitial();
#endif
}
