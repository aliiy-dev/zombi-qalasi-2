using System.Collections.Generic;
using UnityEngine;

public sealed class ObjectiveMatch : MonoBehaviour
{
    public static ObjectiveMatch Current {get;private set;}
    public Vector3 Goal {get;private set;}
    public string Caption {get;private set;}
    OfflineMatch match;
    readonly Vector3[] sites={new Vector3(-8,0,-6),new Vector3(0,0,7),new Vector3(8,0,-4)};
    readonly int[] owners={-1,-1,-1};
    readonly float[] influence=new float[3];
    readonly Dictionary<int,int> individual=new Dictionary<int,int>();
    readonly List<(GameObject item,int team)> tags=new List<(GameObject,int)>();
    GameObject marker;
    float tick, progress, fuse, elapsed;
    int site, round;
    bool planted; Transform carrier;
    public static void Begin(OfflineMatch arena)
    {
        var rules=arena.gameObject.AddComponent<ObjectiveMatch>();
        Current=rules;rules.match=arena;rules.Goal=OfflineMatch.Ground(rules.sites[0]);
        rules.marker=Shapes.Make(PrimitiveType.Cylinder,rules.transform,Vector3.zero,new Vector3(3,0.05f,3),GameAssets.Lit(Color.cyan));
        rules.marker.SetActive(OfflineMatch.Rule!=ArenaRule.FreeForAll && OfflineMatch.Rule!=ArenaRule.KillConfirmed);
        rules.marker.transform.position=rules.Goal;
    }
    void OnDestroy(){if(Current==this)Current=null;}
    public void OnKill(int team,ArenaSoldier attacker,Vector3 position)
    {
        if(match.Finished)return;
        if(OfflineMatch.Rule==ArenaRule.FreeForAll)
        {
            int id=attacker==null?0:match.Soldiers.IndexOf(attacker)+1;
            individual.TryGetValue(id,out int kills);individual[id]=++kills;
            match.Score[id==0?0:1]=Mathf.Max(match.Score[id==0?0:1],kills);
            if(kills>=15)match.FinishObjective(id==0?0:1);
        }
        else if(OfflineMatch.Rule==ArenaRule.KillConfirmed)
        {
            var item=Shapes.Make(PrimitiveType.Cube,transform,Vector3.zero,new Vector3(0.45f,0.6f,0.22f),
                GameAssets.Lit(team==0?Color.cyan:Color.red));
            item.transform.position=position+Vector3.up*0.5f;tags.Add((item,team));
        }
    }
    bool Near(Vector3 p,Vector3 point,float distance)=> (p-point).sqrMagnitude<distance*distance;
    int Control(Vector3 p,float distance)
    {
        var gm=GameManager.I;
        bool blue=!gm.LocalDead && Near(gm.player.position,p,distance),red=false;
        foreach(var b in match.Soldiers)
            if(b.Alive && Near(b.transform.position,p,distance)){if(b.Team==0)blue=true;else red=true;}
        return blue==red?-1:blue?0:1;
    }
    void Add(int team,int points,int limit)
    {
        match.Score[team]+=points;
        if(match.Score[team]>=limit)match.FinishObjective(team);
    }
    void NextRound(int winner)
    {
        Add(winner,1,4);round++;planted=false;progress=fuse=elapsed=0;site=(site+1)%3;
        carrier=null;if(!match.Finished)match.ResetTeams();
    }
    void Update()
    {
        if(match.Finished || GameManager.I.State!=GameState.Playing)return;
        float dt=Time.deltaTime;elapsed+=dt;tick+=dt;
        Goal=OfflineMatch.Ground(sites[site]);marker.transform.position=Goal+Vector3.up*0.04f;
        int control=Control(Goal,3.5f);
        if(OfflineMatch.RoundBased)
        {
            bool blue=!GameManager.I.LocalDead,red=false;
            foreach(var bot in match.Soldiers)if(bot.Alive){if(bot.Team==0)blue=true;else red=true;}
            if(!red || (!blue && !(OfflineMatch.Rule==ArenaRule.SearchDestroy && planted && round%2==0)))
            {NextRound(red?1:0);return;}
        }
        switch(OfflineMatch.Rule)
        {
            case ArenaRule.FreeForAll: Caption="Yakka hisob • 15 gacha"; break;
            case ArenaRule.KillConfirmed:
                Caption="Raqib jetonini olib ochko to'plang";
                for(int i=tags.Count-1;i>=0;i--)
                {
                    var tag=tags[i];int collector=Control(tag.item.transform.position,1.8f);
                    if(collector<0)continue;
                    Destroy(tag.item);tags.RemoveAt(i);
                    if(collector==tag.team)Add(collector,1,20);
                }
                if(tags.Count>0)Goal=tags[0].item.transform.position;
                break;
            case ArenaRule.Domination:
                for(int i=0;i<3;i++)
                {
                    int team=Control(sites[i],3.8f);
                    if(team>=0)influence[i]=Mathf.Clamp(influence[i]+(team==0?dt:-dt),-3,3);
                    if(Mathf.Abs(influence[i])>=3)owners[i]=influence[i]>0?0:1;
                    if(tick>=3 && owners[i]>=0)Add(owners[i],1,60);
                }
                if(tick>=3){tick=0;site=(site+1)%3;}
                Caption=$"Bayroqlar A / B / C: {Owner(0)}   {Owner(1)}   {Owner(2)}";break;
            case ArenaRule.SearchDestroy:
                int attack=round%2;
                if(!planted)
                {
                    progress=control==attack?progress+dt:0;
                    if(progress>=3){planted=true;fuse=25;progress=0;}
                    else if(elapsed>55)NextRound(1-attack);
                }
                else
                {
                    fuse-=dt;progress=control==1-attack?progress+dt:0;
                    if(progress>=4)NextRound(1-attack);else if(fuse<=0)NextRound(attack);
                }
                Caption=planted?$"Terminal faol • bekor qilish • {fuse:0} s":$"{(attack==0?"Ko'k":"Qizil")} terminalni faollashtiradi";
                break;
            case ArenaRule.KnockOut:
            case ArenaRule.Rescue:
                bool rescue=OfflineMatch.Rule==ArenaRule.Rescue;
                int attackers=round%2;
                if(carrier!=null)
                {
                    var holder=carrier.GetComponent<ArenaSoldier>();
                    bool alive=holder!=null?holder.Alive:!GameManager.I.LocalDead;
                    if(!alive)carrier=null;
                    else
                    {
                        int team=holder!=null?holder.Team:0;
                        Goal=match.Spawn(team,2);marker.transform.position=carrier.position+Vector3.up*2;
                        if(Near(carrier.position,Goal,3)){NextRound(team);return;}
                    }
                }
                if(carrier==null)
                {
                    if(!GameManager.I.LocalDead && (!rescue || attackers==0) && Near(GameManager.I.player.position,Goal,2))carrier=GameManager.I.player;
                    foreach(var bot in match.Soldiers)if(carrier==null && bot.Alive && (!rescue || bot.Team==attackers) && Near(bot.transform.position,Goal,2))carrier=bot.transform;
                }
                Caption=carrier!=null?"Tashuvchini evakuatsiyaga olib boring":rescue?"Guruh a'zosini evakuatsiya qiling":"Paketni olib bazaga qayting";
                if(elapsed>60)NextRound(rescue?1-attackers:control<0?round%2:control);
                break;
            case ArenaRule.Headquarters:
                if(control>=0 && tick>=1){Add(control,1,75);tick=0;}
                if(elapsed>=35){elapsed=0;site=(site+1)%3;}
                Caption="Shtabni egallang va himoya qiling";break;
        }
    }
    string Owner(int i)=>owners[i]<0?"—":owners[i]==0?"KO'K":"QIZIL";
}
