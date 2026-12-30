using UnityEngine;
using TMPro;

public sealed class FirstLevel : MonoBehaviour
{
    public GameManager session;
    public CutsceneDirector director;
    public CinematicSequence intro, reveal, escape;
    public WorldPickup cache;
    public EnemyHandler hunter;
    public Transform exitPoint;
    public GameObject objective;
    public TMP_Text objectiveText;
    public Vector2 northRoad, westTurn, southTurn;
    private bool retrieved, escaped, passedWest;
    private float nextRefresh;
    private CapsuleCollider2D body;

    private void Start()
    {
        body = session.survivor.GetComponent<CapsuleCollider2D>();
        cache.Collected += FoundCache;
        intro.TryPlay();
    }

    private void FoundCache()
    {
        if (retrieved) return;
        retrieved = true;
        hunter.gameObject.SetActive(true);
        nextRefresh = 0;
        reveal.TryPlay(() => PlayerControls.ReportNoise(body.bounds.center, 30f));
    }

    private void Update()
    {
        if (objective.activeSelf != session.Playing) objective.SetActive(session.Playing);
        if (!session.Playing || escaped || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.1f;
        Vector2 point = retrieved ? exitPoint.position : cache.transform.position;
        Vector2 position = body.bounds.center;
        string goal = retrieved ? "REACH THE GATE" : "FIND THE RATION CRATE";
        if (!retrieved && position.x > northRoad.x - 4 && position.y < northRoad.y - 1)
        {
            point = northRoad;
            goal = "TAKE THE NORTH ROAD";
        }
        if (retrieved)
        {
            if (position.x <= westTurn.x + 0.8f || position.y < southTurn.y + 1) passedWest = true;
            if (!passedWest) { point = westTurn; goal = "ROUND THE BUILDING"; }
            else if (position.y > southTurn.y + 1)
            {
                point = southTurn;
                goal = "TAKE THE SOUTH ROAD";
            }
        }
        Vector2 delta = point - position;
        int sector = Mathf.RoundToInt(Mathf.Atan2(delta.y, delta.x) / (Mathf.PI / 4));
        string bearing = directions[(sector + 8) % 8];
        objectiveText.text = goal +
            "    " + (delta.magnitude < 1.2f ? "HERE" : bearing + "   " + Mathf.CeilToInt(delta.magnitude) + " M");
    }

    private static readonly string[] directions = { "E", "NE", "N", "NW", "W", "SW", "S", "SE" };

    private void OnTriggerEnter2D(Collider2D other) => TryEscape(other);
    private void OnTriggerStay2D(Collider2D other) => TryEscape(other);
    private void TryEscape(Collider2D other)
    {
        if (!retrieved || escaped || !session.Playing || other != body) return;
        escaped = escape.TryPlay(() => session.Finish(true));
    }

    private void OnDestroy()
    {
        if (cache) cache.Collected -= FoundCache;
    }
}
