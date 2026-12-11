using UnityEngine;

// CS rejimi uchun sahnadagi narsalar: bomba modeli (qo'yilganda miltillaydi va pipillaydi),
// hamda klaviatura: B — sotib olish menyusi, 1–6 — xarid (OnGUI emas, Update'da — ishonchli).
public sealed class BombVisual : MonoBehaviour
{
    GameObject model;
    Light lamp;
    GameObject led;
    float nextBeep, ledOff;

    void Start()
    {
        model = new GameObject("C4");
        var t = model.transform;
        // Blender'da yasalgan C4 modeli (Resources/LP/C4.glb); bo'lmasa oddiy shakllardan
        var prefab = Resources.Load<GameObject>("LP/C4");
        if (prefab != null)
        {
            var g = Instantiate(prefab, t);
            g.transform.localScale = Vector3.one * 1.5f;   // o'yinda uzoqdan ham ko'rinsin
            foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var tr in g.GetComponentsInChildren<Transform>()) if (tr.name.StartsWith("LED")) led = tr.gameObject;
            if (led == null) led = Shapes.Make(PrimitiveType.Sphere, t, new Vector3(0.07f, 0.11f, -0.04f), Vector3.one * 0.02f, GameAssets.Lit(new Color(1f, 0.1f, 0.05f), 8f));
            AddLamp(t);
            model.SetActive(false);
            return;
        }
        var body = GameAssets.Lit(new Color(0.22f, 0.25f, 0.18f), 0f, 0.2f);
        var stick = GameAssets.Lit(new Color(0.68f, 0.18f, 0.10f), 0f, 0.15f);
        var tape = GameAssets.Lit(new Color(0.08f, 0.08f, 0.09f), 0f, 0.3f);
        var pad = GameAssets.Metal(new Color(0.76f, 0.78f, 0.74f));
        var screen = GameAssets.Lit(new Color(0.18f, 0.85f, 0.35f), 2.2f);
        var wire = GameAssets.Lit(new Color(0.95f, 0.75f, 0.1f), 0.2f);
        Shapes.Make(PrimitiveType.Cube, t, new Vector3(0, 0.06f, 0), new Vector3(0.46f, 0.12f, 0.30f), body);
        for (int i = -1; i <= 1; i++)
            Shapes.Make(PrimitiveType.Cylinder, t, new Vector3(0, 0.06f, i * 0.09f), new Vector3(0.085f, 0.22f, 0.085f), stick, false, new Vector3(0, 0, 90));
        Shapes.Make(PrimitiveType.Cube, t, new Vector3(-0.13f, 0.07f, 0), new Vector3(0.05f, 0.14f, 0.32f), tape);
        Shapes.Make(PrimitiveType.Cube, t, new Vector3(0.13f, 0.07f, 0), new Vector3(0.05f, 0.14f, 0.32f), tape);
        Shapes.Make(PrimitiveType.Cube, t, new Vector3(0.02f, 0.135f, 0), new Vector3(0.20f, 0.03f, 0.17f), pad);
        Shapes.Make(PrimitiveType.Cube, t, new Vector3(0.02f, 0.152f, 0.045f), new Vector3(0.13f, 0.012f, 0.05f), screen);
        Shapes.Make(PrimitiveType.Cylinder, t, new Vector3(-0.16f, 0.20f, -0.09f), new Vector3(0.016f, 0.14f, 0.016f), tape);
        Shapes.Make(PrimitiveType.Cube, t, new Vector3(-0.07f, 0.13f, -0.05f), new Vector3(0.08f, 0.015f, 0.015f), wire, false, new Vector3(0, 22, 0));
        led = Shapes.Make(PrimitiveType.Sphere, t, new Vector3(0.14f, 0.155f, -0.07f), Vector3.one * 0.05f, GameAssets.Lit(new Color(1f, 0.1f, 0.05f), 8f));
        AddLamp(t);
        model.SetActive(false);
    }

    void AddLamp(Transform t)
    {
        var lampGo = new GameObject("Lamp");
        lampGo.transform.SetParent(t, false);
        lampGo.transform.localPosition = new Vector3(0, 0.35f, 0);
        lamp = lampGo.AddComponent<Light>();
        lamp.type = LightType.Point; lamp.color = new Color(1f, 0.15f, 0.08f); lamp.range = 4.5f; lamp.intensity = 0; lamp.shadows = LightShadows.None;
    }

    void Update()
    {
        var r = BombRound.Active;
        HandleKeys(r);
        if (model == null) return;
        bool planted = r != null && (r.State == BombRound.Phase.Planted || (r.State == BombRound.Phase.Ended && r.Site >= 0 && r.LastReason != "Bomba portladi"));
        bool dropped = r != null && r.State == BombRound.Phase.Live && r.Dropped;
        model.SetActive(planted || dropped);
        if (!model.activeSelf) return;
        model.transform.position = r.BombPos + Vector3.up * 0.02f;
        bool ticking = r.State == BombRound.Phase.Planted;
        if (ticking && Time.time >= nextBeep)
        {
            float k = Mathf.Clamp01(r.Clock / BombRound.BombTime);
            nextBeep = Time.time + Mathf.Lerp(0.12f, 1f, k);
            ledOff = Time.time + 0.08f;
            Sfx.PlayAt(Sound.Buy, r.BombPos, 0.55f, 1.9f);
        }
        bool on = ticking && Time.time < ledOff;
        led.SetActive(on || !ticking);
        lamp.intensity = on ? 3f : 0f;
    }

    static void HandleKeys(BombRound r)
    {
        var gm = GameManager.I;
        if (r == null && DeathMatch.Current != null) return;   // Deathmatch o'z qurol menyusini boshqaradi
        if (r == null || gm == null || gm.State != GameState.Playing) { BombRound.ShopOpen = false; return; }
        bool dead = gm.LocalDead;
        if (Controls.Pressed(Controls.BuildMode))
        {
            if (BombRound.ShopOpen) BombRound.ShopOpen = false;
            else if (dead) HUD.Message("O'lik holda sotib olib bo'lmaydi");
            else if (!r.CanBuy) HUD.Message("Sotib olish vaqti tugadi — keyingi raundda");
            else BombRound.ShopOpen = true;
        }
        if (BombRound.ShopOpen)
            for (int i = 0; i < 6; i++)
                if (Controls.Pressed(UnityEngine.InputSystem.Key.Digit1 + i)) BombRound.BuyHandler?.Invoke(i);
        if (dead || !r.CanBuy) BombRound.ShopOpen = false;
    }
}
