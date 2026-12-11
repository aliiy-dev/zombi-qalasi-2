using UnityEngine;

// Qatlamlar (Layer): fizika va nurlar (raycast) nimani "ko'rishi"ni boshqaradi.
public static class Layers
{
    public const int Default = 0;
    public const int IgnoreRaycast = 2;
    public const int Player = 6;
    public const int Zombie = 7;
    public const int Building = 8;

    public static int ShootMask => ~((1 << Player) | (1 << IgnoreRaycast));
    public static int ZombieMask => 1 << Zombie;
    public static int BuildingMask => 1 << Building;
    public static int WorldMask => 1 << Default;
}

public enum DamageSource { Bullet, Melee, Explosion, Turret, Trap, Ability }

// Zombilar hujum qila oladigan narsalar: o'yinchi va binolar.
public interface IDamageable
{
    bool IsAlive { get; }
    void TakeDamage(float amount);
    Vector3 ClosestPoint(Vector3 from);
}

// Oddiy shakllardan (kub, shar, silindr) model yig'ish uchun yordamchi.
public static class Shapes
{
    public static GameObject Make(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Material mat,
        bool collider = false, Vector3? euler = null, string name = null)
    {
        var go = GameObject.CreatePrimitive(type);
        if (name != null) go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = euler.HasValue ? Quaternion.Euler(euler.Value) : Quaternion.identity;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    // A nuqtadan B nuqtagacha cho'zilgan silindr (qo'l, suyak va h.k. uchun)
    public static GameObject Limb(Transform parent, Vector3 a, Vector3 b, float thickness, Material mat, string name = null)
    {
        Vector3 mid = (a + b) * 0.5f;
        Vector3 dir = b - a;
        var go = Make(PrimitiveType.Capsule, parent, mid, new Vector3(thickness, dir.magnitude * 0.5f + thickness * 0.25f, thickness), mat, false, null, name);
        go.transform.localRotation = Quaternion.FromToRotation(Vector3.up, dir.normalized);
        return go;
    }

    public static Transform Pivot(Transform parent, Vector3 localPos, string name = "Pivot")
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        return go.transform;
    }

    public static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 0.0001f ? v.normalized : Vector3.forward;
    }
}
