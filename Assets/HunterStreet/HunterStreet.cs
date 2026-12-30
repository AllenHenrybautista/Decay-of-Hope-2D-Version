using UnityEngine;
using UnityEngine.InputSystem;

// The Animator still owns combat timing. The export uses 15 columns and eight 128px rows.
[DefaultExecutionOrder(900)]
public sealed class HunterStreet : MonoBehaviour
{
    public FirstLevel level;
    public Camera view;
    public Transform isometric, cinematic;
    public SpriteRenderer[] actors;
    public Transform[] shadows;
    public Transform rain;
    public GameObject vitals;
    public float followSpeed = 6;
    public FreeRoam district;
    bool low;
    Vector3 focus;
    SpriteRenderer model, original;

    public enum Pose { Idle,Walk,Run,Sprint,MeleeAttack1,Die,TakeDamage,OpenDoor,Rummage,PickUp,InjuredIdle,InjuredRun,Talk,SearchPockets }
    public Sprite[] poses;
    static readonly float[] fps={9,16,20,25,26,16,34,25,14,20,10,18,12,12};
    Pose pose;
    int row,health;
    float elapsed,stun,loot;
    Rigidbody2D motor;
    Animator driver;
    PlayerCombat combat;
    SurvivalInventory pack;
    int items;
    int Contents(){
        int total=0;
        for(int i=0;i<pack.Capacity;i++)total+=pack[i].Quantity;
        return total;
    }
    void InventoryChanged(){
        int count=Contents();
        if(count>items)loot=.72f;
        items=count;
    }
    void OnDestroy(){if(pack)pack.Changed-=InventoryChanged;}
    static int Bearing(Vector2 d)=> (8+Mathf.RoundToInt(Mathf.Atan2(-d.y,d.x)*4/Mathf.PI))%8;
    void Animate(bool movie)
    {
        var gm=level.session;
        if(gm.State==GameManager.Mode.Paused)return;
        var stats=gm.survivor;
        if(stats.currentHealth<health)stun=.4f;
        health=stats.currentHealth;
        Vector2 velocity=motor.velocity;
        bool moving=velocity.sqrMagnitude>.02f;
        bool injured=health<=30 || stats.IsExhausted;
        Pose next=Pose.Idle;
        if(stats.IsDead)next=Pose.Die;
        else if(gm.State==GameManager.Mode.Inventory)next=Pose.SearchPockets;
        else if(!movie && combat.IsAttacking){
            next=Pose.MeleeAttack1;
            row=Bearing(new Vector2(driver.GetFloat("AttackHorizontal"),driver.GetFloat("AttackVertical")));
        }
        else if(stun>0)next=Pose.TakeDamage;
        else if(district.Opening) { next=Pose.OpenDoor;row=district.Inside?3:7; }
        else if(district.Searching) { next=Pose.Rummage;row=Bearing(district.SearchPoint-original.transform.position); }
        else if(loot>0 && (movie || !moving))next=Pose.PickUp;
        else if(movie)next=level.director.speaker.text=="SURVIVOR"?Pose.Talk:Pose.Idle;
        else if(moving){
            row=Bearing(velocity);
            next=injured?Pose.InjuredRun:velocity.magnitude>2.9f?Pose.Sprint:velocity.magnitude>1.95f?Pose.Run:Pose.Walk;
        }
        else if(injured)next=Pose.InjuredIdle;
        if(pose!=next){pose=next;elapsed=0;}
        int n=(int)(elapsed*fps[(int)pose]);
        if(pose==Pose.MeleeAttack1){
            var info=driver.GetCurrentAnimatorStateInfo(0);
            if(info.IsName("Base Layer.AttackStates"))n=(int)(info.normalizedTime*15);
        }
        bool once=pose==Pose.Die||pose==Pose.TakeDamage||pose==Pose.OpenDoor||pose==Pose.PickUp||pose==Pose.MeleeAttack1;
        n=once?Mathf.Min(n,14):n%15;
        model.sprite=poses[(int)pose*120+row*15+n];
        float dt=Time.timeScale>0?Time.deltaTime:Time.unscaledDeltaTime;
        elapsed+=dt;stun-=dt;loot-=dt;
    }

    void Start()
    {
        original=actors[0];
        original.forceRenderingOff=true;
        motor=original.GetComponent<Rigidbody2D>();
        combat=original.GetComponent<PlayerCombat>();
        driver=original.GetComponent<Animator>();
        health=level.session.survivor.currentHealth;
        pack=original.GetComponent<SurvivalInventory>();
        items=Contents();
        pack.Changed+=InventoryChanged;
        model=shadows[0].GetComponentInChildren<SpriteRenderer>(true);
        Snap();
    }

    public void Snap()
    {
        focus=actors[0].transform.position;
        focus.z=-.68f;
        level.director.lens.transform.position=focus+Vector3.back*10;
    }

    void LateUpdate()
    {
        var director=level.director;
        bool movie=director.Running;
        if(vitals && vitals.activeSelf==movie) vitals.SetActive(!movie);
        if(level.session.Playing && Keyboard.current!=null && Keyboard.current.f2Key.wasPressedThisFrame) low=!low;
        view.backgroundColor=district.Inside?new Color(.025f,.032f,.035f):new Color(.08f,.18f,.22f);
        var lens=director.lens;
        if(!movie){
            lens.transform.position=original.transform.position+Vector3.back*10;
            lens.orthographicSize=low?3.3f:5.1f;
        }
        var target=lens.transform.position;
        target.z=-.68f;
        float blend=1-Mathf.Exp(-followSpeed*Time.unscaledDeltaTime);
        focus=Vector3.Lerp(focus,target,blend);
        var rig=movie||low?cinematic:isometric;
        view.transform.rotation=Quaternion.Slerp(view.transform.rotation,rig.rotation,blend);
        view.orthographicSize=Mathf.Lerp(view.orthographicSize,lens.orthographicSize,blend);
        view.transform.position=focus-view.transform.forward*38;
        Shader.SetGlobalVector("_StreetFocus",focus);
        Shader.SetGlobalFloat("_StreetTime",Time.unscaledTime);
        Shader.SetGlobalFloat("_Indoors",district.Inside?1:0);
        rain.position=new Vector3(focus.x,focus.y,0);
        var foot=original.transform.position;
        foot.z=-.055f;
        shadows[0].position=foot;
        Animate(movie);
        model.color=original.color;
        model.enabled=original.enabled;
        model.flipX=model.flipY=false;
        model.transform.rotation=view.transform.rotation;
        model.transform.localScale=Vector3.one;
        model.transform.position=foot-view.transform.forward*.82f;
    }
}