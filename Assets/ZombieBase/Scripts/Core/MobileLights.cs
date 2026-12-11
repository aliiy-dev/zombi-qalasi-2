using System.Collections.Generic;
using UnityEngine;

// Telefonda sahnadagi realtime nurlar soni unumdorlikni pasaytiradi (sahnada ~28 ta).
// Bu skript faqat o'yinchiga eng yaqin bir nechtasini yoqib turadi, qolganini o'chiradi.
// Yo'nalishli (Oy) nurga tegmaydi.
public class MobileLights : MonoBehaviour
{
    const int MaxActive = 6;        // bir vaqtda yoqiq turadigan nurlar
    const float Interval = 0.4f;    // qayta hisoblash oralig'i (soniya)

    readonly List<Light> pool = new List<Light>();
    Transform cam;
    float next;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (Application.isMobilePlatform) new GameObject("MobileLights").AddComponent<MobileLights>();
    }

    void Start() => Rescan();

    void Rescan()
    {
        pool.Clear();
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type != LightType.Directional) pool.Add(l);
    }

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + Interval;

        if (cam == null)
        {
            var c = Camera.main;
            if (c == null) return;
            cam = c.transform;
        }

        // Yangi nurlar qo'shilgan bo'lishi mumkin (portlash, powerup) — vaqti-vaqti bilan yangilaymiz
        if (pool.Count == 0 || Time.frameCount % 240 == 0) Rescan();

        Vector3 p = cam.position;
        pool.RemoveAll(l => l == null);
        pool.Sort((a, b) => (a.transform.position - p).sqrMagnitude.CompareTo((b.transform.position - p).sqrMagnitude));

        for (int i = 0; i < pool.Count; i++)
        {
            bool on = i < MaxActive;
            if (pool[i].enabled != on) pool[i].enabled = on;
        }
    }
}
