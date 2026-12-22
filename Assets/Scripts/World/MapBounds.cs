using UnityEngine;

// The edge of the battlefield: an outline round the playable map (x/z
// corners, made by the map builder part way up the bank at the map edge)
// and a floor under the world. There is no wall; the bank and the hills
// carry on past it. BoundsWatch on each player warns them once they are
// outside, and the server kills them if they stay out.
//
// Built by Tools > Wire and Warfare > Build Western Front Map as
// "Map (generated)/Map Bounds" (the outline is drawn in the Scene view).
public class MapBounds : MonoBehaviour
{
    [Tooltip("Corners of the outline (x, z), in order round the map.")]
    public Vector2[] outline = new Vector2[0];

    [Tooltip("Seconds a player may stay outside before they die.")]
    public float secondsAllowed = 10f;

    [Tooltip("Anyone below this height has fallen out of the world and dies at once (metres).")]
    public float fallOutBelowY = -20f;

    private float[] xs;
    private float[] zs;

    private static MapBounds current;
    private static float nextLookup;

    // The map's bounds, or null on a map without any.
    public static MapBounds Current
    {
        get
        {
            if (current == null && Time.unscaledTime >= nextLookup)
            {
                nextLookup = Time.unscaledTime + 2f;
                current = FindAnyObjectByType<MapBounds>();
            }

            return current;
        }
    }

    private void OnEnable()
    {
        current = this;
        Cache();
    }

    private void OnDisable()
    {
        if (current == this)
        {
            current = null;
        }
    }

    private void OnValidate()
    {
        Cache();
    }

    public bool Inside(Vector3 position)
    {
        if (xs == null || xs.Length != outline.Length)
        {
            Cache();
        }

        return BoundsRules.Inside(position.x, position.z, xs, zs);
    }

    public bool FellOut(Vector3 position)
    {
        return position.y < fallOutBelowY;
    }

    private void Cache()
    {
        int n = outline != null ? outline.Length : 0;
        xs = new float[n];
        zs = new float[n];

        for (int i = 0; i < n; i++)
        {
            xs[i] = outline[i].x;
            zs[i] = outline[i].y;
        }
    }

    private void OnDrawGizmosSelected()
    {
        DrawOutline(new Color(1f, 0.2f, 0.1f, 1f));
    }

    private void OnDrawGizmos()
    {
        DrawOutline(new Color(1f, 0.2f, 0.1f, 0.35f));
    }

    private void DrawOutline(Color colour)
    {
        if (outline == null || outline.Length < 2)
        {
            return;
        }

        Terrain terrain = Terrain.activeTerrain;
        Gizmos.color = colour;
        Vector3 previous = Point(outline[outline.Length - 1], terrain);

        foreach (Vector2 corner in outline)
        {
            Vector3 point = Point(corner, terrain);
            Gizmos.DrawLine(previous, point);
            previous = point;
        }
    }

    private static Vector3 Point(Vector2 corner, Terrain terrain)
    {
        var point = new Vector3(corner.x, 0f, corner.y);
        point.y = terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y + 1f : 2f;
        return point;
    }
}
