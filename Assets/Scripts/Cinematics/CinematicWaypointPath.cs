using UnityEngine;
using UnityEngine.Events;
using System.Collections.Generic;

public sealed class CinematicWaypointPath : MonoBehaviour
{
    [System.Serializable]
    public sealed class Point
    {
        public Vector2 position;
        [Min(0)] public float wait;
        public CinematicAction.Facing facing;
        public UnityEvent onArrival = new UnityEvent();
        public UnityEvent onLeaving = new UnityEvent();
    }

    [Tooltip("World coordinates. Drag the numbered handles in Scene view.")]
    public List<Point> points = new List<Point>();

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        for (int i = 0; i < points.Count; i++)
        {
            Gizmos.DrawWireSphere(points[i].position, .12f);
            if (i > 0) Gizmos.DrawLine(points[i-1].position, points[i].position);
        }
    }
}
