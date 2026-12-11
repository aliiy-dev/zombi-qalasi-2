using System.Collections.Generic;
using UnityEngine;

// Butun ekran interfeysi (IMGUI): bosh menyu, HUD, qahramon paneli, qurilish paneli, pauza, o'yin tugashi.
// Hamma narsa 1920x1080 "virtual" ekranda chiziladi va har qanday o'lchamga moslashadi.
public partial class HUD : MonoBehaviour
{
    static HUD I;
    // Virtual kanvas balandligi. Telefonda kichikroq qilinadi — shunda butun UI (matn va tugmalar)
    // ekranda ancha KATTA ko'rinadi va barmoq bilan bosish oson bo'ladi.
    static float RefH = 1080f;

    float W, scale, fpsSmooth = 60f;
    Texture2D tex;
    Camera cam;
    GUIStyle sLabel, sSmall, sCenter, sCenterSmall, sCenterBold, sRight, sRightBig, sBig, sTitle, sRound, sWrap, sButton;
    bool showControls;
    enum MenuPage { Main, Join, Arena, Settings, Missions, Armory }
    MenuPage page;
    string ipInput = "";
    string nameInput;

    string announce;
    Color announceColor;
    float announceTime = -10f;
    string message;
    float messageTime = -10f;
    float hitmarkerTime = -10f;
    bool hitmarkerKill;

    struct PointPop { public int amount; public float time, x; }
    struct DmgNum { public Vector3 pos; public float amount, time; public bool head; }
    readonly List<PointPop> pointPops = new List<PointPop>();
    readonly List<DmgNum> dmgNums = new List<DmgNum>();

    static readonly Color Gold = new Color(1f, 0.8f, 0.25f);
    static readonly Color Dim = new Color(1f, 1f, 1f, 0.6f);
    static readonly Color Panel = new Color(0.05f, 0.05f, 0.07f, 0.85f);

    void Awake() => I = this;

    public static void Announce(string text, Color color)
    {
        if (I == null) return;
        I.announce = text;
        I.announceColor = color;
        I.announceTime = Time.unscaledTime;
    }

    public static void Message(string text)
    {
        if (I == null) return;
        I.message = text;
        I.messageTime = Time.unscaledTime;
    }

    public static void PointsPopup(int amount)
    {
        if (I == null) return;
        I.pointPops.Add(new PointPop { amount = amount, time = Time.unscaledTime, x = Random.Range(-40f, 20f) });
        if (I.pointPops.Count > 12) I.pointPops.RemoveAt(0);
    }

    public static void DamageNumber(Vector3 pos, float amount, bool head)
    {
        if (I == null) return;
        I.dmgNums.Add(new DmgNum { pos = pos + Random.insideUnitSphere * 0.2f, amount = amount, head = head, time = Time.unscaledTime });
        if (I.dmgNums.Count > 40) I.dmgNums.RemoveAt(0);
    }

    public static void Hitmarker(bool kill)
    {
        if (I == null) return;
        I.hitmarkerTime = Time.unscaledTime;
        I.hitmarkerKill = kill;
    }

    // ---------- Chizish yordamchilari ----------

