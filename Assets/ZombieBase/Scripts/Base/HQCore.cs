using UnityEngine;

// Baza yadrosi: vayron bo'lsa — o'yin tugaydi. Darajasi boshqa binolar sonini va darajasini belgilaydi.
public class HQCore : Buildable
{
    void Awake() => Setup(BuildDB.HQ);

    public int Income => 100 * Level;
    public override string UpgradeBlockReason => null;

    protected override void OnUpgraded() => HUD.Announce($"BAZA YADROSI Lv{Level}", new Color(0.3f, 0.8f, 1f));

    protected override void OnDestroyed()
    {
        FX.Explosion(transform.position + Vector3.up * 2f, 6f);
        NetGame.I?.HostGameOver("Baza yadrosi vayron bo'ldi!");
        GameManager.I.GameOver("Baza yadrosi vayron bo'ldi!");
    }
}
