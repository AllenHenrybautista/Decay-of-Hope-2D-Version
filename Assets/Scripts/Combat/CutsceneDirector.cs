using System;
using System.Collections;
using System.Collections.Generic;
using Cinemachine;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Kind = CinematicAction.Kind;

// The session freezes gameplay. All cinematic timing is independent of timeScale.
public sealed class CutsceneDirector : MonoBehaviour
{
    public GameManager session;
    public Camera lens;
    public CinemachineBrain brain;
    public GameObject dialogue;
    public TMP_Text speaker, message;
    public Image fade;
    public AudioSource effects;
    public bool Running => current != null;
    public bool Previewing => Running && preview;
    public CinematicSequence Current => current;

    private CinematicSequence current;
    private Transform previewFocus;
    private bool singleTest;
    private float holdUntil;
    private Action finished;
    private Vector3 home, cameraPosition;
    private Vector2 shake;
    private float homeSize;
    private bool restoreBrain, preview, advance, ending;
    private int firstFrame, next, limit;
    private readonly List<CinematicActor> actors = new List<CinematicActor>();
    private readonly List<Job> jobs = new List<Job>();

    private sealed class Job
    {
        public CinematicAction action;
        public IEnumerator routine;
        public bool blocking;
    }

    public bool Play(CinematicSequence sequence, Action onEnd = null) => Begin(sequence, onEnd, false, -1);
    public bool Preview(CinematicSequence sequence, int index = -1) => Begin(sequence, null, true, index);

    private bool Begin(CinematicSequence sequence, Action onEnd, bool testing, int index)
    {
        if (!Application.isPlaying || !isActiveAndEnabled || Running || ending || !sequence ||
            !session || !lens || !dialogue || !speaker || !message || sequence.actions.Count == 0 ||
            index >= sequence.actions.Count || (!testing && sequence.playOnce && sequence.Played)) return false;

        if (!session.Enter(GameManager.Mode.Cutscene)) return false;
        current = sequence;
        preview = testing;
        singleTest = testing && index >= 0;
        holdUntil = -1;
        finished = onEnd;
        firstFrame = Time.frameCount;
        next = Mathf.Max(index, 0);
        limit = index < 0 ? sequence.actions.Count : index + 1;
        home = cameraPosition = lens.transform.position;
        homeSize = lens.orthographicSize;
        restoreBrain = brain && brain.enabled;
        if (restoreBrain) brain.enabled = false;
        dialogue.SetActive(true);
        speaker.text = message.text = "";
        SetFade(0);
        try
        {
            // Activate actors referenced by a preview before camera shots target them.
            for (int i = next; i < limit; i++)
            {
                var cue = sequence.actions[i];
                if (cue.actor && UsesActor(cue) && cue.Problem() == null && !actors.Contains(cue.actor))
                {
                    actors.Add(cue.actor);
                    cue.actor.TakeControl();
                }
            }
            if (preview && index >= 0 && actors.Count > 0)
            {
                previewFocus = actors[0].transform;
                lens.orthographicSize = 3;
            }
            if (!preview) sequence.onStart.Invoke();
        }
        catch (Exception ex) { Debug.LogException(ex, this); End(false, false); return false; }
        return true;
    }

    private static bool UsesActor(CinematicAction a) =>
        a.type == Kind.Animation || a.type == Kind.Face || a.type == Kind.Move;

    // Actions on the same track must not compete for a transform or dialogue box.
    private bool CanStart(CinematicAction cue)
    {
        foreach (var job in jobs)
        {
            var active = job.action;
            if (job.blocking || cue.type == Kind.Join) return false;
            if (UsesActor(cue) && UsesActor(active) && cue.actor == active.actor) return false;
            if (active.type == cue.type && (cue.type == Kind.Camera || cue.type == Kind.Shake ||
                cue.type == Kind.Fade || cue.type == Kind.Dialogue)) return false;
        }
        return true;
    }

