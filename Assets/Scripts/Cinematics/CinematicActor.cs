using System.Collections.Generic;
using UnityEngine;
using Facing = CinematicAction.Facing;

[RequireComponent(typeof(Animator)), DisallowMultipleComponent]
public sealed class CinematicActor : MonoBehaviour
{
    public string idleState = "IdleStates", walkState = "WalkStates";
    [Tooltip("Optional. Without a dedicated run state, walk plays faster.")]
    public string runState;
    public bool HasControl { get; private set; }

    private Animator animator;
    private PlayerControls controls;
    private Rigidbody2D body;
    private bool enabledControls, wasActive, eventsEnabled;
    private AnimatorUpdateMode updateMode;
    private AnimatorCullingMode culling;
    private AnimatorStateInfo prior;
    private float oldSpeed;
    private Vector3 original;
    private readonly Dictionary<string,float> floats = new Dictionary<string,float>();

    internal void TakeControl()
    {
        if (HasControl) return;
        wasActive = gameObject.activeSelf;
        if (!wasActive) gameObject.SetActive(true);
        original = transform.position;
        controls = GetComponent<PlayerControls>();
        enabledControls = controls && controls.enabled;
        if (enabledControls) controls.enabled = false;
        body = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        updateMode = animator.updateMode;
        oldSpeed = animator.speed;
        eventsEnabled = animator.fireEvents;
        culling = animator.cullingMode;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.fireEvents = false;
        animator.updateMode = AnimatorUpdateMode.UnscaledTime;
        animator.Update(0);
        prior = animator.GetCurrentAnimatorStateInfo(0);
        floats.Clear();
        foreach (var p in animator.parameters)
            if (p.type == AnimatorControllerParameterType.Float) floats[p.name] = animator.GetFloat(p.name);
        HasControl = true;
    }

    internal void Place(Vector2 point)
    {
        transform.position = new Vector3(point.x, point.y, transform.position.z);
        if (body) body.position = point;
    }

    private void Set(string key, float value)
    {
        if (floats.ContainsKey(key)) animator.SetFloat(key, value);
    }

    private void Direction(Vector2 v, bool moving)
    {
        Vector2 d = v == Vector2.zero ? Vector2.zero :
            Mathf.Abs(v.x) >= Mathf.Abs(v.y) ? Vector2.right * Mathf.Sign(v.x) : Vector2.up * Mathf.Sign(v.y);
        Set("Horizontal", moving ? d.x : 0);
        Set("Vertical", moving ? d.y : 0);
        if (d == Vector2.zero) return;
        Set("LastHorizontal", d.x); Set("LastVertical", d.y);
        Set("IdleHorizontal", d.x); Set("IdleVertical", d.y);
        Set("AttackHorizontal", d.x); Set("AttackVertical", d.y);
        Set("DeathHorizontal", d.x); Set("DeathVertical", d.y);
    }

    internal void Face(Facing facing)
    {
        Vector2 d = facing == Facing.Left ? Vector2.left : facing == Facing.Right ? Vector2.right :
            facing == Facing.Up ? Vector2.up : facing == Facing.Down ? Vector2.down : Vector2.zero;
        Direction(d, false);
        PlayState(idleState, 1);
    }

    internal void Walk(Vector2 direction, bool running)
    {
        Direction(direction, true);
        bool hasRun = running && !string.IsNullOrEmpty(runState);
        PlayState(hasRun ? runState : walkState, running && !hasRun ? 1.5f : 1);
    }

    internal float PlayState(string state, float rate)
    {
        int hash = Animator.StringToHash(state.Contains(".") ? state : animator.GetLayerName(0) + "." + state);
        if (!animator.HasState(0, hash))
        {
            Debug.LogWarning(name + " is missing Animator state " + state, this);
            return 0;
        }
        animator.speed = Mathf.Max(.01f, rate);
        animator.Play(hash, 0, 0);
        animator.Update(0);
        return animator.GetCurrentAnimatorStateInfo(0).length / animator.speed;
    }

    internal void Release(bool restorePosition)
    {
        if (!HasControl) return;
        if (restorePosition) Place(original);
        foreach (var item in floats) animator.SetFloat(item.Key, item.Value);
        animator.speed = oldSpeed;
        if (prior.fullPathHash != 0) animator.Play(prior.fullPathHash, 0, prior.normalizedTime);
        animator.Update(0);
        animator.fireEvents = eventsEnabled;
        animator.cullingMode = culling;
        animator.updateMode = updateMode;
        if (enabledControls && controls && (!TryGetComponent(out PlayerStats stats) || !stats.IsDead))
            controls.enabled = true;
        HasControl = false;
        if (!wasActive) gameObject.SetActive(false);
    }
}
