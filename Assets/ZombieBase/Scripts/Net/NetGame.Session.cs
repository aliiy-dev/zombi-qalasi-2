using System.Collections.Generic;
using System.IO;
using UnityEngine;

public enum SessionKind : byte { Zombies, Versus, Relay }

public partial class NetGame
{
    public SessionKind Kind { get; private set; }
    public ArenaRule LanRule {get;private set;}=ArenaRule.Bomb;
    static readonly ArenaRule[] LanRules={ArenaRule.Bomb,ArenaRule.TeamDeathmatch,ArenaRule.Hardpoint,ArenaRule.GunGame};
    public void CycleRule(){if(InLobby && Net.IsHost)LanRule=LanRules[(System.Array.IndexOf(LanRules,LanRule)+1)%LanRules.Length];}
    // CS rejimi (bomba): xost hisoblaydi, mijozlar kadrdan oladi
    public BombRound Bomb {get;private set;}
    readonly List<BombRound.Actor> bombActors=new List<BombRound.Actor>();
    public Vector3 Station=>new Vector3(new[]{0,-8,8}[station],0,new[]{-6,6,6}[station]);
    int station;
    float stationTime,controlTime;
    int controlling=-1;
    int WeaponFor(PlayerInfo p)=>Bomb!=null?(p.primary>=0?p.primary:Mathf.Max(0,p.pistol)):LanRule==ArenaRule.GunGame?Mathf.Clamp(p.kills,0,WeaponDB.All.Length-1):RifleIndex;
    int Goal=>LanRule==ArenaRule.Hardpoint?100:LanRule==ArenaRule.GunGame?WeaponDB.All.Length:ScoreLimit;
    void LocalGun(PlayerInfo p)
    {
        var weapons=GameManager.I.Weapons;
        if(Bomb!=null){BombRound.ApplyLoadout(weapons,p.pistol>=0?p.pistol:BombRound.DefaultPistol(Bomb.Attackers==p.team),p.primary);return;}
        weapons.Slots.Clear();weapons.Give(WeaponDB.All[WeaponFor(p)]);
    }
    void TickStation(float dt)
    {
        stationTime+=dt;
        if(stationTime>=45){station=(station+1)%3;stationTime=controlTime=0;}
        int mask=0;
        foreach(var p in Players)if(!p.away && p.hp>0 && (p.pos-Station).sqrMagnitude<14)mask|=1<<p.team;
        int team=mask==1?0:mask==2?1:-1;
        if(team!=controlling){controlling=team;controlTime=0;}
        if(team<0)return;
        controlTime+=dt;if(controlTime>=1){controlTime-=1;TeamScore[team]++;}
    }
    public int Capacity => Kind == SessionKind.Versus ? 10 : 4;
    public bool Versus => InGame && Kind == SessionKind.Versus;
    public bool Relay => InGame && Kind == SessionKind.Relay;
    public readonly int[] TeamScore = new int[2];
    public float MatchSeconds { get; private set; }
    public bool SessionOver { get; private set; }
    public int RelayStage { get; private set; }
    public float RelayProgress { get; private set; }
    public static readonly Vector3[] RelaySites = { new Vector3(0,0,-6), new Vector3(0,0,18), new Vector3(-20,0,30) };
    public static readonly string[] RelayTasks = { "Radioga yetib boring", "Uzatkichni tiklang", "Jamoa bilan evakuatsiyaga yeting" };
    public string SessionTitle => Kind == SessionKind.Versus ? "5v5 "+OfflineMatch.RuleNames[(int)LanRule] : Kind == SessionKind.Relay ? "Special Ops — Aloqa" : "Zombies";
    float tick;
    const int RifleIndex = 7;
    const int ScoreLimit = 30;
    public int LocalTeam => Find(Net.LocalId)?.team ?? 0;
    public void Host(SessionKind kind) { Kind = kind; Host(); }

