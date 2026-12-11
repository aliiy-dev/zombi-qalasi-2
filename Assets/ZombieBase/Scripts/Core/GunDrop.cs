using System.Collections.Generic;
using UnityEngine;

// Yerga tushgan qurol (CS kabi): o'lgan o'yinchi/botning qurolida qoladi, boshqalar uni olib ishlata oladi.
// Offline'da BombMatch, LAN'da xost boshqaradi; mijozlar ro'yxatni kadrdan oladi (Sync).
public sealed class GunDrop : MonoBehaviour
{
    public static readonly List<GunDrop> All = new List<GunDrop>();
    static int nextId = 1;
    public int Id { get; private set; }
    public int Weapon { get; private set; }
    public WeaponDef Def => WeaponDB.All[Weapon];
    public bool IsPistol => Def.cls == WeaponClass.Pistol;
    public float BlockUntil;
    float spin;

    public static GunDrop Spawn(int weapon, Vector3 pos, int id = 0)
    {
        if (weapon < 0 || weapon >= WeaponDB.All.Length) return null;
        var go = new GameObject("Drop " + WeaponDB.All[weapon].name);
        var drop = go.AddComponent<GunDrop>();
        drop.Id = id > 0 ? id : nextId++;
        drop.Weapon = weapon;
        drop.spin = Random.Range(0f, 360f);
        go.transform.position = OfflineMatch.Ground(pos) + Vector3.up * 0.12f;
        BuildModel(go.transform, WeaponDB.All[weapon]);
        go.transform.rotation = Quaternion.Euler(0, drop.spin, 90);   // yon tomoni bilan yerda yotadi
        All.Add(drop);
        return drop;
    }

    static void BuildModel(Transform parent, WeaponDef def)
    {
        string path = def.cls switch
        {
            WeaponClass.Pistol => "LP/Gun_Pistol",
            WeaponClass.Shotgun => "LP/Gun_Shotgun",
            _ => "LP/Gun_Rifle"
        };
        var prefab = Resources.Load<GameObject>(path);
        float length = def.cls == WeaponClass.Pistol ? 0.3f : def.cls == WeaponClass.SMG ? 0.6f : def.cls == WeaponClass.Sniper ? 1.15f : 0.95f;
        if (prefab == null)
        {
            Shapes.Make(PrimitiveType.Cube, parent, Vector3.zero, new Vector3(0.08f, 0.1f, length), GameAssets.Lit(def.color));
            return;
        }
        var g = Instantiate(prefab, parent);
        foreach (var c in g.GetComponentsInChildren<Collider>()) Destroy(c);
        var rs = g.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        var s = b.size;
        // eng uzun o'qi gorizontal (+Z), yerga yotqizilgan
        g.transform.localRotation = s.x >= s.y && s.x >= s.z ? Quaternion.Euler(0, -90, 0) : s.y >= s.x && s.y >= s.z ? Quaternion.Euler(90, 0, 0) : Quaternion.identity;
        float len = Mathf.Max(s.x, Mathf.Max(s.y, s.z));
        if (len > 0.001f) g.transform.localScale *= length / len;
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        g.transform.position += parent.position - b.center;
    }

    void OnDestroy() => All.Remove(this);

    public static void Clear()
    {
        foreach (var d in All.ToArray()) if (d != null) Destroy(d.gameObject);
        All.Clear();
    }

    public static GunDrop Nearest(Vector3 pos, float radius)
    {
        GunDrop best = null;
        float bestD = radius * radius;
        foreach (var d in All)
        {
            if (d == null || Time.time < d.BlockUntil) continue;
            Vector3 o = d.transform.position - pos; o.y = 0;
            float dd = o.sqrMagnitude;
            if (dd < bestD) { bestD = dd; best = d; }
        }
        return best;
    }

    public static void Remove(GunDrop d) { if (d != null) { All.Remove(d); Destroy(d.gameObject); } }

    // Mijoz: xost yuborgan ro'yxatga moslash
    public static void Sync(List<(int id, int weapon, Vector3 pos)> list)
    {
        foreach (var d in All.ToArray())
            if (d == null || !list.Exists(x => x.id == d.Id)) { if (d != null) Destroy(d.gameObject); All.Remove(d); }
        foreach (var x in list)
            if (!All.Exists(d => d != null && d.Id == x.id)) Spawn(x.weapon, x.pos, x.id);
    }

    // O'lgan askar qaysi qurolni tashlaydi: asosiy qurol, bo'lmasa to'pponcha (CS kabi)
    public static int DropOf(int pistol, int primary) => primary >= 0 ? primary : pistol;

    // Qurolni olish: bo'sh uyachaga avtomatik, aks holda E bilan almashtirish (eski qurol shu yerga tushadi)
    public static bool TryTake(Vector3 pos, bool usePressed, ref int pistol, ref int primary)
    {
        var d = Nearest(pos, 1.7f);
        if (d == null) return false;
        bool empty = d.IsPistol ? pistol < 0 : primary < 0;
        if (!empty && !usePressed) return false;
        int old = d.IsPistol ? pistol : primary;
        if (d.IsPistol) pistol = d.Weapon; else primary = d.Weapon;
        Vector3 at = d.transform.position;
        Remove(d);
        if (old >= 0) Spawn(old, at + Vector3.right * 0.4f);
        return true;
    }
}