    void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, tex);
        GUI.color = old;
    }

    void Text(Rect r, string s, GUIStyle st, Color c)
    {
        var old = st.normal.textColor;
        st.normal.textColor = new Color(0f, 0f, 0f, c.a * 0.8f);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), s, st);
        st.normal.textColor = c;
        GUI.Label(r, s, st);
        st.normal.textColor = old;
    }

    void Bar(Rect r, float frac, Color fg, Color bg)
    {
        Fill(r, bg);
        Fill(new Rect(r.x, r.y, r.width * Mathf.Clamp01(frac), r.height), fg);
    }

    static Texture2D MakeTex(Color c)
    {
        var t = new Texture2D(1, 1);
        t.SetPixel(0, 0, c);
        t.Apply();
        return t;
    }

    // Uslublar keshlanadi: OnGUI kadrda bir necha marta chaqiriladi, har safar yangi GUIStyle
    // yaratish telefonda doimiy GC "musor"i va davriy qotishlarga olib kelardi.
    readonly Dictionary<int, GUIStyle> styleCache = new Dictionary<int, GUIStyle>();

    GUIStyle Style(int size, TextAnchor anchor, bool bold = false)
    {
        int key = (size << 5) | ((int)anchor << 1) | (bold ? 1 : 0);
        if (styleCache.TryGetValue(key, out var s)) return s;
        s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, clipping = TextClipping.Overflow };
        s.normal.textColor = Color.white;
        styleCache[key] = s;
        return s;
    }

    void EnsureStyles()
    {
        if (sLabel != null) return;
        tex = Texture2D.whiteTexture;
        sLabel = Style(26, TextAnchor.MiddleLeft);
        sSmall = Style(19, TextAnchor.MiddleLeft);
        sCenter = Style(26, TextAnchor.MiddleCenter);
        sCenterSmall = Style(19, TextAnchor.MiddleCenter);
        sCenterBold = Style(30, TextAnchor.MiddleCenter, true);
        sRight = Style(28, TextAnchor.MiddleRight, true);
        sRightBig = Style(56, TextAnchor.MiddleRight, true);
        sBig = Style(64, TextAnchor.MiddleCenter, true);
        sTitle = Style(120, TextAnchor.MiddleCenter, true);
        sRound = Style(130, TextAnchor.MiddleLeft, true);
        sWrap = Style(21, TextAnchor.UpperLeft);
        sWrap.wordWrap = true;
        sWrap.clipping = TextClipping.Clip;

        sButton = new GUIStyle(GUI.skin.button) { fontSize = 30, fontStyle = FontStyle.Bold };
        sButton.normal.background = MakeTex(new Color(0.1f, 0.1f, 0.12f, 0.92f));
        sButton.hover.background = MakeTex(new Color(0.55f, 0.07f, 0.07f, 0.95f));
        sButton.active.background = MakeTex(new Color(0.8f, 0.1f, 0.1f, 1f));
        sButton.normal.textColor = sButton.hover.textColor = sButton.active.textColor = Color.white;
    }

    // ---------- Asosiy chizish ----------

    void OnGUI()
    {
        var gm = GameManager.I;
        if (gm == null) return;
        EnsureStyles();
        // Telefonda kanvasni kichraytiramiz => UI kattaroq va barmoq bilan bosish oson
        RefH = TouchInput.Active ? 760f : 1080f;
        scale = Screen.height / RefH;
        W = Screen.width / scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        if (cam == null) cam = gm.Motor.cam.GetComponent<Camera>();
        if (Time.unscaledDeltaTime > 0.0001f) fpsSmooth = Mathf.Lerp(fpsSmooth, 1f / Time.unscaledDeltaTime, 0.08f);
        if (GameOptions.ShowFps && gm.State == GameState.Playing)
            Text(new Rect(18, RefH - 38, 180, 30), $"FPS: {Mathf.RoundToInt(fpsSmooth)}", sSmall, new Color(0.55f, 1f, 0.55f));

        var session=NetGame.I;
        if(session!=null && (session.Versus || session.Relay) && (session.SessionOver || session.Versus))
        {
            DrawSession(gm,session);
            return;
        }
        if (session!=null && session.Relay && gm.State==GameState.Playing)
            DrawObjective(NetGame.RelayTasks[session.RelayStage],NetGame.RelaySites[session.RelayStage]);
        if (OfflineMatch.Current != null)
        {
            DrawArena(gm, OfflineMatch.Current);
            if(ObjectiveMatch.Current!=null && gm.State==GameState.Playing && !OfflineMatch.Current.Finished)
                DrawObjective(ObjectiveMatch.Current.Caption,ObjectiveMatch.Current.Goal);
            var op=Operation.Current;
            if(op!=null && gm.State==GameState.Playing && !OfflineMatch.Current.Finished) DrawObjective(op.TaskText,op.Site);
            return;
        }
        switch (gm.State)
        {
            case GameState.MainMenu: DrawMainMenu(gm); break;
            case GameState.Playing:
                DrawGame(gm);
                if (gm.HeroPanelOpen) DrawHeroPanel(gm);
                break;
            case GameState.Paused:
                DrawGame(gm);
                DrawPause(gm);
                break;
            case GameState.GameOver: DrawGameOver(gm); break;
            case GameState.Victory: DrawVictory(gm); break;
        }
    }

    void DrawGame(GameManager gm)
    {
        float now = Time.unscaledTime;
        var weapons = gm.Weapons;
        var health = gm.Health;
        var hero = gm.Hero;
        var rounds = RoundManager.I;
        var eco = Economy.I;
        var build = gm.Build;
        float cx = W * 0.5f;
        var story = StoryManager.I;
        if (story != null && story.IntroActive)
        {
            DrawIntro(story);
            return;
        }

        if (weapons.ScopeActive) DrawScope();

        float hurt = health.DamageFlash * 0.35f + (1f - health.HP / health.MaxHP) * 0.25f;
        if (hurt > 0.01f) Fill(new Rect(0, 0, W, RefH), new Color(0.6f, 0f, 0f, hurt));

        DrawWorldLabels(now);

        if (build.Active) Fill(new Rect(cx - 3, RefH / 2 - 3, 6, 6), Color.white);
        else if (!weapons.ScopeActive) DrawCrosshair(weapons.Spread, now);

        // Baza yadrosi
        var hq = gm.HQ;
        Text(new Rect(cx - 300, 10, 600, 30), $"BAZA YADROSI  Lv{hq.Level}", sCenter, new Color(0.6f, 0.9f, 1f));
        Bar(new Rect(cx - 250, 44, 500, 14), hq.HP / hq.MaxHP, new Color(0.2f, 0.8f, 1f), new Color(0f, 0f, 0f, 0.6f));
        if (Time.time - hq.LastHitTime < 1.5f && Mathf.Sin(now * 12f) > 0f)
            Text(new Rect(cx - 300, 62, 600, 30), "BAZA HUJUM OSTIDA!", sCenter, Color.red);

        // Telefonda Space/Enter yo'q — ekran oqim tugmalari (pauza, raundni boshlash)
        if (TouchInput.Active)
        {
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
            if (GUI.Button(new Rect(W - 180, 10, 150, 56), "PAUZA", Style(24, TextAnchor.MiddleCenter, true)))
                gm.Pause();
            if (!rounds.InCombat && GUI.Button(new Rect(cx - 170, 78, 340, 64), "RAUNDNI BOSHLASH", Style(26, TextAnchor.MiddleCenter, true)))
                rounds.SkipPrep();
            GUI.backgroundColor = Color.white;
        }

        // Raund holati
        string status = rounds.InCombat
            ? $"Zombilar: {rounds.Remaining}"
            : $"Keyingi raund: {Mathf.CeilToInt(rounds.PrepTimeLeft)} s     [{Controls.StartRound}] — hozir boshlash";
        Text(new Rect(24, 12, 900, 34), status, sLabel, Color.white);
        if (!rounds.InCombat)
            Text(new Rect(24, 46, 900, 28), $"[{Controls.BuildMode}] qurilish   •   [{Controls.HeroPanel}] mahoratlar   •   [{Controls.Interact}] sotib olish", sSmall, Dim);
        Text(new Rect(W - 324, 12, 300, 28), $"[{Controls.Pause}] pauza / boshqaruv", Style(18, TextAnchor.MiddleRight), Dim);
        if (story != null) DrawStoryHud(story, rounds, now);
        if (Net.Online) DrawTeam(gm);
#if UNITY_WEBGL && !UNITY_EDITOR
        if (GameManager.NeedsClickToLock && !gm.LocalDead)
            Text(new Rect(0, RefH * 0.45f, W, 50), "Davom etish uchun ekranni bosing", sBig, Color.white);
#endif
        if (gm.LocalDead)
        {
            Fill(new Rect(0, 0, W, RefH), new Color(0.3f, 0f, 0f, 0.35f));
            Text(new Rect(0, RefH * 0.4f, W, 80), "SIZ YIQILDINGIZ", sBig, new Color(1f, 0.2f, 0.2f));
            Text(new Rect(0, RefH * 0.4f + 80, W, 34), "Raund oxirida qaytasiz — jamoangiz chidashi kerak", sCenter, Color.white);
        }

        if(NetGame.I==null || !NetGame.I.Relay)DrawAdButton(gm);

        // Raund raqami (chap past, qizil)
        Text(new Rect(34, RefH - 205, 300, 36), "RAUND", sLabel, new Color(0.8f, 0.1f, 0.1f));
        Text(new Rect(28, RefH - 185, 400, 150), rounds.Round.ToString(), sRound, new Color(0.75f, 0.04f, 0.04f));

        // Perklar
        float px = 34;
        foreach (var p in gm.Perks.Owned)
        {
            var d = PerkDB.Get(p);
            Fill(new Rect(px, RefH - 262, 48, 48), d.color);
            Text(new Rect(px, RefH - 262, 48, 48), d.shortName, sCenter, Color.white);
            px += 56;
        }

        // Telefonda ekran tugmalari pastki-o'ng burchakni egallaydi — pul va o'q yozuvini teparoqqa ko'taramiz
        float lift = TouchInput.Active ? 150f : 0f;

        // Ochko
        Text(new Rect(W - 440, RefH - 250 - lift, 410, 64), "$" + eco.Points.ToString("N0"), sRightBig, eco.DoublePoints ? Gold : Color.white);
        for (int i = pointPops.Count - 1; i >= 0; i--)
        {
            float t = now - pointPops[i].time;
            if (t > 1.2f) { pointPops.RemoveAt(i); continue; }
            var p = pointPops[i];
            Color c = p.amount >= 0 ? new Color(1f, 0.85f, 0.3f, 1f - t / 1.2f) : new Color(1f, 0.3f, 0.3f, 1f - t / 1.2f);
            Text(new Rect(W - 240 + p.x, RefH - 285 - lift - t * 70f, 200, 30), (p.amount >= 0 ? "+$" : "-$") + Mathf.Abs(p.amount), sCenter, c);
        }

        // Qurol va o'q
        var w = weapons.Current;
        if (w != null)
        {
            for (int i = 0; i < weapons.Slots.Count; i++)
            {
                var s = weapons.Slots[i];
                bool cur = i == weapons.CurrentIndex;
                Text(new Rect(W - 540, RefH - 180 - lift - (weapons.Slots.Count - 1 - i) * 26, 510, 26), $"{i + 1}. {s.DisplayName}",
                    Style(cur ? 24 : 19, TextAnchor.MiddleRight, cur), cur ? (s.level > 0 ? ViewModelBuilder.UpgradeColor(s.level) : Color.white) : Dim);
            }
            Text(new Rect(W - 540, RefH - 150 - lift, 510, 70), $"{w.mag} / {w.reserve}", sRightBig, w.mag == 0 ? Color.red : Color.white);
            if (weapons.IsReloading)
            {
                Bar(new Rect(W - 330, RefH - 72 - lift, 300, 8), weapons.ReloadProgress, Color.white, new Color(0f, 0f, 0f, 0.6f));
                Text(new Rect(W - 540, RefH - 62 - lift, 510, 26), "Qayta o'qlanmoqda...", Style(19, TextAnchor.MiddleRight), Dim);
            }
            else if (w.mag == 0 && w.reserve == 0) Text(new Rect(W - 540, RefH - 70 - lift, 510, 26), "O'q-dori tugadi!", Style(20, TextAnchor.MiddleRight, true), Color.red);
            else if (w.mag <= w.MagSize / 4) Text(new Rect(W - 540, RefH - 70, 510, 26), $"[{Controls.Reload}] qayta o'qlash", Style(20, TextAnchor.MiddleRight, true), Gold);
        }

        // Jon
        Bar(new Rect(cx - 250, RefH - 56, 500, 22), health.HP / health.MaxHP, new Color(0.8f, 0.12f, 0.12f), new Color(0f, 0f, 0f, 0.6f));
        Text(new Rect(cx - 250, RefH - 57, 500, 24), $"{health.HP:0} / {health.MaxHP:0}", sCenterSmall, Color.white);

        // Qahramon: daraja, XP, mahoratlar
        Bar(new Rect(cx - 250, RefH - 72, 500, 8), hero.XP / (float)hero.XPToNext, new Color(0.65f, 0.35f, 1f), new Color(0f, 0f, 0f, 0.6f));
        Text(new Rect(cx - 250, RefH - 106, 120, 30), $"Lv {hero.Level}", Style(24, TextAnchor.MiddleLeft, true), Gold);
        for (int i = 0; i < 3; i++) DrawAbility(hero, i, new Rect(cx - 150 + i * 105, RefH - 190, 92, 80));
        if (hero.SkillPoints > 0 && Mathf.Sin(now * 5f) > -0.3f)
            Text(new Rect(cx - 250, RefH - 226, 500, 30), $"+{hero.SkillPoints} mahorat ochkosi — [{Controls.HeroPanel}] ni bosing", sCenterSmall, Gold);

        // Bonus taymerlari
        float by = 300;
        if (PowerUp.InstaKill)
        {
            Text(new Rect(W - 480, by, 450, 30), $"BIR ZARBADA O'LDIRISH  {PowerUp.InstaKillUntil - Time.time:0}s", Style(22, TextAnchor.MiddleRight, true), new Color(1f, 0.3f, 0.3f));
            by += 34;
        }
        if (eco.DoublePoints)
            Text(new Rect(W - 480, by, 450, 30), $"IKKI BAROBAR OCHKO  {eco.DoublePointsUntil - Time.time:0}s", Style(22, TextAnchor.MiddleRight, true), Gold);

        // Interaktiv matn
        string prompt = gm.Interactor.Prompt;
        if (!string.IsNullOrEmpty(prompt))
        {
            var r = new Rect(cx - 500, RefH * 0.6f, 1000, 46);
            Fill(r, new Color(0f, 0f, 0f, 0.55f));
            Text(r, prompt, sCenter, Color.white);
        }

        if (build.Active) DrawBuildPanel(gm);

        float at = now - announceTime;
        if (at < 3f)
        {
            float a = at < 2.3f ? 1f : 1f - (at - 2.3f) / 0.7f;
            Text(new Rect(0, RefH * 0.22f, W, 100), announce, sBig, new Color(announceColor.r, announceColor.g, announceColor.b, a));
        }
        float mt = now - messageTime;
        if (mt < 2.8f)
        {
            float a = mt < 2.2f ? 1f : 1f - (mt - 2.2f) / 0.6f;
            Text(new Rect(0, RefH * 0.68f, W, 40), message, sCenter, new Color(1f, 0.9f, 0.55f, a));
        }
    }

    void DrawIntro(StoryManager story)
    {
        Fill(new Rect(0, 0, W, RefH), Color.black);
        float t = story.IntroTime;
        int line = Mathf.Min(StoryManager.IntroLines.Length - 1, (int)(t / StoryManager.IntroLineTime));
        for (int i = 0; i <= line; i++)
        {
            string s = StoryManager.IntroLines[i];
            float lt = t - i * StoryManager.IntroLineTime;
            int chars = i < line ? s.Length : Mathf.Clamp((int)(lt * 40f), 0, s.Length);
            float a = i < line ? 0.55f : 1f;
            Text(new Rect(0, 300 + i * 56, W, 50), s.Substring(0, chars), Style(i == StoryManager.IntroLines.Length - 1 ? 36 : 28, TextAnchor.MiddleCenter, i == StoryManager.IntroLines.Length - 1),
                i == StoryManager.IntroLines.Length - 1 ? new Color(0.9f, 0.15f, 0.1f, a) : new Color(0.9f, 0.9f, 0.9f, a));
        }
        Text(new Rect(0, 150, W, 80), "QAL'A-7", Style(70, TextAnchor.MiddleCenter, true), new Color(0.85f, 0.08f, 0.08f));
        if (TouchInput.Active)
        {
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.6f);
            if (GUI.Button(new Rect(W * 0.5f - 160, RefH - 110, 320, 62), "O'TKAZIB YUBORISH", Style(26, TextAnchor.MiddleCenter, true)))
                story.SkipIntro();
            GUI.backgroundColor = Color.white;
        }
        else Text(new Rect(0, RefH - 80, W, 30), $"[{Controls.Jump}] — o'tkazib yuborish", sCenterSmall, Dim);
    }

    void DrawStoryHud(StoryManager story, RoundManager rounds, float now)
    {
        // Topshiriq
        string ch = story.ChallengeText;
        if (ch != null) Text(new Rect(24, 78, 900, 28), ch, Style(20, TextAnchor.MiddleLeft, true), new Color(0.55f, 0.9f, 1f));
        if (story.Streak >= 3) Text(new Rect(24, 106, 600, 28), $"Ketma-ket: {story.Streak}", Style(20, TextAnchor.MiddleLeft, true), new Color(1f, 0.6f, 0.2f));

        // Radio xabari
        if (story.CurrentRadio.HasValue)
        {
            var msg = story.CurrentRadio.Value;
            var r = new Rect(24, 150, 560, 110);
            Fill(r, new Color(0f, 0.05f, 0.02f, 0.75f));
            Fill(new Rect(r.x, r.y, 5, r.height), new Color(0.3f, 1f, 0.4f));
            Text(new Rect(r.x + 18, r.y + 6, r.width - 30, 28), "RADIO — " + msg.speaker.ToUpper(), Style(19, TextAnchor.MiddleLeft, true), new Color(0.4f, 1f, 0.5f));
            GUI.Label(new Rect(r.x + 18, r.y + 36, r.width - 30, 70), msg.text, sWrap);
        }

        // Hujjat o'qish
        if (now < story.ReadingUntil)
        {
            var r = new Rect(W - 620, 130, 590, 300);
            Fill(r, new Color(0.12f, 0.1f, 0.07f, 0.92f));
            Text(new Rect(r.x + 20, r.y + 14, r.width - 40, 34), story.ReadingTitle, Style(24, TextAnchor.MiddleLeft, true), new Color(1f, 0.85f, 0.55f));
            GUI.Label(new Rect(r.x + 20, r.y + 60, r.width - 40, 200), story.ReadingText, sWrap);
            Text(new Rect(r.x + 20, r.yMax - 36, r.width - 40, 26), $"Topilgan hujjatlar: {story.IntelFound}/{StoryManager.IntelTotal}", sSmall, Dim);
        }

        // Evakuatsiya
        if (rounds.ExfilActive)
        {
            bool inLz = rounds.PlayerInLZ;
            Text(new Rect(0, 90, W, 50), $"EVAKUATSIYA: {Mathf.CeilToInt(rounds.ExfilTimeLeft)} s", Style(40, TextAnchor.MiddleCenter, true), new Color(1f, 0.55f, 0.15f));
            Text(new Rect(0, 140, W, 30), inLz ? "Siz qo'nish maydonidasiz — chidang!" : "Qizil tutunli qo'nish maydoniga boring (shimolda)!", sCenter, inLz ? new Color(0.4f, 1f, 0.4f) : Color.red);
            if (rounds.landingZone != null && cam != null)
            {
                Vector3 sp = cam.WorldToScreenPoint(rounds.landingZone.position + Vector3.up * 2f);
                if (sp.z > 0f)
                {
                    float x = Mathf.Clamp(sp.x / scale, 40, W - 40), y = Mathf.Clamp((Screen.height - sp.y) / scale, 60, RefH - 60);
                    float dist = Vector3.Distance(cam.transform.position, rounds.landingZone.position);
                    Text(new Rect(x - 100, y - 20, 200, 40), $"[ QO'NISH ] {dist:0} m", Style(22, TextAnchor.MiddleCenter, true), new Color(1f, 0.3f, 0.2f));
                }
            }
        }
    }

    void DrawVictory(GameManager gm)
    {
        Fill(new Rect(0, 0, W, RefH), new Color(0f, 0.12f, 0.05f, 0.8f));
        Text(new Rect(0, 140, W, 140), "EVAKUATSIYA MUVAFFAQIYATLI!", Style(84, TextAnchor.MiddleCenter, true), new Color(0.4f, 1f, 0.5f));
        Text(new Rect(0, 285, W, 40), "Siz Qal'a-7 dan tirik chiqdingiz. Signal lagerga yetib bordi.", sCenter, Color.white);
        var eco = Economy.I;
        Text(new Rect(0, 350, W, 60), $"{RoundManager.I.Round} raund • {eco.Kills} zombi • ${eco.TotalEarned:N0} ishlandi", Style(36, TextAnchor.MiddleCenter, true), Gold);
        int intel = StoryManager.I != null ? StoryManager.I.IntelFound : 0;
        Text(new Rect(0, 410, W, 34), $"Topilgan hujjatlar: {intel}/{StoryManager.IntelTotal}     Evakuatsiyalar soni: {PlayerPrefs.GetInt("Evacuations", 0)}", sCenter, Dim);
        float bx = W / 2 - 220;
        if (GUI.Button(new Rect(bx, 500, 440, 70), "YANA O'YNASH", sButton)) gm.Restart(false);
        if (GUI.Button(new Rect(bx, 590, 440, 70), "BOSH MENYU", sButton)) gm.Restart(true);
    }

    void DrawAbility(Hero hero, int i, Rect r)
    {
        int lvl = hero.AbilityLevel[i];
        Fill(r, lvl > 0 ? new Color(0.12f, 0.1f, 0.2f, 0.85f) : new Color(0.05f, 0.05f, 0.05f, 0.7f));
        Text(new Rect(r.x, r.y + 4, r.width, 30), hero.KeyFor(i).ToString(), Style(26, TextAnchor.MiddleCenter, true), lvl > 0 ? Color.white : Dim);
        Text(new Rect(r.x, r.y + 34, r.width, 22), Hero.Names[i], Style(14, TextAnchor.MiddleCenter), Dim);
        for (int l = 0; l < Hero.MaxLevels[i]; l++)
            Fill(new Rect(r.x + 8 + l * ((r.width - 16) / Hero.MaxLevels[i]), r.y + r.height - 12, (r.width - 16) / Hero.MaxLevels[i] - 4, 6), l < lvl ? Gold : new Color(1f, 1f, 1f, 0.2f));
        float left = hero.CooldownLeft(i);
        if (lvl > 0 && left > 0f)
        {
            float frac = left / hero.Cooldown(i);
            Fill(new Rect(r.x, r.y, r.width, r.height * frac), new Color(0f, 0f, 0f, 0.65f));
            Text(new Rect(r.x, r.y, r.width, r.height), Mathf.CeilToInt(left).ToString(), Style(30, TextAnchor.MiddleCenter, true), Color.white);
        }
    }

    void DrawCrosshair(float spread, float now)
    {
        float cx = W * 0.5f, cy = RefH * 0.5f;
        float gap = GameOptions.CrosshairStatic ? 5f : (5f + spread * 9f);
        var c = GameOptions.CrosshairColor;
        Fill(new Rect(cx - 1, cy - gap - 11, 2, 11), c);
        Fill(new Rect(cx - 1, cy + gap, 2, 11), c);
        Fill(new Rect(cx - gap - 11, cy - 1, 11, 2), c);
        Fill(new Rect(cx + gap, cy - 1, 11, 2), c);

        if (now - hitmarkerTime < 0.2f)
        {
            Color hc = hitmarkerKill ? new Color(1f, 0.2f, 0.2f) : Color.white;
            var m = GUI.matrix;
            for (int i = 0; i < 4; i++)
            {
                GUIUtility.RotateAroundPivot(45f + 90f * i, new Vector2(cx * scale, cy * scale));
                Fill(new Rect(cx + 7, cy - 1, 11, 2), hc);
                GUI.matrix = m;
            }
        }
    }

    void DrawScope()
    {
        float size = RefH;
        float x0 = (W - size) * 0.5f;
        Fill(new Rect(0, 0, x0, RefH), Color.black);
        Fill(new Rect(x0 + size, 0, W - x0 - size, RefH), Color.black);
        for (int i = 0; i < 12; i++)
        {
            float k = i / 12f;
            float inset = size * 0.5f * (1f - Mathf.Sqrt(1f - k * k));
            Fill(new Rect(x0, i * size / 24f, inset, size / 24f), Color.black);
            Fill(new Rect(x0 + size - inset, i * size / 24f, inset, size / 24f), Color.black);
            Fill(new Rect(x0, RefH - (i + 1) * size / 24f, inset, size / 24f), Color.black);
            Fill(new Rect(x0 + size - inset, RefH - (i + 1) * size / 24f, inset, size / 24f), Color.black);
        }
        Fill(new Rect(x0, RefH / 2 - 1, size, 2), Color.black);
        Fill(new Rect(W / 2 - 1, 0, 2, RefH), Color.black);
    }

    void DrawWorldLabels(float now)
    {
        if (cam == null) return;
        for (int i = dmgNums.Count - 1; i >= 0; i--)
        {
            var d = dmgNums[i];
            float t = now - d.time;
            if (t > 0.8f) { dmgNums.RemoveAt(i); continue; }
            Vector3 sp = cam.WorldToScreenPoint(d.pos + Vector3.up * t * 0.8f);
            if (sp.z <= 0f) continue;
            float x = sp.x / scale, y = (Screen.height - sp.y) / scale;
            Color c = d.head ? new Color(1f, 0.8f, 0.1f, 1f - t / 0.8f) : new Color(1f, 1f, 1f, 1f - t / 0.8f);
            Text(new Rect(x - 60, y - 15, 120, 30), Mathf.RoundToInt(d.amount).ToString(), d.head ? Style(22, TextAnchor.MiddleCenter, true) : sCenterSmall, c);
        }
        foreach (var p in PowerUp.Active)
        {
            Vector3 sp = cam.WorldToScreenPoint(p.transform.position + Vector3.up * 0.7f);
            if (sp.z <= 0f || sp.z > 40f) continue;
            float x = sp.x / scale, y = (Screen.height - sp.y) / scale;
            Text(new Rect(x - 200, y - 15, 400, 30), p.Name, Style(20, TextAnchor.MiddleCenter, true), p.Color);
        }
    }

    void DrawBuildPanel(GameManager gm)
    {
        var b = gm.Build;
        var defs = BuildDB.Placeable;
        int hq = gm.HQ.Level;
        float h = 90 + defs.Length * 64 + 140;
        Fill(new Rect(20, 130, 480, h), Panel);
        Text(new Rect(40, 142, 440, 36), "QURILISH REJIMI", Style(30, TextAnchor.MiddleLeft, true), new Color(1f, 0.6f, 0.15f));
        for (int i = 0; i < defs.Length; i++)
        {
            var d = defs[i];
            float y = 190 + i * 64;
            if (i == b.Selected) Fill(new Rect(28, y - 4, 464, 60), new Color(1f, 0.55f, 0.1f, 0.3f));
            bool locked = hq < d.hqRequired;
            Text(new Rect(40, y, 300, 28), $"{i + 1}. {d.name}", sLabel, locked ? Dim : Color.white);
            Text(new Rect(40, y, 440, 28), "$" + d.cost, Style(24, TextAnchor.MiddleRight, true), Economy.I.CanAfford(d.cost) ? Gold : new Color(1f, 0.35f, 0.35f));
            string sub = locked ? $"Baza yadrosi Lv{d.hqRequired} kerak" : $"{d.desc}   ({BuildSystem.Count(d.kind)}/{d.maxCount(hq)})";
            Text(new Rect(40, y + 28, 440, 24), sub, Style(17, TextAnchor.MiddleLeft), Dim);
        }
        float hy = 200 + defs.Length * 64;
        string[] hints =
        {
            "G'ildirak / raqamlar — tanlash",
            $"LMB — qurish     [{Controls.Rotate}] — burish",
            $"[{Controls.Sell}] — sotish (50%)     [{Controls.Interact}] — ta'mir/kuchaytirish",
            $"RMB yoki [{Controls.BuildMode}] — chiqish",
        };
        for (int i = 0; i < hints.Length; i++) Text(new Rect(40, hy + i * 28, 440, 26), hints[i], Style(18, TextAnchor.MiddleLeft), Dim);
        if (!b.Valid && !string.IsNullOrEmpty(b.InvalidReason))
            Text(new Rect(0, RefH * 0.5f + 40, W, 34), b.InvalidReason, Style(24, TextAnchor.MiddleCenter, true), new Color(1f, 0.35f, 0.35f));
    }

    void DrawHeroPanel(GameManager gm)
    {
        var hero = gm.Hero;
        Fill(new Rect(0, 0, W, RefH), new Color(0f, 0f, 0f, 0.6f));
        var r = new Rect(W / 2 - 570, 130, 1140, 760);
        Fill(r, Panel);
        Text(new Rect(r.x, r.y + 20, r.width, 70), $"QAHRAMON — DARAJA {hero.Level}", sBig, Gold);
        Text(new Rect(r.x, r.y + 95, r.width, 30),
            $"Tajriba: {hero.XP}/{hero.XPToNext}     Mahorat ochkolari: {hero.SkillPoints}     Passiv: +{(hero.DamageMult - 1f) * 100f:0}% zarar", sCenter, Color.white);

        for (int i = 0; i < 3; i++)
        {
            var c = new Rect(r.x + 30 + i * 365, r.y + 150, 345, 500);
            Fill(c, new Color(1f, 1f, 1f, 0.06f));
            int lvl = hero.AbilityLevel[i];
            Text(new Rect(c.x, c.y + 14, c.width, 40), $"[{hero.KeyFor(i)}] {Hero.Names[i]}", sCenterBold, Color.white);
            int max = Hero.MaxLevels[i];
            for (int l = 0; l < max; l++)
                Fill(new Rect(c.x + c.width / 2 - max * 22 + l * 44 + 4, c.y + 66, 36, 10), l < lvl ? Gold : new Color(1f, 1f, 1f, 0.2f));
            GUI.Label(new Rect(c.x + 20, c.y + 92, c.width - 40, 290), hero.Describe(i), sWrap);
            bool can = hero.CanLevel(i, out string reason);
            GUI.enabled = can;
            if (GUI.Button(new Rect(c.x + 30, c.y + 395, c.width - 60, 58), lvl == 0 ? "O'RGANISH" : "KUCHAYTIRISH", sButton)) hero.LevelUpAbility(i);
            GUI.enabled = true;
            if (!can && reason != null) Text(new Rect(c.x, c.y + 460, c.width, 28), reason, sCenterSmall, Dim);
        }
        if (GUI.Button(new Rect(W / 2 - 160, r.yMax - 88, 320, 60), $"YOPISH [{Controls.HeroPanel}]", sButton)) gm.ToggleHeroPanel();
    }

    void DrawMainMenu(GameManager gm)
    {
        Fill(new Rect(0, 0, W, RefH), new Color(0f, 0f, 0f, 0.5f));
        if (showControls)
        {
            DrawControls();
            return;
        }
        var net = NetGame.I;
        if (net != null && net.InLobby)
        {
            DrawLobby(net);
            return;
        }
        if (page == MenuPage.Settings) { DrawOptions(); return; }
        if (page == MenuPage.Missions || page == MenuPage.Armory) { DrawOperations(gm); return; }
        if (page == MenuPage.Arena)
        {
            float arenaX = W / 2 - 220;
            Text(new Rect(0, 120, W, 100), "OFFLINE 5v5", sTitle, Color.white);
            Text(new Rect(0, 235, W, 50), "Siz + 4 ittifoqchi   /   5 raqib", sCenter, Color.white);
            if (GUI.Button(new Rect(arenaX, 325, 440, 65), OfflineMatch.RuleNames[(int)OfflineMatch.Rule], sButton))
                OfflineMatch.Rule = (ArenaRule)(((int)OfflineMatch.Rule + 1) % OfflineMatch.RuleNames.Length);
            if (GUI.Button(new Rect(arenaX, 408, 440, 65), "Botlar: " + BombRound.SkillNames[BombRound.Skill], sButton))
                BombRound.CycleSkill();
            if (GUI.Button(new Rect(arenaX, 500, 440, 65), "BOSHLASH", sButton)) OfflineMatch.Begin(gm);
            if (GUI.Button(new Rect(arenaX, 665, 440, 65), "Xarita: "+ArenaMap.Names[ArenaMap.Selection],sButton)) ArenaMap.Cycle();
            if (GUI.Button(new Rect(arenaX, 585, 440, 65), "ORQAGA", sButton)) page = MenuPage.Main;
            return;
        }
        if (page == MenuPage.Join)
        {
            DrawJoin(net);
            return;
        }

        Text(new Rect(0, 48, W, 100), "ZOMBI QAL'ASI 2", sTitle, Color.white);
        float x=W/2-455, y=180;
        GUIStyle field=new GUIStyle(GUI.skin.textField){fontSize=24};
        Text(new Rect(x,y,140,44),"Ismingiz",sLabel,Color.white);
        string name=GUI.TextField(new Rect(x+150,y,290,44),NetGame.LocalName,16,field);
        if(name!=NetGame.LocalName && name.Trim().Length>0) NetGame.LocalName=name;
        y+=66;
        if(MenuButton(x,y,"OFFLINE 5v5")) page=MenuPage.Arena;
        if(MenuButton(x+465,y,"5v5 HOST (LAN)")) net.Host(SessionKind.Versus);
        if(MenuButton(x,y+75,"KAMPANIYA")) page=MenuPage.Missions;
        if(MenuButton(x+465,y+75,"SPECIAL OPS HOST")) net.Host(SessionKind.Relay);
        if(MenuButton(x,y+150,"ZOMBIES SOLO")) gm.StartGame();
        if(MenuButton(x+465,y+150,"ZOMBIES HOST")) net.Host(SessionKind.Zombies);
        if(MenuButton(x,y+225,"QUROL USTAXONASI")) page=MenuPage.Armory;
        if(MenuButton(x+465,y+225,"LAN / IP ORQALI KIRISH")) {page=MenuPage.Join;net.StartSearch();}
        if(MenuButton(x,y+300,"SOZLAMALAR")) page=MenuPage.Settings;
        if(MenuButton(x+465,y+300,"BOSHQARUV")) showControls=true;
        if(MenuButton(W/2-220,y+385,"CHIQISH")) gm.Quit();
        Text(new Rect(0,y+460,W,40),NetGame.Status??"",sCenter,Gold);
    }

    void DrawJoin(NetGame net)
    {
        var r = new Rect(W / 2 - 480, 110, 960, 820);
        Fill(r, Panel);
        Text(new Rect(r.x, r.y + 16, r.width, 60), "LAN O'YINGA QO'SHILISH", sBig, Gold);
        Text(new Rect(r.x, r.y + 82, r.width, 30), "Bir xil Wi-Fi tarmog'idagi o'yinlar avtomatik topiladi", sCenterSmall, Dim);

        var games = net != null ? net.FoundGames() : new List<NetGame.LanGame>();
        float y = r.y + 130;
        // CS 1.6 uslubidagi server jadvali: server | xarita | rejim | o'yinchilar | ping
        var head = Style(20, TextAnchor.MiddleLeft, true);
        float cx = r.x + 60;
        Text(new Rect(cx + 14, y, 300, 28), "SERVER", head, Dim);
        Text(new Rect(cx + 320, y, 230, 28), "XARITA", head, Dim);
        Text(new Rect(cx + 555, y, 160, 28), "REJIM", head, Dim);
        Text(new Rect(cx + 700, y, 90, 28), "O'YINCHI", head, Dim);
        Text(new Rect(cx + 790, y, 60, 28), "PING", head, Dim);
        y += 34;
        if (games.Count == 0) Text(new Rect(r.x, y + 20, r.width, 34), "Qidirilmoqda... (xost \"O'yin yaratish\" ni bosgan bo'lishi kerak)", sCenter, Dim);
        var cell = Style(21, TextAnchor.MiddleLeft, false);
        foreach (var g in games)
        {
            bool full = g.count >= g.capacity;
            GUI.enabled = !g.started && !full;
            var row = new Rect(cx, y, r.width - 120, 56);
            if (GUI.Button(row, "", sButton)) net.Join(g.ip);
            GUI.enabled = true;
            Color tc = g.started || full ? Dim : Color.white;
            Text(new Rect(cx + 14, y, 300, 56), g.name + (g.started ? "  [boshlangan]" : ""), cell, tc);
            Text(new Rect(cx + 320, y, 230, 56), g.map, cell, Gold);
            Text(new Rect(cx + 555, y, 160, 56), g.mode, cell, tc);
            Text(new Rect(cx + 700, y, 90, 56), $"{g.count}/{g.capacity}", cell, full ? new Color(1f, 0.5f, 0.4f) : tc);
            Color pc = g.ping < 40 ? new Color(0.4f, 1f, 0.5f) : g.ping < 100 ? Gold : new Color(1f, 0.5f, 0.4f);
            Text(new Rect(cx + 790, y, 60, 56), g.ping.ToString(), cell, pc);
            y += 64;
            if (y > r.y + 520) break;
        }

        float my = r.y + 580;
        Text(new Rect(r.x + 60, my, 420, 44), "Yoki xost IP manzili:", sLabel, Color.white);
        var tf = new GUIStyle(GUI.skin.textField) { fontSize = 26, alignment = TextAnchor.MiddleLeft };
        ipInput = GUI.TextField(new Rect(r.x + 330, my, 330, 44), ipInput, 32, tf);
        if (GUI.Button(new Rect(r.x + 680, my - 4, 220, 52), "ULANISH", sButton) && ipInput.Trim().Length > 0) net.Join(ipInput);
        if (!string.IsNullOrEmpty(NetGame.Status)) Text(new Rect(r.x, my + 60, r.width, 34), NetGame.Status, sCenter, new Color(1f, 0.5f, 0.4f));
        if (GUI.Button(new Rect(W / 2 - 150, r.yMax - 80, 300, 60), "ORQAGA", sButton))
        {
            page = MenuPage.Main;
            net?.StopSearch();
        }
    }

    void DrawLobby(NetGame net)
    {
        var r = new Rect(W / 2 - 480, 110, 960, 820);
        Fill(r, Panel);
        Text(new Rect(r.x, r.y + 16, r.width, 60), net.SessionTitle, sBig, Gold);
        if (Net.IsHost)
        {
            string ips = string.Join(",  ", NetIO.LocalIPv4());
            Text(new Rect(r.x, r.y + 84, r.width, 30), $"Sizning IP manzilingiz: {ips}", sCenter, new Color(0.5f, 1f, 0.6f));
            Text(new Rect(r.x, r.y + 116, r.width, 28), "Do'stlaringiz bir xil Wi-Fi'da \"Qo'shilish\" ni bossin", sCenterSmall, Dim);
        }
        float y = r.y + 170;
        for (int i = 0; i < net.Capacity; i++)
        {
            var slot = new Rect(r.x + 35 + (i % 2) * 450, y, 435, 55);
            Fill(slot, new Color(1f, 1f, 1f, 0.06f));
            if (i < net.Players.Count)
            {
                var p = net.Players[i];
                string tag = p.id == 0 ? "  (xost)" : "";
                string you = p.id == Net.LocalId ? "  — siz" : "";
                Text(slot, $"{i + 1}.  {p.name}{tag}{you}", Style(30, TextAnchor.MiddleCenter, true), Color.white);
            }
            else Text(slot, "bo'sh joy", sCenter, Dim);
            if(i%2==1) y += 64;
        }
        if (Net.IsHost)
        {
            if(net.Kind==SessionKind.Versus)
            {
                if(GUI.Button(new Rect(r.x+50,r.y+496,420,40),ArenaMap.Names[ArenaMap.Selection],sButton))ArenaMap.Cycle();
                if(GUI.Button(new Rect(r.x+480,r.y+496,420,40),OfflineMatch.RuleNames[(int)net.LanRule],sButton))net.CycleRule();
            }
            GUI.enabled=net.Kind==SessionKind.Zombies || net.Players.Count>=2;
            if (GUI.Button(new Rect(W / 2 - 220, r.y + 540, 440, 72), "BOSHLASH", sButton)) net.HostStartGame();
            GUI.enabled=true;
        }
        else Text(new Rect(r.x, r.y + 555, r.width, 40), "Xost o'yinni boshlashini kuting...", sCenter, Gold);
        if (GUI.Button(new Rect(W / 2 - 150, r.yMax - 80, 300, 60), "CHIQISH", sButton)) net.Leave();
    }

    // O'yin ichida: jamoadoshlar paneli va boshlari ustida ismlar
    void DrawTeam(GameManager gm)
    {
        var net = NetGame.I;
        if (net == null) return;
        float y = 44;
        foreach (var p in net.Players)
        {
            if (p.id == Net.LocalId) continue;
            bool dead = p.Dead;
            Text(new Rect(W - 324, y, 300, 26), p.name + (dead ? "  (yiqilgan)" : ""), Style(20, TextAnchor.MiddleRight, true), dead ? new Color(1f, 0.3f, 0.3f) : Color.white);
            Bar(new Rect(W - 224, y + 26, 200, 6), p.hp / 100f, dead ? Color.gray : new Color(0.3f, 0.9f, 0.4f), new Color(0f, 0f, 0f, 0.6f));
            y += 40;

            if (p.avatar == null || cam == null) continue;
            Vector3 sp = cam.WorldToScreenPoint(p.avatar.transform.position + Vector3.up * 2.2f);
            if (sp.z <= 0f || sp.z > 80f) continue;
            float x = sp.x / scale, yy = (Screen.height - sp.y) / scale;
            Text(new Rect(x - 150, yy - 16, 300, 32), p.name, Style(20, TextAnchor.MiddleCenter, true), dead ? new Color(1f, 0.3f, 0.3f) : p.avatar.TeamColor * 1.3f);
        }
    }
    void DrawControls()
    {
        var r = new Rect(W / 2 - 540, 50, 1080, 980);
        Fill(r, Panel);
        Text(new Rect(r.x, r.y + 14, r.width, 60), "BOSHQARUV", sBig, Gold);
        Text(new Rect(r.x, r.y + 76, r.width, 28), "O'zgartirish uchun tugmani bosing, keyin yangi tugmani bosing (Esc — bekor qilish)", sCenterSmall, Dim);

        var binds = Controls.Bindable;
        int perCol = (binds.Length + 1) / 2;
        for (int i = 0; i < binds.Length; i++)
        {
            float x = r.x + 50 + (i / perCol) * 510;
            float y = r.y + 120 + (i % perCol) * 58;
            Text(new Rect(x, y, 280, 46), binds[i].label, sLabel, Color.white);
            string keyName = rebindIndex == i ? "..." : binds[i].get().ToString();
            if (GUI.Button(new Rect(x + 285, y + 2, 190, 44), keyName, sButton)) rebindIndex = i;
        }

        float iy = r.y + 120 + perCol * 58 + 10;
        Text(new Rect(r.x + 50, iy, r.width - 100, 30), "Sichqoncha: qarash  •  LMB: otish  •  RMB: nishonga olish  •  G'ildirak / 1 / 3: qurol almashtirish  •  Esc: pauza", sCenterSmall, Dim);
        if (GUI.Button(new Rect(W / 2 - 330, r.yMax - 80, 300, 60), "STANDARTGA QAYTARISH", sButton)) { Controls.ResetDefaults(); rebindIndex = -1; }
        if (GUI.Button(new Rect(W / 2 + 30, r.yMax - 80, 300, 60), "ORQAGA", sButton)) { showControls = false; rebindIndex = -1; }
    }

    // Tugmani qayta belgilash: keyingi bosilgan tugmani olamiz
    int rebindIndex = -1;
    public static bool IsRebinding => I != null && I.rebindIndex >= 0;

    void Update()
    {
        if (rebindIndex < 0) return;
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb == null) return;
        foreach (var k in kb.allKeys)
        {
            if (k == null || !k.wasPressedThisFrame) continue;
            if (k.keyCode != UnityEngine.InputSystem.Key.Escape) Controls.Rebind(rebindIndex, k.keyCode);
            rebindIndex = -1;
            break;
        }
    }

    void DrawArena(GameManager gm, OfflineMatch match)
    {
        var dmatch = DeathMatch.Current;
        if (dmatch != null)
        {
            if (gm.State == GameState.Paused && !match.Finished) { BombRound.ShopOpen = false; DrawPause(gm); return; }
            DrawDeathMatch(gm, match, dmatch);
            return;
        }
        string score = $"KO'K   {match.Score[0]}    —    {match.Score[1]}   QIZIL";
        if (match.Finished)
        {
            Fill(new Rect(0, 0, W, RefH), Panel);
            string result = match.Score[0] == match.Score[1] ? "DURANG" : match.Score[0] > match.Score[1] ? "G'ALABA" : "MAG'LUBIYAT";
            Text(new Rect(0, 180, W, 110), result, sTitle, Color.white);
            Text(new Rect(0, 310, W, 65), score, sCenterBold, Color.white);
            if (GUI.Button(new Rect(W/2-220, 460, 440, 64), "YANA O'YNASH", sButton)) gm.Restart(false);
            if (GUI.Button(new Rect(W/2-220, 545, 440, 64), "BOSH MENYU", sButton)) gm.Restart(true);
            return;
        }
        if (gm.State == GameState.Paused) { BombRound.ShopOpen = false; DrawPause(gm); return; }
        var bomb = BombMatch.Current;
        if (bomb != null) { DrawBomb(gm, bomb.R, bomb.PlayerArmor, bomb.Buy); return; }
        int seconds = Mathf.CeilToInt(match.Remaining);
        Text(new Rect(0, 14, W, 52), score, sCenterBold, Color.white);
        Text(new Rect(0, 64, W, 40), $"{OfflineMatch.RuleNames[(int)OfflineMatch.Rule]}   {seconds/60}:{seconds%60:00}", sCenter, Color.white);
        if (OfflineMatch.Rule == ArenaRule.Hardpoint)
        {
            var point = cam.WorldToScreenPoint(match.Objective + Vector3.up * 2);
            if (point.z > 0) Text(new Rect(point.x/scale-90, (Screen.height-point.y)/scale, 180, 40), "STANSIYA", sCenterBold, Gold);
        }
        if (gm.LocalDead)
        {
            Text(new Rect(0, RefH * 0.14f, W, 90), "DEAD", sBig, new Color(1f, 0.25f, 0.2f));
            Text(new Rect(0, RefH * 0.14f + 88, W, 44), OfflineMatch.RoundBased ? "Keyingi raundni kuting" : $"Qaytish: {Mathf.CeilToInt(match.RespawnTime)}", sCenterBold, Color.white);
            string specHint = gm.Motor.SpectateFree
                ? "ERKIN KUZATUV — ESDF: uchish  •  Space/Ctrl: tepaga/pastga  •  LMB: o'yinchini kuzatish"
                : $"KUZATILMOQDA: {gm.Motor.SpectateName}   •   LMB: keyingi  •  RMB: erkin parvoz";
            Text(new Rect(0, RefH - 190, W, 44), specHint, sCenterBold, Gold);
        }
        else Text(new Rect(W/2-25, RefH/2-25, 50, 50), Time.unscaledTime-hitmarkerTime < 0.15f ? "×" : "+", sCenter, Color.white);
        if(Operation.Current==null && OfflineMatch.Rule!=ArenaRule.FreeForAll && OfflineMatch.Rule!=ArenaRule.GunGame)
            Text(new Rect(25,RefH-145,400,50),FieldSentry.Status,sSmall,Gold);
        var gun = gm.Weapons.Current;
        if (gun != null) Text(new Rect(W-530, RefH-95, 500, 65), $"{gun.DisplayName}   {gun.mag} / {gun.reserve}", sRight, Color.white);
        Text(new Rect(30, RefH-95, 300, 65), $"HP   {gm.Health.HP:0}", sLabel, Color.white);
    }

    void DrawPause(GameManager gm)
    {
        Fill(new Rect(0, 0, W, RefH), new Color(0f, 0f, 0f, 0.6f));
        if(page==MenuPage.Settings){DrawOptions();return;}
        if (showControls)
        {
            DrawControls();
            return;
        }
        if(MenuButton(W/2-220,790,"SOZLAMALAR")) page=MenuPage.Settings;
        Text(new Rect(0, 120, W, 100), "PAUZA", sTitle, Color.white);
        float bx = W / 2 - 220, by = 250;
        if (GUI.Button(new Rect(bx, by, 440, 62), "DAVOM ETISH", sButton)) gm.Resume();
        if (GUI.Button(new Rect(bx, by + 76, 440, 62), "BOSHQARUV", sButton)) showControls = true;
        bool full = Screen.fullScreenMode != FullScreenMode.Windowed;
        if (GUI.Button(new Rect(bx, by + 152, 440, 62), full ? "OYNA REJIMI [F11]" : "TO'LIQ EKRAN [F11]", sButton)) GameManager.ToggleFullscreen();

        Text(new Rect(bx, by + 228, 440, 30), $"Sichqoncha sezgirligi: {Controls.MouseSensitivity:0.00}", sCenter, Color.white);
        float v = GUI.HorizontalSlider(new Rect(bx + 20, by + 266, 400, 30), Controls.MouseSensitivity, 0.02f, 0.4f);
        if (!Mathf.Approximately(v, Controls.MouseSensitivity)) Controls.MouseSensitivity = v;
        Text(new Rect(bx, by + 294, 440, 30), $"Ovoz balandligi: {AudioListener.volume * 100f:0}%", sCenter, Color.white);
        float vol = GUI.HorizontalSlider(new Rect(bx + 20, by + 332, 400, 30), AudioListener.volume, 0f, 1f);
        if (!Mathf.Approximately(vol, AudioListener.volume))
        {
            AudioListener.volume = vol;
            PlayerPrefs.SetFloat("MasterVolume", vol);
        }

        if (GUI.Button(new Rect(bx, by + 372, 440, 62), "QAYTA BOSHLASH", sButton)) gm.Restart(false);
        if (GUI.Button(new Rect(bx, by + 448, 440, 62), "BOSH MENYU", sButton)) gm.Restart(true);
    }

    // Chekkadagi "reklama ko'rib o'qlarni to'ldirish" tugmasi — har raundda bir marta.
    // Telefonda barmoq bilan bosiladi; kompyuterda kursor qulflangani uchun [H] tugmasi ham ishlaydi.
    void DrawAdButton(GameManager gm)
    {
        var ads = AdManager.Instance;
        if (ads == null || !gm.CanAdRefill || !ads.IsRewardedReady()) return;

        const float bw = 230f, bh = 56f;
        var r = new Rect(24f, 100f, bw, bh);   // holat matnlari ostida, chap yuqorida
        GUI.backgroundColor = new Color(1f, 0.82f, 0.25f, 0.95f);
        bool pressed = GUI.Button(r, "REKLAMA +O'Q", Style(24, TextAnchor.MiddleCenter, true));
        GUI.backgroundColor = Color.white;

        if (pressed || Controls.Pressed(UnityEngine.InputSystem.Key.H))
            ads.ShowRewarded(() => AdReward.Refill());
    }

    void DrawGameOver(GameManager gm)
    {
        Fill(new Rect(0, 0, W, RefH), new Color(0.25f, 0f, 0f, 0.75f));
        // Telefonda kanvas past (RefH ~760), shuning uchun hamma narsa yuqoriroq va ixchamroq
        float k = TouchInput.Active ? 0.55f : 1f;
        Text(new Rect(0, 150 * k, W, 140), "O'YIN TUGADI", sTitle, new Color(0.9f, 0.1f, 0.1f));
        Text(new Rect(0, 290 * k, W, 40), gm.GameOverReason, sCenter, Color.white);
        var eco = Economy.I;
        Text(new Rect(0, 330 * k, W, 60), $"Siz {RoundManager.I.Round}-raundgacha omon qoldingiz", Style(40, TextAnchor.MiddleCenter, true), Gold);
        Text(new Rect(0, 395 * k, W, 34), $"O'ldirilgan zombilar: {eco.Kills}     Boshga otish: {eco.Headshots}     Jami ishlangan: ${eco.TotalEarned:N0}", sCenter, Color.white);
        float bx = W / 2 - 220;
        float by = TouchInput.Active ? 300f : 540f;
        float bh = TouchInput.Active ? 64f : 70f;
        float gap = bh + 14f;

        // DAVOM ETISH: reklama ko'rib tirilish (o'yinda bir marta). Reklama tayyor bo'lmasa ham ishlaydi.
        if (gm.CanAdRevive && AdManager.Instance != null)
        {
            GUI.backgroundColor = new Color(1f, 0.82f, 0.25f);
            if (GUI.Button(new Rect(bx, by, 440, bh), "DAVOM ETISH  (reklama)", sButton))
            {
                var ads = AdManager.Instance;
                if (ads.IsRewardedReady()) ads.ShowRewarded(() => AdReward.Revive());
                else ads.ShowInterstitial(() => AdReward.Revive());   // mukofotli yo'q bo'lsa oddiy reklama; u ham yo'q bo'lsa darrov davom
            }
            GUI.backgroundColor = Color.white;
            by += gap;
        }

        if (GUI.Button(new Rect(bx, by, 440, bh), "QAYTA BOSHLASH", sButton)) gm.Restart(false);
        if (GUI.Button(new Rect(bx, by + gap, 440, bh), "BOSH MENYU", sButton)) gm.Restart(true);
    }
}
