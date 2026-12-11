using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

// LAN multiplayer boshqaruvchisi: lobby, o'yinchilar, zombi/bino/bonus sinxronizatsiyasi, voqealar.
// Xost dunyoni hisoblaydi (zombilar AI, raundlar, binolar); mijozlar o'z o'yinchisini boshqaradi va natijalarni xostga yuboradi.
[DefaultExecutionOrder(-60)]
public partial class NetGame : MonoBehaviour
{
    public static NetGame I { get; private set; }
    public const int MaxPlayers = 4;
    public const int HQNetId = 1;

    public class PlayerInfo
    {
        public string resumeKey; public bool away;
        public int id, team, slot, life, kills, mag;
        public float returnAt, reloading, lastPose, shotReady;
        public string name;
        public Vector3 pos;
        public float yaw, pitch, hp = 100f;
        public int pistol = -1, primary = -1;   // CS rejimi: sotib olingan qurollar (WeaponDB indeksi)
        public bool armor, use, crouch, lastUse;
        public int weapon = -1;
        public byte flags;
        public RemoteAvatar avatar;
        public bool Dead => (flags & 1) != 0;
    }

    public readonly List<PlayerInfo> Players = new List<PlayerInfo>();
    public readonly Dictionary<int, Zombie> Zombies = new Dictionary<int, Zombie>();
    public readonly Dictionary<int, Buildable> Buildings = new Dictionary<int, Buildable>();
    public readonly Dictionary<int, PowerUp> PowerUps = new Dictionary<int, PowerUp>();

    public bool InLobby { get; private set; }
    public bool InGame { get; private set; }
    public bool Searching => discovery != null && Net.Mode == NetMode.Offline;
    public static string Status;

    static readonly string resumeKey=Guid.NewGuid().ToString("N");
    NetTransport transport;
    NetDiscovery discovery;
    float sendTimer, pingTimer, deathCheck;
    int nextZombieId = 1, nextBuildId = 2, nextPowerId = 1;

    public static string LocalName
    {
        get => PlayerPrefs.GetString("PlayerName", "O'yinchi");
        set => PlayerPrefs.SetString("PlayerName", string.IsNullOrWhiteSpace(value) ? "O'yinchi" : value.Trim());
    }

    void Awake()
    {
        I = this;
        // Sahna qayta yuklanganda tarmoq holati tozalanadi (menyuga qaytish = ulanishni uzish)
        Net.Mode = NetMode.Offline;
        Net.LocalId = 0;
    }

    void Start()
    {
        if (GameManager.I != null && GameManager.I.HQ != null)
        {
            GameManager.I.HQ.NetId = HQNetId;
            Buildings[HQNetId] = GameManager.I.HQ;
        }
    }

    void OnDestroy() => Shutdown();
    void OnApplicationQuit() => Shutdown();

    // ================= Lobby =================

    public void Host()
    {
        Shutdown();
        transport = new NetTransport();
        if (!transport.StartHost(out string err))
        {
            Status = err;
            transport = null;
            return;
        }
        discovery = new NetDiscovery();
        discovery.StartResponder();
        Net.Mode = NetMode.Host;
        Net.LocalId = 0;
        Players.Clear();
        Players.Add(new PlayerInfo { id = 0, name = LocalName });
        InLobby = true;
        Status = null;
        UpdateDiscoveryInfo();
    }

    public void StartSearch()
    {
        StopSearch();
        discovery = new NetDiscovery();
        discovery.StartSearch();
        pingTimer = 0f;
    }

    public void StopSearch()
    {
        if (Net.Mode != NetMode.Offline) return;
        discovery?.Stop();
        discovery = null;
    }

    // LAN'da topilgan server (CS 1.6 ro'yxati kabi): nomi, xarita, rejim, o'yinchilar, ping
    public struct LanGame
    {
        public string ip, name, map, mode;
        public int count, capacity, ping;
        public bool started;
    }

    // Xost bir nechta tarmoq kartasi orqali javob beradi — ro'yxatda bitta bo'lishi uchun belgi
    static readonly string ServerToken = Guid.NewGuid().ToString("N").Substring(0, 8);