    private void LateUpdate()
    {
        if (!Running) return;
        if (session.State != GameManager.Mode.Cutscene) { End(false, false); return; }
        var k = Keyboard.current;
        if (Time.frameCount != firstFrame)
        {
            if (k != null && k.escapeKey.wasPressedThisFrame && (preview || current.allowSkip))
            { Skip(); return; }
            if ((k != null && (k.eKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame)) ||
                (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)) Advance();
        }

        try
        {
            for (int i = 0; i < jobs.Count && Running;)
            {
                if (jobs[i].routine.MoveNext()) i++;
                else if (Running) jobs.RemoveAt(i);
            }
            while (Running && next < limit && CanStart(current.actions[next]))
            {
                var action = current.actions[next++];
                var job = new Job { action = action, blocking = !action.parallel, routine = Run(action) };
                if (job.routine.MoveNext() && Running) jobs.Add(job);
            }
            if (!Running) return;
            if (previewFocus)
            {
                cameraPosition = previewFocus.position;
                cameraPosition.z = home.z;
            }
            lens.transform.position = cameraPosition + (Vector3)shake;
            if (jobs.Count == 0 && next >= limit)
            {
                // Make an instant face change or camera cut visible before restoring the scene.
                if (singleTest && holdUntil < 0) holdUntil = Time.unscaledTime + 1;
                if (!singleTest || Time.unscaledTime >= holdUntil) End(true, false);
            }
        }
        catch (Exception ex) { Debug.LogException(ex, this); End(false, false); }
        finally { advance = false; }
    }

    private IEnumerator Run(CinematicAction a)
    {
        var issue = a.Problem();
        if (issue != null) { Debug.LogWarning(current.name + ": " + issue, current); yield break; }
        float until = Time.unscaledTime + a.delay;
        while (Time.unscaledTime < until) yield return null;
        if (!preview) a.onStart.Invoke();
        if (!Running) yield break;

        float elapsed = 0;
        switch (a.type)
        {
            case Kind.Dialogue:
                speaker.text = a.speaker;
                message.text = a.line;
                message.maxVisibleCharacters = int.MaxValue;
                message.ForceMeshUpdate();
                int count = message.textInfo.characterCount;
                float reveal = a.charactersPerSecond > 0 ? count / a.charactersPerSecond : 0;
                message.maxVisibleCharacters = reveal > 0 ? 0 : count;
                while (true)
                {
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                    if (advance)
                    {
                        advance = false;
                        if (message.maxVisibleCharacters >= count) break;
                        elapsed = reveal;
                    }
                    message.maxVisibleCharacters = elapsed >= reveal ? count : Mathf.FloorToInt(elapsed * a.charactersPerSecond);
                    if (a.autoAdvance > 0 && elapsed >= reveal + a.autoAdvance) break;
                }
                speaker.text = message.text = "";
                break;

            case Kind.Move:
                for (int i = 0; i < a.path.points.Count; i++)
                {
                    var point = a.path.points[i];
                    Vector2 start = a.actor.transform.position;
                    float distance = Vector2.Distance(start, point.position);
                    if (!(i == 0 && a.snapToFirst) && distance > .001f)
                    {
                        a.actor.Walk(point.position - start, a.run);
                        elapsed = 0;
                        float duration = distance / (Mathf.Max(.01f,a.speed) * (a.run ? 1.5f : 1));
                        while (elapsed < duration)
                        {
                            yield return null;
                            elapsed += Time.unscaledDeltaTime;
                            a.actor.Place(Vector2.Lerp(start, point.position, elapsed / duration));
                        }
                    }
                    a.actor.Place(point.position);
                    a.actor.Face(point.facing);
                    if (!preview) point.onArrival.Invoke();
                    if (!Running) yield break;
                    until = Time.unscaledTime + point.wait;
                    while (Time.unscaledTime < until) yield return null;
                    if (!preview) point.onLeaving.Invoke();
                    if (!Running) yield break;
                }
                a.actor.Face(a.facing);
                break;
            case Kind.Face:
                a.actor.Face(a.facing);
                break;
            case Kind.Animation:
                a.actor.Face(a.facing);
                float length = a.actor.PlayState(a.state, a.playbackSpeed);
                if (length > 0)
                {
                    float total = a.loop ? Mathf.Max(.01f, a.duration) : length;
                    float restart = length;
                    while (elapsed < total)
                    {
                        yield return null;
                        elapsed += Time.unscaledDeltaTime;
                        if (a.loop && elapsed >= restart && elapsed < total)
                        {
                            a.actor.PlayState(a.state, a.playbackSpeed);
                            restart += length;
                        }
                    }
                    a.actor.Face(a.facing);
                }
                break;

            case Kind.Camera:
                Vector3 from = cameraPosition;
                float size = lens.orthographicSize;
                do
                {
                    float t = a.duration <= 0 ? 1 : Mathf.Clamp01(elapsed / a.duration);
                    float blend = t == 1 ? 1 : a.easing.Evaluate(t);
                    Vector3 target = (a.target ? a.target.position : from) + (Vector3)a.offset;
                    target.z = home.z;
                    cameraPosition = Vector3.LerpUnclamped(from, target, blend);
                    lens.orthographicSize = Mathf.Max(.1f, Mathf.LerpUnclamped(size, a.zoom, blend));
                    if (t >= 1) break;
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                } while (true);
                break;
            case Kind.Shake:
                while (elapsed < a.duration)
                {
                    shake = new Vector2(Mathf.Sin(elapsed * 67), Mathf.Cos(elapsed * 91))
                        * (a.strength * (1 - elapsed / a.duration));
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }
                shake = Vector2.zero;
                break;
            case Kind.Fade:
                float alpha = fade ? fade.color.a : 0;
                while (elapsed < a.duration)
                {
                    SetFade(Mathf.Lerp(alpha, a.opacity, elapsed / a.duration));
                    yield return null;
                    elapsed += Time.unscaledDeltaTime;
                }
                SetFade(a.opacity);
                break;
            case Kind.Sound:
                if (effects) effects.PlayOneShot(a.clip, a.volume);
                until = Time.unscaledTime + a.clip.length;
                while (Time.unscaledTime < until) yield return null;
                break;
            case Kind.Wait:
                until = Time.unscaledTime + a.duration;
                while (Time.unscaledTime < until) yield return null;
                break;
        }
        if (!preview && Running) a.onComplete.Invoke();
    }

