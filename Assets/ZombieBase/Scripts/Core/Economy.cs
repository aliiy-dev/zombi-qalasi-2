using UnityEngine;

// Ochko (pul) tizimi — Black Ops Zombies uslubida: har tegish +10, o'ldirish +60, boshga +100, pichoq +130.
[DefaultExecutionOrder(-90)]
public class Economy : MonoBehaviour
{
    public static Economy I { get; private set; }

    public int startPoints = 500;
    public int Points { get; private set; }
    public int Kills { get; set; }
    public int Headshots { get; set; }
    public int TotalEarned { get; private set; }
    public float DoublePointsUntil { get; set; }
    public bool DoublePoints => Time.time < DoublePointsUntil;

    void Awake()
    {
        I = this;
        Points = startPoints;
    }

    public void Add(int amount, bool canDouble = true)
    {
        if (canDouble && DoublePoints) amount *= 2;
        Points += amount;
        TotalEarned += amount;
        HUD.PointsPopup(amount);
    }

    public bool CanAfford(int cost) => Points >= cost;

    public bool Spend(int cost)
    {
        if (Points < cost)
        {
            Sfx.Play2D(Sound.Denied, 0.6f);
            HUD.Message("Pul yetarli emas!");
            return false;
        }
        Points -= cost;
        HUD.PointsPopup(-cost);
        return true;
    }
}
