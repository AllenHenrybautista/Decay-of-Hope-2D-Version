using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections.Generic;

// The block grid uses the same XY physics plane as First Light.
public sealed class FreeRoam : MonoBehaviour
{
    public HunterStreet street;
    public StreetXZ layout;
    Vector3 CarPoint(int id) => layout && layout.cars[id] ? layout.cars[id].position : Auto(id);
    Vector3 RelayPoint(int id) => layout && layout.relays[id] ? layout.relays[id].position : Mast(id);
    public Transform interiorAnchor;
    public StreetHouse[] houses;
    public StreetRoom Loaded { get; private set; }
    public EnemyHandler[] walkers,reinforcements;
    readonly List<EnemyHandler> called=new List<EnemyHandler>();
    int wave;
    public CinematicSequence relayLesson;
    public SurvivalItemData food,medical;
    public CinematicSequence briefing,field,evac;

    public Transform marker;
    public Material actors;
    public int Stage {get;private set;}
    public bool Inside => room>=0;
    public int Room => room;
    public int Floor { get; private set; } // zero-based, ground floor first
    readonly HashSet<int> upperLoot = new HashSet<int>();
    int FloorKey => Floor * Count + room;
    bool CabinetGoal => Floor > 0 ? !upperLoot.Contains(FloorKey) : Site == room && Goal == Task.House;
    public int Defeated {get;private set;}
    public float Signal {get;private set;}
    public const int Count=35, Home=17;
    public enum Task {Car,House,Relay,Exit}
    public static int Id(int x,int y)=>(y+2)*7+x+3;
    public static Vector3 P(float u,float v)=>new Vector3((u+v)*.707107f,(v-u)*.707107f,0);
    public static Vector3 Block(int id)=>P((id%7-3)*26,(id/7-2)*26);
    
    public static Vector3 Auto(int id)=>Block(id)+P(-4,-5);
    public static Vector3 Interior(int id)=>Block(id)+P(0,260);
    