    private void SetFade(float value)
    {
        if (!fade) return;
        fade.color = new Color(0, 0, 0, value);
        fade.enabled = value > 0;
    }

    public void Advance() => advance = Running;
    public void Skip()
    {
        if (Running && (current.allowSkip || preview)) End(true, true);
    }
    public void StopPreview()
    {
        if (Previewing) End(false, false);
    }

    private void End(bool completed, bool skipped)
    {
        if (!Running || ending) return;
        ending = true;
        var sequence = current;
        var callback = finished;
        current = null;
        previewFocus = null;
        finished = null;
        jobs.Clear();
        advance = false;
        shake = Vector2.zero;
        if (effects) effects.Stop();
        if (dialogue) dialogue.SetActive(false);
        SetFade(0);
        if (lens) { lens.transform.position = home; lens.orthographicSize = homeSize; }
        if (restoreBrain && brain) brain.enabled = true;
        if (skipped && !preview)
        {
            foreach (var cue in sequence.actions)
                if (cue.type == Kind.Move && cue.actor && cue.path && cue.path.points.Count > 0)
                    cue.actor.Place(cue.path.points[cue.path.points.Count-1].position);
        }
        foreach (var actor in actors) if (actor) actor.Release(preview || !completed);
        actors.Clear();
        if (session) session.Leave(GameManager.Mode.Cutscene);
        ending = false;
        if (preview || !completed || !session || !session.Playing) return;
        sequence.Played = true;
        if (skipped) sequence.onSkipped.Invoke();
        sequence.onComplete.Invoke();
        callback?.Invoke();
    }

    private void OnDisable() => End(false, false);
}
