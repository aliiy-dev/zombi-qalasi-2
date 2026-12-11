using System.Collections.Generic;
using UnityEngine;

// Sirli quti: 950 ochkoga tasodifiy qurol (AWP, Negev, P90 faqat shu yerdan chiqadi).
public class MysteryBox : Interactable
{
    public int cost = 950;
    enum State { Idle, Rolling, Offering }

    State state;
    float timer, nextSwap;
    WeaponDef offered;
    GameObject display;
    Transform holder;

    void Start() => holder = Shapes.Pivot(transform, new Vector3(0f, 1.1f, 0f), "Display");

    void Update()
    {
        float dt = Time.deltaTime;
        if (state == State.Rolling)
        {
            timer -= dt;
            float k = 1f - timer / 2.5f;
            holder.localPosition = new Vector3(0f, 1.1f + k * 0.6f, 0f);
            if (Time.time >= nextSwap)
            {
                nextSwap = Time.time + Mathf.Lerp(0.05f, 0.3f, k);
                ShowRandom();
            }
            if (timer <= 0f)
            {
                state = State.Offering;
                timer = 8f;
                Sfx.Play2D(Sound.Buy, 0.8f);
                HUD.Message($"{offered.name} — olish uchun [{Controls.Interact}]");
            }
        }
        else if (state == State.Offering)
        {
            timer -= dt;
            holder.Rotate(0f, 40f * dt, 0f);
            if (timer <= 0f) Close();
        }
    }

    void ShowRandom()
    {
        var pool = new List<WeaponDef>();
        foreach (var w in WeaponDB.All)
            if (w.id != "glock" && (offered == null || w != offered || pool.Count == 0) && GameManager.I.Weapons.Find(w.id) == null)
                pool.Add(w);
        if (pool.Count == 0) pool.AddRange(WeaponDB.All);
        offered = pool[Random.Range(0, pool.Count)];
        if (display != null) Destroy(display);
        display = ViewModelBuilder.Build(offered, 0, holder, out _, false);
        display.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        display.transform.localScale = Vector3.one * 2f;
    }

    void Close()
    {
        state = State.Idle;
        if (display != null) Destroy(display);
        holder.localRotation = Quaternion.identity;
    }

    public override string GetPrompt()
    {
        switch (state)
        {
            case State.Idle: return $"[{Controls.Interact}] Sirli quti — ${cost} (tasodifiy qurol)";
            case State.Offering: return $"[{Controls.Interact}] {offered.name} olish";
            default: return null;
        }
    }

    public override void Interact()
    {
        if (state == State.Idle)
        {
            if (!Economy.I.Spend(cost)) return;
            state = State.Rolling;
            timer = 2.5f;
            nextSwap = 0f;
            Sfx.Play2D(Sound.PowerUp, 0.7f, 0.7f);
        }
        else if (state == State.Offering)
        {
            GameManager.I.Weapons.Give(offered);
            Sfx.Play2D(Sound.Buy, 0.8f);
            HUD.Message($"{offered.name} olindi!");
            Close();
        }
    }
}