    public List<LanGame> FoundGames()
    {
        var list = new List<LanGame>();
        var seen = new Dictionary<string, int>();
        if (discovery == null) return list;
        foreach (var kv in discovery.Found)
        {
            if ((DateTime.UtcNow - kv.Value.time).TotalSeconds > 4) continue;
            var parts = kv.Value.info.Split('|');
            list.Add(new LanGame
            {
                ip = kv.Key,
                name = parts.Length > 0 ? parts[0] : "?",
                count = parts.Length > 1 && int.TryParse(parts[1], out int c) ? c : 1,
                started = parts.Length > 2 && parts[2] == "1",
                map = parts.Length > 3 ? parts[3] : "?",
                mode = parts.Length > 4 ? parts[4] : "",
                capacity = parts.Length > 5 && int.TryParse(parts[5], out int cap) ? cap : 4,
                ping = kv.Value.ms,
            });
            string token = parts.Length > 6 ? parts[6] : kv.Key;
            int last = list.Count - 1;
            if (seen.TryGetValue(token, out int prev))
            {
                // bir xil server: Wi-Fi (192.168.x / 10.x) manzili afzal, virtual adapterlar (masalan 192.168.56.x) emas
                if (Score(list[last].ip) > Score(list[prev].ip)) list[prev] = list[last];
                list.RemoveAt(last);
            }
            else seen[token] = last;
        }
        list.Sort((a, b) => a.ping.CompareTo(b.ping));
        return list;
    }

    static int Score(string ip) =>
        ip.StartsWith("192.168.56.") ? 0 : ip.StartsWith("127.") ? 1 : ip.StartsWith("192.168.") || ip.StartsWith("10.") ? 3 : 2;

    // Xost xaritasi nomi: zombi rejimi — qal'a xaritasi, arena rejimlari — tanlangan arena
    public string MapName => Kind == SessionKind.Zombies ? "Qal'a — o'rmon" : ArenaMap.Names[ArenaMap.Selection];

    public void Join(string ip)
    {
        StopSearch();
        Shutdown();
        transport = new NetTransport();
        if (!transport.Connect(ip.Trim(), out string err))
        {
            Status = err;
            transport = null;
            return;
        }
        Net.Mode = NetMode.Client;
        Players.Clear();
        Status = "Ulanmoqda...";
        transport.Send(0, NetIO.Pack(Msg.Hello, w => {w.Write(LocalName);w.Write(resumeKey);}));
    }

