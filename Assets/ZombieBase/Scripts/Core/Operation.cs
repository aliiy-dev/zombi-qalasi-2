using UnityEngine;
using UnityEngine.InputSystem;

public sealed class Operation : MonoBehaviour
{
    public static Operation Current {get;private set;}
    public static int Mission {get;private set;}
    public static int Loadout {get=>Mathf.Clamp(PlayerPrefs.GetInt("ops.loadout",7),0,WeaponDB.All.Length-1);set=>PlayerPrefs.SetInt("ops.loadout",value);}
    public static int Attachment {get=>PlayerPrefs.GetInt("ops.attachment",0);set=>PlayerPrefs.SetInt("ops.attachment",value);}
    public static readonly string[] AttachmentNames={"Standart","Optika","Tutqich","Keng magazin"};
    public static bool Custom => OfflineMatch.Current!=null && OfflineMatch.Rule!=ArenaRule.GunGame;
    public static bool Range => Current!=null && Mission<0;
    public static readonly string[] Names={"Yo'qolgan patrul","Aloqa markazi","Oxirgi reys"};
    static readonly Vector3[] sites={new Vector3(0,0,-6),new Vector3(0,0,19),new Vector3(-20,0,30),new Vector3(10,0,-8)};
    static readonly string[][] tasks={
        new[]{"Patrul signaliga yeting","Ikki raqibni yenging","Patrulni bazaga olib qayting"},
        new[]{"Aloqa terminaliga yeting","Uzatkich yonida 10 soniya qoling","Hisobotni qo'mondonga yetkazing"},
        new[]{"Qo'nish hududini toping","Uch raqibni yenging","Evakuatsiya nuqtasiga yeting"}};
    int stage, kills;
    float hold;
    bool persist;
    public int Stage=>stage;
    public Vector3 Site=>OfflineMatch.Ground(sites[Range?0:(Mission+stage)%sites.Length]);
    public string TaskText=>Range?$"Poligon | {WeaponDB.All[Loadout].name} | G: keyingi qurol | Nishonlar: {kills}":
        Names[Mission]+"   •   "+tasks[Mission][Mathf.Min(stage,2)]+(stage==1?(Mission==1?$" ({hold:0}/10)":$" ({kills}/{(Mission==0?2:3)})"):"");
    public static void Begin(GameManager gm,int mission,bool resume,bool save=true)
    {
        Mission=mission;
        var op=gm.gameObject.AddComponent<Operation>(); Current=op;op.persist=save;
        op.stage=resume?Mathf.Clamp(PlayerPrefs.GetInt("ops.stage",0),0,2):0;
        if(mission>=0) op.Save();
        OfflineMatch.Rule=ArenaRule.TeamDeathmatch;
        OfflineMatch.Begin(gm);
        if(mission<0)
            for(int i=0;i<3;i++)
            {
                var target=GameObject.CreatePrimitive(PrimitiveType.Cube);
                target.name="Poligon nishoni";target.transform.position=new Vector3((i-1)*2,1.2f,-2+i);
                target.transform.localScale=new Vector3(0.65f,1.2f,0.2f);
                target.GetComponent<Renderer>().sharedMaterial=GameAssets.Lit(Color.yellow);
                target.AddComponent<RangePlate>();
            }
    }
    void Save()
    {
        if(!persist || Mission<0) return;
        PlayerPrefs.SetInt("ops.mission",Mission);PlayerPrefs.SetInt("ops.stage",stage);PlayerPrefs.Save();
    }
    public void Elimination(){kills++;}
    void OnDestroy(){if(Current==this) Current=null;}
    void Update()
    {
        var gm=GameManager.I;var match=OfflineMatch.Current;
        if(match==null || match.Finished || !GameManager.InputActive) return;
        if(Range)
        {
            if(Controls.Pressed(Controls.Interact))
            { Loadout=(Loadout+1)%WeaponDB.All.Length;gm.Weapons.Slots.Clear();gm.Weapons.Give(WeaponDB.All[Loadout]); }
            return;
        }
        bool near=Vector3.Distance(gm.player.position,Site)<4;
        if(stage==1 && Mission==1) hold=near?hold+Time.deltaTime:hold;
        bool ready=stage!=1?near:Mission==1?hold>=10:kills>=(Mission==0?2:3);
        if(!ready) return;
        stage++;kills=0;
        if(stage<3){Save();HUD.Announce("Nazorat nuqtasi",Color.cyan);return;}
        if(persist){PlayerPrefs.SetInt("ops.unlocked",Mathf.Max(PlayerPrefs.GetInt("ops.unlocked",0),Mathf.Min(2,Mission+1)));
            PlayerPrefs.DeleteKey("ops.stage"); PlayerPrefs.Save();}
        match.FinishObjective(0);
    }
}
public sealed class RangePlate : MonoBehaviour
{
    public void Hit(){Operation.Current.Elimination();HUD.Hitmarker(true);transform.position+=Vector3.up*(transform.position.y>1.5f?-0.5f:0.5f);}
}
