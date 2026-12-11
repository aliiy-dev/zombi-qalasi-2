using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Telefon uchun CS/PUBG uslubidagi ekran boshqaruvi + QO'LDA SOZLASH rejimi.
//  - chap yarmi: floating yurish joystigi (oxirigacha itarsa yugurish)
//  - o'ng yarmi: surib qarash (kamera) + OT / MO'LJAL / O'Q / SAKRA / PICHOQ klasteri
//  - "SOZLASH" tugmasi: har bir tugmani surib ko'chirish va kattalashtirish/kichraytirish, saqlanadi.
// MUHIM: Update boshqa skriptlardan OLDIN (kamera burilishi o'rnatilishi uchun).
[DefaultExecutionOrder(-200)]
public class TouchControls : MonoBehaviour
{
    static Texture2D circleTex, ringTex;

    float S, w, h;

    class Ctl
    {
        public string id, label;
        public Vector2 baseCenter;   // standart markaz (piksel)
        public float baseRadius;     // standart radius (piksel)
        public Key key;
        public bool isFire, isAim, isStick;
        public Vector2 off;          // saqlangan siljish (normallashgan, ekranga nisbatan)
        public float scale = 1f;     // saqlangan o'lcham ko'paytmasi
        public Vector2 Center => baseCenter + new Vector2(off.x * 1920f * (Screen.height / 1080f), off.y * Screen.height);
        public float Radius => baseRadius * scale;
    }
    readonly List<Ctl> ctls = new List<Ctl>();
    Ctl stick;

    // joystik holati
    int moveFinger = -1, lookFinger = -1;
    Vector2 moveOrigin, moveKnob, lookPrev;

