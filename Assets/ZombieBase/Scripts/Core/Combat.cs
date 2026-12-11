using System.Collections.Generic;
using UnityEngine;

// Umumiy jang funksiyalari (portlash, zarba to'lqini). Multiplayerda zarar faqat xostda hisoblanadi.
public static class Combat
{
    static readonly List<(Transform t, IDamageable d)> players = new List<(Transform, IDamageable)>();

    // attacker: kim sababchi (-1 = shu kompyuterdagi o'yinchi)
    public static void Explode(Vector3 pos, float radius, float damage, DamageSource source,
        bool hurtPlayer, bool hurtBuildings, bool hurtZombies = true, int attacker = -1)
    {
        if (attacker < 0) attacker = Net.LocalId;

        // Mijoz: o'zida effekt, zararni xost hisoblaydi
        if (Net.IsClient)
        {
            FX.Explosion(pos, radius);
            NetGame.I?.SendExplode(pos, radius, damage, source);
            return;
        }

        FX.Explosion(pos, radius);
        NetGame.I?.HostFx(0, pos, radius, attacker == Net.LocalId ? -1 : attacker);

        if (hurtZombies)
        {
            var done = new HashSet<Zombie>();
            foreach (var col in Physics.OverlapSphere(pos, radius, Layers.ZombieMask, QueryTriggerInteraction.Ignore))
            {
                var hb = col.GetComponent<ZombieHitbox>();
                if (hb == null || hb.Owner.Dead || !done.Add(hb.Owner)) continue;
                Vector3 p = col.ClosestPoint(pos);
                float falloff = Mathf.Lerp(1f, 0.4f, Vector3.Distance(pos, p) / radius);
                hb.Owner.ApplyDamage(damage * falloff, p, (hb.Owner.transform.position - pos).normalized, source, false, attacker);
            }
        }

        if (hurtPlayer)
        {
            NetGame.LivingPlayers(players);
            foreach (var pl in players)
            {
                float d = Vector3.Distance(pl.t.position + Vector3.up, pos);
                if (d < radius) pl.d.TakeDamage(damage * Mathf.Lerp(1f, 0.3f, d / radius));
            }
        }

        if (hurtBuildings)
        {
            var done = new HashSet<Buildable>();
            foreach (var col in Physics.OverlapSphere(pos, radius, Layers.BuildingMask, QueryTriggerInteraction.Ignore))
            {
                var b = col.GetComponentInParent<Buildable>();
                if (b != null && done.Add(b)) b.TakeDamage(damage);
            }
        }
    }

    // Qahramonning "Zarba to'lqini" mahorati: atrofdagi zombilarni yaralaydi, uloqtiradi va hushidan ketkazadi
    public static void Shockwave(Vector3 pos, float radius, float damage, float stun, int attacker = -1)
    {
        if (attacker < 0) attacker = Net.LocalId;
        if (Net.IsClient)
        {
            ShockwaveFx(pos, radius);
            NetGame.I?.SendArea(pos, radius, damage, stun);
            return;
        }
        if (attacker == Net.LocalId) ShockwaveFx(pos, radius);
        NetGame.I?.HostFx(1, pos, radius, attacker == Net.LocalId ? -1 : attacker);

        var done = new HashSet<Zombie>();
        foreach (var col in Physics.OverlapSphere(pos, radius, Layers.ZombieMask, QueryTriggerInteraction.Ignore))
        {
            var hb = col.GetComponent<ZombieHitbox>();
            if (hb == null || hb.Owner.Dead || !done.Add(hb.Owner)) continue;
            Vector3 dir = Shapes.Flat(hb.Owner.transform.position - pos);
            hb.Owner.ApplyDamage(damage, hb.Owner.AimPoint, dir, DamageSource.Ability, false, attacker);
            if (!hb.Owner.Dead)
            {
                hb.Owner.Stun(stun);
                hb.Owner.Knockback(dir * 3f);
            }
        }
    }

    public static void ShockwaveFx(Vector3 pos, float radius)
    {
        FX.Burst(pos + Vector3.up * 0.3f, Vector3.up, new Color(0.3f, 0.8f, 1f), 70, radius * 3f, 0.25f, 0.4f, 0f, 90f);
        FX.Flash(pos + Vector3.up, new Color(0.3f, 0.8f, 1f), 10f, radius * 2f, 0.35f);
        Sfx.PlayAt(Sound.Explosion, pos, 0.8f, 1.6f);
        var gm = GameManager.I;
        if (gm != null && Vector3.Distance(gm.player.position, pos) < radius * 2f) gm.Motor.Shake(0.3f);
    }
}
