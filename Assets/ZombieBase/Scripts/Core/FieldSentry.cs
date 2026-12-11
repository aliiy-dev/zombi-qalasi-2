using UnityEngine;

public sealed class FieldSentry : MonoBehaviour
{
    float expires,next;
    static float ready;
    public static string Status=>Time.time>=ready?"Q • Sentry":$"Sentry {Mathf.CeilToInt(ready-Time.time)}s";
    public static void ResetRound(){ready=0;}
    public static void Deploy(GameManager gm)
    {
        if(Time.time<ready)return;
        ready=Time.time+40;
        var go=new GameObject("Sentry");go.transform.position=OfflineMatch.Ground(gm.player.position+gm.player.forward*1.8f);
        var metal=GameAssets.Metal(Color.gray);
        Shapes.Make(PrimitiveType.Cylinder,go.transform,Vector3.up*0.3f,new Vector3(0.85f,0.3f,0.85f),metal);
        Shapes.Make(PrimitiveType.Cube,go.transform,Vector3.up*0.85f,new Vector3(0.55f,0.45f,0.75f),metal);
        go.AddComponent<FieldSentry>().expires=Time.time+12;
    }
    void Update()
    {
        var match=OfflineMatch.Current;
        if(match==null || match.Finished || Time.time>expires){Destroy(gameObject);return;}
        if(Time.time<next || GameManager.I.State!=GameState.Playing)return;
        next=Time.time+0.4f;
        var origin=transform.position+Vector3.up;
        foreach(var bot in match.Soldiers)
        {
            if(bot.Team!=1 || !bot.Alive)continue;
            var end=bot.transform.position+Vector3.up;
            if(Vector3.Distance(origin,end)>18)continue;
            if(Physics.Linecast(origin,end,out var hit,Layers.WorldMask|Layers.BuildingMask) && hit.transform!=bot.transform)continue;
            FX.Tracer(origin,end,Color.cyan);Sfx.PlayAt(Sound.Turret,origin,0.35f);bot.Hit(18,null);break;
        }
    }
}
