using System.Collections.Generic;
using UnityEngine;

// A line on the ground round where the Officer's shells are going to fall. He alone sees one while he chooses the
// spot (StrikeCaller); once it is called, the explosive ones' stays for his side in blue, and for the enemy in red
// where he is warned at all (StrikeStats.WarnsEnemy), till the last shell has gone off (the user, 26 December 2026).
// Only a look, on each player's own screen.
public class StrikeArea : MonoBehaviour
{
    private const int Points = 160;
    private const float Width = 0.3f, FadeSeconds = 1f;

    private static readonly Color Ours = new Color(0.3f, 0.6f, 1f, 0.85f), Theirs = new Color(1f, 0.22f, 0.16f, 0.85f);
    private static readonly List<StrikeArea> shown = new List<StrikeArea>();
    private static Material material;

    private LineRenderer line;
    private Color colour;
    private float goneAt;

    public static void Show(StrikeType type, Vector3 mark, Vector3 ahead, bool friendly, float seconds)
    {
        if (Application.isBatchMode || FrontAmbience.Headless)
        {
            return;
        }

        LineRenderer line = Make("StrikeArea");
        Lay(line, type, mark, ahead);
        line.widthMultiplier = Width;
        StrikeArea area = line.gameObject.AddComponent<StrikeArea>();
        area.line = line;
        area.colour = friendly ? Ours : Theirs;
        area.goneAt = Time.time + seconds;
        line.startColor = line.endColor = area.colour;
        shown.Add(area);
    }

    public static void ClearAll()
    {
        foreach (StrikeArea area in shown)
        {
            if (area != null)
            {
                Destroy(area.gameObject);
            }
        }

        shown.Clear();
    }

    public static LineRenderer Make(string name)
    {
        LineRenderer line = new GameObject(name) { layer = KillPhotos.NotInPhotos }.AddComponent<LineRenderer>();
        line.sharedMaterial = material != null ? material : material = new Material(Shader.Find("Sprites/Default"));
        line.loop = true;
        line.positionCount = Points;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    // Along the ground. mark, ahead: as FortificationManager.LayStrike has them.
    public static void Lay(LineRenderer line, StrikeType type, Vector3 mark, Vector3 ahead)
    {
        Terrain terrain = Terrain.activeTerrain;

        for (int i = 0; i < Points; i++)
        {
            StrikeRules.Edge(type, i / (float)Points, out float x, out float z);
            Vector3 point = FortificationManager.StrikeSpot(mark, ahead, x, z);

            if (terrain != null)
            {
                point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
            }

            line.SetPosition(i, point + Vector3.up * 0.4f);
        }
    }

    private void Update()
    {
        float left = goneAt - Time.time;

        if (left <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        if (left < FadeSeconds)
        {
            line.startColor = line.endColor = new Color(colour.r, colour.g, colour.b, colour.a * left / FadeSeconds);
        }
    }

    private void OnDestroy()
    {
        shown.Remove(this);
    }
}