    public void Leave()
    {
        if (transport != null && Net.IsClient) transport.Send(0, NetIO.Pack(Msg.Bye));
        Shutdown();
        Net.Mode = NetMode.Offline;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    void Shutdown()
    {
        transport?.Stop();
        transport = null;
        discovery?.Stop();
        discovery = null;
        InLobby = false;
        InGame = false;
        if (BombRound.Active == Bomb) BombRound.Active = null;
        Bomb = null;
    }

    public void HostStartGame()
    {
        if (!Net.IsHost || !InLobby) return;
        InLobby = false;
        InGame = true;
        transport.Broadcast(NetIO.Pack(Msg.Start,w=>{w.Write((byte)ArenaMap.Selection);w.Write((byte)LanRule);}));
        BeginSession();
        UpdateDiscoveryInfo();
    }

    void UpdateDiscoveryInfo()
    {
        if (discovery != null && Net.IsHost)
            discovery.Info = $"{LocalName.Replace('|', '/')}|{Players.Count}|{(InGame ? 1 : 0)}|{MapName}|{SessionTitle}|{Capacity}|{ServerToken}";
    }

    void BroadcastLobby()
    {
        transport.Broadcast(NetIO.Pack(Msg.Lobby, w =>
        {
            w.Write((byte)Players.Count);
            foreach (var p in Players) { w.Write((byte)p.id); w.Write(p.name); }
            w.Write((byte)Kind);
        }));
        UpdateDiscoveryInfo();
    }

    public PlayerInfo Find(int id) => Players.Find(p => p.id == id);

    // ================= Asosiy sikl =================

    void Update()
    {
        if (discovery != null && Net.Mode == NetMode.Offline)
        {
            pingTimer -= Time.unscaledDeltaTime;
            if (pingTimer <= 0f) { pingTimer = 1f; discovery.Ping(); }
        }
        if (transport == null) return;

        while (transport.Disconnected.TryDequeue(out int pid)) OnDisconnect(pid);
        int budget = 2000;
        while (budget-- > 0 && transport != null && transport.Incoming.TryDequeue(out var m))
        {
            try { Handle(m.peer, m.data); }
            catch (Exception e) { Debug.LogWarning($"[Net] xabar xatosi: {e.Message}"); }
        }
        if (transport == null || !InGame) return;

        if (Versus) { SessionTick(); return; }
        if (Relay) RelayTick();
        sendTimer -= Time.unscaledDeltaTime;
        if (sendTimer <= 0f)
        {
            sendTimer = 0.05f;
            if (Net.IsHost) SendSnapshot();
            else SendState();
        }

        if (Net.IsHost)
        {
            deathCheck -= Time.deltaTime;
            if (deathCheck <= 0f)
            {
                deathCheck = 0.5f;
                CheckAllDead();
            }
        }
    }

    void OnDisconnect(int pid)
    {
        if (Net.IsClient)
        {
            Status = "Xost bilan aloqa uzildi.";
            Shutdown();
            Net.Mode = NetMode.Offline;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
            return;
        }
        var p = Find(pid);
        if (p == null) return;
        if (p.avatar != null) Destroy(p.avatar.gameObject);
        if(Versus && !SessionOver){p.away=true;p.avatar=null;BroadcastLobby();return;}
        Players.Remove(p);
        HUD.Message($"{p.name} o'yindan chiqdi");
        if (InLobby || Versus) BroadcastLobby();
        UpdateDiscoveryInfo();
    }

    void Handle(int peer, byte[] data)
    {
        var r = new BinaryReader(new MemoryStream(data));
        var type = (Msg)r.ReadByte();
        if (Versus && Net.IsHost)
        {
            var fighter=Find(peer);
            if(type==Msg.Hello) { HandleHost(peer,type,r,data); return; }
            if(fighter==null || SessionOver) return;
            if(type==Msg.ArenaPose) ReadPose(fighter,r);
            if(type==Msg.ArenaShot){int life=r.ReadInt32();var dir=NetIO.V(r);bool melee=r.ReadBoolean();int gun=r.BaseStream.Position<r.BaseStream.Length?r.ReadSByte():-1;Vector3? eye=r.BaseStream.Position<r.BaseStream.Length?NetIO.V(r):(Vector3?)null;ResolveShot(fighter,life,dir,melee,gun,eye);}
            if(type==Msg.ArenaBuy) DoBuy(fighter,r.ReadByte());
            if(type==Msg.ArenaReload) Reload(fighter);
            if(type==Msg.Bye) transport.Drop(peer);
            return;
        }
        if (Net.IsHost) HandleHost(peer, type, r, data);
        else HandleClient(type, r);
    }

    // ================= Xost tomoni =================

    void HandleHost(int peer, Msg type, BinaryReader r, byte[] raw)
    {
        switch (type)
        {
            case Msg.Hello:
            {
                string name = r.ReadString();
                string key=r.BaseStream.Position<r.BaseStream.Length?r.ReadString():"";
                var prior=Versus && !SessionOver && key.Length==32?Players.Find(x=>x.away && x.resumeKey==key):null;
                if(prior!=null && peer<=254)
                {
                    prior.id=peer;prior.away=false;SpawnFighter(prior);
                    transport.Send(peer,NetIO.Pack(Msg.Welcome,w=>w.Write((byte)peer)));
                    BroadcastLobby();
                    transport.Send(peer,NetIO.Pack(Msg.Start,w=>{w.Write((byte)ArenaMap.Selection);w.Write((byte)LanRule);}));
                    return;
                }
                if (Players.Count >= Capacity || InGame || Find(peer)!=null || peer>254)
                {
                    transport.Send(peer, NetIO.Pack(Msg.Full, w => w.Write(InGame ? "O'yin allaqachon boshlangan" : "Lobby to'la")));
                    return;
                }
                Players.Add(new PlayerInfo { id = peer, name = name,resumeKey=key });
                transport.Send(peer, NetIO.Pack(Msg.Welcome, w => w.Write((byte)peer)));
                BroadcastLobby();
                break;
            }
            case Msg.State:
            {
                var p = Find(peer);
                if (p == null) return;
                ReadState(r, p);
                break;
            }
            case Msg.Hit:
            {
                int zid = r.ReadInt32();
                float dmg = r.ReadSingle();
                Vector3 point = NetIO.V(r), dir = NetIO.V(r);
                var src = (DamageSource)r.ReadByte();
                bool head = r.ReadBoolean();
                if (Zombies.TryGetValue(zid, out var z) && z != null) z.ApplyDamage(dmg, point, dir, src, head, peer);
                break;
            }
            case Msg.Explode:
            {
                Vector3 pos = NetIO.V(r);
                float radius = r.ReadSingle(), dmg = r.ReadSingle();
                var src = (DamageSource)r.ReadByte();
                Combat.Explode(pos, radius, dmg, src, false, false, true, peer);
                break;
            }
            case Msg.Area:
            {
                Vector3 pos = NetIO.V(r);
                float radius = r.ReadSingle(), dmg = r.ReadSingle(), stun = r.ReadSingle();
                Combat.Shockwave(pos, radius, dmg, stun, peer);
                break;
            }
            case Msg.ShotFx:
            {
                transport.Broadcast(raw, peer);
                PlayShotFx(r);
                break;
            }
            case Msg.BuildReq:
            {
                var kind = (BuildKind)r.ReadByte();
                Vector3 pos = NetIO.V(r);
                float rotY = r.ReadSingle();
                var go = BuildFactory.Create(kind, pos, Quaternion.Euler(0f, rotY, 0f));
                RegisterBuilding(go.GetComponent<Buildable>());
                break;
            }
            case Msg.BuildAct:
            {
                int id = r.ReadInt32();
                byte act = r.ReadByte();
                if (Buildings.TryGetValue(id, out var b) && b != null)
                {
                    if (act == 0) b.RepairFull();
                    else b.ApplyUpgrade();
                }
                break;
            }
            case Msg.SellReq:
            {
                int id = r.ReadInt32();
                if (id != HQNetId && Buildings.TryGetValue(id, out var b) && b != null) Destroy(b.gameObject);
                break;
            }
            case Msg.ExfilReq: RoundManager.I.StartExfil(); break;
            case Msg.StartRoundReq: RoundManager.I.SkipPrep(); break;
            case Msg.Bye: transport.Drop(peer); break;
        }
    }

    void ReadState(BinaryReader r, PlayerInfo p)
    {
        p.pos = NetIO.V(r);
        p.yaw = r.ReadSingle();
        p.pitch = r.ReadSingle();
        p.weapon = r.ReadSByte();
        p.flags = r.ReadByte();
        p.hp = r.ReadSingle();
        if (InGame && p.id != Net.LocalId)
        {
            if (p.avatar == null) p.avatar = RemoteAvatar.Create(p.id, p.name);
            p.avatar.SetState(p.pos, p.yaw, p.pitch, p.weapon, p.flags, p.hp);
        }
    }

    void WriteLocalState(BinaryWriter w)
    {
        var gm = GameManager.I;
        NetIO.W(w, gm.player.position);
        w.Write(gm.player.eulerAngles.y);
        w.Write(gm.Motor.Pitch);
        var cur = gm.Weapons.Current;
        w.Write((sbyte)(cur != null ? Array.IndexOf(WeaponDB.All, cur.def) : -1));
        byte flags = 0;
        if (gm.LocalDead) flags |= 1;
        if (gm.Weapons.IsAiming) flags |= 2;
        if (gm.Motor.Stance > 0) flags |= 4;   // o'tirgan — RemoteAvatar "Duck" animatsiyasi
        w.Write(flags);
        w.Write(gm.Health.HP);
    }

    void SendState() => transport.Send(0, NetIO.Pack(Msg.State, WriteLocalState));

    void SendSnapshot()
    {
        var rm = RoundManager.I;
        var gm = GameManager.I;
        var data = NetIO.Pack(Msg.Snapshot, w =>
        {
            w.Write(rm.Round);
            w.Write(rm.InCombat);
            w.Write(rm.PrepTimeLeft);
            w.Write((short)rm.Remaining);
            w.Write(rm.ExfilActive);
            w.Write(rm.ExfilTimeLeft);
            w.Write(gm.HQ.HP);
            w.Write((byte)gm.HQ.Level);
            w.Write(Mathf.Max(0f, PowerUp.InstaKillUntil - Time.time));

            w.Write((byte)Players.Count);
            foreach (var p in Players)
            {
                w.Write((byte)p.id);
                w.Write(p.name);
                if (p.id == Net.LocalId) WriteLocalState(w);
                else
                {
                    NetIO.W(w, p.pos); w.Write(p.yaw); w.Write(p.pitch); w.Write((sbyte)p.weapon); w.Write(p.flags); w.Write(p.hp);
                }
            }

            var zs = new List<KeyValuePair<int, Zombie>>();
            foreach (var kv in Zombies) if (kv.Value != null && !kv.Value.Dead) zs.Add(kv);
            w.Write((short)zs.Count);
            foreach (var kv in zs)
            {
                var z = kv.Value;
                w.Write(kv.Key);
                w.Write((byte)z.Def.kind);
                NetIO.W(w, z.transform.position);
                w.Write(z.transform.eulerAngles.y);
                w.Write(z.NetAnim);
                w.Write(z.NetSpeed);
            }

            var bs = new List<KeyValuePair<int, Buildable>>();
            foreach (var kv in Buildings) if (kv.Value != null && kv.Key != HQNetId && kv.Value.IsAlive) bs.Add(kv);
            w.Write((short)bs.Count);
            foreach (var kv in bs)
            {
                var b = kv.Value;
                w.Write(kv.Key);
                w.Write((byte)b.Def.kind);
                NetIO.W(w, b.transform.position);
                w.Write(b.transform.eulerAngles.y);
                w.Write((byte)b.Level);
                w.Write(b.HP);
                w.Write(b.MaxHP);
            }

            var ps = new List<KeyValuePair<int, PowerUp>>();
            foreach (var kv in PowerUps) if (kv.Value != null) ps.Add(kv);
            w.Write((short)ps.Count);
            foreach (var kv in ps)
            {
                w.Write(kv.Key);
                w.Write((byte)kv.Value.Type);
                NetIO.W(w, kv.Value.transform.position);
            }
        });
        transport.Broadcast(data);
    }

    public void RegisterZombie(Zombie z)
    {
        if (!Net.IsHost) return;
        z.NetId = nextZombieId++;
        Zombies[z.NetId] = z;
    }

    public void RegisterBuilding(Buildable b)
    {
        if (!Net.IsHost || b == null) return;
        b.NetId = nextBuildId++;
        Buildings[b.NetId] = b;
    }

    public void RegisterPowerUp(PowerUp p)
    {
        if (!Net.IsHost) return;
        p.NetId = nextPowerId++;
        PowerUps[p.NetId] = p;
    }

    // Zombi o'ldi (xostda) — hammaga xabar
    public void HostZombieDied(Zombie z, Vector3 dir, bool headshot)
    {
        if (!Net.IsHost) return;
        Zombies.Remove(z.NetId);
        transport.Broadcast(NetIO.Pack(Msg.ZombieDied, w => { w.Write(z.NetId); NetIO.W(w, dir); w.Write(headshot); }));
    }

    // Mukofot: o'q tekkizgan yoki o'ldirgan o'yinchiga ochko va XP
    public static void Reward(int playerId, int points, int xp, bool kill, bool headshot, ZombieKind kind, DamageSource src)
    {
        if (playerId == Net.LocalId || !Net.Online)
        {
            ApplyReward(points, xp, kill, headshot, kind, src);
            return;
        }
        I?.transport?.Send(playerId, NetIO.Pack(Msg.Reward, w =>
        {
            w.Write(points); w.Write(xp); w.Write(kill); w.Write(headshot); w.Write((byte)kind); w.Write((byte)src);
        }));
    }

    static void ApplyReward(int points, int xp, bool kill, bool headshot, ZombieKind kind, DamageSource src)
    {
        if (points > 0) Economy.I.Add(points);
        if (xp > 0) GameManager.I.Hero.AddXP(xp);
        if (!kill) return;
        Economy.I.Kills++;
        if (headshot) Economy.I.Headshots++;
        StoryManager.I?.OnKill(kind, src, headshot);
        if (src == DamageSource.Bullet || src == DamageSource.Melee)
        {
            HUD.Hitmarker(true);
            Sfx.Play2D(Sound.Kill, 0.4f);
        }
    }

    public void SendDamage(int playerId, float amount)
    {
        if (playerId == Net.LocalId) { GameManager.I.Health.TakeDamage(amount); return; }
        transport?.Send(playerId, NetIO.Pack(Msg.Damage, w => w.Write(amount)));
    }

    public void HostFx(byte kind, Vector3 pos, float radius, int except = -1)
    {
        if (!Net.IsHost) return;
        transport.Broadcast(NetIO.Pack(Msg.Fx, w => { w.Write(kind); NetIO.W(w, pos); w.Write(radius); }), except);
    }

    public void HostPowerTaken(PowerUp p)
    {
        if (!Net.IsHost) return;
        PowerUps.Remove(p.NetId);
        transport.Broadcast(NetIO.Pack(Msg.PowerTaken, w => { w.Write(p.NetId); w.Write((byte)p.Type); }));
    }

    public void HostRoundEnd(int income)
    {
        if (!Net.IsHost) return;
        transport.Broadcast(NetIO.Pack(Msg.RoundEnd, w => w.Write(income)));
    }

    public void HostGameOver(string reason)
    {
        if (!Net.IsHost) return;
        transport.Broadcast(NetIO.Pack(Msg.GameOver, w => w.Write(reason)));
    }

    public void HostExfilResult(int playerId, bool victory)
    {
        if (playerId == Net.LocalId)
        {
            if (victory) GameManager.I.Victory();
            else GameManager.I.GameOver("Vertolyot sizsiz uchib ketdi!");
            return;
        }
        transport?.Send(playerId, victory ? NetIO.Pack(Msg.Victory) : NetIO.Pack(Msg.GameOver, w => w.Write("Vertolyot sizsiz uchib ketdi!")));
    }

    void CheckAllDead()
    {
        if (GameManager.I.State != GameState.Playing) return;
        foreach (var p in Players)
        {
            bool dead = p.id == Net.LocalId ? GameManager.I.LocalDead : p.Dead;
            if (!dead) return;
        }
        const string reason = "Butun jamoa halok bo'ldi!";
        HostGameOver(reason);
        GameManager.I.GameOver(reason);
    }

    // Tirik o'yinchilar (xostda zombilar nishon tanlashi uchun)
    public static void LivingPlayers(List<(Transform t, IDamageable d)> list)
    {
        list.Clear();
        var gm = GameManager.I;
        if (!gm.LocalDead && gm.Health.IsAlive) list.Add((gm.player, gm.Health));
        if (I == null || !Net.IsHost) return;
        foreach (var p in I.Players)
            if (p.id != Net.LocalId && p.avatar != null && p.avatar.IsAlive) list.Add((p.avatar.transform, p.avatar));
    }

    static readonly List<(Transform t, IDamageable d)> tmpPlayers = new List<(Transform, IDamageable)>();

    public static bool NearestPlayer(Vector3 pos, out Transform t, out IDamageable d)
    {
        LivingPlayers(tmpPlayers);
        t = null;
        d = null;
        float best = float.MaxValue;
        foreach (var p in tmpPlayers)
        {
            float dist = (p.t.position - pos).sqrMagnitude;
            if (dist < best) { best = dist; t = p.t; d = p.d; }
        }
        return t != null;
    }

    public int PlayerCount => Net.Online ? Mathf.Max(1, Players.Count) : 1;

    // ================= Mijoz -> xost so'rovlari =================

    public void SendHit(Zombie z, float dmg, Vector3 point, Vector3 dir, DamageSource src, bool head) =>
        transport?.Send(0, NetIO.Pack(Msg.Hit, w => { w.Write(z.NetId); w.Write(dmg); NetIO.W(w, point); NetIO.W(w, dir); w.Write((byte)src); w.Write(head); }));

    public void SendExplode(Vector3 pos, float radius, float dmg, DamageSource src) =>
        transport?.Send(0, NetIO.Pack(Msg.Explode, w => { NetIO.W(w, pos); w.Write(radius); w.Write(dmg); w.Write((byte)src); }));

    public void SendArea(Vector3 pos, float radius, float dmg, float stun) =>
        transport?.Send(0, NetIO.Pack(Msg.Area, w => { NetIO.W(w, pos); w.Write(radius); w.Write(dmg); w.Write(stun); }));

    public void SendShotFx(Vector3 from, Vector3 to, int weapon)
    {
        if (transport == null || !InGame) return;
        var data = NetIO.Pack(Msg.ShotFx, w => { NetIO.W(w, from); NetIO.W(w, to); w.Write((byte)weapon); });
        if (Net.IsHost) transport.Broadcast(data);
        else transport.Send(0, data);
    }

    public void SendBuild(BuildKind kind, Vector3 pos, float rotY) =>
        transport?.Send(0, NetIO.Pack(Msg.BuildReq, w => { w.Write((byte)kind); NetIO.W(w, pos); w.Write(rotY); }));

    public void SendBuildAct(int id, byte act) => transport?.Send(0, NetIO.Pack(Msg.BuildAct, w => { w.Write(id); w.Write(act); }));
    public void SendSell(int id) => transport?.Send(0, NetIO.Pack(Msg.SellReq, w => w.Write(id)));
    public void SendExfil() => transport?.Send(0, NetIO.Pack(Msg.ExfilReq));
    public void SendStartRound() => transport?.Send(0, NetIO.Pack(Msg.StartRoundReq));

    // ================= Mijoz tomoni =================

    void HandleClient(Msg type, BinaryReader r)
    {
        switch (type)
        {
            case Msg.Welcome:
                Net.LocalId = r.ReadByte();
                InLobby = true;
                Status = null;
                break;
            case Msg.Lobby:
            {
                int n = r.ReadByte();
                var old = new Dictionary<int, PlayerInfo>();
                foreach (var p in Players) old[p.id] = p;
                Players.Clear();
                for (int i = 0; i < n; i++)
                {
                    int id = r.ReadByte();
                    string name = r.ReadString();
                    if (!old.TryGetValue(id, out var p)) p = new PlayerInfo { id = id };
                    p.name = name;
                    Players.Add(p);
                }
                foreach(var prev in old.Values)if(Find(prev.id)==null && prev.avatar!=null) Destroy(prev.avatar.gameObject);
                if (r.BaseStream.Position < r.BaseStream.Length) Kind=(SessionKind)r.ReadByte();
                break;
            }
            case Msg.Full:
                Status = "Qo'shilib bo'lmadi: " + r.ReadString();
                Shutdown();
                Net.Mode = NetMode.Offline;
                break;
            case Msg.Start:
                if(r.BaseStream.Position<r.BaseStream.Length){ArenaMap.Selection=r.ReadByte()%ArenaMap.Names.Length;LanRule=(ArenaRule)r.ReadByte();}
                InLobby = false;
                InGame = true;
                BeginSession();
                break;
            case Msg.ArenaFrame: if(Versus) ReadFrame(r); break;
            case Msg.ArenaMarker: if(Versus) HUD.Hitmarker(r.ReadBoolean()); break;
            case Msg.RelayStage:
                if(Relay) { RelayStage=r.ReadInt32(); if(RelayStage>=RelaySites.Length) FinishSession(); }
                break;
            case Msg.Snapshot: ApplySnapshot(r); break;
            case Msg.Reward:
            {
                int pts = r.ReadInt32(), xp = r.ReadInt32();
                bool kill = r.ReadBoolean(), head = r.ReadBoolean();
                var kind = (ZombieKind)r.ReadByte();
                var src = (DamageSource)r.ReadByte();
                ApplyReward(pts, xp, kill, head, kind, src);
                break;
            }
            case Msg.Damage: GameManager.I.Health.TakeDamage(r.ReadSingle()); break;
            case Msg.ZombieDied:
            {
                int id = r.ReadInt32();
                Vector3 dir = NetIO.V(r);
                bool head = r.ReadBoolean();
                if (Zombies.TryGetValue(id, out var z) && z != null) z.PuppetDie(dir, head);
                Zombies.Remove(id);
                break;
            }
            case Msg.ShotFx: PlayShotFx(r); break;
            case Msg.Fx:
            {
                byte kind = r.ReadByte();
                Vector3 pos = NetIO.V(r);
                float radius = r.ReadSingle();
                if (kind == 0) FX.Explosion(pos, radius);
                else if (kind == 1) Combat.ShockwaveFx(pos, radius);
                else if (kind == 2) AcidPool.Create(pos, 0f, true);
                break;
            }
            case Msg.PowerTaken:
            {
                int id = r.ReadInt32();
                var t = (PowerUpType)r.ReadByte();
                if (PowerUps.TryGetValue(id, out var p) && p != null) Destroy(p.gameObject);
                PowerUps.Remove(id);
                PowerUp.ApplyEffect(t);
                break;
            }
            case Msg.RoundEnd: RoundManager.I.ClientRoundEnd(r.ReadInt32()); break;
            case Msg.GameOver: GameManager.I.GameOver(r.ReadString()); break;
            case Msg.Victory: GameManager.I.Victory(); break;
        }
    }

    void PlayShotFx(BinaryReader r)
    {
        Vector3 from = NetIO.V(r), to = NetIO.V(r);
        int weapon = r.ReadByte();
        FX.Tracer(from, to, new Color(1f, 0.85f, 0.5f));
        Sound s = weapon < WeaponDB.All.Length ? WeaponDB.All[weapon].sound : Sound.Turret;
        Sfx.PlayAt(s, from, weapon < WeaponDB.All.Length ? 0.9f : 0.4f, UnityEngine.Random.Range(0.94f, 1.06f));
    }

    readonly HashSet<int> seen = new HashSet<int>();
    readonly List<int> toRemove = new List<int>();

    void ApplySnapshot(BinaryReader r)
    {
        var rm = RoundManager.I;
        var gm = GameManager.I;
        int round = r.ReadInt32();
        bool inCombat = r.ReadBoolean();
        float prep = r.ReadSingle();
        int remaining = r.ReadInt16();
        bool exfil = r.ReadBoolean();
        float exfilLeft = r.ReadSingle();
        float hqHp = r.ReadSingle();
        int hqLevel = r.ReadByte();
        float insta = r.ReadSingle();
        rm.NetApply(round, inCombat, prep, remaining, exfil, exfilLeft);
        gm.HQ.NetSet(hqLevel, hqHp, -1f);
        PowerUp.InstaKillUntil = insta > 0f ? Time.time + insta : 0f;

        // O'yinchilar
        int pc = r.ReadByte();
        seen.Clear();
        for (int i = 0; i < pc; i++)
        {
            int id = r.ReadByte();
            string name = r.ReadString();
            var p = Find(id);
            if (p == null) { p = new PlayerInfo { id = id, name = name }; Players.Add(p); }
            p.name = name;
            ReadState(r, p);
            seen.Add(id);
        }
        for (int i = Players.Count - 1; i >= 0; i--)
            if (!seen.Contains(Players[i].id))
            {
                if (Players[i].avatar != null) Destroy(Players[i].avatar.gameObject);
                Players.RemoveAt(i);
            }

        // Zombilar
        int zc = r.ReadInt16();
        seen.Clear();
        for (int i = 0; i < zc; i++)
        {
            int id = r.ReadInt32();
            var kind = (ZombieKind)r.ReadByte();
            Vector3 pos = NetIO.V(r);
            float yaw = r.ReadSingle();
            byte anim = r.ReadByte();
            float speed = r.ReadSingle();
            seen.Add(id);
            if (!Zombies.TryGetValue(id, out var z) || z == null)
            {
                z = ZombieFactory.Create(kind, pos, Mathf.Max(1, round));
                z.MakePuppet(id, yaw);
                Zombies[id] = z;
            }
            z.PuppetTarget(pos, yaw, anim, speed);
        }
        toRemove.Clear();
        foreach (var kv in Zombies) if (!seen.Contains(kv.Key)) toRemove.Add(kv.Key);
        foreach (var id in toRemove)
        {
            if (Zombies[id] != null) Destroy(Zombies[id].gameObject);
            Zombies.Remove(id);
        }

        // Binolar
        int bc = r.ReadInt16();
        seen.Clear();
        seen.Add(HQNetId);
        for (int i = 0; i < bc; i++)
        {
            int id = r.ReadInt32();
            var kind = (BuildKind)r.ReadByte();
            Vector3 pos = NetIO.V(r);
            float rotY = r.ReadSingle();
            int level = r.ReadByte();
            float hp = r.ReadSingle(), maxHp = r.ReadSingle();
            seen.Add(id);
            if (!Buildings.TryGetValue(id, out var b) || b == null)
            {
                var go = BuildFactory.Create(kind, pos, Quaternion.Euler(0f, rotY, 0f));
                b = go.GetComponent<Buildable>();
                b.NetId = id;
                Buildings[id] = b;
            }
            b.NetSet(level, hp, maxHp);
        }
        toRemove.Clear();
        foreach (var kv in Buildings) if (!seen.Contains(kv.Key)) toRemove.Add(kv.Key);
        foreach (var id in toRemove)
        {
            var b = Buildings[id];
            if (b != null)
            {
                FX.Burst(b.transform.position + Vector3.up, Vector3.up, new Color(0.4f, 0.35f, 0.3f), 30, 5f, 0.3f, 1f, 1.5f, 70f);
                Destroy(b.gameObject);
            }
            Buildings.Remove(id);
        }

        // Bonuslar
        int puc = r.ReadInt16();
        seen.Clear();
        for (int i = 0; i < puc; i++)
        {
            int id = r.ReadInt32();
            var t = (PowerUpType)r.ReadByte();
            Vector3 pos = NetIO.V(r);
            seen.Add(id);
            if (!PowerUps.TryGetValue(id, out var p) || p == null)
            {
                p = PowerUp.Spawn(t, pos - Vector3.up);
                p.NetId = id;
                PowerUps[id] = p;
            }
        }
        toRemove.Clear();
        foreach (var kv in PowerUps) if (!seen.Contains(kv.Key)) toRemove.Add(kv.Key);
        foreach (var id in toRemove)
        {
            if (PowerUps[id] != null) Destroy(PowerUps[id].gameObject);
            PowerUps.Remove(id);
        }
    }
}
