using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Hun spikes (the user's wish): the spike of the Pickelhaube on the German elites, on their
// helmets and up through their hoods, all in dark steel (his choice). The Officer's is on his Pickelhaube (OfficerHelmet.cs). On a helmet it flies off
// with it. SetUpEliteWearFromCommandLine makes them.
public static partial class SoldierAnimationSetup
{
    private static readonly Color SpikeSteel = new Color(0.205f, 0.222f, 0.23f), SpikeSteelDark = new Color(0.128f, 0.14f, 0.146f);

    // As bold as the class (the user's rule; the full 13 cm on everybody were too big, 8 is his
    // smallest): 12, 11, 10, 9 and 8 cm. The
    // Sentry stands in the open behind his plates, the Tank Hunter hides.
    private static readonly Dictionary<EliteKind, float> SpikeSizes = new Dictionary<EliteKind, float>
    {
        { EliteKind.Sentry, 0.93f }, { EliteKind.TrenchRaider, 0.853f }, { EliteKind.FlameTrooper, 0.775f }, { EliteKind.FieldSurgeon, 0.698f }, { EliteKind.TankHunter, 0.62f },
    };

    // From where it stands: a plate with four studs, a string of pearls, the neck, the fluted spike.
    private static Facets Spike(Vector3 foot, Vector3 up, bool hooded, float size)
    {
        var f = new Facets();
        up = Vector3.Slerp(up.normalized, Vector3.up, 0.6f).normalized;
        Color metal = SpikeSteel, dark = SpikeSteelDark;
        Quaternion turn = Quaternion.FromToRotation(Vector3.up, up);
        Vector3 On(float around, float radius, float high) => foot + turn * new Vector3(Mathf.Sin(around * Mathf.Deg2Rad) * radius, high, Mathf.Cos(around * Mathf.Deg2Rad) * radius);

        // Through cloth it stands in a leather ring.
        if (hooded) f.Lathe(BlackLeather, foot, up, 20, (-0.014f, 0.046f), (-0.007f, 0.0475f), (-0.001f, 0.045f), (0.0015f, 0.038f), (0.0015f, 0.02f));

        f.Lathe(metal, foot, up, 24, (-0.013f, 0.04f), (-0.007f, 0.0405f), (-0.0035f, 0.0385f), (0.0005f, 0.034f), (0.0042f, 0.0275f), (0.007f, 0.0205f), (0.0085f, 0.0185f), (0.0085f, 0.0145f));
        for (int i = 0; i < 4; i++)
        {
            Vector3 stud = On(45f + i * 90f, 0.0305f, 0.0022f);
            f.Lathe(dark, stud, up, 10, (-0.002f, 0.0062f), (0.0008f, 0.006f), (0.0012f, 0.0048f));
            f.Ball(metal, stud + up * 0.0022f, 0.0045f, 10, 5);
        }

        for (int i = 0; i < 16; i++) f.Ball(metal, On(i * 22.5f, 0.0166f, 0.0102f), 0.0028f, 7, 4);
        f.Lathe(dark, foot, up, 16, (0.008f, 0.0152f), (0.0128f, 0.0136f), (0.018f, 0.0112f), (0.0205f, 0.011f));
        f.Lathe(metal, foot, up, 16, (0.0195f, 0.0112f), (0.0208f, 0.0142f), (0.0238f, 0.0149f), (0.0268f, 0.0138f), (0.028f, 0.0112f));

        // Eight flutes, running up to the point.
        const float from = 0.0275f, to = 0.128f;
        float Radius(float t) => Mathf.Lerp(0.0112f, 0.0011f, Mathf.Pow(t, 0.92f));
        f.Lathe(dark, foot, up, 16, Enumerable.Range(0, 9).Select(i => { float t = i / 8f; return (Mathf.Lerp(from, to, t), Radius(t) * 0.84f); }).Append((to + 0.0012f, 0f)).ToArray());
        for (int i = 0; i < 8; i++)
            f.Sweep(metal, 5, 1f, turn * Vector3.forward, false, Enumerable.Range(0, 9).Select(k => { float t = k / 8f, r = Radius(t); return (On(i * 45f, r * 0.72f, Mathf.Lerp(from, to, t)), Mathf.Max(0.0006f, r * 0.33f), Mathf.Max(0.0006f, r * 0.33f)); }).ToArray());
        f.Ball(metal, foot + up * (to + 0.0006f), 0.0016f, 8, 5);

        // From afar as long but half as thick again, or it would be gone at 25 m.
        f.FarAs(g =>
        {
            if (hooded) g.Lathe(BlackLeather, foot, up, 8, (-0.014f, 0.046f), (-0.002f, 0.046f), (0.0015f, 0.036f));
            g.Lathe(metal, foot, up, 8, (-0.01f, 0.041f), (0f, 0.036f), (0.0085f, 0.02f));
            g.Lathe(metal, foot, up, 6, (0.006f, 0.0185f), (0.03f, 0.0168f), (0.1295f, 0.0042f));
        });
        return f.In(Matrix4x4.Translate(foot) * Matrix4x4.Scale(Vector3.one * size) * Matrix4x4.Translate(-foot));
    }

    // The top of a thing he wears on his head, over the middle of it.
    private static (Vector3 at, Vector3 up) CrownOf(Figure b, IEnumerable<MeshFilter> shells)
    {
        var feel = new List<MeshCollider>();

        foreach (MeshFilter shell in shells)
        {
            MeshCollider skin = new GameObject("Crown").AddComponent<MeshCollider>();
            skin.transform.SetPositionAndRotation(shell.transform.position, shell.transform.rotation);
            skin.transform.localScale = shell.transform.lossyScale;
            skin.sharedMesh = shell.sharedMesh;
            feel.Add(skin);
        }

        Physics.SyncTransforms();

        // Four points round the middle give the slope, the highest of all five the height.
        Vector3 Down(float x, float z)
        {
            var ray = new Ray(new Vector3(x, b.eyeY + 1f, z), Vector3.down);
            float near = 2f;
            foreach (MeshCollider skin in feel) if (skin.Raycast(ray, out RaycastHit hit, near)) near = hit.distance;
            return ray.GetPoint(near);
        }

        const float wide = 0.03f;
        Vector3 middle = Down(0f, b.headZ), left = Down(-wide, b.headZ), right = Down(wide, b.headZ), ahead = Down(0f, b.headZ + wide), behind = Down(0f, b.headZ - wide);
        foreach (MeshCollider skin in feel) Object.DestroyImmediate(skin.gameObject);
        // Some have a pinhole at the very top.
        middle.y = Mathf.Max(middle.y, (left.y + right.y + ahead.y + behind.y) * 0.25f + 0.0025f);
        Vector3 up = Vector3.Cross(ahead - behind, right - left).normalized;
        return (middle, up.y < 0f ? -up : up);
    }

    private static (Vector3 at, Vector3 up) CrownOf(Figure b, Facets shape)
    {
        GameObject shown = shape.Show("Crown");
        (Vector3, Vector3) top = CrownOf(b, shown.GetComponentsInChildren<MeshFilter>());
        Object.DestroyImmediate(shown);
        return top;
    }
}
