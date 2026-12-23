using UnityEngine;

// How deep the ground may be dug, spot by spot (DigRules.Allowed): full depth in
// the open, less in a trench that is there already and by a building. Worked
// out by the map builder from its own plan (MapBuilder.DigLimits) and saved, so
// that the server and every client go by the very same numbers.
public class DigLimits : ScriptableObject
{
    public float lowX, lowZ;
    [Tooltip("Metres between two values.")]
    public float cell = 1.25f;
    public int across, along;

    [Tooltip("Centimetres, row by row along x.")]
    [HideInInspector] public byte[] depth = new byte[0];

    // Metres, evenly between the values; beyond the map as at its edge.
    public float At(float x, float z)
    {
        if (depth == null || across < 2 || along < 2 || depth.Length < across * along)
        {
            return DigRules.OpenDepth;
        }

        float u = Mathf.Clamp((x - lowX) / cell, 0f, across - 1.001f), v = Mathf.Clamp((z - lowZ) / cell, 0f, along - 1.001f);
        int i = (int)u, k = (int)v;
        float near = Mathf.Lerp(depth[k * across + i], depth[k * across + i + 1], u - i);
        float far = Mathf.Lerp(depth[(k + 1) * across + i], depth[(k + 1) * across + i + 1], u - i);
        return Mathf.Lerp(near, far, v - k) * 0.01f;
    }
}
