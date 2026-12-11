using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Telefon uchun ekran boshqaruvi holati. TouchControls (UI) shu yerni to'ldiradi,
// Controls esa klaviatura bilan birga shu qiymatlarni o'qiydi.
public static class TouchInput
{
    public static bool Active;              // ekran boshqaruvi yoqilganmi (telefon)
    public static Vector2 Move;             // chap joystick (-1..1)
    public static Vector2 Look;             // o'ng tomonni surish (piksel/kadr)
    public static bool Fire, Aim;

    static readonly HashSet<Key> held = new HashSet<Key>();
    static readonly HashSet<Key> pressed = new HashSet<Key>();

    public static void SetHeld(Key k, bool on)
    {
        if (on) { if (held.Add(k)) pressed.Add(k); }
        else held.Remove(k);
    }

    public static void Tap(Key k) => pressed.Add(k);

    public static bool IsHeld(Key k) => Active && held.Contains(k);
    public static bool WasPressed(Key k) => Active && pressed.Contains(k);

    // Har kadr oxirida chaqiriladi — "shu kadrda bosildi" ro'yxatini tozalaydi
    public static void EndFrame()
    {
        pressed.Clear();
        Look = Vector2.zero;
    }

    public static void Clear()
    {
        held.Clear();
        pressed.Clear();
        Move = Vector2.zero;
        Look = Vector2.zero;
        Fire = Aim = false;
    }
}
