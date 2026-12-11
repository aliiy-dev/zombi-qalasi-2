using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public partial class HUD
{
    bool MenuButton(float x,float y,string label)=>GUI.Button(new Rect(x,y,440,60),label,sButton);
    void DrawObjective(string label,Vector3 site)
    {
        Text(new Rect(0,112,W,45),label,sCenterBold,Gold);
        Vector3 screen=cam.WorldToScreenPoint(site+Vector3.up*2);
        if(screen.z>0) Text(new Rect(screen.x/scale-70,(Screen.height-screen.y)/scale,140,35),"◆",sCenter,Gold);
    }
    void DrawOperations(GameManager gm)
    {
        float x=W/2-220;
        if(page==MenuPage.Armory)
        {
            Text(new Rect(0,100,W,100),"QUROL USTAXONASI",sTitle,Color.white);
            var gun=WeaponDB.All[Operation.Loadout];
            if(MenuButton(x,280,gun.name+"  ›")) Operation.Loadout=(Operation.Loadout+1)%WeaponDB.All.Length;
            Text(new Rect(0,360,W,50),$"Magazin {gun.magSize}   •   Zarar {gun.damage}   •   Qayta o'qlash {gun.reloadTime:0.0} s",sCenter,Color.white);
            if(MenuButton(x,435,Operation.AttachmentNames[Operation.Attachment]))Operation.Attachment=(Operation.Attachment+1)%4;
            if(MenuButton(x,505,"POLIGONDA SINASH")) Operation.Begin(gm,-1,false);
        }
        else
        {
            Text(new Rect(0,80,W,100),"KAMPANIYA",sTitle,Color.white);
            for(int i=0;i<Operation.Names.Length;i++)
            {
                GUI.enabled=i<=PlayerPrefs.GetInt("ops.unlocked",0);
                if(MenuButton(x,210+i*73,Operation.Names[i])) Operation.Begin(gm,i,false);
            }
            GUI.enabled=PlayerPrefs.HasKey("ops.stage");
            if(MenuButton(x,445,"CHECKPOINTDAN DAVOM ETISH")) Operation.Begin(gm,PlayerPrefs.GetInt("ops.mission",0),true);
            GUI.enabled=true;
        }
        if(MenuButton(x,615,"ORQAGA")) page=MenuPage.Main;
    }
    void DrawOptions()
    {
        float x1 = W / 2 - 470, x2 = W / 2 + 30;
        Text(new Rect(0, 40, W, 90), "SOZLAMALAR", sTitle, Color.white);

        // Chap ustun: Kamera, Boshqaruv, Ovoz, Nishon, Botlar
        float fov = OptionSlider(x1, 165, "Ko'rish burchagi (FOV)", GameOptions.Fov, 60, 110);
        if (!Mathf.Approximately(fov, GameOptions.Fov)) { PlayerPrefs.SetFloat("ops.fov", fov); }

        float sens = OptionSlider(x1, 250, "Sichqoncha sezgirligi", Controls.MouseSensitivity, 0.02f, 0.4f);
        if (!Mathf.Approximately(sens, Controls.MouseSensitivity)) Controls.MouseSensitivity = sens;

        float volume = OptionSlider(x1, 335, "Umumiy ovoz", AudioListener.volume, 0, 1);
        if (!Mathf.Approximately(volume, AudioListener.volume)) { AudioListener.volume = volume; PlayerPrefs.SetFloat("MasterVolume", volume); }

        float gamma = OptionSlider(x1, 420, "Yorqinlik (Gamma)", GameOptions.Gamma, 0f, 0.8f);
        if (!Mathf.Approximately(gamma, GameOptions.Gamma)) { PlayerPrefs.SetFloat("ops.gamma", gamma); GameOptions.Apply(); }

        if (MenuButton(x1, 515, "Nishon rangi: " + GameOptions.CrosshairColorName)) GameOptions.CycleCrosshairColor();
        if (MenuButton(x1, 590, "Nishon turi: " + (GameOptions.CrosshairStatic ? "Statik (CS)" : "Dinamik"))) GameOptions.ToggleCrosshairStatic();
        if (MenuButton(x1, 665, "Botlar darajasi: " + BombRound.SkillNames[BombRound.Skill])) BombRound.CycleSkill();

        // O'ng ustun: CS 1.6 / CS2 Grafika sozlamalari
        if (MenuButton(x2, 165, "Grafika: " + GameOptions.QualityName)) GameOptions.CycleQuality();
        if (MenuButton(x2, 240, "Silliqlash (AA): " + GameOptions.AaName)) GameOptions.CycleAa();
        if (MenuButton(x2, 315, "Soyalar: " + (GameOptions.Shadows ? "ON" : "OFF"))) GameOptions.ToggleShadows();
        if (MenuButton(x2, 390, "Bloom effekti: " + (GameOptions.Bloom ? "ON" : "OFF"))) GameOptions.ToggleBloom();
        if (MenuButton(x2, 465, "FPS chegarasi: " + GameOptions.FrameLabel)) GameOptions.CycleFrames();
        if (MenuButton(x2, 540, "VSync: " + (GameOptions.VSync ? "ON" : "OFF"))) GameOptions.ToggleVSync();
        if (MenuButton(x2, 615, "FPS ko'rsatish: " + (GameOptions.ShowFps ? "ON" : "OFF"))) GameOptions.ToggleShowFps();
        if (MenuButton(x2, 690, "Oyna / to'liq ekran [F11]")) GameManager.ToggleFullscreen();

        if (MenuButton(W / 2 - 220, 795, "SAQLASH VA QAYTISH")) { PlayerPrefs.Save(); page = MenuPage.Main; }
    }
    float OptionSlider(float x,float y,string name,float value,float min,float max)
    {
        Text(new Rect(x,y,440,35),$"{name}   {value:0.##}",sCenter,Color.white);
        return GUI.HorizontalSlider(new Rect(x,y+43,440,30),value,min,max);
    }
    void DrawSession(GameManager gm,NetGame net)
    {
        if(net.SessionOver)
        {
            Fill(new Rect(0,0,W,RefH),Panel);
            string title=net.Relay?"MISSIYA BAJARILDI":net.TeamScore[0]==net.TeamScore[1]?"DURANG":
                net.TeamScore[net.LocalTeam]>net.TeamScore[1-net.LocalTeam]?"G'ALABA":"MAG'LUBIYAT";
            Text(new Rect(0,165,W,110),title,sTitle,Color.white);
            if(net.Versus) Text(new Rect(0,300,W,60),$"{net.TeamScore[0]}   —   {net.TeamScore[1]}",sCenterBold,Gold);
            if(MenuButton(W/2-220,455,"BOSH MENYU")) net.Leave();
            return;
        }
        if(gm.State==GameState.Paused){BombRound.ShopOpen=false;DrawPause(gm);return;}
        if(net.Bomb!=null)
        {
            DrawBomb(gm,net.Bomb,net.LocalArmor,net.RequestBuy);
            if(Controls.Held(Controls.HeroPanel))
            {
                Fill(new Rect(W/2-330,160,660,60+net.Players.Count*43),Panel);
                int row=0;
                foreach(var p in net.Players) Text(new Rect(W/2-310,175+row++*43,620,40),$"{(p.team==0?"KO'K":"QIZIL")}   {p.name}   {p.kills} o'ldirish   $ {net.Bomb.GetMoney(p.id)}{(p.hp<=0?"   (o'lik)":"")}",sCenterBold,p.team==0?Blue:Red);
            }
            return;
        }
        int t=Mathf.CeilToInt(net.MatchSeconds);
        Text(new Rect(0,16,W,60),$"KO'K {net.TeamScore[0]}    —    {net.TeamScore[1]} QIZIL     {t/60}:{t%60:00}",sCenterBold,Color.white);
        if(net.LanRule==ArenaRule.Hardpoint)DrawObjective("Stansiyani egallang",net.Station);
        Text(new Rect(0,80,W,42),net.LocalTeam==0?"Siz: KO'K":"Siz: QIZIL",sCenter,Gold);
        Text(new Rect(0,RefH/2-25,W,50),gm.LocalDead?"Qayta tirilish…":"+",sCenter,Color.white);
        Text(new Rect(25,RefH-80,480,50),$"HP {gm.Health.HP:0}    {gm.Weapons.Current?.DisplayName}  {gm.Weapons.Current?.mag}",sLabel,Color.white);
        if(Controls.Held(Controls.HeroPanel))
        {
            int index=0;
            foreach(var p in net.Players) Text(new Rect(W/2-220,175+index++*43,440,40),$"{(p.team==0?"KO'K":"QIZIL")}   {p.name}   {p.kills}",sCenterBold,Color.white);
        }
    }
}
public static class GameOptions
{
    static readonly int[] limits = { 60, 120, 144, 240, -1 };
    static readonly string[] QualityNames = { "Past (CS 1.6)", "O'rta", "Yuqori", "Ultra (CS2)" };
    static readonly string[] AaNames = { "Yo'q", "FXAA", "SMAA" };
    static readonly string[] CrosshairNames = { "Yashil", "Havorang", "Sariq", "Oq", "Qizil" };
    static readonly Color[] CrosshairColors =
    {
        new Color(0.25f, 1f, 0.35f, 0.95f),
        new Color(0.25f, 0.9f, 1f, 0.95f),
        new Color(1f, 0.9f, 0.2f, 0.95f),
        new Color(1f, 1f, 1f, 0.95f),
        new Color(1f, 0.25f, 0.25f, 0.95f),
    };

    static int FrameIndex => Mathf.Clamp(PlayerPrefs.GetInt("ops.frame", Application.isMobilePlatform ? 0 : 2), 0, limits.Length - 1);
    public static int FrameLimit => limits[FrameIndex];
    public static string FrameLabel => FrameLimit < 0 ? "Cheksiz" : FrameLimit.ToString();
    public static float Fov => PlayerPrefs.GetFloat("ops.fov", 90f);
    public static float Gamma => PlayerPrefs.GetFloat("ops.gamma", Application.isMobilePlatform ? 0.45f : 0.35f);
    public static int Quality => Mathf.Clamp(PlayerPrefs.GetInt("ops.quality", Application.isMobilePlatform ? 0 : 2), 0, QualityNames.Length - 1);
    public static string QualityName => QualityNames[Quality];
    public static int Aa => Mathf.Clamp(PlayerPrefs.GetInt("ops.aa", Application.isMobilePlatform ? 0 : 2), 0, AaNames.Length - 1);
    public static string AaName => AaNames[Aa];
    public static bool Shadows => PlayerPrefs.GetInt("ops.shadows", Application.isMobilePlatform ? 0 : 1) != 0;
    public static bool VSync => PlayerPrefs.GetInt("ops.vsync", 0) != 0;
    public static bool Bloom => PlayerPrefs.GetInt("ops.bloom", Application.isMobilePlatform ? 0 : 1) != 0;
    public static bool ShowFps => PlayerPrefs.GetInt("ops.showfps", 1) != 0;
    public static int CrosshairColorIndex => Mathf.Clamp(PlayerPrefs.GetInt("ops.xhair", 0), 0, CrosshairColors.Length - 1);
    public static string CrosshairColorName => CrosshairNames[CrosshairColorIndex];
    public static Color CrosshairColor => CrosshairColors[CrosshairColorIndex];
    public static bool CrosshairStatic => PlayerPrefs.GetInt("ops.xhairStatic", 0) != 0;

    public static void CycleFrames() { PlayerPrefs.SetInt("ops.frame", (FrameIndex + 1) % limits.Length); Apply(); }
    public static void CycleQuality() { PlayerPrefs.SetInt("ops.quality", (Quality + 1) % QualityNames.Length); Apply(); }
    public static void CycleAa() { PlayerPrefs.SetInt("ops.aa", (Aa + 1) % AaNames.Length); Apply(); }
    public static void ToggleShadows() { PlayerPrefs.SetInt("ops.shadows", Shadows ? 0 : 1); Apply(); }
    public static void ToggleVSync() { PlayerPrefs.SetInt("ops.vsync", VSync ? 0 : 1); Apply(); }
    public static void ToggleBloom() { PlayerPrefs.SetInt("ops.bloom", Bloom ? 0 : 1); Apply(); }
    public static void ToggleShowFps() => PlayerPrefs.SetInt("ops.showfps", ShowFps ? 0 : 1);
    public static void CycleCrosshairColor() => PlayerPrefs.SetInt("ops.xhair", (CrosshairColorIndex + 1) % CrosshairColors.Length);
    public static void ToggleCrosshairStatic() => PlayerPrefs.SetInt("ops.xhairStatic", CrosshairStatic ? 0 : 1);

    public static void Apply()
    {
        Application.targetFrameRate = FrameLimit;
        QualitySettings.vSyncCount = VSync ? 1 : 0;
        int q = Quality;
        QualitySettings.shadows = Shadows ? UnityEngine.ShadowQuality.All : UnityEngine.ShadowQuality.Disable;
        QualitySettings.shadowResolution = q == 0 ? UnityEngine.ShadowResolution.Low : q == 1 ? UnityEngine.ShadowResolution.Medium : q == 2 ? UnityEngine.ShadowResolution.High : UnityEngine.ShadowResolution.VeryHigh;
        QualitySettings.lodBias = q == 0 ? 0.7f : q == 1 ? 1.2f : q == 2 ? 2.0f : 2.5f;
        QualitySettings.anisotropicFiltering = q == 0 ? AnisotropicFiltering.Disable : q == 1 ? AnisotropicFiltering.Enable : AnisotropicFiltering.ForceEnable;

        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = q == 0 ? 0.75f : q == 1 ? 0.9f : 1f;
            urp.msaaSampleCount = q == 0 ? 1 : q == 1 ? 2 : 4;
            urp.shadowDistance = Shadows ? (q == 0 ? 35f : q == 1 ? 60f : q == 2 ? 90f : 120f) : 0f;
        }

        var cam = Camera.main;
        if (cam != null)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            if (data != null)
            {
                data.antialiasing = Aa == 0 ? AntialiasingMode.None : Aa == 1 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality = q >= 2 ? AntialiasingQuality.High : AntialiasingQuality.Low;
                data.renderShadows = Shadows;
            }
        }

        foreach (var vol in Object.FindObjectsByType<Volume>())
        {
            if (vol.sharedProfile == null) continue;
            if (vol.sharedProfile.TryGet<ColorAdjustments>(out var color)) color.postExposure.value = Gamma;
            if (vol.sharedProfile.TryGet<Bloom>(out var bloom)) bloom.active = Bloom;
        }
    }
}