    // sozlash rejimi
    bool editMode;
    Ctl selected;
    int dragFinger = -1;
    Vector2 dragGrab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        bool force = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-zbtouch") >= 0;
        if (Application.isMobilePlatform || force)
            new GameObject("TouchControls").AddComponent<TouchControls>();
    }

    void Awake()
    {
        TouchInput.Active = true;
        if (Touchscreen.current == null) InputSystem.AddDevice<Touchscreen>();
        // Faqat yotiq (landscape) — burilishda yuza o'lchami buzilmasin
        Screen.orientation = ScreenOrientation.LandscapeLeft;
        Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
        Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
        Layout();
        StartCoroutine(LogScreen());
    }

    // Diagnostika: "yarim ekran" muammosi qaytsa, logcat'dan sababini ko'rish uchun
    System.Collections.IEnumerator LogScreen()
    {
        yield return new WaitForSecondsRealtime(3f);
        var cam = Camera.main;
        Debug.Log($"[Screen] {Screen.width}x{Screen.height} safe={Screen.safeArea} dpi={Screen.dpi} " +
                  $"res={Screen.currentResolution} cam={(cam ? cam.pixelRect.ToString() : "yo'q")}");
    }

    void Layout()
    {
        w = Screen.width; h = Screen.height;
        // 1.45x — telefonda tugmalar barmoqqa qulay katta bo'lishi uchun
        S = Mathf.Clamp(h / 1080f, 0.55f, 2.2f) * 0.95f;

        ctls.Clear();
        // Kichik va ixcham: joystik kichik, OT o'rtacha, qolganlari kichik
        float br = 80f * S, mr = 52f * S, sr = 46f * S;
        float stickR = 105f * S;

        Ctl Add(string id, string label, Vector2 c, float r, Key key = default, bool fire = false, bool aim = false, bool isStick = false)
        {
            var ctl = new Ctl { id = id, label = label, baseCenter = c, baseRadius = r, key = key, isFire = fire, isAim = aim, isStick = isStick };
            // saqlangan sozlamalarni yuklaymiz
            ctl.off = new Vector2(PlayerPrefs.GetFloat("tc3_" + id + "_x", 0f), PlayerPrefs.GetFloat("tc3_" + id + "_y", 0f));
            ctl.scale = PlayerPrefs.GetFloat("tc3_" + id + "_s", 1f);
            ctls.Add(ctl);
            return ctl;
        }

        // Joystik (chap past)
        stick = Add("stick", "", new Vector2(40f * S + stickR, h - 40f * S - stickR), stickR, isStick: true);

        // O'ng pastki klaster
        Vector2 fire = new Vector2(w - br - 36f * S, h - br - 36f * S);
        Add("fire", "OT", fire, br, fire: true);
        Add("aim", "MO'LJAL", fire + new Vector2(-br - mr - 10f * S, 14f * S), mr, aim: true);
        Add("reload", "O'Q", fire + new Vector2(-mr - 4f * S, -br - mr - 6f * S), mr, Controls.Reload);
        Add("jump", "SAKRA", fire + new Vector2(br * 0.5f, -br - mr * 2f - 16f * S), mr, Controls.Jump);
        // Sotib olish / ishlatish (bochka, devor, quti yonida) — MO'LJAL tugmasining chap tomoni
        Add("interact", "OL", fire + new Vector2(-br - mr * 2f - sr - 22f * S, 14f * S), sr, Controls.Interact);

        // Qurol almashtirish (1, 2) — chap tomon o'rtasida, joystikdan tepada
        int slots = (GameManager.I != null && GameManager.I.Weapons != null) ? Mathf.Max(2, GameManager.I.Weapons.MaxSlots) : 2;
        Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3 };
        for (int i = 0; i < slots && i < 3; i++)
            Add("gun" + (i + 1), (i + 1).ToString(), new Vector2(36f * S + sr, h * 0.42f + i * (sr * 2.2f + 8f * S)), sr, digits[i]);
    }

    void Save()
    {
        foreach (var c in ctls)
        {
            PlayerPrefs.SetFloat("tc3_" + c.id + "_x", c.off.x);
            PlayerPrefs.SetFloat("tc3_" + c.id + "_y", c.off.y);
            PlayerPrefs.SetFloat("tc3_" + c.id + "_s", c.scale);
        }
        PlayerPrefs.Save();
    }

    void ResetDefaults()
    {
        foreach (var c in ctls) { c.off = Vector2.zero; c.scale = 1f; }
    }

    void Update()
    {
        if (!Mathf.Approximately(w, Screen.width) || !Mathf.Approximately(h, Screen.height)) Layout();
        var ts = Touchscreen.current;
        if (ts == null) return;

        if (editMode) { UpdateEdit(ts); return; }

        bool fire = false, aim = false, sprint = false, moveFound = false, lookFound = false;
        var down = new HashSet<Key>();
        Vector2 look = Vector2.zero;

        foreach (TouchControl t in ts.touches)
        {
            if (!t.press.isPressed) continue;
            Vector2 g = new Vector2(t.position.ReadValue().x, h - t.position.ReadValue().y);
            int id = t.touchId.ReadValue();

            Ctl hit = null;
            foreach (var c in ctls)
                if (!c.isStick && (g - c.Center).sqrMagnitude <= c.Radius * c.Radius) { hit = c; break; }

            if (hit != null)
            {
                if (hit.isFire) fire = true;
                else if (hit.isAim) aim = true;
                else down.Add(hit.key);
                continue;
            }

            if (g.x < w * 0.5f)   // chap yarmi: joystik
            {
                if (moveFinger == -1 || moveFinger == id)
                {
                    if (moveFinger == -1) { moveFinger = id; moveOrigin = g; }
                    Vector2 d = g - moveOrigin;
                    float dist = d.magnitude, rad = stick.Radius;
                    if (dist > rad) { moveOrigin = g - d / dist * rad; d = g - moveOrigin; }
                    moveKnob = g;
                    Vector2 mv = new Vector2(d.x, -d.y) / rad;
                    TouchInput.Move = mv;
                    if (mv.magnitude > 0.92f) sprint = true;
                    moveFound = true;
                }
            }
            else   // o'ng yarmi: qarash
            {
                if (lookFinger == -1 || lookFinger == id)
                {
                    if (lookFinger == -1) { lookFinger = id; lookPrev = g; }
                    look += new Vector2(g.x - lookPrev.x, -(g.y - lookPrev.y)) * 1.3f;
                    lookPrev = g;
                    lookFound = true;
                }
            }
        }

        if (!moveFound) { moveFinger = -1; TouchInput.Move = Vector2.zero; }
        if (!lookFound) lookFinger = -1;

        TouchInput.Fire = fire; TouchInput.Aim = aim; TouchInput.Look = look;
        TouchInput.SetHeld(Controls.Sprint, sprint);
        foreach (var c in ctls)
            if (!c.isStick && !c.isFire && !c.isAim) TouchInput.SetHeld(c.key, down.Contains(c.key));
    }

    void UpdateEdit(Touchscreen ts)
    {
        TouchInput.Move = Vector2.zero; TouchInput.Look = Vector2.zero;
        TouchInput.Fire = TouchInput.Aim = false;

        bool anyDown = false;
        foreach (TouchControl t in ts.touches)
        {
            if (!t.press.isPressed) continue;
            anyDown = true;
            Vector2 g = new Vector2(t.position.ReadValue().x, h - t.position.ReadValue().y);
            int id = t.touchId.ReadValue();
            if (dragFinger == -1)
            {
                // pastki paneldagi tugmalar ustini surmaymiz
                if (g.y > h - 90f * S) continue;
                foreach (var c in ctls)
                    if ((g - c.Center).sqrMagnitude <= c.Radius * c.Radius) { selected = c; dragFinger = id; dragGrab = g - c.Center; break; }
            }
            else if (dragFinger == id && selected != null)
            {
                Vector2 nc = g - dragGrab;
                selected.off = new Vector2((nc.x - selected.baseCenter.x) / (1920f * (h / 1080f)), (nc.y - selected.baseCenter.y) / h);
            }
        }
        if (!anyDown) dragFinger = -1;
    }

    void LateUpdate() { if (!editMode) TouchInput.EndFrame(); }

    // ---------------------------------------------------------------- chizish

    void OnGUI()
    {
        bool playing = GameManager.I != null && GameManager.I.State == GameState.Playing;
        if (!editMode && (!playing || (AdManager.Instance != null && AdManager.Instance.Showing))) return;
        if (circleTex == null) { circleTex = MakeCircle(96, false); ringTex = MakeCircle(96, true); }

        if (editMode) { DrawEdit(); return; }

        // Joystik
        if (moveFinger != -1)
        {
            Disc(moveOrigin, stick.Radius, new Color(1f, 1f, 1f, 0.10f), ringTex);
            Disc(moveKnob, stick.Radius * 0.4f, new Color(1f, 1f, 1f, 0.32f), circleTex);
        }
        else Disc(stick.Center, stick.Radius, new Color(1f, 1f, 1f, 0.07f), ringTex);

        foreach (var c in ctls)
        {
            if (c.isStick) continue;
            bool on = c.isFire ? TouchInput.Fire : c.isAim ? TouchInput.Aim : TouchInput.IsHeld(c.key);
            Color col = c.isFire ? new Color(0.9f, 0.18f, 0.15f, on ? 0.7f : 0.42f) : new Color(0.1f, 0.1f, 0.12f, on ? 0.75f : 0.5f);
            Disc(c.Center, c.Radius, col, circleTex);
            Disc(c.Center, c.Radius, new Color(1f, 1f, 1f, 0.25f), ringTex);
            Label(c);
        }

        // "SOZLASH" tugmasi (yuqori markaz-chap)
        GUI.backgroundColor = new Color(0f, 0f, 0f, 0.55f);
        if (GUI.Button(new Rect(w * 0.5f - 230f * S, 10f * S, 150f * S, 52f * S), "SOZLASH", BtnStyle(20)))
        {
            editMode = true; selected = null; Time.timeScale = 0f;
        }
        GUI.backgroundColor = Color.white;
    }

    void DrawEdit()
    {
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(0, 0, w, h), Texture2D.whiteTexture);
        GUI.color = Color.white;

        // joystik
        Disc(stick.Center, stick.Radius, new Color(1f, 1f, 1f, selected == stick ? 0.3f : 0.12f), ringTex);
        if (selected == stick) Disc(stick.Center, stick.Radius, new Color(1f, 0.82f, 0.25f, 0.4f), ringTex);
        LabelTxt(stick.Center, stick.Radius, "YURISH");

        foreach (var c in ctls)
        {
            if (c.isStick) continue;
            Color col = c.isFire ? new Color(0.9f, 0.18f, 0.15f, 0.55f) : new Color(0.15f, 0.15f, 0.18f, 0.7f);
            Disc(c.Center, c.Radius, col, circleTex);
            Disc(c.Center, c.Radius, new Color(1f, 1f, 1f, c == selected ? 0.9f : 0.3f), ringTex);
            if (c == selected) Disc(c.Center, c.Radius, new Color(1f, 0.82f, 0.25f, 0.35f), circleTex);
            Label(c);
        }

        var st = BtnStyle(Mathf.RoundToInt(26 * S));
        GUI.Label(new Rect(0, 24f * S, w, 40f * S), "Tugmani surib joylang. Pastdagi slayder bilan o'lchamini o'zgartiring.", st);

        // tanlangan tugma o'lcham slayderi
        if (selected != null)
        {
            GUI.Label(new Rect(w * 0.5f - 300f * S, h - 150f * S, 160f * S, 40f * S), "O'lcham:", st);
            float ns = GUI.HorizontalSlider(new Rect(w * 0.5f - 130f * S, h - 138f * S, 280f * S, 40f * S), selected.scale, 0.55f, 2.0f);
            selected.scale = ns;
        }

        float by = h - 80f * S, bw = 190f * S, bh = 64f * S;
        GUI.backgroundColor = new Color(0.2f, 0.6f, 0.2f, 0.9f);
        if (GUI.Button(new Rect(w * 0.5f - bw * 1.6f, by, bw, bh), "SAQLASH", st)) { Save(); editMode = false; Time.timeScale = 1f; }
        GUI.backgroundColor = new Color(0.5f, 0.3f, 0.1f, 0.9f);
        if (GUI.Button(new Rect(w * 0.5f - bw * 0.5f, by, bw, bh), "STANDART", st)) ResetDefaults();
        GUI.backgroundColor = new Color(0.4f, 0.4f, 0.4f, 0.9f);
        if (GUI.Button(new Rect(w * 0.5f + bw * 0.6f, by, bw, bh), "BEKOR", st)) { Layout(); editMode = false; Time.timeScale = 1f; }
        GUI.backgroundColor = Color.white;
    }

    GUIStyle _btn;
    GUIStyle BtnStyle(int size)
    {
        _btn = _btn ?? new GUIStyle(GUI.skin.button);
        _btn.fontSize = size; _btn.fontStyle = FontStyle.Bold; _btn.normal.textColor = Color.white;
        _btn.alignment = TextAnchor.MiddleCenter; _btn.wordWrap = true;
        return _btn;
    }

    void Label(Ctl c) => LabelTxt(c.Center, c.Radius, c.label);
    void LabelTxt(Vector2 center, float radius, string text)
    {
        var st = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.RoundToInt(19f * S), fontStyle = FontStyle.Bold, wordWrap = true };
        st.normal.textColor = Color.white;
        GUI.Label(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), text, st);
    }

    static void Disc(Vector2 center, float radius, Color color, Texture2D tex)
    {
        var prev = GUI.color; GUI.color = color;
        GUI.DrawTexture(new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f), tex);
        GUI.color = prev;
    }

    static Texture2D MakeCircle(int size, bool ring)
    {
        var tex = new Texture2D(size, size, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave };
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = ring ? Mathf.Clamp01(2f - Mathf.Abs(d - (r - 3f))) * (d <= r ? 1f : 0f) : Mathf.Clamp01((r - d) / 1.5f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return tex;
    }
}

