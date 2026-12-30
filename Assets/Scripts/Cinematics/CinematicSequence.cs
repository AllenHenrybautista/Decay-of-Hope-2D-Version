using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

[Serializable]
public sealed class CinematicAction
{
    public enum Kind { Camera, Move, Face, Animation, Dialogue, Wait, Shake, Fade, Sound, Event, Join }
    public enum Facing { Keep, Left, Right, Up, Down }
    public Kind type;
    public string label;
    [Min(0)] public float delay;
    [Tooltip("Start the next action immediately. Use Join to wait for all concurrent actions.")]
    public bool parallel;
    [Min(0)] public float duration = .85f;

    public Transform target;
    public Vector2 offset;
    [Min(.1f)] public float zoom = 4;
    public AnimationCurve easing = AnimationCurve.EaseInOut(0,0,1,1);
    [Min(0)] public float strength = .12f;
    [Range(0,1)] public float opacity;

    public CinematicActor actor;
    public CinematicWaypointPath path;
    public Facing facing;
    [Min(.01f)] public float speed = 2;
    public bool run, snapToFirst;
    public string state;
    [Min(.01f)] public float playbackSpeed = 1;
    public bool loop;

    public string speaker;
    [TextArea(2,5)] public string line;
    [Min(0)] public float charactersPerSecond = 42;
    [Tooltip("Zero waits for input. Positive values advance this many seconds after all text appears.")]
    [Min(0)] public float autoAdvance;
    public AudioClip clip;
    [Range(0,1)] public float volume = .8f;

    public UnityEvent onStart = new UnityEvent();
    public UnityEvent onComplete = new UnityEvent();

    public string Problem()
    {
        switch (type)
        {
            case Kind.Move:
                if (!path || path.points.Count == 0) return "Assign a path with at least one waypoint.";
                goto case Kind.Face;
            case Kind.Animation:
                if (string.IsNullOrWhiteSpace(state)) return "Select an Animator state.";
                goto case Kind.Face;
            case Kind.Face:
                if (!actor || !actor.GetComponent<Animator>()) return "Assign an actor with an Animator.";
                break;
            case Kind.Sound:
                if (!clip) return "Assign an audio clip.";
                break;
            case Kind.Dialogue:
                if (string.IsNullOrWhiteSpace(line)) return "Enter a line of dialogue.";
                break;
        }
        return null;
    }
}

public sealed class CinematicSequence : MonoBehaviour
{
    public CutsceneDirector director;
    public bool allowSkip = true;
    [Tooltip("Once per scene load. Play Mode tests never consume this flag.")]
    public bool playOnce = true;
    public List<CinematicAction> actions = new List<CinematicAction>();
    public UnityEvent onStart = new UnityEvent();
    public UnityEvent onSkipped = new UnityEvent();
    [Tooltip("Runs on normal completion and skip. Put required story changes here.")]
    public UnityEvent onComplete = new UnityEvent();
    public bool Played { get; internal set; }

    public void Play() => TryPlay();
    public bool TryPlay(Action finished = null) => director && director.Play(this, finished);
}
