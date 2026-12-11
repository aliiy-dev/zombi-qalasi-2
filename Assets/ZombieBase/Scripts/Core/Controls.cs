using UnityEngine;
using UnityEngine.InputSystem;

// Barcha boshqaruv tugmalari shu yerda. Standart: ESDF (E=oldinga, S=chapga, D=orqaga, F=o'ngga). O'yinchi Pauza > Boshqaruv menyusida o'zgartira oladi (PlayerPrefs da saqlanadi).
public static class Controls
{
    public static Key Forward = Key.E;
    public static Key Left = Key.S;
    public static Key Back = Key.D;
    public static Key Right = Key.F;

    public static Key Jump = Key.Space;
    public static Key Sprint = Key.LeftShift;
    public static Key Reload = Key.R;
    public static Key Interact = Key.G;
    public static Key Melee = Key.V;

    public static Key Grenade = Key.Q;      // 1-mahorat
    public static Key Shockwave = Key.C;    // 2-mahorat
    public static Key Ultimate = Key.X;     // Ulti

    public static Key BuildMode = Key.B;
    public static Key Rotate = Key.T;
    public static Key Sell = Key.Z;
    public static Key HeroPanel = Key.Tab;
    public static Key Pause = Key.Escape;
    public static Key StartRound = Key.Enter;
    public static Key Fullscreen = Key.F11;

    // O'zgartirsa bo'ladigan tugmalar: nomi (ekranda), olish va o'rnatish
    public static readonly (string label, System.Func<Key> get, System.Action<Key> set)[] Bindable =
    {
        ("Oldinga", () => Forward, k => Forward = k),
        ("Chapga", () => Left, k => Left = k),
        ("Orqaga", () => Back, k => Back = k),
        ("O'ngga", () => Right, k => Right = k),
        ("Sakrash", () => Jump, k => Jump = k),
        ("Yugurish", () => Sprint, k => Sprint = k),
        ("Qayta o'qlash", () => Reload, k => Reload = k),
        ("Sotib olish / ishlatish", () => Interact, k => Interact = k),
        ("Pichoq", () => Melee, k => Melee = k),
        ("Granata", () => Grenade, k => Grenade = k),
        ("Zarba to'lqini", () => Shockwave, k => Shockwave = k),
        ("Havo hujumi (ulti)", () => Ultimate, k => Ultimate = k),
        ("Qurilish rejimi", () => BuildMode, k => BuildMode = k),
        ("Binoni burish", () => Rotate, k => Rotate = k),
        ("Binoni sotish", () => Sell, k => Sell = k),
        ("Qahramon mahoratlari", () => HeroPanel, k => HeroPanel = k),
        ("Raundni boshlash", () => StartRound, k => StartRound = k),
    };

    static Controls() => Load();

    public static void Load()
    {
        foreach (var b in Bindable)
        {
            int saved = PlayerPrefs.GetInt("bind_" + b.label, -1);
            if (saved > 0 && System.Enum.IsDefined(typeof(Key), saved)) b.set((Key)saved);
        }
    }

    public static void Rebind(int index, Key key)
    {
        Bindable[index].set(key);
        PlayerPrefs.SetInt("bind_" + Bindable[index].label, (int)key);
    }

    public static void ResetDefaults()
    {
        foreach (var b in Bindable) PlayerPrefs.DeleteKey("bind_" + b.label);
        Forward = Key.E; Left = Key.S; Back = Key.D; Right = Key.F;
        Jump = Key.Space; Sprint = Key.LeftShift; Reload = Key.R; Interact = Key.G; Melee = Key.V;
        Grenade = Key.Q; Shockwave = Key.C; Ultimate = Key.X;
        BuildMode = Key.B; Rotate = Key.T; Sell = Key.Z; HeroPanel = Key.Tab; StartRound = Key.Enter;
    }

    public static float MouseSensitivity
    {
        get => PlayerPrefs.GetFloat("MouseSensitivity", 0.1f);
        set => PlayerPrefs.SetFloat("MouseSensitivity", value);
    }

    public static bool Held(Key key)
    {
        var kb = Keyboard.current;
        return (key==Sprint && Gamepad.current!=null && Gamepad.current.leftStickButton.isPressed) || (kb != null && kb[key].isPressed) || TouchInput.IsHeld(key);
    }

    public static bool Pressed(Key key)
    {
        var kb = Keyboard.current;
        var pad=Gamepad.current;
        if(pad!=null && ((key==Jump && pad.buttonSouth.wasPressedThisFrame) || (key==Reload && pad.buttonWest.wasPressedThisFrame) || (key==Interact && pad.buttonNorth.wasPressedThisFrame) || (key==Pause && pad.startButton.wasPressedThisFrame)))return true;
        return (kb != null && kb[key].wasPressedThisFrame) || TouchInput.WasPressed(key);
    }

    public static Vector2 Move
    {
        get
        {
            Vector2 m = Vector2.zero;
            if (Held(Forward) || Held(Key.UpArrow)) m.y += 1f;
            if (Held(Back) || Held(Key.DownArrow)) m.y -= 1f;
            if (Held(Right) || Held(Key.RightArrow)) m.x += 1f;
            if (Held(Left) || Held(Key.LeftArrow)) m.x -= 1f;
            if (TouchInput.Active) m += TouchInput.Move;      // ekrandagi joystick
            if(Gamepad.current!=null)m+=Gamepad.current.leftStick.ReadValue();
            return Vector2.ClampMagnitude(m, 1f);
        }
    }

    public static Vector2 Look
    {
        get
        {
            if (TouchInput.Active && TouchInput.Look != Vector2.zero) return TouchInput.Look;
            Vector2 delta=Mouse.current!=null?Mouse.current.delta.ReadValue():Vector2.zero;
            if(Gamepad.current!=null) delta+=Gamepad.current.rightStick.ReadValue()*Time.unscaledDeltaTime*1000;
            return delta;
        }
    }
    public static float Scroll => Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
    public static bool FireHeld => (Gamepad.current!=null && Gamepad.current.rightTrigger.isPressed) || (Mouse.current != null && Mouse.current.leftButton.isPressed) || (TouchInput.Active && TouchInput.Fire);
    public static bool FirePressed => (Gamepad.current!=null && Gamepad.current.rightTrigger.wasPressedThisFrame) || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) || (TouchInput.Active && TouchInput.Fire);
    public static bool AimHeld => (Gamepad.current!=null && Gamepad.current.leftTrigger.isPressed) || (Mouse.current != null && Mouse.current.rightButton.isPressed) || (TouchInput.Active && TouchInput.Aim);
    public static bool AimPressed => (Gamepad.current!=null && Gamepad.current.leftTrigger.wasPressedThisFrame) || (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) || (TouchInput.Active && TouchInput.Aim);

    public static int WeaponSlotPressed()
    {
        if (Pressed(Key.Digit1)) return 0;
        if (Pressed(Key.Digit2)) return 1;
        if (Pressed(Key.Digit3)) return 2;
        return -1;
    }
}
