using System.Collections.Generic;
using UnityEngine;

// Material shablonlari. O'yin davomida yaratiladigan obyektlar (zombilar, binolar, qurollar) shu shablonlardan rang oladi.
[DefaultExecutionOrder(-200)]
public class GameAssets : MonoBehaviour
{
    public static GameAssets I { get; private set; }

    public Material litTemplate;
    public Material unlitTemplate;
    public Material particleTemplate;
    public Material skinTemplate;   // teri uchun (ixtiyoriy tekstura)
    public Material metalTemplate;  // qurol metallari uchun

    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    void Awake()
    {
        I = this;
        cache.Clear();
    }

    public static Material Lit(Color color, float emission = 0f, float smoothness = 0.25f) =>
        Get("lit", I.litTemplate, color, emission, smoothness, false);

    public static Material Metal(Color color, float emission = 0f) =>
        Get("metal", I.metalTemplate != null ? I.metalTemplate : I.litTemplate, color, emission, 0.6f, false, 0.8f);

    public static Material Skin(Color color) =>
        Get("skin", I.skinTemplate != null ? I.skinTemplate : I.litTemplate, color, 0f, 0.35f, false);

    public static Material Unlit(Color color, bool transparent = false) =>
        Get("unlit", I.unlitTemplate, color, 0f, 0f, transparent);

    static Material Get(string kind, Material template, Color color, float emission, float smoothness, bool transparent, float metallic = 0f)
    {
        string key = kind + color + emission + smoothness + transparent;
        if (cache.TryGetValue(key, out var m) && m != null) return m;

        m = new Material(template);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (emission > 0f)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        if (transparent) MakeTransparent(m);
        cache[key] = m;
        return m;
    }

    static void MakeTransparent(Material m)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        m.SetInt("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
    }
}
