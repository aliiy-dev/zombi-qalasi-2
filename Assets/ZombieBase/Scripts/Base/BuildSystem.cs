using UnityEngine;

// Qurilish rejimi [B]: sichqoncha g'ildiragi bilan bino tanlang, LMB bilan qo'ying, T bilan buring, Z bilan soting.
public class BuildSystem : MonoBehaviour
{
    public Transform cam;
    public float reach = 14f;

    public bool Active { get; private set; }
    public int Selected { get; private set; }
    public bool Valid { get; private set; }
    public string InvalidReason { get; private set; }
    public BuildDef SelectedDef => BuildDB.Placeable[Selected];

    GameObject ghost;
    BuildKind ghostKind;
    bool ghostValid;
    float rotationY;
    Vector3 ghostPos;

    public static int Count(BuildKind kind)
    {
        int n = 0;
        foreach (var b in Buildable.All)
            if (b.Def != null && b.Def.kind == kind) n++;
        return n;
    }

    public void SetActive(bool on)
    {
        Active = on;
        if (!on && ghost != null) Destroy(ghost);
    }

    void Update()
    {
        if (!GameManager.InputActive)
        {
            if (ghost != null) ghost.SetActive(false);
            return;
        }
        if (Controls.Pressed(Controls.BuildMode)) SetActive(!Active);
        if (!Active) return;

        int n = BuildDB.Placeable.Length;
        float sc = Controls.Scroll;
        if (sc > 0.1f) Selected = (Selected - 1 + n) % n;
        else if (sc < -0.1f) Selected = (Selected + 1) % n;
        for (int i = 0; i < n && i < 9; i++)
            if (Controls.Pressed(UnityEngine.InputSystem.Key.Digit1 + i)) Selected = i;
        if (Controls.Pressed(Controls.Rotate)) rotationY = (rotationY + 90f) % 360f;

        UpdateGhost();

        if (Controls.FirePressed) TryPlace();
        else if (Controls.AimPressed) SetActive(false);
        else if (Controls.Pressed(Controls.Sell)) TrySell();
    }

    void UpdateGhost()
    {
        var def = SelectedDef;
        if (ghost == null || ghostKind != def.kind)
        {
            if (ghost != null) Destroy(ghost);
            ghost = BuildFactory.Create(def.kind, Vector3.zero, Quaternion.identity, true);
            ghostKind = def.kind;
            ghostValid = true;
        }
        ghost.SetActive(true);

        Vector3 pos;
        if (Physics.Raycast(cam.position, cam.forward, out var hit, reach, Layers.WorldMask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.7f)
            pos = hit.point;
        else
        {
            pos = cam.position + Shapes.Flat(cam.forward) * 6f;
            pos.y = 0f;
            if (Physics.Raycast(pos + Vector3.up * 5f, Vector3.down, out var down, 10f, Layers.WorldMask, QueryTriggerInteraction.Ignore)) pos.y = down.point.y;
        }
        pos.x = Mathf.Round(pos.x * 2f) * 0.5f;
        pos.z = Mathf.Round(pos.z * 2f) * 0.5f;
        ghostPos = pos;
        var rot = Quaternion.Euler(0f, rotationY, 0f);
        ghost.transform.SetPositionAndRotation(pos, rot);

        Valid = Validate(def, pos, rot, out string reason);
        InvalidReason = reason;
        if (Valid != ghostValid)
        {
            ghostValid = Valid;
            BuildFactory.SetGhost(ghost, Valid);
        }
    }

    bool Validate(BuildDef def, Vector3 pos, Quaternion rot, out string reason)
    {
        int hq = GameManager.I.HQ.Level;
        reason = null;
        if (hq < def.hqRequired) reason = $"Baza yadrosi Lv{def.hqRequired} kerak";
        else if (Count(def.kind) >= def.maxCount(hq)) reason = $"Limit {def.maxCount(hq)} ta — Baza yadrosini kuchaytiring";
        else if (!Economy.I.CanAfford(def.cost)) reason = "Pul yetarli emas";
        else
        {
            var half = new Vector3(def.size.x * 0.5f, Mathf.Max(0.05f, def.size.y * 0.5f - 0.05f), def.size.z * 0.5f) * 0.95f;
            Vector3 center = pos + Vector3.up * (def.size.y * 0.5f + 0.15f);
            int mask = Layers.WorldMask | Layers.BuildingMask | Layers.ZombieMask | (1 << Layers.Player);
            if (Physics.CheckBox(center, half, rot, mask, QueryTriggerInteraction.Collide)) reason = "Bu joy band";
        }
        return reason == null;
    }

    void TryPlace()
    {
        var def = SelectedDef;
        if (!Valid)
        {
            HUD.Message(InvalidReason);
            Sfx.Play2D(Sound.Denied, 0.5f);
            return;
        }
        if (!Economy.I.Spend(def.cost)) return;
        if (Net.IsClient) NetGame.I?.SendBuild(def.kind, ghostPos, rotationY);
        else
        {
            var go = BuildFactory.Create(def.kind, ghostPos, Quaternion.Euler(0f, rotationY, 0f));
            NetGame.I?.RegisterBuilding(go.GetComponent<Buildable>());
        }
        FX.Burst(ghostPos + Vector3.up * 0.2f, Vector3.up, new Color(0.45f, 0.4f, 0.32f), 20, 3f, 0.25f, 0.8f, 0.5f, 80f);
        Sfx.Play2D(Sound.Build, 0.8f);
    }

    void TrySell()
    {
        int mask = Layers.WorldMask | Layers.BuildingMask;
        if (!Physics.Raycast(cam.position, cam.forward, out var hit, reach, mask, QueryTriggerInteraction.Collide)) return;
        var b = hit.collider.GetComponentInParent<Buildable>();
        if (b == null || b is HQCore) return;
        int refund = b.Invested / 2;
        Economy.I.Add(refund, false);
        HUD.Message($"{b.Def.name} sotildi: +${refund}");
        Sfx.Play2D(Sound.Buy, 0.6f, 0.8f);
        if (Net.IsClient) NetGame.I?.SendSell(b.NetId);
        else Destroy(b.gameObject);
    }
}
