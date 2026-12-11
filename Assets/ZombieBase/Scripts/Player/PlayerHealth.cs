using UnityEngine;

// O'yinchi joni. Zarba olmay 4 soniya o'tsa, jon asta tiklanadi (Black Ops uslubi).
public class PlayerHealth : MonoBehaviour, IDamageable
{
    public float HP { get; private set; }
    public float MaxHP => GameManager.I.Perks.Has(PerkType.IronSkin) ? 250f : 100f;
    public bool IsAlive => HP > 0f;
    public float DamageFlash { get; private set; }

    float lastHit = -10f;

    void Start() => HP = MaxHP;

    void Update()
    {
        DamageFlash = Mathf.MoveTowards(DamageFlash, 0f, Time.deltaTime * 1.5f);
        if (!NetGame.I.Versus && BombRound.Active == null && DeathMatch.Current == null && IsAlive && !GameManager.I.LocalDead && Time.time - lastHit > 4f && HP < MaxHP)
            HP = Mathf.Min(MaxHP, HP + 30f * Time.deltaTime);
    }

    public void TakeDamage(float amount)
    {
        if (!IsAlive || GameManager.I.LocalDead || GameManager.I.State != GameState.Playing) return;
        HP -= amount;
        lastHit = Time.time;
        DamageFlash = 1f;
        StoryManager.I?.OnPlayerDamaged();
        Sfx.Play2D(Sound.Hurt, 0.7f, Random.Range(0.9f, 1.1f));
        GameManager.I.Motor.Shake(0.25f);
        if (HP <= 0f)
        {
            HP = 0f;
            GameManager.I.OnLocalDeath();
        }
    }

    public Vector3 ClosestPoint(Vector3 from) => transform.position;

    public void SetArenaHealth(float hp)
    {
        if (HP > hp) DamageFlash = 1;
        HP = hp;
    }

    public void HealFull() => HP = MaxHP;
}
