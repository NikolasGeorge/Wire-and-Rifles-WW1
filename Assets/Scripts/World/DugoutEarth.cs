using System;
using System.Collections.Generic;
using UnityEngine;

// The earth heaped over a dugout as a net of points (DugoutRules.HeapAt): for the model and
// its solid part, and once more for every finished one, drawn over into the ground it stands
// on, so that it swells out of it and nowhere meets it at an edge (the user's wish).
public static class DugoutEarth
{
    private const float Under = -0.9f, Cut = -0.12f;
    private const float Hidden = 0.05f;     // under the ground where it has run out

    private static readonly float[] Aside = MakeAside(), Along = MakeAlong();

    private static float[] MakeAside()
    {
        var right = new List<float> { 0.5f, 1f, 1.45f, 1.5f, 1.62f, 1.8f };
        for (float x = 2.05f; x < DugoutRules.HeapHalf; x += 0.27f) right.Add(x);
        right.Add(DugoutRules.HeapHalf);
        var all = new List<float> { 0f };

        foreach (float x in right)
        {
            all.Add(x);
            all.Insert(0, -x);
        }

        return all.ToArray();
    }

    private static float[] MakeAlong()
    {
        var all = new List<float> { DugoutRules.HeapFront, -0.24f, -0.12f, 0f, 0.12f, 0.24f, 0.36f, 0.5f, 0.65f, 0.82f, 1f };
        for (float z = 1.25f; z < DugoutRules.HeapBack; z += 0.28f) all.Add(z);
        all.Add(DugoutRules.HeapBack);
        return all.ToArray();
    }

    // ground: its height at a spot in the dugout's axes, over the sill; null: none, the
    // heap goes on down. less: smaller by this, for what is solid.
    public static void Fill(Mesh mesh, Func<float, float, float> ground, float less = 0f)
    {
        int across = Aside.Length, rows = Along.Length;
        var points = new Vector3[across * rows];
        var lies = new Color[points.Length];
        var gone = new bool[points.Length];
        var paint = new Vector2[points.Length];

        for (int n = 0; n < rows; n++)
        {
            for (int i = 0; i < across; i++)
            {
                float x = Aside[i], z = Along[n], height;
                int at = n * across + i;
                lies[at] = new Color(0f, 1f, 0f);

                if (Mathf.Abs(x) < 1.48f && z < 0.6f)
                {
                    // Behind the bags and the beam: it only closes the gap over them.
                    z = Mathf.Max(z, Cut);
                    height = DugoutRules.HeapAt(x, z) - 0.3f * (1f - Mathf.InverseLerp(Cut, 0.6f, z));
                }
                else
                {
                    height = Mathf.Max(Under, DugoutRules.HeapAt(x, z));

                    if (ground != null)
                    {
                        float its = ground(x, z);

                        // At its own rim there is nothing left of it.
                        float rim = Mathf.Clamp01(Mathf.Min((DugoutRules.HeapHalf - Mathf.Abs(x)) / 0.8f, (DugoutRules.HeapBack - z) / 0.8f, (z - DugoutRules.HeapFront) / 0.25f));
                        gone[at] = height < its - DugoutRules.Swell - 0.02f || rim <= 0f && height < its;
                        height = DugoutRules.Swelling(height, its, DugoutRules.Swell * Mathf.Max(0.01f, rim));
                        float over = height - its, on = 1f - Mathf.Clamp01(over / 0.3f);
                        height -= Hidden * Mathf.Clamp01(1f - over / 0.06f);
                        lies[at] = new Color(on, 0.85f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.9f, over)), 0f);
                    }
                }

                points[at] = new Vector3(x - Mathf.Clamp(x, -1f, 1f) * less, height - less, z + (n < 8 ? less : 0f));
                paint[at] = new Vector2(x, z) / 5f;
            }
        }

        var corners = new List<int>();

        for (int n = 0; n + 1 < rows; n++)
        {
            for (int i = 0; i + 1 < across; i++)
            {
                int here = n * across + i;

                if (!(gone[here] && gone[here + 1] && gone[here + across] && gone[here + across + 1]))
                {
                    corners.AddRange(new[] { here, here + across, here + 1, here + 1, here + across, here + across + 1 });
                }
            }
        }

        mesh.Clear();
        mesh.vertices = points;
        mesh.uv = paint;
        mesh.colors = lies;
        mesh.triangles = corners.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
    }
}
