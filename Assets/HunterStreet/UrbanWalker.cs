using UnityEngine;

[DefaultExecutionOrder(920)]
public sealed class UrbanWalker : MonoBehaviour
{
    public EnemyHandler enemy;
    public SpriteRenderer model;
    public Camera lens;
    public Transform survivor;
    public Sprite[] idle,walk,attack,hurt,dead;
    SpriteRenderer original;
    Vector3 previous;
    float phase, movingUntil;
    Sprite[] clip;
    void Awake()
    {
        original=enemy.GetComponent<SpriteRenderer>();
        original.forceRenderingOff=true;
        previous=transform.position;
    }
    void FixedUpdate()
    {
        if (!enemy.IsDead) enemy.isNear=(survivor.position-transform.position).sqrMagnitude<64;
    }
    void LateUpdate()
    {
        var delta=transform.position-previous;
        previous=transform.position;
        if(delta.sqrMagnitude>.000001f) movingUntil=Time.time+.105f;
        var state=enemy.State;
        Sprite[] next=enemy.IsDead?dead:enemy.IsStaggered?hurt:state==EnemyHandler.Behavior.Attack?attack:
            Time.time<movingUntil?walk:idle;
        if(next!=clip){clip=next;phase=0;}
        float fps=clip==attack?clip.Length/.4f:clip==hurt?16:clip==walk?12:clip==dead?9:6;
        int frame=(int)phase;
        frame=clip==walk||clip==idle?frame%clip.Length:Mathf.Min(clip.Length-1,frame);
        model.sprite=clip[frame];
        phase+=Time.deltaTime*fps;
        if(clip==attack||state==EnemyHandler.Behavior.Chase) model.flipX=survivor.position.x<previous.x;
        else if(clip==walk && Mathf.Abs(delta.x)>.0001f) model.flipX=delta.x<0;
        model.color=original.color;
        var foot=previous;
        foot.z=-.055f;
        model.transform.parent.position=foot;
        model.transform.rotation=lens.transform.rotation;
        model.transform.position=foot-lens.transform.forward*.76f;
    }
}