    void BeginSession()
    {
        var gm = GameManager.I;
        gm.StartGame();
        if (Kind == SessionKind.Zombies) return;
        MatchSeconds = 300;
        if (Relay) { RoundManager.I.SkipPrep(); return; }
        RoundManager.I.enabled = gm.Build.enabled = gm.Interactor.enabled = gm.Hero.enabled = false;
        StoryManager.I.enabled = false;
        ArenaMap.Prepare(gm);
        gm.Weapons.Slots.Clear();
        gm.Weapons.Give(WeaponDB.All[RifleIndex]);
        for (int i=0; i<Players.Count; i++){var p=Players[i];p.team=i%2;p.slot=i/2;}
        Bomb=null;
        if(LanRule==ArenaRule.Bomb)
        {
            Bomb=new BombRound();
            BombRound.Active=Bomb;BombRound.LocalId=Net.LocalId;BombRound.LocalTeam=LocalTeam;BombRound.BuyHandler=RequestBuy;
            GunDrop.Clear();
            foreach(var p in Players){p.pistol=BombRound.DefaultPistol(Bomb.Attackers==p.team);p.primary=-1;p.armor=false;}
            Bomb.Begin(BombActors());
        }
        else if(BombRound.Active!=null)BombRound.Active=null;
        foreach(var p in Players) SpawnFighter(p);
        Debug.Log($"[Versus] roster={Players.Count} blue={(Players.Count+1)/2} red={Players.Count/2}");
    }

    void SpawnFighter(PlayerInfo p)
    {
        bool south=Bomb!=null?Bomb.Attackers==p.team:p.team==0;
        p.pos=ArenaMap.Spawn(south,p.slot) + Vector3.up*0.12f;
        p.hp=100; p.life++; p.mag=WeaponDB.All[WeaponFor(p)].magSize;
        p.yaw=south?0:180; p.use=false; p.shotReady=Time.unscaledTime+0.5f;
        p.lastPose=Time.unscaledTime; p.reloading=0;
        if (p.id==Net.LocalId) ApplyLocalSpawn(p);
    }

    void ApplyLocalSpawn(PlayerInfo p)
    {
        var gm=GameManager.I;
        var cc=gm.player.GetComponent<CharacterController>();
        cc.enabled=false; gm.player.position=p.pos; cc.enabled=true;
        gm.Motor.SetLook(p.yaw,0);
        gm.SetArenaHealth(100); LocalGun(p);
    }

