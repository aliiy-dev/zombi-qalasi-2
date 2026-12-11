# 🧟 Zombi Qal'asi 2 — ochiq kodli low-poly FPS (Unity 6)

**Zombi Qal'asi 2** — Unity 6 (URP) da yozilgan birinchi shaxs (FPS) o'yini: zombilarga qarshi bazani himoya qilish, bot va do'stlar bilan 5v5 jang, bomba qo'yish rejimi va **bir Wi-Fi ichida LAN multiplayer**. O'yin to'liq o'zbek tilida.

Loyiha **ochiq kodli va bepul**. Unity'da shooter, zombi survival, bot sun'iy intellekti yoki LAN multiplayer qanday yoziladi — shularni o'rganmoqchi bo'lganlar uchun tayyor misol.

> English summary is at the bottom.

---

## ✨ Nimalar bor

**Zombi rejimi (survival)**
- Raundlar, devordagi qurollar, perklar, sirli quti, qurolni kuchaytirish, bonuslar
- Baza qurish: yadro, devorlar, minoralar, tuzoqlar, oltin kon (B — qurilish rejimi)
- Qahramon darajasi, XP, mahorat ochkolari, 3 ta mahorat (granata, zarba to'lqini, havo hujumi)

**Jang rejimlari (5v5, botlar bilan offline yoki LAN'da odamlar bilan)**
- **Bomba (CS uslubida):** sotib olish bosqichi, bomba qo'yish/zararsizlantirish, pul iqtisodi, MR12, tomon almashish
- **Team Deathmatch** va **Deathmatch** (hamma hammaga qarshi)
- 3 ta xarita, jumladan o'zimiz yasagan cho'l xaritasi **"Qumtepa"**
- Bot qiyinligi: Oson / O'rta / Qiyin / Ekspert (reaksiya, aniqlik, boshga tegish)

**Multiplayer**
- Bir Wi-Fi/LAN ichida: host server ochadi, boshqalar ro'yxatda server nomi, xarita, rejim, o'yinchilar soni va pingni ko'radi va qo'shiladi (internet shart emas)

**Texnik**
- Sahna **kod orqali quriladi** (`Editor/ZombieBaseBuilder.cs`) — qo'lda yig'ilgan sahna yo'q, hamma narsani kodda o'zgartirish mumkin
- 10+ qurol (pistoletlar, avtomatlar, snayper, drobovik, pulemyot), pichoq, AWP optikasi
- IMGUI HUD, kunduzgi low-poly grafika, URP post-processing
- Windows, WebGL va Android build skriptlari

## 🎮 Boshqaruv (ESDF)

| Tugma | Vazifa |
|---|---|
| E / S / D / F (yoki strelkalar) | Yurish: oldinga / chapga / orqaga / o'ngga |
| Sichqoncha | Qarash |
| LMB / RMB | Otish / nishonga olish |
| Shift / Space | Yugurish / sakrash |
| R | Qayta o'qlash |
| G | Sotib olish, ta'mirlash; jang rejimida bomba qo'yish/zararsizlantirish (bosib turing) |
| V | Pichoq zarbasi |
| 1 / 2 / 3, g'ildirak | Qurol almashtirish |
| Q / C / X | Granata / zarba to'lqini / havo hujumi |
| B | Qurilish rejimi (T — burish, Z — sotish); jang rejimida — do'kon |
| Tab | Qahramon mahoratlari / hisob jadvali |
| Enter | Raundni erta boshlash |
| F11 | To'liq ekran |
| Esc | Pauza va sozlamalar |

Tugmalarni o'zgartirish: `Assets/ZombieBase/Scripts/Core/Controls.cs`.

## 🚀 Ishga tushirish

### 1. Unity
[Unity Hub](https://unity.com/download) orqali **Unity 6000.6.2f1** o'rnating, repozitoriyani klon qiling va Unity Hub'da **Add project from disk** bilan oching.

```bash
git clone https://github.com/aliiy-dev/zombi-qalasi-2.git
```

### 2. Bitta bepul paketni qo'shing (majburiy)

Birinchi shaxs qo'llari va ularning animatsiyalari **Infima Games — Low Poly Shooter Pack - Free Sample** paketidan olingan. Uning litsenziyasi (Unity Asset Store EULA) paketni GitHub'da tarqatishga ruxsat bermaydi, shuning uchun u repoda **yo'q**. Paket **bepul**:

1. Unity Asset Store'da [Low Poly Shooter Pack - Free Sample](https://assetstore.unity.com/packages/templates/systems/low-poly-shooter-pack-free-sample-144839) ni "My Assets" ga qo'shing.
2. Unity'da **Window → Package Manager → My Assets** → paketni **Import** qiling. U `Assets/Infima Games/` papkasiga tushadi.
   ⚠️ Paket import paytida `ProjectSettings` ni ham o'zgartirishi mumkin — import oynasida **ProjectSettings** belgisini olib tashlang.
3. Paket ichidagi ikkita faylga o'yin ovozini ulash uchun bittadan qator qo'shing:

   `Assets/Infima Games/Low Poly Shooter Pack - Free Sample/Code/Animation/PlaySoundBehaviour.cs` — klass ichiga va `OnStateEnter` boshiga:
   ```csharp
   public static System.Action<AudioClip> Hook;
   // OnStateEnter(...) ichida birinchi qator:
   if (Hook != null) { Hook(clip); return; }
   ```

   `.../Code/Animation/PlaySoundCharacterBehaviour.cs` — xuddi shunday:
   ```csharp
   public static System.Action<int, float> Hook;
   // OnStateEnter(...) ichida birinchi qator:
   if (Hook != null) { Hook((int)soundType, delay); return; }
   ```
4. Menyudan **Tools → Zombi Qal'asi → Low-poly grafikani tayyorlash** ni bosing (qo'l prefabini va materiallarni URP'ga moslab qayta yaratadi).
5. **Tools → Zombi Qal'asi → Sahnani qayta qurish**, keyin `Assets/ZombieBase/Scenes/Main.unity` ni ochib ▶ **Play**.

### 3. Build

Menyuda: **Tools → Zombi Qal'asi → Windows uchun .exe yig'ish** (yoki WebGL / Android). Buyruq satridan:

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.2f1\Editor\Unity.exe" -batchmode -quit -projectPath . -buildTarget StandaloneWindows64 -executeMethod ZombieBasePipeline.BuildWindowsReleaseFromCommandLine
```

LAN'ni bitta kompyuterda sinash: bir nusxani `-zbhost`, ikkinchisini `-zbjoin 127.0.0.1` argumenti bilan ishga tushiring.

## 📁 Kod tuzilishi

| Papka | Nima bor |
| --- | --- |
| `Assets/ZombieBase/Scripts/Core/` | GameManager, boshqaruv, raund qoidalari (`BombRound`, `BombMatch`), botlar (`ArenaSoldier`), sozlamalar |
| `Assets/ZombieBase/Scripts/Zombies/` | Zombi AI, to'lqinlar, modellar |
| `Assets/ZombieBase/Scripts/Weapons/` | Qurollar, otish, o'q tushishi, FP qo'llar (`FPRig`), pichoq |
| `Assets/ZombieBase/Scripts/Player/` | Harakat (`PlayerMotor`), sog'liq, qahramon mahoratlari |
| `Assets/ZombieBase/Scripts/Base/` | Baza qurish: devor, minora, tuzoq |
| `Assets/ZombieBase/Scripts/Net/` | LAN multiplayer (server qidirish, sinxronlash, masofaviy avatarlar) |
| `Assets/ZombieBase/Scripts/UI/` | HUD, menyular, telefon tugmalari |
| `Assets/ZombieBase/Editor/` | Sahna quruvchi, low-poly quvuri, build skriptlari |

## 📜 Litsenziya

- **O'yin kodi** (`Assets/ZombieBase/**/*.cs` va boshqa o'zimiz yozgan fayllar) — [MIT](LICENSE).
- **3D modellar va ovozlar** — asosan **CC0** (Quaternius, Kenney, OpenGameArt, Poly Haven). Har bir papkada `License.txt` bor, batafsil: [THIRD_PARTY.md](THIRD_PARTY.md).
- **Infima Low Poly Shooter Pack** — repoga kiritilmagan, Asset Store EULA bo'yicha har kim o'zi yuklab oladi.
- **Ad SDK (LevelPlay)** Unity Package Manager orqali avtomatik yuklanadi; reklama kaliti (`AdManager.cs`) — o'zingiznikiga almashtiring yoki reklamani o'chiring.

## 🤝 Hissa qo'shish

Xato yoki g'oya bo'lsa — **Issue** oching, kod yaxshilasangiz — **Pull Request** yuboring. Loyihadan foydalansangiz, ⭐ bosib qo'ying.

---

## English

**Zombi Qal'asi 2** ("Zombie Fortress 2") is an open-source low-poly FPS made in **Unity 6000.6.2f1 (URP)**: zombie base defense with building and hero skills, 5v5 bot matches (bomb defusal, TDM, deathmatch) with four bot difficulty levels, an original desert map, and **LAN multiplayer with a server browser**. The whole scene is generated from code (`Editor/ZombieBaseBuilder.cs`). UI language is Uzbek.

**Setup:** open in Unity 6000.6.2f1, import the free **Infima Games "Low Poly Shooter Pack - Free Sample"** from the Asset Store (not redistributable, so not included; untick ProjectSettings on import), add the two `Hook` lines shown above, run **Tools → Zombi Qal'asi → Low-poly grafikani tayyorlash** and **Sahnani qayta qurish**, then play `Assets/ZombieBase/Scenes/Main.unity`. Movement keys are **ESDF**.

**License:** our code is [MIT](LICENSE); models and sounds are mostly CC0 (see [THIRD_PARTY.md](THIRD_PARTY.md)).
