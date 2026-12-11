using System.Collections.Generic;
using UnityEngine;

// Haqiqiy 3D qurol modellari ro'yxati (Editor quruvchi Assets/ZombieBase/Models/Weapons dan to'ldiradi).
// Model bo'lmasa, ViewModelBuilder oddiy shakllardan yasaydi.
public class WeaponModels : MonoBehaviour
{
    [System.Serializable]
    public class Entry
    {
        public string id;
        public GameObject prefab;
        public Vector3 euler;          // modelni "stvoli +Z tomonga" qaratish uchun burilish
        public float length = 0.6f;    // qurolning uzunligi (metr)
        public Material material;      // ixtiyoriy: model uchun material
        public float gripZ = 0.38f;    // o'ng qo'l (dasta) — orqadan uzunlik ulushi
        public float foreZ = 0.68f;    // chap qo'l (old qism) — orqadan uzunlik ulushi
    }

    public static WeaponModels I { get; private set; }
    public List<Entry> entries = new List<Entry>();

    void Awake() => I = this;

    public static Entry Get(string id)
    {
        if (I == null) return null;
        foreach (var e in I.entries)
            if (e.id == id && e.prefab != null) return e;
        return null;
    }
}