    public void EndTestOnClock(){if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-session-check")>=0) MatchSeconds=0;}
    void SessionTick()
    {
        float dt=Time.unscaledDeltaTime;
        if (Net.IsHost && !SessionOver)
        {
            if(Bomb==null)MatchSeconds=Mathf.Max(0,MatchSeconds-dt);
            else BombHostTick(dt);
            foreach(var p in Players)
            {
                if(p.away)continue;
                if(Bomb==null && p.hp<=0 && Time.unscaledTime>=p.returnAt) SpawnFighter(p);
                if(p.reloading>0 && Time.unscaledTime>=p.reloading)
                { p.mag=WeaponDB.All[WeaponFor(p)].magSize; p.reloading=0; }
            }
            if(LanRule==ArenaRule.Hardpoint)TickStation(dt);
            if(Bomb!=null){if(Bomb.State==BombRound.Phase.MatchOver)FinishSession();}
            else if(MatchSeconds<=0 || TeamScore[0]>=Goal || TeamScore[1]>=Goal) FinishSession();
        }
        tick-=dt;
        if(tick>0) return;
        tick=0.05f;
        var local=Find(Net.LocalId);
        if(local==null) return;
        var gm=GameManager.I;
        if(local.hp>0 && !SessionOver)
        {
            if(Net.IsHost)
            {local.pos=gm.player.position; local.yaw=gm.player.eulerAngles.y; local.pitch=gm.Motor.Pitch; local.crouch=gm.Motor.Stance>0;}
            else transport.Send(0,NetIO.Pack(Msg.ArenaPose,w=>{
                w.Write(local.life); NetIO.W(w,gm.player.position); w.Write(gm.player.eulerAngles.y); w.Write(gm.Motor.Pitch);
                w.Write(LocalUse); w.Write(gm.Motor.Stance>0);
            }));
        }
        if(Net.IsHost) transport.Broadcast(NetIO.Pack(Msg.ArenaFrame,WriteFrame));
    }

    void WriteFrame(BinaryWriter w)
    {
        w.Write(SessionOver); w.Write(MatchSeconds); w.Write(TeamScore[0]); w.Write(TeamScore[1]);
        w.Write(station);w.Write(Players.Count);
        foreach(var p in Players)
        {
            w.Write(p.id);w.Write(p.away); w.Write(p.team); w.Write(p.life); w.Write(p.hp); w.Write(p.kills);
            NetIO.W(w,p.pos); w.Write(p.yaw); w.Write(p.pitch); w.Write(p.crouch||p.use);
        }
        if(Bomb==null)return;
        var b=Bomb;
        w.Write((byte)b.State);w.Write(b.Clock);w.Write(b.Elapsed);w.Write(b.Round);w.Write(b.Wins[0]);w.Write(b.Wins[1]);
        w.Write(b.Site);w.Write(b.Worker);w.Write(b.Carrier);w.Write(b.Progress);w.Write(b.Dropped);NetIO.W(w,b.BombPos);
        w.Write(b.LastWinner);w.Write(b.LastReason);
        w.Write(Players.Count);
        foreach(var p in Players){w.Write(p.id);w.Write(b.GetMoney(p.id));w.Write(p.pistol);w.Write(p.primary);w.Write(p.armor);}
        int drops=0;foreach(var d in GunDrop.All)if(d!=null)drops++;
        w.Write(drops);
        foreach(var d in GunDrop.All)if(d!=null){w.Write(d.Id);w.Write(d.Weapon);NetIO.W(w,d.transform.position);}
    }

    void ReadFrame(BinaryReader r)
    {
        bool done=r.ReadBoolean(); MatchSeconds=r.ReadSingle(); TeamScore[0]=r.ReadInt32(); TeamScore[1]=r.ReadInt32();
        station=r.ReadInt32(); int count=r.ReadInt32();
        for(int i=0;i<count;i++)
        {
            int id=r.ReadInt32();bool away=r.ReadBoolean();int team=r.ReadInt32(), life=r.ReadInt32();
            float hp=r.ReadSingle(); int kills=r.ReadInt32();
            Vector3 pos=NetIO.V(r); float yaw=r.ReadSingle(), pitch=r.ReadSingle(); bool low=r.ReadBoolean();
            var p=Find(id);
            if(p==null) continue;
            bool born=life!=p.life;bool gunChanged=LanRule==ArenaRule.GunGame && kills!=p.kills;p.away=away;
            p.team=team; p.life=life; p.hp=hp; p.pos=pos; p.yaw=yaw; p.pitch=pitch; p.kills=kills; p.crouch=low;
            if(id==Net.LocalId)
            {
                if(born) ApplyLocalSpawn(p);else if(gunChanged)LocalGun(p);
                GameManager.I.SetArenaHealth(hp);
            }
            else DrawFighter(p);
        }
        if(Bomb!=null)
        {
            var b=Bomb;var old=b.State;
            b.State=(BombRound.Phase)r.ReadByte();b.Clock=r.ReadSingle();b.Elapsed=r.ReadSingle();b.Round=r.ReadInt32();
            b.Wins[0]=r.ReadInt32();b.Wins[1]=r.ReadInt32();
            b.Site=r.ReadInt32();b.Worker=r.ReadInt32();b.Carrier=r.ReadInt32();b.Progress=r.ReadSingle();b.Dropped=r.ReadBoolean();b.BombPos=NetIO.V(r);
            b.LastWinner=r.ReadInt32();b.LastReason=r.ReadString();
            int n=r.ReadInt32();
            for(int i=0;i<n;i++)
            {
                int id=r.ReadInt32(),money=r.ReadInt32(),pistol=r.ReadInt32(),primary=r.ReadInt32();bool armor=r.ReadBoolean();
                b.Money[id]=money;
                var p=Find(id);if(p==null)continue;
                bool changed=p.pistol!=pistol||p.primary!=primary;
                p.pistol=pistol;p.primary=primary;p.armor=armor;
                if(id==Net.LocalId){if(changed)LocalGun(p);}
                else DrawFighter(p);
            }
            int dropCount=r.ReadInt32();
            var dropList=new List<(int,int,Vector3)>();
            for(int i=0;i<dropCount;i++)dropList.Add((r.ReadInt32(),r.ReadInt32(),NetIO.V(r)));
            GunDrop.Sync(dropList);
            BombRound.LocalTeam=LocalTeam;
            if(old!=b.State)OnBombState(old,b.State);
        }
        if(done && !SessionOver) FinishSession();
    }

    void DrawFighter(PlayerInfo p)
    {
        if(p.away){if(p.avatar!=null)p.avatar.gameObject.SetActive(false);return;}
        if(p.avatar!=null)p.avatar.gameObject.SetActive(true);
        if(p.avatar==null) p.avatar=RemoteAvatar.Create(p.team,p.name);
        p.avatar.SetState(p.pos,p.yaw,p.pitch,WeaponFor(p),(byte)(p.hp<=0?1:(p.use||p.crouch?16:0)),p.hp);
    }

    void ReadPose(PlayerInfo p,BinaryReader r)
    {
        int life=r.ReadInt32(); Vector3 pos=NetIO.V(r);
        float yaw=r.ReadSingle(), pitch=r.ReadSingle();
        bool use=r.BaseStream.Position<r.BaseStream.Length && r.ReadBoolean();
        bool low=r.BaseStream.Position<r.BaseStream.Length && r.ReadBoolean();
        if(p.hp<=0 || life!=p.life || !float.IsFinite(pos.sqrMagnitude) || !float.IsFinite(yaw) || !float.IsFinite(pitch)) return;
        float dt=Mathf.Clamp(Time.unscaledTime-p.lastPose,0.02f,0.75f);
        p.lastPose=Time.unscaledTime;
        p.pos=Vector3.MoveTowards(p.pos,pos,dt*14f+0.08f);
        p.yaw=yaw; p.pitch=Mathf.Clamp(pitch,-88,88); p.use=use; p.crouch=low; DrawFighter(p);
    }

    public void RequestShot(Vector3 direction,bool melee=false)
    {
        var p=Find(Net.LocalId);
        if(!Versus || p==null || SessionOver) return;
        var held=GameManager.I.Weapons.Current;
        int gun=held!=null?System.Array.IndexOf(WeaponDB.All,held.def):-1;
        Vector3 eye=GameManager.I.Weapons.cam.position;
        if(Net.IsHost) ResolveShot(p,p.life,direction,melee,gun,eye);
        else transport.Send(0,NetIO.Pack(Msg.ArenaShot,w=>{w.Write(p.life);NetIO.W(w,direction);w.Write(melee);w.Write((sbyte)gun);NetIO.W(w,eye);}));
    }

    public void RequestReload()
    {
        var p=Find(Net.LocalId);
        if(p==null || !Versus) return;
        if(Net.IsHost) Reload(p); else transport.Send(0,NetIO.Pack(Msg.ArenaReload));
    }

    void Reload(PlayerInfo p)
    {
        if(p.hp>0 && p.mag<WeaponDB.All[WeaponFor(p)].magSize && p.reloading==0)
            p.reloading=Time.unscaledTime+WeaponDB.All[WeaponFor(p)].reloadTime;
    }

    void ResolveShot(PlayerInfo p,int life,Vector3 dir,bool melee,int held=-1,Vector3? eye=null)
    {
        if(SessionOver || p.hp<=0 || p.life!=life || !float.IsFinite(dir.sqrMagnitude) || dir.sqrMagnitude<0.9f ||
            Time.unscaledTime+0.012f<p.shotReady || (Bomb!=null && Bomb.Frozen) || (!melee && Bomb==null && (p.mag<=0 || p.reloading>0))) return;
        var gun=WeaponDB.All[WeaponFor(p)];
        if(Bomb!=null && held>=0 && (held==p.pistol || held==p.primary)) gun=WeaponDB.All[held];
        dir.Normalize();
        p.shotReady=Time.unscaledTime+(melee?0.55f:1f/gun.fireRate);
        if(!melee) p.mag--;
        Vector3 origin=p.pos+Vector3.up*1.5f;
        // O'yinchining haqiqiy ko'zi (o'tirganda pastroq); joyidan juda uzoq bo'lsa ishonilmaydi
        if(eye.HasValue && float.IsFinite(eye.Value.sqrMagnitude) && (eye.Value-(p.pos+Vector3.up*1.2f)).sqrMagnitude<1.6f*1.6f) origin=eye.Value;
        float best=melee?2.4f:gun.range;
        if(Physics.Raycast(origin,dir,out var wall,best,Layers.WorldMask|Layers.BuildingMask,QueryTriggerInteraction.Ignore)) best=wall.distance;
        PlayerInfo victim=null;bool head=false;
        foreach(var other in Players)
        {
            if(other.away || other.id==p.id || other.hp<=0) continue;
            Vector3 offset=other.pos+Vector3.up*1.05f-origin;
            float t=Vector3.Dot(offset,dir);
            Vector3 miss=offset-t*dir;
            if(t<=0 || t>=best || new Vector2(miss.x,miss.z).sqrMagnitude>0.38f*0.38f || Mathf.Abs(miss.y)>0.85f) continue;
            best=t; victim=other; head=miss.y>WeaponController.HeadLine-1.05f;
        }
        var fx=NetIO.Pack(Msg.ShotFx,w=>{NetIO.W(w,origin);NetIO.W(w,origin+dir*best);w.Write((byte)WeaponFor(p));});
        transport.Broadcast(fx,p.id);
        if(p.id!=Net.LocalId) FX.Tracer(origin,origin+dir*best,Color.yellow);
        if(victim==null || victim.team==p.team) return;
        float damage=melee?100:gun.damage*(head?gun.headMult:1f);
        if(Bomb!=null && victim.armor && !head && !melee) damage*=0.65f;
        victim.hp=Mathf.Max(0,victim.hp-damage);
        if(victim.id==Net.LocalId) GameManager.I.SetArenaHealth(victim.hp);
        if(victim.hp<=0)
        {
            p.kills++;victim.returnAt=Time.unscaledTime+3;victim.use=false;
            if(Bomb!=null){Bomb.OnKill(p.id);HostDrop(victim);}
            else if(LanRule==ArenaRule.GunGame)
            {
                TeamScore[p.team]=Mathf.Max(TeamScore[p.team],p.kills);p.mag=WeaponDB.All[WeaponFor(p)].magSize;p.reloading=0;
                if(p.id==Net.LocalId)LocalGun(p);
            }
            else if(LanRule!=ArenaRule.Hardpoint)TeamScore[p.team]++;
        }
        if(p.id==Net.LocalId) HUD.Hitmarker(victim.hp<=0);
        else transport.Send(p.id,NetIO.Pack(Msg.ArenaMarker,w=>w.Write(victim.hp<=0)));
        if(victim.id!=Net.LocalId) DrawFighter(victim);
    }

    void FinishSession()
    {
        if(SessionOver) return;
        SessionOver=true; GameManager.I.Pause(); Cursor.lockState=CursorLockMode.None; Cursor.visible=true;
        Debug.Log($"[Session] END {TeamScore[0]}-{TeamScore[1]}");
    }

    void RelayTick()
    {
        if(!Net.IsHost || SessionOver || GameManager.I.State==GameState.GameOver) return;
        Vector3 site=RelaySites[RelayStage];
        bool ready=true;
        foreach(var p in Players)
        {
            Vector3 pos=p.id==0?GameManager.I.player.position:p.pos;
            if(Vector3.Distance(pos,site)>5.5f || (p.id==0?GameManager.I.LocalDead:p.Dead)) ready=false;
        }
        if(ready) RelayProgress+=Time.deltaTime;
        if(RelayProgress<3) return;
        RelayProgress=0; RelayStage++;
        if(RelayStage==RelaySites.Length) FinishSession();
        transport.Broadcast(NetIO.Pack(Msg.RelayStage,w=>w.Write(RelayStage)));
    }

    // ================= CS rejimi (bomba) =================
    public static bool TestUse;   // avtotest: G tugmasi bosilgandek
    bool LocalUse=>TestUse || BombRound.LocalUseHeld();

    List<BombRound.Actor> BombActors()
    {
        bombActors.Clear();
        foreach(var p in Players)
        {
            bool local=p.id==Net.LocalId;
            if(local) p.use=LocalUse;
            Vector3 pos=local && InGame?GameManager.I.player.position:p.pos;
            bombActors.Add(new BombRound.Actor{id=p.id,team=p.team,alive=!p.away && p.hp>0,use=p.use,pos=pos});
        }
        return bombActors;
    }

    void BombHostTick(float dt)
    {
        var old=Bomb.State;
        bool restart=Bomb.Tick(dt,BombActors(),ArenaMap.Sites);
        HostPickups();
        TeamScore[0]=Bomb.Wins[0];TeamScore[1]=Bomb.Wins[1];
        BombRound.LocalTeam=LocalTeam;
        if(old!=Bomb.State)OnBombState(old,Bomb.State);
        if(restart)NewBombRound();
    }

    void OnBombState(BombRound.Phase old,BombRound.Phase now)
    {
        var b=Bomb;
        if(now==BombRound.Phase.Planted)HUD.Announce("BOMBA QO'YILDI",new Color(1f,0.4f,0.1f));
        if(now==BombRound.Phase.Freeze && b.Round==BombRound.Half)HUD.Announce("TOMONLAR ALMASHDI",Color.white);
        if(now!=BombRound.Phase.Ended)return;
        bool won=b.LastWinner==LocalTeam;
        HUD.Announce(won?"RAUND SIZNIKI":"RAUND YUTQAZILDI",won?new Color(0.3f,0.75f,1f):new Color(1f,0.25f,0.2f));
        HUD.Message(b.LastReason);
        Debug.Log($"[Bomb] ROUND {b.Round+1} winner={b.LastWinner} reason={b.LastReason} score={b.Wins[0]}-{b.Wins[1]}");
        if(b.LastReason!="Bomba portladi")return;
        FX.Explosion(b.BombPos,BombRound.BlastRadius*0.5f);
        Sfx.PlayAt(Sound.Explosion,b.BombPos,1f);
        if(!Net.IsHost)return;
        foreach(var p in Players)
        {
            Vector3 pos=p.id==Net.LocalId?GameManager.I.player.position:p.pos;
            if(p.hp<=0 || (pos-b.BombPos).sqrMagnitude>=BombRound.BlastRadius*BombRound.BlastRadius)continue;
            p.hp=0;p.use=false;HostDrop(p);
            if(p.id==Net.LocalId)GameManager.I.SetArenaHealth(0);
        }
    }

    // Yangi raund: o'lganlar (yoki yarim vaqtda hamma) faqat to'pponcha bilan qaytadi
    void NewBombRound()
    {
        bool half=Bomb.Round==BombRound.Half;
        GunDrop.Clear();
        foreach(var p in Players)
        {
            if(p.away)continue;
            if(p.hp<=0 || half){p.primary=-1;p.armor=false;p.pistol=BombRound.DefaultPistol(Bomb.Attackers==p.team);}
            SpawnFighter(p);
        }
    }

    // O'lgan o'yinchi qurolini tashlaydi (asosiy, bo'lmasa to'pponcha)
    void HostDrop(PlayerInfo p)
    {
        int w=GunDrop.DropOf(p.pistol,p.primary);
        if(w<0)return;
        Vector3 pos=p.id==Net.LocalId?GameManager.I.player.position:p.pos;
        GunDrop.Spawn(w,pos);
        if(w==p.primary)p.primary=-1;else p.pistol=-1;
    }

    // Qurol olish: bo'sh uyachaga avtomatik, E bosilganda almashtirish
    void HostPickups()
    {
        foreach(var p in Players)
        {
            bool press=p.use && !p.lastUse; p.lastUse=p.use;
            if(p.away || p.hp<=0)continue;
            Vector3 pos=p.id==Net.LocalId?GameManager.I.player.position:p.pos;
            int pistol=p.pistol<0?BombRound.DefaultPistol(Bomb.Attackers==p.team):p.pistol;
            if(!GunDrop.TryTake(pos,press,ref pistol,ref p.primary))continue;
            p.pistol=pistol;
            if(p.id==Net.LocalId){LocalGun(p);HUD.Message(WeaponDB.All[WeaponFor(p)].name+" olindi");}
        }
    }

    void DoBuy(PlayerInfo p,int item)
    {
        if(Bomb==null || p==null || p.hp<=0 || SessionOver)return;
        if(Bomb.TryBuy(p.id,item,Bomb.Attackers==p.team,ref p.pistol,ref p.primary,ref p.armor) && p.id==Net.LocalId)LocalGun(p);
    }

    public bool RequestBuy(int item)
    {
        var p=Find(Net.LocalId);
        if(Bomb==null || p==null || p.hp<=0)return false;
        if(Net.IsHost){int before=Bomb.GetMoney(p.id);DoBuy(p,item);return Bomb.GetMoney(p.id)!=before;}
        transport.Send(0,NetIO.Pack(Msg.ArenaBuy,w=>w.Write((byte)item)));
        return true;
    }
    public bool LocalArmor=>Find(Net.LocalId)?.armor??false;
}