    public static Vector3 Mast(int id)=>Block(id)+P(6,-5);
    public static readonly int[] Route={Home,Home,Id(-3,-1),Id(-2,2),Id(0,2),
        Id(3,1),Id(2,-2),Id(0,-2),Id(-3,-2),Id(-3,2),Id(3,2),Id(3,-2)};
    static readonly Task[] goals={Task.Car,Task.House,Task.Car,Task.House,Task.Relay,
        Task.Car,Task.House,Task.Relay,Task.Car,Task.House,Task.Relay,Task.Exit};
    static readonly string[] orders={"SEARCH CAR","RADIO HOUSE","FIND BATTERY","FIND FUSE","NORTH RELAY",
        "FIND CABLE","FIND COIL","SOUTH RELAY","FIND CELL","FIND ANTENNA","EAST RELAY","EVAC GATE"};
    static readonly string[] finds={"FOOD","RADIO","BATTERY","FUSE","","CABLE","COIL","","CELL","ANTENNA","",""};
    static readonly string[] directions={"E","NE","N","NW","W","SW","S","SE"};
    public Task Goal=>goals[Stage];
    public int Site=>Route[Stage];
    public Vector3 Destination=>Inside?(CabinetGoal?Loaded.search.position:Loaded.exit.position):
        Goal==Task.Car?CarPoint(Site):Goal==Task.House?houses[Site].Door:RelayPoint(Site);
    readonly bool[] cars=new bool[Count],homes=new bool[Count];
    readonly List<SpriteRenderer> drops=new List<SpriteRenderer>();
    FirstLevel level;
    GameManager gm;
    SurvivalInventory inventory;
    Rigidbody2D body;
    int room=-1,search=-1,relay=-1;
    float searchTime,nextWave,noticeUntil,nextCheck;
    string notice;
    bool escaping,scanDrops;
    Vector3 Player=>body.transform.position;
    void Start()
    {
        level=street.level;
        gm=level.session;
        inventory=gm.survivor.GetComponent<SurvivalInventory>();
        body=gm.survivor.GetComponent<Rigidbody2D>();
        foreach(var enemy in walkers)enemy.Died+=Killed;
        level.intro.TryPlay();
    }
    void Killed(EnemyHandler enemy){Defeated++;scanDrops=true;}
    void Message(string text,float seconds=2.5f){notice=text;noticeUntil=Time.time+seconds;}
    public bool Searching=>search>=0;
    public Vector3 SearchPoint=>search>=Count?Loaded.search.position:CarPoint(search);
    public bool Opening {get;private set;}
    System.Collections.IEnumerator Cross(int id, int floor = 0)
    {
        Opening=true;
        Vector3 from=Player;
        yield return new WaitForSeconds(.56f);
        if(!gm.survivor.IsDead && Vector2.Distance(Player,from)<1.25f)Travel(id, floor);
        Opening=false;
    }
    void Travel(int id, int floor)
    {
        Vector3 point;
        if (id >= 0)
        {
            var layout = houses[id].GetFloor(floor);
            if (!layout || !layout.Ready || !interiorAnchor || (floor + 1 < houses[id].FloorCount && !layout.stairs))
            {
                Message("DOOR LOCKED");
                Debug.LogError("Missing room prefab or interaction point", houses[id]);
                return;
            }
            // Keep each address spatially separate for sleeping walkers and dropped items.
            if (Loaded)
            {
                Loaded.gameObject.SetActive(false);
                Destroy(Loaded.gameObject);
            }
            interiorAnchor.position = Interior(id) + P(0, floor * 260);
            Loaded = Instantiate(layout, interiorAnchor, false);
            point = floor < Floor ? Loaded.stairs.position : Loaded.arrival.position;
        }
        else
        {
            point = houses[room].Door + P(0,-.35f);
            Loaded.gameObject.SetActive(false);
            Destroy(Loaded.gameObject);
            Loaded = null;
        }
        room=id;
        Floor=floor;
        body.velocity=Vector2.zero;
        body.position=point;
        body.transform.position=point;
        street.rain.gameObject.SetActive(!Inside);
        street.Snap();
        noticeUntil=0;
        search=-1;
        nextCheck=0;
    }
    void Advance()
    {
        int from=Stage;
        while(Stage<goals.Length && (Goal==Task.Car && cars[Site] || Goal==Task.House && homes[Site])) Stage++;
        if(from==0 && Stage==1) briefing.TryPlay();
        else if(from<=1 && Stage>1) field.TryPlay();
    }
    void Collect(int id,bool house)
    {
        var item=(id==Home?!house:((id%2==0) ^ house))?food:medical;
        if (house && Floor > 0)
        {
            if (upperLoot.Contains(FloorKey)) return;
            var supply = (id + Floor) % 2 == 0 ? food : medical;
            if (!inventory.TryAdd(supply, 1)) { Message("PACK FULL"); return; }
            upperLoot.Add(FloorKey);
            Message(supply == food ? "GOT FOOD" : "GOT MEDS");
            return;
        }
        var seen=house?homes:cars;
        if(seen[id])return;
        int part=-1;
        for(int k=0;k<goals.Length;k++)
            if(Route[k]==id && goals[k]==(house?Task.House:Task.Car))part=k;
        bool added=inventory.TryAdd(item,1);
        if(!added && part<=0){Message("PACK FULL");return;}
        seen[id]=true;
        string found=part>0?finds[part]:"";
        if(!added && part>=0) found+=" / FULL";
        if(added)found+=(found.Length>0?" + ":"")+(item==food?"FOOD":"MEDS");
        Message(found.Length>0?"GOT "+found:"PACK FULL");
        Advance();
    }
    void SignalUpdate()
    {
        if(relay<0)return;
        float range=Vector2.Distance(Player,RelayPoint(Site));
        if(!Inside && range<=8){
            Signal+=Time.deltaTime;
            if(Signal>=nextWave){
                nextWave+=12;
                if(wave<reinforcements.Length){
                    var walker=reinforcements[wave++];
                    walker.transform.position=RelayPoint(Site)+P(wave%2==0?-7:6,wave%3==0?-3:0);
                    walker.Died+=Killed;
                    walker.gameObject.SetActive(true);
                    called.Add(walker);
                }
                PlayerControls.ReportNoise(Player,17);
            }
        }
        if(Signal<Duration)return;
        relay=-1;
        Signal=0;
        if(Goal==Task.Exit){
            escaping=true;
            if(!evac.TryPlay(()=>gm.Finish(true)))gm.Finish(true);
            return;
        }
        Stage++;
        Advance();
        Message("RELAY ONLINE");
    }
    public float Duration=>Stage==4?35:Stage==7?45:Stage==10?55:50;
    void Update()
    {
        bool playing=gm.Playing && !escaping;
        if(level.objective.activeSelf!=playing)level.objective.SetActive(playing);
        if(marker.gameObject.activeSelf!=playing)marker.gameObject.SetActive(playing);
        if(!playing || Opening)return;
        if(Time.time>=nextCheck){
            nextCheck=Time.time+.25f;
            foreach(var walker in called)if(walker)walker.gameObject.SetActive((walker.transform.position-Player).sqrMagnitude<576);
            foreach(var enemy in walkers){
                if(!enemy)continue;
                // The next house is 26 metres away. Only wake walkers in this interior.
                bool close = Inside
                    ? (enemy.transform.position - interiorAnchor.position).sqrMagnitude < 13 * 13
                    : (enemy.transform.position - Player).sqrMagnitude < 24 * 24;
                if(enemy.gameObject.activeSelf!=close)enemy.gameObject.SetActive(close);
            }
        }
        SignalUpdate();
        if(escaping)return;
        var k=Keyboard.current;
        bool use=k!=null && k.eKey.wasPressedThisFrame;
        Vector3 target=Destination;
        marker.position=target+Vector3.back*((Inside?(CabinetGoal?1.48f:.47f):Goal==Task.Car?1.9f:3.3f)+.12f*Mathf.Sin(Time.time*4));
        Vector2 delta=target-Player;
        if(delta.magnitude>7){
            Vector3 forward=new Vector3(delta.x,delta.y,0).normalized;
            marker.position=Player+forward*2.3f+Vector3.back*.32f;
            marker.rotation=Quaternion.LookRotation(forward,Vector3.back);
        }else marker.rotation=Quaternion.identity;
        int sector=Mathf.RoundToInt(Mathf.Atan2(delta.y,delta.x)*4/Mathf.PI);
        string hint=(Inside && (Goal!=Task.House || room!=Site)?"LEAVE HOUSE":Inside?"CABINET":orders[Stage])+"  "+directions[(sector+8)%8]+" "+Mathf.CeilToInt(delta.magnitude)+"m";
        if (Inside && houses[room].FloorCount > 1)
        {
            string targetName = Floor > 0 ? (upperLoot.Contains(FloorKey) ? "STAIRS DOWN" : "CABINET") :
                (CabinetGoal ? "CABINET" : "EXIT");
            hint = Loaded.label + "  F" + (Floor+1) + " / " + targetName + "  " +
                directions[(sector+8)%8] + " " + Mathf.CeilToInt(delta.magnitude) + "m";
        }
        int nearby=-1;
        bool house=false;
        string action="";
        if(Inside){
            if(Vector2.Distance(Player,Loaded.exit.position)<1.25f){
                action = Floor == 0 ? "[E] EXIT HOUSE" : "[E] DOWN TO F" + Floor;
                if(use){StartCoroutine(Floor == 0 ? Cross(-1) : Cross(room, Floor-1));return;}
            }
            else if (Floor+1 < houses[room].FloorCount && Loaded.stairs &&
                     Vector2.Distance(Player,Loaded.stairs.position)<1.35f)
            {
                action = "[E] UP TO F" + (Floor+2);
                if(use){StartCoroutine(Cross(room, Floor+1));return;}
            }
            else if(Vector2.Distance(Player,Loaded.search.position)<1.85f){nearby=room;house=true;}
        }else{
            for(int i=0;i<Count;i++){
                if(Vector2.Distance(Player,houses[i].Door)<1.28f){
                    action="[E] ENTER HOUSE";
                    if(use){StartCoroutine(Cross(i));return;}
                    break;
                }
                if (layout)
                {
                    if (layout.InReach(Player, i)) { nearby = i; break; }
                    continue;
                }
                Vector3 d=Player-Auto(i);
                float x=Mathf.Max(0,Mathf.Abs((d.x-d.y)*.707107f)-1.85f);
                float y=Mathf.Max(0,Mathf.Abs((d.x+d.y)*.707107f)-.86f);
                if(x*x+y*y<1.65f){nearby=i;break;}
            }
            if((Goal==Task.Relay||Goal==Task.Exit) && delta.magnitude<2 && relay<0){
                action=Goal==Task.Relay?"[E] POWER RELAY":"[E] CALL EVAC";
                if(use){relay=Stage;nextWave=0;Signal=0;noticeUntil=0;if(Stage==4)relayLesson.TryPlay();}
            }
        }
        if(nearby>=0){
            int id=nearby+(house?Count:0);
            bool used = !house ? cars[nearby] : Floor > 0 ? upperLoot.Contains(FloorKey) : homes[nearby];
            action=used?"SEARCHED":house?"[E] SEARCH CABINET":"[E] SEARCH CAR";
            if(!used && use && search<0){search=id;searchTime=0;PlayerControls.ReportNoise(Player,4);}
            if(search==id){
                searchTime+=Time.deltaTime;
                action="SEARCHING  "+Mathf.FloorToInt(searchTime*50)+"%";
                if(searchTime>=2){search=-1;Collect(nearby,house);}
            }else search=-1;
        }else search=-1;
        if(relay>=0)hint=!Inside && delta.magnitude<=8?"STAY NEAR RADIO   "+Mathf.CeilToInt(Duration-Signal)+"s":"RETURN   "+hint;
        if(Time.time<noticeUntil)action=notice;
        level.objectiveText.text = action.Length == 0 ? hint : hint + "\n" + action;
    }
    void LateUpdate()
    {
        if(scanDrops){
            scanDrops=false;
            foreach(var pickup in FindObjectsOfType<WorldPickup>()){
                var sr=pickup.GetComponent<SpriteRenderer>();
                if(!sr||drops.Contains(sr))continue;
                sr.sharedMaterial=actors;
                drops.Add(sr);
            }
        }
        for(int n=drops.Count-1;n>=0;n--){
            var sr=drops[n];
            if(!sr){drops.RemoveAt(n);continue;}
            sr.transform.rotation=street.view.transform.rotation;
            Vector3 p=sr.transform.position;p.z=-.42f;sr.transform.position=p;
        }
    }
}

