using System;
using System.Collections;
using UnityEngine;

public sealed class OperationsCheck : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string[] args=Environment.GetCommandLineArgs();
        if(Array.IndexOf(args,"-session-check")>=0 || Array.IndexOf(args,"-operations-check")>=0)
            new GameObject("Release check").AddComponent<OperationsCheck>();
    }
    static void End(bool ok,string message)
    {
        Debug.Log("[OpsCheck] "+(ok?"PASS ":"FAIL ")+message);
        Application.Quit(ok?0:2);
    }
    IEnumerator Start()
    {
        yield return null;
        var args=Environment.GetCommandLineArgs();var gm=GameManager.I;var net=NetGame.I;
        if(Array.IndexOf(args,"-operations-check")>=0)
        {
            int index=Array.IndexOf(args,"-mission");
            int mission=index<0?0:int.Parse(args[index+1]);
            Operation.Begin(gm,mission,false,false);
            var op=Operation.Current;
            if(mission<0)
            {
                var plates=FindObjectsByType<RangePlate>(FindObjectsSortMode.None);
                if(plates.Length>0)plates[0].Hit();
                End(plates.Length==3 && op.TaskText.Contains("1"),op.TaskText);yield break;
            }
            Time.timeScale=4;
            float limit=Time.realtimeSinceStartup+30;
            while(!OfflineMatch.Current.Finished && Time.realtimeSinceStartup<limit)
            {
                Teleport(gm,op.Site);
                if(op.Stage==1 && mission!=1)
                    foreach(var bot in OfflineMatch.Current.Soldiers)if(bot.Team==1 && bot.Alive)bot.Hit(1000,null);
                yield return null;
            }
            End(OfflineMatch.Current.Finished && op.Stage==3,"mission "+mission+" stages "+op.Stage);yield break;
        }
        bool host=Array.IndexOf(args,"-server")>=0;
        bool relay=Array.IndexOf(args,"-relay")>=0;
        int count=Array.IndexOf(args,"-roster");
        int expected=count>=0?int.Parse(args[count+1]):2;
        if(host)net.Host(relay?SessionKind.Relay:SessionKind.Versus);else net.Join("127.0.0.1");
        float deadline=Time.realtimeSinceStartup+95;
        while(!net.InGame && Time.realtimeSinceStartup<deadline)
        {
            if(host && net.Players.Count==expected)net.HostStartGame();
            yield return null;
        }
        if(!net.InGame){End(false,"lobby "+net.Players.Count);yield break;}
        int roster=net.Players.Count;
        deadline=Time.realtimeSinceStartup+35;
        float nextShot=0;
        while(!net.SessionOver && Time.realtimeSinceStartup<deadline)
        {
            if(relay)Teleport(gm,NetGame.RelaySites[Mathf.Min(net.RelayStage,2)]);
            else if(!host && Net.LocalId==1 && Time.time>nextShot)
            {
                var victim=net.Find(0);
                var local=net.Find(Net.LocalId);
                if(victim!=null && local!=null && local.hp>0)
                {
                    Vector3 dir=(victim.pos+Vector3.up*1.3f-(local.pos+Vector3.up*1.5f)).normalized;
                    gm.Motor.SetLook(Mathf.Atan2(dir.x,dir.z)*Mathf.Rad2Deg,-Mathf.Asin(dir.y)*Mathf.Rad2Deg);
                    gm.Weapons.SendMessage("Fire");
                }
                nextShot=Time.time+0.23f;
            }
            if(host && !relay && net.TeamScore[1]>0 && net.Find(0).life>=2)net.EndTestOnClock();
            yield return null;
        }
        bool success=net.SessionOver && roster==expected && (relay?net.RelayStage==3:net.TeamScore[1]>0);
        string result=$"roster={roster} relayStage={net.RelayStage} score={net.TeamScore[0]}-{net.TeamScore[1]}";
        if(host)yield return new WaitForSecondsRealtime(1);
        End(success,result);
    }
    static void Teleport(GameManager gm,Vector3 pos)
    {
        var cc=gm.player.GetComponent<CharacterController>();cc.enabled=false;
        gm.player.position=OfflineMatch.Ground(pos)+Vector3.up*0.1f;cc.enabled=true;
    }
}
