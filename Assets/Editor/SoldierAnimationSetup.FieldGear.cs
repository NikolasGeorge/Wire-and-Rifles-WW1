using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Four pieces after Battlefield 1's, from pages the user sent: the Trench Raider's club, the repair
// tool (a spanner whose other end is a hammer with a pick), the Granatenwerfer 16 with its bomb and
// the heliograph. In the paint of the rest of the equipment (KitPaint.cs). The club and
// the mortar are in the game (Mortar is put together of Mortar_Base, Mortar_Tube, which tips about its
// trunnions, and Mortar_Bomb; Mortar_Carried is the same laid flat, by the bar of its plate);
// RepairTool and Heliograph are models only so far.
// Batch FieldGearFromCommandLine makes them anew, fits the club and renders field-gear.png.
public static partial class SoldierAnimationSetup
{
    private static readonly string[] FieldGear = { "RaiderClub", "RepairTool", "Mortar_Base", "Mortar_Tube", "Mortar_Bomb", "Heliograph" };

    // Where the tube of the mortar turns, how far up it is tipped, and where on it the bomb sits.
    private static readonly Vector3 MortarTrunnion = new Vector3(0f, 0.13f, -0.012f);
    private const float MortarTipped = 50f, MortarSeat = 0.1f;

    // Words on something flat, by their middle; right and up as they are read.
    private static void Print(Facets f, Color of, string words, Vector3 middle, Vector3 right, Vector3 up, float high)
    {
        float wide = high * 0.54f, step = high * 0.75f, from = -((words.Length - 1) * step + wide) * 0.5f;
        Vector3 outward = Vector3.Cross(up, right);
        (Vector3, Vector3) On(float x, float y) => (middle + right * x + up * ((y - 0.5f) * high), outward);

        for (int n = 0; n < words.Length; n++)
        {
            (float x, float y)[][] strokes = letters.TryGetValue(words[n], out var letter) ? letter : figures.TryGetValue(words[n], out var figure) ? new[] { figure } : null;
            if (strokes == null) continue;
            foreach ((float x, float y)[] line in strokes)
            for (int i = 1; i < line.Length; i++) f.Stroke(of, On(from + n * step + line[i - 1].x * wide, line[i - 1].y), On(from + n * step + line[i].x * wide, line[i].y), high * 0.15f);
        }
    }

    // A band round something turned about z, cut crosswise to be gripped.
    private static void Knurled(Facets f, Color of, float from, float to, float radius, int around, int along, float high)
    {
        Vector3 P(int i, float z) => new Vector3(Mathf.Cos(i * Mathf.PI * 2f / around) * radius, Mathf.Sin(i * Mathf.PI * 2f / around) * radius, z);
        f.OnlyNear(() => { for (int i = 0; i < around; i++) f.Chequered(of, P(i, from), P(i + 1, from), P(i + 1, to), P(i, to), (P(i, 0f) + P(i + 1, 0f)).normalized, 1, along, high); });
    }

    // ---- The Raider's club ----

    // Along z, its head at +z: a hexagonal bar, a turned head with twelve points, vines engraved round them.
    private static void RaiderClubParts(Bench b)
    {
        const float foot = 0.158f, r = 0.0247f;
        b.Draw(f =>
        {
            f.Sweep(Steel, 6, 1f, Vector3.up, false, (new Vector3(0f, 0f, -0.14f), 0.0082f, 0.0082f), (new Vector3(0f, 0f, 0.165f), 0.0082f, 0.0082f));
            f.Lathe(Steel, Vector3.forward * foot, Vector3.forward, 28, (0f, 0.0098f), (0.0024f, 0.0146f), (0.0072f, 0.0146f), (0.0096f, 0.0118f), (0.0125f, 0.0118f), (0.029f, 0.0238f), (0.031f, 0.0253f), (0.0425f, 0.0253f), (0.0434f, 0.0236f), (0.0456f, 0.0236f), (0.0465f, r), (0.1395f, r), (0.1404f, 0.0236f), (0.1426f, 0.0236f), (0.1435f, 0.0253f), (0.163f, 0.0253f), (0.1655f, 0.0238f), (0.1695f, 0.0205f), (0.1712f, 0.0182f), (0.1712f, 0.0105f), (0.1698f, 0.0098f));
            Knurled(f, Steel, foot + 0.0315f, foot + 0.042f, 0.0254f, 32, 3, 0.0011f);
            Knurled(f, Steel, foot + 0.144f, foot + 0.1625f, 0.0254f, 32, 5, 0.0011f);
        });

        // On the head: so far along it, so far round it.
        (Vector3 at, Vector3 outward) On(float z, float round) { float a = round / r; var way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); return (way * (r + 0.0001f) + Vector3.forward * z, way); }
        void Engraved(Facets f, List<Vector3> line)
        {
            for (int i = 1; i < line.Count; i++)
            {
                f.Stroke(Dark, On(line[i - 1].x, line[i - 1].y), On(line[i].x, line[i].y), 0.0011f);
                Vector3 aside = Vector3.Cross(line[i] - line[i - 1], Vector3.forward).normalized * 0.00088f;
                f.Stroke(EdgeOfSteel, On(line[i - 1].x + aside.x, line[i - 1].y + aside.y), On(line[i].x + aside.x, line[i].y + aside.y), 0.0005f);
            }
        }

        for (int row = 0; row < 4; row++)
        {
            float round = row * Mathf.PI * 0.5f * r;

            for (int n = 0; n < 3; n++)
            {
                float z = foot + 0.093f + (n - 1) * 0.0315f, way = n % 2 == 0 ? 1f : -1f;
                Vector3 middle = new Vector3(z, round, 0f);

                // One point: a collar, a neck and a bullet's shape, ground bright towards its tip.
                b.Put(On(z, round).at, Quaternion.LookRotation(On(z, round).outward), f =>
                {
                    f.Lathe(Steel, Vector3.back * 0.003f, Vector3.forward, 12, (0f, 0.0072f), (0.0042f, 0.0072f), (0.0052f, 0.0062f), (0.0062f, 0.0052f), (0.0076f, 0.0052f), (0.0084f, 0.0058f), (0.0265f, 0.0058f));
                    f.Lathe(Worn, Vector3.forward * 0.0234f, Vector3.forward, 12, (0f, 0.0058f), (0.006f, 0.0052f), (0.0115f, 0.0039f), (0.0165f, 0.0021f), (0.0198f, 0f));
                }, new Vector3(row * 0.03f, n * 0.02f, n * 0.05f));

                b.Draw(f => f.OnlyNear(() =>
                {
                    foreach ((float from, float to, float near, float far) in new[] { (-30f, 215f, 0.0092f, 0.0098f), (0f, 178f, 0.0122f, 0.0116f) })
                    {
                        var line = Enumerable.Range(0, 13).Select(i => { float t = i / 12f, a = way * Mathf.Lerp(from, to, t) * Mathf.Deg2Rad, far2 = Mathf.Lerp(near, far, t); return middle + new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * far2; }).ToList();
                        Engraved(f, line);
                    }

                    // A vine to the next one, curled up at its end.
                    if (n == 2) return;
                    Vector3 p = middle + new Vector3(0.0085f, way * 0.0095f, 0f);
                    Engraved(f, Facets.Curve(new[] { p, p + new Vector3(0.006f, way * 0.0042f, 0f), p + new Vector3(0.0125f, way * 0.0025f, 0f), p + new Vector3(0.0165f, way * 0.0058f, 0f), p + new Vector3(0.0145f, way * 0.0092f, 0f), p + new Vector3(0.0112f, way * 0.0078f, 0f), p + new Vector3(0.0128f, way * 0.0056f, 0f) }, 3));
                    Engraved(f, Facets.Curve(new[] { p + new Vector3(0.004f, way * 0.0035f, 0f), p + new Vector3(0.0035f, way * 0.0075f, 0f), p + new Vector3(0.0062f, way * 0.0098f, 0f), p + new Vector3(0.0085f, way * 0.0078f, 0f) }, 3));
                }));
            }
        }

        // What he holds: a collar, black leather sewn on in seven turns, a pommel.
        b.Draw(f =>
        {
            f.Lathe(Steel, Vector3.back * 0.146f, Vector3.forward, 22, (0f, 0.0165f), (0.0014f, 0.0192f), (0.008f, 0.0192f), (0.0098f, 0.0178f), (0.0112f, 0.0142f), (0.0136f, 0.0132f), (0.0152f, 0.0098f));
            f.Lathe(Steel, Vector3.back * 0.33f, Vector3.forward, 22, (0f, 0.0055f), (0.0022f, 0.0118f), (0.0062f, 0.0162f), (0.0112f, 0.0186f), (0.0205f, 0.0194f), (0.0214f, 0.0181f), (0.0236f, 0.0181f), (0.0245f, 0.0194f), (0.0285f, 0.0194f), (0.0302f, 0.0178f), (0.0325f, 0.0152f));
        });
        b.Draw(f =>
        {
            var cuts = new List<(float, float)>();

            for (int i = 0; i < 7; i++)
            {
                float z = i * 0.0218f, thick = 0.0171f + 0.0009f * Mathf.Sin((i + 0.5f) / 7f * Mathf.PI);
                cuts.AddRange(new[] { (z, thick - 0.0016f), (z + 0.0012f, thick), (z + 0.0197f, thick), (z + 0.0209f, thick - 0.0016f) });
            }

            f.Lathe(KitHide, Vector3.back * 0.2985f, Vector3.forward, 20, cuts.ToArray());
        });
    }

    private static Color EdgeOfSteel => Worn;

    // ---- The repair tool ----

    // Along z, the hammer at +z, its pick at +y, the jaws at -z. One forging with its flash ground off.
    private static void RepairToolParts(Bench b)
    {
        const float half = 0.0082f;
        (float z, float y)[] side = { (0.092f, 0.0195f), (0.03f, 0.0188f), (-0.04f, 0.0194f), (-0.078f, 0.0212f), (-0.096f, 0.0262f), (-0.11f, 0.0365f), (-0.124f, 0.0498f), (-0.138f, 0.0592f), (-0.153f, 0.0622f), (-0.167f, 0.0582f), (-0.1775f, 0.0488f), (-0.1832f, 0.0368f), (-0.181f, 0.0312f), (-0.1585f, 0.0302f), (-0.142f, 0.0168f) };
        var body = new List<(float, float)> { (0.172f, 0.0165f), (0.1665f, 0.0205f), (0.133f, 0.0292f), (0.1195f, 0.0262f), (0.108f, 0.0215f) };
        body.AddRange(side);
        body.AddRange(side.Reverse().Select(p => (p.z, -p.y)));
        body.AddRange(new[] { (0.112f, -0.0202f), (0.128f, -0.0232f), (0.168f, -0.0215f), (0.172f, -0.0165f) });
        b.Draw(f =>
        {
            f.Cut(KitTin, -half, half, 0.0022f, body.ToArray());

            // The hollow along either side of the shank, a lip round it, and what is stamped in it.
            foreach (int x in Sides)
            {
                var rim = new List<(Vector3, float, float)>();
                for (int i = 0; i <= 8; i++) { float a = (i * 22.5f) * Mathf.Deg2Rad; rim.Add((new Vector3(x * (half + 0.0001f), Mathf.Cos(a) * 0.0098f, 0.0895f + Mathf.Sin(a) * 0.0098f), 0.0016f, 0.0011f)); }
                for (int i = 0; i <= 8; i++) { float a = (180f + i * 22.5f) * Mathf.Deg2Rad; rim.Add((new Vector3(x * (half + 0.0001f), Mathf.Cos(a) * 0.0098f, -0.0645f + Mathf.Sin(a) * 0.0098f), 0.0016f, 0.0011f)); }
                f.Sweep(KitTin, 6, 1f, Vector3.right * x, true, rim.ToArray());
                var floor = rim.Select(p => (p.Item1.z, p.Item1.y)).ToArray();
                f.Cut(Dark, x > 0 ? half - 0.002f : -half - 0.0002f, x > 0 ? half + 0.0002f : -half + 0.002f, 0f, floor);
                f.Cut(Steel, x > 0 ? half - 0.002f : -half - 0.0005f, x > 0 ? half + 0.0005f : -half + 0.002f, 0f, floor.Select(p => (p.Item1 > 0f ? 0.0895f + (p.Item1 - 0.0895f) * 0.82f : -0.0645f + (p.Item1 + 0.0645f) * 0.82f, p.Item2 * 0.82f)).ToArray());
                f.OnlyNear(() => Print(f, Worn, "1916", new Vector3(x * (half + 0.0006f), 0f, -0.04f), Vector3.forward * x, Vector3.up, 0.0088f));
                f.OnlyNear(() => Print(f, Dark, "35", new Vector3(x * half, 0f, -0.112f), Vector3.forward * x, Vector3.up, 0.0115f));
            }

            // Ground where it grips the nut.
            foreach (int y in Sides) f.Turned(Worn, new Vector3(0f, y * 0.0305f, -0.1705f), new Vector3(half * 2f - 0.003f, 0.0016f, 0.018f), Quaternion.Euler(-y * 2.5f, 0f, 0f), 0f);
        });

        // The pick: out of the head, drawn to a point that droops.
        b.Draw(f =>
        {
            f.Sweep(KitTin, 14, 0.5f, Vector3.forward, false, (new Vector3(0f, 0.014f, 0.1495f), 0.0112f, 0.0205f), (new Vector3(0f, 0.026f, 0.1495f), 0.0108f, 0.0196f), (new Vector3(0f, 0.036f, 0.1492f), 0.01f, 0.0162f), (new Vector3(0f, 0.05f, 0.1482f), 0.0088f, 0.0122f), (new Vector3(0f, 0.068f, 0.1462f), 0.0074f, 0.009f), (new Vector3(0f, 0.082f, 0.144f), 0.0062f, 0.0068f));
            f.Sweep(Steel, 8, 0.6f, Vector3.forward, false, (new Vector3(0f, 0.0815f, 0.1441f), 0.0061f, 0.0067f), (new Vector3(0f, 0.094f, 0.1418f), 0.004f, 0.0044f), (new Vector3(0f, 0.107f, 0.139f), 0.0012f, 0.0012f));
        });

        // The hammer: a neck, a round head with a flat bright face.
        b.Draw(f =>
        {
            f.Sweep(KitTin, 16, 0.6f, Vector3.forward, false, (new Vector3(0f, -0.012f, 0.1495f), 0.0115f, 0.0205f), (new Vector3(0f, -0.0245f, 0.1495f), 0.0122f, 0.0178f), (new Vector3(0f, -0.0325f, 0.1495f), 0.0142f, 0.0162f), (new Vector3(0f, -0.039f, 0.1495f), 0.0176f, 0.0182f));
            f.Lathe(KitTin, new Vector3(0f, -0.036f, 0.1495f), Vector3.down, 26, (0f, 0.0172f), (0.0026f, 0.0212f), (0.006f, 0.0236f), (0.0115f, 0.0246f), (0.024f, 0.0246f), (0.0285f, 0.0232f), (0.0312f, 0.0202f));
            f.Lathe(Worn, new Vector3(0f, -0.0668f, 0.1495f), Vector3.down, 26, (0f, 0.0204f), (0.0014f, 0.0186f), (0.0021f, 0.0122f), (0.0024f, 0f));
        });

        // The cheeks either side and the block through its end.
        b.Draw(f =>
        {
            foreach (int x in Sides)
            {
                f.Turned(KitTin, new Vector3(x * 0.0118f, 0.0015f, 0.1475f), new Vector3(0.0062f, 0.0165f, 0.0425f), Quaternion.identity, 0.0014f);
                f.Lathe(Worn, new Vector3(x * 0.0146f, 0.0015f, 0.1475f), Vector3.right * x, 14, (0f, 0.0052f), (0.0011f, 0.0048f), (0.0014f, 0.0028f), (0.0006f, 0f));
            }

            f.Turned(KitTin, new Vector3(0f, 0.0015f, 0.1745f), new Vector3(0.0232f, 0.0225f, 0.0105f), Quaternion.identity, 0.0016f);
        });
    }

    // ---- The mortar ----

    // On the ground at 0, shooting towards +z; the spade before it goes down into the earth.
    private static void MortarBaseParts(Bench b)
    {
        const float top = 0.036f;
        Vector3 c = MortarTrunnion;

        // The plate, half a moon, lying flat: what is thick along x is thick along y.
        var moon = new List<(float, float)> { (0.15f, 0.272f), (0.1425f, 0.289f), (0.125f, 0.2985f) };
        for (int i = 0; i <= 20; i++) { float a = i * 9f * Mathf.Deg2Rad; moon.Add((0.1f - 0.285f * Mathf.Sin(a), 0.302f * Mathf.Cos(a))); }
        moon.AddRange(new[] { (0.125f, -0.2985f), (0.1425f, -0.289f), (0.15f, -0.272f) });
        b.Put(Vector3.zero, Quaternion.Euler(0f, 0f, 90f), f =>
        {
            f.Cut(KitShell, 0f, top, 0.005f, moon.ToArray());
            f.Cut(Dark, -0.002f, 0.004f, 0f, moon.Select(p => ((p.Item1 - 0.02f) * 0.95f + 0.02f, p.Item2 * 0.95f)).ToArray());
        });

        // The spade.
        b.Put(new Vector3(0f, 0.022f, 0.1485f), Quaternion.Euler(11f, 0f, 0f) * Quaternion.Euler(0f, 90f, 0f), f =>
            f.Cut(KitShell, -0.0045f, 0.0045f, 0.0014f, (-0.268f, 0.008f), (0.268f, 0.008f), (0.262f, -0.012f), (0.238f, -0.098f), (0.225f, -0.108f), (-0.225f, -0.108f), (-0.238f, -0.098f), (-0.262f, -0.012f)));
        b.Draw(f =>
        {
            for (int i = -4; i <= 4; i++) if (i != 0) f.Rivet(Iron, new Vector3(i * 0.056f, top, 0.136f), Vector3.up, 0.0052f);

            // A bar to carry it by.
            f.Hose(Iron, 0.0062f, 9, 5, new Vector3(-0.086f, 0.02f, 0.146f), new Vector3(-0.086f, 0.0215f, 0.168f), new Vector3(-0.074f, 0.0225f, 0.182f), new Vector3(-0.035f, 0.023f, 0.186f), new Vector3(0.035f, 0.023f, 0.186f), new Vector3(0.074f, 0.0225f, 0.182f), new Vector3(0.086f, 0.0215f, 0.168f), new Vector3(0.086f, 0.02f, 0.146f));
            foreach (int x in Sides) { f.Turned(Iron, new Vector3(x * 0.086f, 0.0195f, 0.1535f), new Vector3(0.026f, 0.027f, 0.007f), Quaternion.identity, 0.0012f); foreach (int y in Sides) f.Rivet(Worn, new Vector3(x * 0.086f + 0.0f, 0.0195f + y * 0.0098f, 0.157f), Vector3.forward, 0.0024f); }

            // The strap over its edge that keeps the turntable from lifting.
            f.Turned(Iron, new Vector3(0f, top + 0.0016f, 0.122f), new Vector3(0.036f, 0.004f, 0.062f), Quaternion.identity, 0.0011f);
            f.Turned(Iron, new Vector3(0f, 0.018f, 0.1525f), new Vector3(0.036f, 0.042f, 0.004f), Quaternion.identity, 0.0011f);
            f.Turned(Iron, new Vector3(0f, top + 0.0072f, 0.0925f), new Vector3(0.036f, 0.0105f, 0.018f), Quaternion.identity, 0.0018f);
            foreach (int x in Sides) f.Screw(Worn, new Vector3(x * 0.0102f, top + 0.0036f, 0.128f), Vector3.up, 0.0042f, x * 40f);
        });

        // Something rough for either foot.
        foreach (int x in Sides)
        {
            b.Put(new Vector3(x * 0.182f, top, 0.052f), Quaternion.LookRotation(new Vector3(x * 0.8f, 0f, -0.6f)), f =>
            {
                f.Turned(KitTin, new Vector3(0f, 0.0008f, 0f), new Vector3(0.038f, 0.0036f, 0.128f), Quaternion.identity, 0.0009f);
                f.OnlyNear(() => f.Chequered(KitTin, new Vector3(-0.016f, 0.0026f, -0.052f), new Vector3(0.016f, 0.0026f, -0.052f), new Vector3(0.016f, 0.0026f, 0.052f), new Vector3(-0.016f, 0.0026f, 0.052f), Vector3.up, 5, 16, 0.0017f));
                foreach (int z in Sides) foreach (int w in Sides) f.Rivet(Worn, new Vector3(w * 0.0125f, 0.0026f, z * 0.058f), Vector3.up, 0.0026f);
            }, new Vector3(x * 0.05f, 0f, 0f));
        }

        // The ring with degrees round its front, the table on it, the lever that holds it.
        b.Draw(f =>
        {
            f.Lathe(KitTin, Vector3.up * top, Vector3.up, 44, (0f, 0.0985f), (0.0032f, 0.0985f), (0.0042f, 0.0975f), (0.0042f, 0.07f));
            f.OnlyNear(() =>
            {
                for (int d = -85; d <= 85; d += 5)
                {
                    float a = d * Mathf.Deg2Rad;
                    Vector3 way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)), up = Vector3.up * (top + 0.0044f);
                    f.Stroke(Dark, (way * 0.097f + up, Vector3.up), (way * (d % 15 == 0 ? 0.0885f : 0.092f) + up, Vector3.up), 0.0013f);
                    if (d % 30 == 0 && d != 0) Print(f, Dark, Mathf.Abs(d).ToString(), way * 0.0825f + up, Vector3.Cross(way, Vector3.down), way, 0.0085f);
                }
            });
            f.Lathe(KitGun, Vector3.up * top, Vector3.up, 36, (0f, 0.0745f), (0.0088f, 0.0745f), (0.0106f, 0.0728f), (0.0106f, 0.03f));
            f.Sweep(Iron, 10, 0.5f, Vector3.up, false, (new Vector3(0.066f, 0.0492f, 0.05f), 0.011f, 0.0032f), (new Vector3(0.096f, 0.0486f, 0.066f), 0.0098f, 0.0032f), (new Vector3(0.122f, 0.0462f, 0.078f), 0.0078f, 0.0032f), (new Vector3(0.152f, 0.0462f, 0.083f), 0.0072f, 0.0032f), (new Vector3(0.182f, 0.0468f, 0.08f), 0.0082f, 0.0034f), (new Vector3(0.192f, 0.0474f, 0.078f), 0.0062f, 0.003f));
            f.Lathe(Worn, new Vector3(0.069f, 0.0505f, 0.0515f), Vector3.up, 6, (0f, 0.0088f), (0.0062f, 0.0088f), (0.0072f, 0.0078f));
        });

        // The carriage: a floor, two cheeks with the bearings, a wall behind.
        b.Draw(f =>
        {
            f.Turned(KitGun, new Vector3(0f, 0.0505f, -0.02f), new Vector3(0.116f, 0.0085f, 0.174f), Quaternion.identity, 0.0014f);
            f.Turned(KitGun, new Vector3(0f, 0.0625f, 0.0625f), new Vector3(0.106f, 0.023f, 0.006f), Quaternion.identity, 0.0014f);
            for (int x = -1; x <= 1; x++) f.Screw(Worn, new Vector3(x * 0.036f, 0.0625f, 0.0655f), Vector3.forward, 0.0034f, x * 35f);

            foreach (int x in Sides)
            {
                (float z, float y)[] cheek = { (0.066f, 0.053f), (0.066f, 0.0762f), (0.044f, 0.0795f), (0.0245f, 0.0925f), (0.0125f, 0.1185f), (0.0075f, 0.1345f), (-0.0005f, 0.1452f), (-0.012f, 0.1492f), (-0.0235f, 0.1452f), (-0.0315f, 0.1345f), (-0.0365f, 0.1185f), (-0.0485f, 0.0925f), (-0.068f, 0.0795f), (-0.105f, 0.0762f), (-0.105f, 0.053f) };
                f.Cut(KitGun, x * 0.0525f - 0.0038f, x * 0.0525f + 0.0038f, 0.0013f, cheek);
                f.Turned(KitGun, new Vector3(x * 0.0625f, 0.0565f, -0.02f), new Vector3(0.0165f, 0.005f, 0.166f), Quaternion.identity, 0.0012f);
                foreach (float z in new[] { 0.05f, 0.012f, -0.052f, -0.09f }) f.Lathe(Worn, new Vector3(x * 0.0635f, 0.0588f, z), Vector3.up, 6, (0f, 0.0044f), (0.0032f, 0.0044f), (0.0038f, 0.0036f));
                foreach (float z in new[] { 0.0005f, -0.0245f }) f.Turned(KitGun, new Vector3(x * 0.0578f, 0.0855f, z), new Vector3(0.0055f, 0.056f, 0.0052f), Quaternion.Euler((z + 0.012f) * 700f, 0f, 0f), 0.0011f);
                f.Lathe(KitGun, new Vector3(x * 0.0555f, c.y, c.z), Vector3.right * x, 20, (0f, 0.0176f), (0.0052f, 0.0176f), (0.0068f, 0.016f));
                f.Lathe(Worn, new Vector3(x * 0.0618f, c.y, c.z), Vector3.right * x, 6, (0f, 0.0112f), (0.0062f, 0.0112f), (0.0074f, 0.0096f));
            }
        });
        b.Put(new Vector3(0f, 0.052f, -0.1025f), Quaternion.Euler(-13f, 0f, 0f) * Quaternion.Euler(0f, 90f, 0f), f =>
        {
            f.Cut(KitGun, -0.0032f, 0.0032f, 0.0012f, (-0.057f, 0f), (0.057f, 0f), (0.057f, 0.058f), (0.0365f, 0.0915f), (-0.0365f, 0.0915f), (-0.057f, 0.058f));
            foreach (int z in Sides) for (int i = 0; i < 2; i++) f.Rivet(Worn, new Vector3(0.0032f, 0.0125f + i * 0.036f, z * 0.0485f), Vector3.right, 0.003f);
            f.Turned(Brass, new Vector3(0.0036f, 0.052f, -0.019f), new Vector3(0.0016f, 0.024f, 0.046f), Quaternion.identity, 0.0004f);
            f.OnlyNear(() =>
            {
                Print(f, Dark, "GR 16", new Vector3(0.0046f, 0.0572f, -0.019f), Vector3.forward, Vector3.up, 0.0085f);
                Print(f, Dark, "NR 2417", new Vector3(0.0046f, 0.0462f, -0.019f), Vector3.forward, Vector3.up, 0.0058f);
            });
        });

        // The arc with its degrees, standing on a foot at the left of the table.
        b.Draw(f =>
        {
            const float near = 0.1f, far = 0.123f, from = -31f, to = 112f, x = -0.0705f;
            (float z, float y) P(float d, float r) => (c.z + Mathf.Cos(d * Mathf.Deg2Rad) * r, c.y + Mathf.Sin(d * Mathf.Deg2Rad) * r);
            var arc = Enumerable.Range(0, 23).Select(i => P(Mathf.Lerp(from, to, i / 22f), far)).Concat(Enumerable.Range(0, 23).Select(i => P(Mathf.Lerp(to, from, i / 22f), near))).ToArray();
            f.Cut(KitTin, x - 0.0022f, x + 0.0022f, 0.0006f, arc);
            f.Turned(KitGun, new Vector3(x + 0.0052f, 0.0585f, 0.072f), new Vector3(0.02f, 0.012f, 0.062f), Quaternion.identity, 0.0014f);
            foreach (float z in new[] { 0.082f, 0.0965f }) f.Screw(Worn, new Vector3(x - 0.0048f, 0.0588f, z), Vector3.left, 0.003f, z * 5000f);
            f.OnlyNear(() =>
            {
                for (int d = 0; d <= 105; d += 5)
                {
                    (float z, float y) a = P(d, far - 0.0008f), e = P(d, d % 15 == 0 ? far - 0.0085f : far - 0.0052f);
                    f.Stroke(Dark, (new Vector3(x - 0.0023f, a.y, a.z), Vector3.left), (new Vector3(x - 0.0023f, e.y, e.z), Vector3.left), 0.0012f);
                    if (d % 15 != 0 || d == 0 || d > 90) continue;
                    (float z, float y) n = P(d, near + 0.0068f);
                    Vector3 way = new Vector3(0f, Mathf.Sin(d * Mathf.Deg2Rad), Mathf.Cos(d * Mathf.Deg2Rad));
                    Print(f, Dark, d.ToString(), new Vector3(x - 0.0023f, n.y, n.z), Vector3.Cross(way, Vector3.right), way, 0.0072f);
                }
            });

            // The bar that clamps the trunnions.
            Vector3 hub = new Vector3(-0.0785f, c.y, c.z), along = Quaternion.Euler(-14f, 0f, 0f) * Vector3.forward;
            f.Lathe(Worn, new Vector3(-0.068f, c.y, c.z), Vector3.left, 14, (0f, 0.0072f), (0.0165f, 0.0072f), (0.0178f, 0.006f));
            f.Tube(Worn, hub - along * 0.052f, hub + along * 0.082f, 0.0046f, 0.0046f, 10);
            foreach (float end in new[] { -0.052f, 0.082f }) f.Ball(Worn, hub + along * end, 0.0066f, 10, 6);
        });

        // The lanyard over the wall behind, a toggle on it.
        b.Draw(f =>
        {
            Vector3 low = new Vector3(0.024f, 0.083f, -0.1415f);
            f.Hose(Cord, 0.0021f, 6, 6, new Vector3(0f, 0.09f, -0.055f), new Vector3(0.006f, 0.098f, -0.075f), new Vector3(0.016f, 0.139f, -0.112f), new Vector3(0.021f, 0.1475f, -0.1235f), new Vector3(0.0235f, 0.14f, -0.1325f), new Vector3(0.024f, 0.11f, -0.138f), low);
            f.Lathe(Walnut, low + new Vector3(-0.024f, -0.002f, 0f), Vector3.right, 12, (0f, 0.0036f), (0.002f, 0.0058f), (0.018f, 0.0068f), (0.0215f, 0.0052f), (0.0265f, 0.0052f), (0.03f, 0.0068f), (0.046f, 0.0058f), (0.048f, 0.0036f));
        });
    }

    // About its trunnions at 0, along z.
    private static void MortarTubeParts(Bench b)
    {
        b.Draw(f =>
        {
            f.Lathe(Worn, Vector3.left * 0.052f, Vector3.right, 16, (0f, 0.0128f), (0.104f, 0.0128f));
            f.Lathe(KitGun, Vector3.zero, Vector3.forward, 26, (-0.046f, 0.0205f), (-0.0435f, 0.0238f), (-0.014f, 0.0288f), (0.02f, 0.0302f), (0.05f, 0.0322f), (0.0605f, 0.0338f), (0.062f, 0.0385f), (0.0635f, 0.0398f), (0.0745f, 0.0398f), (0.076f, 0.0385f), (0.0775f, 0.0348f), (0.097f, 0.0342f), (0.1015f, 0.0322f), (0.1045f, 0.0272f), (0.1045f, 0.0202f), (0.099f, 0.0182f));
            f.Lathe(Dark, Vector3.forward * 0.0985f, Vector3.forward, 18, (0f, 0.0184f), (0.0005f, 0.018f));
            // The spigot, a bright rod with a rounded end.
            f.Lathe(Worn, Vector3.forward * 0.09f, Vector3.forward, 14, (0f, 0.0086f), (0.095f, 0.0086f), (0.101f, 0.0066f), (0.103f, 0.003f));
            for (int i = 0; i < 8; i++) { float a = (i + 0.5f) * 45f * Mathf.Deg2Rad; Vector3 way = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f); f.Lathe(Worn, way * 0.039f + Vector3.forward * 0.069f, way, 6, (0f, 0.0042f), (0.0036f, 0.0042f), (0.0044f, 0.0034f)); }
            // Two loops to lift it by.
            f.Hose(KitGun, 0.0058f, 8, 5, new Vector3(0f, 0.028f, 0.09f), new Vector3(0f, 0.052f, 0.0935f), new Vector3(0f, 0.069f, 0.086f), new Vector3(0f, 0.073f, 0.062f), new Vector3(0f, 0.066f, 0.04f), new Vector3(0f, 0.047f, 0.0325f), new Vector3(0f, 0.026f, 0.033f));
            f.Hose(KitGun, 0.0052f, 8, 5, new Vector3(0f, 0.026f, 0.022f), new Vector3(0f, 0.045f, 0.0225f), new Vector3(0f, 0.058f, 0.013f), new Vector3(0f, 0.059f, -0.01f), new Vector3(0f, 0.048f, -0.028f), new Vector3(0f, 0.022f, -0.031f));
            // The breech, the ring of its firing pin.
            f.Lathe(Iron, Vector3.back * 0.044f, Vector3.back, 18, (0f, 0.0182f), (0.0012f, 0.0194f), (0.0085f, 0.0194f), (0.0097f, 0.0182f), (0.0105f, 0.0098f), (0.0135f, 0.0092f));
            f.Ring(Worn, Vector3.back * 0.0625f, Vector3.right, 0.0062f, 0.0015f, 12, 6);
            // What runs along the arc: a block, its clamp and a pointer.
            f.Turned(KitGun, new Vector3(-0.05f, 0f, 0.1115f), new Vector3(0.042f, 0.012f, 0.013f), Quaternion.identity, 0.0014f);
            f.Turned(KitGun, new Vector3(-0.0335f, 0f, 0.1f), new Vector3(0.012f, 0.014f, 0.036f), Quaternion.identity, 0.0014f);
            f.Turned(KitGun, new Vector3(-0.0705f, 0f, 0.0955f), new Vector3(0.013f, 0.017f, 0.01f), Quaternion.identity, 0.0012f);
            f.Turned(KitGun, new Vector3(-0.0705f, 0f, 0.1275f), new Vector3(0.013f, 0.017f, 0.0095f), Quaternion.identity, 0.0012f);
            foreach (int y in Sides) f.Turned(KitGun, new Vector3(-0.075f, y * 0.0065f, 0.1115f), new Vector3(0.0036f, 0.0042f, 0.033f), Quaternion.identity, 0.0008f);
            f.Turned(Red, new Vector3(-0.0737f, 0f, 0.1175f), new Vector3(0.001f, 0.0014f, 0.0125f), Quaternion.identity, 0f);
        });
    }

    // Slipped over the spigot by its tail; its nose at +z.
    private static void MortarBombParts(Bench b)
    {
        b.Draw(f =>
        {
            f.Lathe(KitBomb, Vector3.zero, Vector3.forward, 16, (0.0035f, 0.0102f), (0f, 0.0106f), (0f, 0.0128f), (0.0014f, 0.0142f), (0.088f, 0.0142f), (0.112f, 0.0152f), (0.1215f, 0.0195f), (0.126f, 0.0238f), (0.13f, 0.0298f));
            f.Lathe(Dark, Vector3.forward * 0.0032f, Vector3.back, 12, (0f, 0.0104f), (0.0004f, 0.0102f));
            f.Lathe(Iron, Vector3.forward * 0.104f, Vector3.forward, 16, (0f, 0.0148f), (0.0012f, 0.0172f), (0.0072f, 0.0172f), (0.0084f, 0.0152f));
        });
        for (int i = 0; i < 4; i++)
            b.Put(Vector3.zero, Quaternion.Euler(0f, 0f, 45f + i * 90f), f => f.Cut(KitBomb, -0.0016f, 0.0016f, 0.0006f, (0.01f, 0.0125f), (0.013f, 0.0335f), (0.0205f, 0.042f), (0.034f, 0.0452f), (0.0555f, 0.0448f), (0.0665f, 0.0402f), (0.0785f, 0.0265f), (0.0905f, 0.0125f)), new Vector3(0f, i * 0.021f, i * 0.017f));

        // Cast iron in squares, that it may fly apart.
        const float foot = 0.13f, tall = 0.0965f, r = 0.0332f;
        const int rows = 7, around = 11;
        b.Draw(f =>
        {
            f.OnlyNear(() =>
            {
                f.Lathe(KitBomb, Vector3.forward * foot, Vector3.forward, 22, (0f, r - 0.0046f), (tall, r - 0.0046f));
                float wide = 2f * (r - 0.0024f) * Mathf.Tan(Mathf.PI / around) - 0.0024f, high = tall / rows - 0.0024f;

                for (int j = 0; j < rows; j++)
                for (int i = 0; i < around; i++)
                {
                    Quaternion turn = Quaternion.Euler(0f, 0f, i * 360f / around);
                    f.Turned(KitBomb, turn * new Vector3(0f, r - 0.0034f, 0f) + Vector3.forward * (foot + (j + 0.5f) * tall / rows), new Vector3(wide, 0.0068f, high), turn, 0.0019f);
                }
            });
            f.OnlyAfar(g => g.Lathe(KitBomb, Vector3.forward * foot, Vector3.forward, 8, (0f, r), (tall, r)));
            f.Lathe(KitBomb, Vector3.forward * (foot + tall), Vector3.forward, 22, (-0.0012f, 0.0262f), (0f, 0.0318f), (0.0042f, 0.0318f), (0.0062f, 0.0296f), (0.0086f, 0.0202f), (0.0098f, 0.0142f));
            f.Lathe(Brass, Vector3.forward * (foot + tall + 0.0092f), Vector3.forward, 14, (0f, 0.0142f), (0.0012f, 0.0152f), (0.0052f, 0.0152f), (0.0062f, 0.0118f), (0.0165f, 0.0108f), (0.0182f, 0.0082f), (0.0295f, 0.0078f), (0.0312f, 0.0056f));
        });
    }

    // ---- The heliograph ----

    // A round mirror in a fork, tipped about the two screws at its sides. at = its middle; the fork's foot is 0.09 below.
    private static void HelioMirror(Bench b, Vector3 at, float yaw, float tilt)
    {
        const float r = 0.0745f, fork = 0.0905f;
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f), tipped = turn * Quaternion.Euler(tilt, 0f, 0f);
        b.Put(at, turn, f =>
        {
            f.Sweep(Steel, 10, 0.55f, Vector3.forward, false, Enumerable.Range(0, 19).Select(i => { float a = (180f + i * 10f) * Mathf.Deg2Rad; return (new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * fork, 0.0034f, 0.0074f); }).ToArray());

            foreach (int x in Sides)
            {
                f.Turned(Steel, new Vector3(x * fork, 0.004f, 0f), new Vector3(0.0085f, 0.019f, 0.0165f), Quaternion.identity, 0.0014f);
                f.Lathe(Worn, new Vector3(x * (r - 0.001f), 0f, 0f), Vector3.right * x, 10, (0f, 0.0042f), (0.0225f, 0.0042f));
                f.Lathe(Brass, new Vector3(x * (fork + 0.0042f), 0f, 0f), Vector3.right * x, 14, (0f, 0.0062f), (0.0014f, 0.0082f), (0.0082f, 0.0082f), (0.0094f, 0.0072f));
            }
        });
        b.Put(at, tipped, f =>
        {
            f.Lathe(Steel, Vector3.back * 0.0062f, Vector3.forward, 40, (0f, 0.068f), (0.0012f, 0.0725f), (0.003f, r), (0.0102f, r), (0.0116f, 0.0733f), (0.0116f, 0.0698f), (0.0102f, 0.0686f));
            f.Lathe(KitMirror, Vector3.forward * 0.0038f, Vector3.forward, 40, (0f, 0.0692f), (0.0004f, 0.0688f));
            // The spot without silver he sights through.
            f.OnlyNear(() => f.Lathe(Dark, Vector3.forward * 0.0042f, Vector3.forward, 10, (0f, 0.0024f), (0.0002f, 0.0023f)));
            f.Lathe(Steel, Vector3.back * 0.006f, Vector3.back, 18, (0f, 0.0182f), (0.0032f, 0.0172f), (0.0044f, 0.0082f), (0.0072f, 0.0075f));
            for (int i = 0; i < 3; i++) f.Screw(Worn, Quaternion.Euler(0f, 0f, i * 120f + 30f) * Vector3.up * 0.0545f + Vector3.back * 0.0064f, Vector3.back, 0.0034f, i * 50f);
        });
    }

    // On its three legs at 0, the large mirror facing +z.
    private static void HeliographParts(Bench b)
    {
        const float hip = 0.925f;

        for (int i = 0; i < 3; i++)
        {
            Vector3 way = Quaternion.Euler(0f, 180f + i * 120f, 0f) * Vector3.forward, from = way * 0.0435f + Vector3.up * hip, to = way * 0.385f + Vector3.down * 0.03f;
            float far = Vector3.Distance(from, to);
            b.Put(from, Quaternion.LookRotation(to - from, way), f =>
            {
                f.Lathe(Walnut, Vector3.zero, Vector3.forward, 14, (0.06f, 0.0145f), (0.49f, 0.0152f), (0.5f, 0.0138f), (far - 0.08f, 0.0118f));
                f.Lathe(KitTin, Vector3.zero, Vector3.forward, 16, (-0.012f, 0.0092f), (-0.006f, 0.0138f), (0.001f, 0.0154f), (0.108f, 0.0162f), (0.1095f, 0.0174f), (0.1165f, 0.0174f), (0.118f, 0.0158f));
                f.Lathe(Brass, Vector3.forward * 0.472f, Vector3.forward, 16, (0f, 0.0158f), (0.0012f, 0.0182f), (0.0235f, 0.0182f), (0.0247f, 0.0168f), (0.027f, 0.0142f));
                f.Lathe(Worn, new Vector3(0f, 0.0165f, 0.484f), Vector3.up, 8, (0f, 0.0036f), (0.012f, 0.0036f));
                f.Turned(Worn, new Vector3(0f, 0.0305f, 0.484f), new Vector3(0.0026f, 0.0105f, 0.021f), Quaternion.identity, 0.0009f);
                f.Lathe(Iron, Vector3.forward * (far - 0.1f), Vector3.forward, 12, (0f, 0.0118f), (0.0014f, 0.0144f), (0.0265f, 0.0144f), (0.028f, 0.0128f), (0.058f, 0.0098f), (0.1f, 0.0008f));
                foreach (int x in Sides) f.Rivet(Worn, new Vector3(x * 0.0158f, 0f, 0.088f), Vector3.right * x, 0.0034f);
            }, new Vector3(0.012f * i, 0.017f * i, 0.13f * i));
            b.Put(way * 0.0405f + Vector3.up * hip, Quaternion.LookRotation(way), f =>
            {
                foreach (int x in Sides) f.Cut(Steel, x * 0.0192f - 0.0024f, x * 0.0192f + 0.0024f, 0.0008f, (-0.02f, -0.015f), (0.004f, -0.0135f), (0.0125f, -0.0075f), (0.0142f, 0.0015f), (0.0095f, 0.0102f), (-0.001f, 0.0162f), (-0.02f, 0.0182f));
                f.Lathe(Worn, new Vector3(-0.0245f, 0f, 0.003f), Vector3.right, 8, (0f, 0.0046f), (0.0565f, 0.0046f));
                f.Lathe(Brass, new Vector3(0.0216f, 0f, 0.003f), Vector3.right, 10, (0f, 0.0072f), (0.0052f, 0.0066f));
                foreach (int side in Sides) f.Turned(Brass, new Vector3(0.0285f, side * 0.0092f, 0.003f), new Vector3(0.003f, 0.0135f, 0.0072f), Quaternion.Euler(0f, 0f, -side * 20f), 0.001f);
            });
        }

        // The head: a bright socket, the dark collar that turns on it between two brass rings.
        b.Draw(f =>
        {
            f.Lathe(KitTin, Vector3.up * 0.894f, Vector3.up, 26, (0f, 0.0142f), (0.0035f, 0.0192f), (0.0125f, 0.0242f), (0.0565f, 0.0252f), (0.0585f, 0.0302f), (0.0605f, 0.0322f), (0.069f, 0.0322f), (0.071f, 0.0302f));
            f.Lathe(Steel, Vector3.up * 0.965f, Vector3.up, 28, (0f, 0.0302f), (0.0016f, 0.0328f), (0.052f, 0.0328f), (0.0545f, 0.0302f), (0.0565f, 0.0212f), (0.064f, 0.0202f), (0.066f, 0.0162f), (0.0675f, 0.0122f));
            foreach (float y in new[] { 0.972f, 1.0055f }) f.Lathe(Brass, Vector3.up * y, Vector3.up, 28, (0f, 0.0328f), (0.0012f, 0.0356f), (0.0062f, 0.0356f), (0.0074f, 0.0328f));
            f.OnlyNear(() =>
            {
                for (int d = 0; d < 360; d += 10) { Vector3 way = Quaternion.Euler(0f, d, 0f) * Vector3.forward; f.Stroke(Dark, (way * 0.0357f + Vector3.up * 0.9738f, way), (way * 0.0357f + Vector3.up * 0.9766f, way), 0.0008f); }
            });
            // What clamps it, at his right.
            f.Lathe(Worn, new Vector3(0.0315f, 0.9925f, 0f), Vector3.right, 10, (0f, 0.0044f), (0.0135f, 0.0044f));
        });
        b.Put(Vector3.zero, Quaternion.Euler(0f, 27f, 0f), f => f.OnlyNear(() => Lettered(f, KitTin, "HELIO 1916", 0.992f, 0.0085f, 0.0329f)));
        b.Put(new Vector3(0.044f, 0.9925f, 0f), Quaternion.LookRotation(Vector3.right), f => { f.Lathe(Brass, Vector3.zero, Vector3.forward, 20, (0f, 0.0072f), (0.0012f, 0.0098f), (0.0105f, 0.0098f), (0.0117f, 0.0086f)); Knurled(f, Brass, 0.0018f, 0.01f, 0.0099f, 20, 2, 0.0008f); });

        // The large mirror on its post.
        Vector3 large = new Vector3(0f, 1.138f, 0f);
        const float tilt = -16f;
        b.Draw(f =>
        {
            f.Lathe(Steel, Vector3.up * 1.028f, Vector3.up, 14, (0f, 0.0102f), (0.016f, 0.0092f), (0.0195f, 0.0112f), (0.0225f, 0.0112f));
            f.Turned(Steel, new Vector3(0f, 1.0485f, 0f), new Vector3(0.0265f, 0.0095f, 0.0168f), Quaternion.identity, 0.0016f);
            foreach (int x in Sides) f.Screw(Worn, new Vector3(x * 0.0085f, 1.0485f, 0.0084f), Vector3.forward, 0.0026f, x * 30f);
        });
        HelioMirror(b, large, 0f, tilt);

        // Behind it the key, and the rod from that to the mirror's upper edge: pressed, it throws the flash.
        Vector3 edge = large + Quaternion.Euler(tilt, 0f, 0f) * new Vector3(0f, 0.069f, -0.0105f), key = new Vector3(0f, 1.0035f, -0.0545f);
        b.Draw(f =>
        {
            Vector3 up = (edge - key).normalized;
            f.Turned(Steel, new Vector3(0f, 0.9945f, -0.0405f), new Vector3(0.015f, 0.0095f, 0.024f), Quaternion.identity, 0.0014f);
            f.Turned(Brass, new Vector3(0f, 1.0022f, -0.0575f), new Vector3(0.0092f, 0.0036f, 0.058f), Quaternion.Euler(-4f, 0f, 0f), 0.0008f);
            f.Lathe(Ebony, new Vector3(0f, 0.9985f, -0.083f), Vector3.up, 16, (0f, 0.0062f), (0.0052f, 0.0062f), (0.0066f, 0.0112f), (0.0092f, 0.0122f), (0.0108f, 0.0112f), (0.0115f, 0.0062f));
            f.Tube(Worn, key, edge, 0.0028f, 0.0028f, 8);
            f.Lathe(Brass, key + up * 0.06f, up, 12, (0f, 0.0042f), (0.0012f, 0.0072f), (0.0125f, 0.0072f), (0.0137f, 0.0042f));
            f.Lathe(KitCopper, edge - up * 0.034f, up, 10, (0f, 0.0036f), (0.0012f, 0.0052f), (0.0245f, 0.0052f), (0.0257f, 0.0036f));
            f.Turned(Steel, edge + new Vector3(0f, -0.0005f, 0.0035f), new Vector3(0.0105f, 0.0095f, 0.0135f), Quaternion.Euler(tilt, 0f, 0f), 0.0012f);
        });

        // The arm with the second one, for when the sun is behind him.
        Vector3 arm = new Vector3(-0.96f, 0f, 0.28f).normalized;
        b.Put(Vector3.up * 0.988f, Quaternion.LookRotation(arm), f =>
        {
            f.Turned(Steel, Vector3.forward * 0.114f, new Vector3(0.0098f, 0.0165f, 0.166f), Quaternion.identity, 0.0018f);
            foreach (int x in Sides) f.Turned(Steel, new Vector3(x * 0.0052f, 0f, 0.113f), new Vector3(0.0022f, 0.0072f, 0.118f), Quaternion.identity, 0.0008f);
            f.Turned(Steel, new Vector3(0f, 0.0015f, 0.2f), new Vector3(0.0215f, 0.0265f, 0.0225f), Quaternion.identity, 0.0022f);
            f.Screw(Worn, new Vector3(0f, 0.0015f, 0.2112f), Vector3.forward, 0.0052f, 40f);
            f.Lathe(Brass, new Vector3(0f, -0.0118f, 0.2f), Vector3.down, 14, (0f, 0.0058f), (0.0032f, 0.0058f), (0.0044f, 0.0088f), (0.0125f, 0.0088f), (0.0137f, 0.0076f));
            f.Lathe(Worn, new Vector3(0f, 0.012f, 0.2f), Vector3.up, 10, (0f, 0.0046f), (0.048f, 0.0046f));
            f.Turned(Steel, new Vector3(0f, 0.0605f, 0.2f), new Vector3(0.0225f, 0.0115f, 0.0165f), Quaternion.Euler(0f, 90f, 0f), 0.0016f);
        });
        HelioMirror(b, Vector3.up * 1.1455f + arm * 0.2f, 38f, -9f);
    }

    // ---- Together ----

    // Mortar.prefab: the base, on it the tube at the usual angle, on that a bomb.
    // As it is carried: by the bar of its plate like a case, the tube laid down, no bomb on it.
    private static readonly Vector3 MortarBar = new Vector3(0f, 0.186f, -0.023f);

    private static GameObject CarriedMortar(bool anew)
    {
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(EquipmentFolder + "/Mortar_Carried.prefab");
        return made != null && !anew ? made : MortarWhole("Mortar_Carried", 12f, false);
    }

    private static GameObject MortarWhole(string called = "Mortar", float tipped = MortarTipped, bool loaded = true)
    {
        var whole = new GameObject(called);
        Transform Under(string name, Transform on, Vector3 at, Quaternion turn)
        {
            Transform made = ((GameObject)PrefabUtility.InstantiatePrefab(Equipment(name))).transform;
            made.name = name.Substring(7);
            made.SetParent(on, false);
            made.localPosition = at;
            made.localRotation = turn;
            return made;
        }

        Transform stands = whole.transform;

        if (!loaded)
        {
            stands = new GameObject("Upright").transform;
            stands.SetParent(whole.transform, false);
            stands.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        }

        Under("Mortar_Base", stands, Vector3.zero, Quaternion.identity);
        Transform tube = Under("Mortar_Tube", stands, MortarTrunnion, Quaternion.Euler(-tipped, 0f, 0f));
        if (loaded) Under("Mortar_Bomb", tube, Vector3.forward * MortarSeat, Quaternion.identity);
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(whole, EquipmentFolder + "/" + called + ".prefab");
        Object.DestroyImmediate(whole);
        return saved;
    }

    public static void FieldGearFromCommandLine()
    {
        bool more = several;
        several = true; // not out yet
        EquipmentAnew(FieldGear, new[] { ("Raider Club", 3) }, new StringBuilder("[Field gear]\n"));
        several = more;
        MortarWhole();
        FieldGearPictures();
        Finished();
    }

    // The mortar alone (about 40 s): its parts, how it is carried, and its crew: mortar-crew.png.
    public static void MortarFromCommandLine()
    {
        bool more = several;
        several = true;
        MortarWhole();
        CarriedMortar(true);
        EquipmentAnew(new[] { "Mortar_Base", "Mortar_Tube", "Mortar_Bomb" }, new[] { ("Mortar", 5) }, new StringBuilder("[Mortar]\n"));
        several = more;
        MortarCrewPictures();
        Finished();
    }

    // His map on the real one, from two places (25 s; saves nothing): mortar-map.png, and where bombs come down in the log.
    public static void MortarMapFromCommandLine()
    {
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        Physics.SyncTransforms();
        var log = new StringBuilder("[Mortar map]\n");
        var places = new[] { (at: new Vector3(45f, 0f, 138f), yaw: 180f), (at: new Vector3(30f, 0f, 30f), yaw: 180f) };
        const int size = 1024;
        var sheet = new Texture2D(size * places.Length, size, TextureFormat.RGB24, false);
        var rt = new RenderTexture(size, size, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Color[] scale = MortarCrew.Scale().GetPixels();
        Camera lens = null;

        for (int i = 0; i < places.Length; i++)
        {
            var gun = new GameObject("Mortar").transform;
            Vector3 feet = places[i].at;
            feet.y = ShellBarrage.SurfaceY(feet);
            gun.SetPositionAndRotation(feet, Quaternion.Euler(0f, places[i].yaw, 0f));
            bool may = FortificationManager.MortarSpot(feet, gun.forward, out Vector3 stands, out string why);
            log.AppendFormat("  {0}: {1}\n", feet.ToString("F1"), may ? "stands at " + stands.ToString("F1") : why);
            Vector3 muzzle = stands + Vector3.up * MortarGun.MuzzleHeight;

            foreach (float metres in new[] { 40f, 90f, 144f, 200f })
            {
                bool lands = MortarGun.Trace(muzzle, places[i].yaw, metres, out Vector3 at, out float seconds);
                MortarGun.Trace(muzzle, places[i].yaw, metres, out Vector3 blown, out _, new Vector2(1f, 0f));
                float aside = 0f, ahead = metres;
                FortificationManager.ServerLayOn(at, muzzle, places[i].yaw, new Vector2(1f, 0f), blown, ref aside, ref ahead);
                MortarGun.Trace(muzzle, places[i].yaw + Mathf.Atan2(aside, ahead) * Mathf.Rad2Deg, Mathf.Min(MortarRules.MaxRange, new Vector2(aside, ahead).magnitude), out Vector3 pinned, out _, new Vector2(1f, 0f));
                log.AppendFormat("    laid for {0} m: {1} at {2:0.0} m, height {3:0.0}, {4:0.0} s, {5:0.0} m off in the strongest wind, {6:0.0} marked by two\n", metres, lands ? "down" : "nowhere", FortificationManager.HorizontalDistance(at, muzzle), at.y, seconds, FortificationManager.HorizontalDistance(at, blown), FortificationManager.HorizontalDistance(at, pinned));
            }

            MortarCrew.TakeMap(ref lens, gun, rt);
            MortarCrew.TakeMap(ref lens, gun, rt);
            RenderTexture.active = rt;
            var read = new Texture2D(size, size, TextureFormat.RGB24, false);
            read.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            RenderTexture.active = null;
            sheet.SetPixels(i * size, 0, size, size, read.GetPixels().Select((c, n) => Color.Lerp(c * new Color(1f, 0.93f, 0.8f), scale[n], scale[n].a)).ToArray());
            Object.DestroyImmediate(gun.gameObject);
        }

        System.IO.File.WriteAllBytes("Builds/soldier-shots/mortar-map.png", sheet.EncodeToPNG());
        Object.DestroyImmediate(lens.gameObject);
        Debug.Log(log.ToString());
        Finished();
    }

    // How the flags show the wind that carries its bombs (20 s): mortar-wind.png.
    public static void MortarWindFromCommandLine()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        GameObject flag = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Map/Objective_Flag.prefab");
        var winds = new[] { new Vector2(0.15f, 0f), new Vector2(0.4f, 0f), new Vector2(0.7f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, -0.5f) };
        var shots = new (System.Action, System.Func<(Vector3, Vector3)>)[winds.Length];

        for (int i = 0; i < winds.Length; i++)
        {
            var foot = new Vector3(i * 60f, 0f, 0f);
            ObjectiveFlag one = Object.Instantiate(flag, foot, Quaternion.Euler(0f, 30f, 0f)).GetComponent<ObjectiveFlag>();
            one.Preview(winds[i]);
            one.Show(i % 2 == 0 ? 100f : -100f, 2.3f);
            shots[i] = (() => { }, () => (foot + new Vector3(1f, 5f, -20f), foot + new Vector3(1f, 8f, 0f)));
        }

        Sheet("Builds/soldier-shots", "mortar-wind", 6, shots, 320, 320);
        Sheet("Builds/soldier-shots", "mortar-wind", 6, shots, 320, 320);
        Finished();
    }

    public static void MortarCrewFromCommandLine()
    {
        MortarCrewPictures();
        Finished();
    }

    // Him behind it: at rest, fetching the next bomb, turned aside, and as he sees himself.
    private static void MortarCrewPictures()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.36f, 0.31f, 0.24f) };
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var log = new StringBuilder("[Mortar crew]\n");
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar, log);
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        MortarGun gun = FortificationManager.BuildVisual(FortificationType.Mortar, new Vector3(0f, 0f, MortarGun.CrewBehind), Quaternion.identity).AddComponent<MortarGun>();
        var front = (new Vector3(1.35f, 1.15f, 1.9f), new Vector3(0f, 0.5f, 0.3f));
        var side = (new Vector3(-2.1f, 0.95f, 0.75f), new Vector3(0f, 0.5f, 0.3f));
        var right = (new Vector3(2.1f, 1.05f, 0.1f), new Vector3(0f, 0.5f, 0.3f));
        var shots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();

        void Shot(float turned, float metres, float since, (Vector3, Vector3) from) => shots.Add((() =>
        {
            gun.Preview(turned, metres, since);
            Vector3 way = Quaternion.Euler(0f, turned, 0f) * Vector3.forward;
            gun.transform.position = way * MortarGun.CrewBehind;
            soldier.root.transform.rotation = Quaternion.Euler(0f, turned, 0f);
            gun.transform.rotation = Quaternion.identity;
            Carry(visuals, soldier, new Loadout { primary = visuals.GetWorld(WeaponId.Lmg, Team.AlliedPowers) });
            soldier.driver.SetItem(5, visuals.GetItem("Mortar"));
            soldier.Pose(Vector2.zero, false, 1f, MortarCrew.LooksDown, null, 0f, HeldStance.Kit, 5, HeldAction.Mortar, 0.5f);
        }, () => from));

        Shot(0f, 60f, 99f, front);
        Shot(0f, 60f, 99f, side);
        Shot(0f, 60f, 99f, right);
        Shot(0f, 60f, 99f, (new Vector3(1.5f, 1.6f, -0.95f), new Vector3(0f, 0.3f, 1f)));
        Shot(0f, 200f, 0.4f, right);
        Shot(0f, 200f, 0.85f, front);
        Shot(0f, 45f, 1.2f, side);
        Shot(35f, 200f, 99f, front);
        Sheet("Builds/soldier-shots", "mortar-crew", 4, shots.ToArray());
        Sheet("Builds/soldier-shots", "mortar-crew", 4, shots.ToArray());
        // With his own eyes: as he comes to it, bent over it, as he fetches a bomb, and to one side.
        var eyes = new[] { (since: 99f, right: 0f, down: MortarCrew.StartsDown), (since: 99f, right: 0f, down: 62f), (since: 0.85f, right: 0f, down: 40f), (since: 1.25f, right: 0f, down: 40f), (since: 99f, right: 85f, down: 10f), (since: 99f, right: 0f, down: -40f) };
        const int wide = 640, high = 360;
        var sheet = new Texture2D(wide * 3, high * 2, TextureFormat.RGB24, false);
        var rt = new RenderTexture(wide, high, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        Camera cam = new GameObject("Eyes").AddComponent<Camera>();
        cam.fieldOfView = 80f;
        cam.nearClipPlane = 0.05f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
        cam.targetTexture = rt;

        for (int i = 0; i < eyes.Length; i++)
        {
            shots[0].Item1();
            gun.Preview(0f, 120f, eyes[i].since);
            soldier.Pose(Vector2.zero, false, 1f, MortarCrew.LooksDown, null, 0f, HeldStance.Kit, 5, HeldAction.Mortar, 0.5f);
            if (i == 0) log.AppendFormat("  his head is {0} from the foot of it\n", (soldier.animator.GetBoneTransform(HumanBodyBones.Head).position - gun.transform.position).ToString("F2"));
            soldier.animator.GetBoneTransform(HumanBodyBones.Head).localScale = Vector3.one * MortarCrew.HeadScale;
            cam.transform.SetPositionAndRotation(gun.transform.position + MortarCrew.EyesFromIt, Quaternion.Euler(eyes[i].down, eyes[i].right, 0f));
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, wide, high), i % 3 * wide, (1 - i / 3) * high);
            RenderTexture.active = null;
        }

        System.IO.File.WriteAllBytes("Builds/soldier-shots/mortar-eyes.png", sheet.EncodeToPNG());
        Object.DestroyImmediate(cam.gameObject);
        Object.DestroyImmediate(soldier.root);
        Object.DestroyImmediate(gun.gameObject);
        Debug.Log(log.ToString());
    }

    public static void FieldGearPicturesFromCommandLine()
    {
        FieldGearPictures();
        Finished();
    }

    // field-gear.png: each whole and close by; the last row beside a man, for its size.
    private static void FieldGearPictures()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        foreach (Light sun in Object.FindObjectsByType<Light>()) { sun.transform.rotation = Quaternion.Euler(38f, 160f, 0f); sun.intensity = 1.3f; }
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = Vector3.one * 8f;
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.33f, 0.28f, 0.215f) };
        ground.GetComponent<Renderer>().sharedMaterial.SetFloat("_Smoothness", 0.05f);

        Transform Shown(string name, Vector3 at, Quaternion turn)
        {
            var made = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EquipmentFolder + "/" + name + ".prefab"));
            made.transform.SetPositionAndRotation(at, turn);
            foreach (LODGroup levels in made.GetComponentsInChildren<LODGroup>()) levels.ForceLOD(0);
            return made.transform;
        }

        Vector3 club = new Vector3(0f, 1f, 0f), tool = new Vector3(6f, 1f, 0f), mortar = new Vector3(12f, 0f, 0f), bomb = new Vector3(18f, 1f, 0f), helio = new Vector3(24f, 0f, 0f), men = new Vector3(32f, 0f, 0f);
        // Lying across the picture, seen from +z: its head at the left.
        Shown("RaiderClub", club, Quaternion.LookRotation(new Vector3(1f, 0.12f, 0f)) * Quaternion.Euler(0f, 0f, 22f));
        Shown("RepairTool", tool, Quaternion.LookRotation(new Vector3(1f, 0.1f, 0f)));
        Shown("Mortar", mortar, Quaternion.identity);
        Shown("Mortar_Bomb", bomb, Quaternion.LookRotation(new Vector3(1f, 0.3f, 0f)));
        Shown("Mortar_Tube", bomb + new Vector3(0.05f, -0.3f, 0f), Quaternion.LookRotation(new Vector3(1f, 0.3f, 0f)));
        Shown("Heliograph", helio, Quaternion.identity);
        Shown("Mortar", men + new Vector3(0.75f, 0f, 0.1f), Quaternion.identity);
        Shown("Heliograph", men + new Vector3(-0.85f, 0f, 0.1f), Quaternion.identity);
        Soldier man = Soldier.Spawn(AlliedSoldier, AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath), AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar, new StringBuilder());
        man.root.transform.position = men;
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        var carried = new Loadout { primary = visuals.GetWorld(WeaponId.SemiAutoRifle, Team.AlliedPowers) };
        carried.items[3] = visuals.GetItem("Raider Club");
        Carry(visuals, man, carried);
        man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Tool, 3);
        foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;

        (System.Action, System.Func<(Vector3, Vector3)>) See(Vector3 at, Vector3 from, Vector3 to) => (() => { }, () => (at + from, at + to));
        var shots = new[]
        {
            See(club, new Vector3(0f, 0.22f, 0.8f), Vector3.zero), See(club, new Vector3(0.36f, 0.16f, 0.27f), new Vector3(0.24f, 0.03f, 0f)), See(tool, new Vector3(0f, 0.12f, 0.46f), new Vector3(0f, 0.01f, 0f)), See(tool, new Vector3(0.3f, 0.16f, 0.3f), new Vector3(0.06f, 0.02f, 0f)),
            See(mortar, new Vector3(-0.62f, 0.5f, 0.66f), new Vector3(0f, 0.13f, 0.02f)), See(mortar, new Vector3(-0.72f, 0.2f, 0.06f), new Vector3(0f, 0.17f, 0.04f)), See(mortar, new Vector3(0.42f, 0.42f, -0.52f), new Vector3(0f, 0.12f, 0f)), See(bomb, new Vector3(0.16f, 0.12f, 0.56f), new Vector3(0.12f, -0.08f, 0f)),
            See(helio, new Vector3(-0.7f, 1.35f, 1.7f), new Vector3(-0.04f, 0.6f, 0f)), See(helio, new Vector3(0.12f, 1.2f, 0.54f), new Vector3(-0.075f, 1.07f, 0f)), See(helio, new Vector3(0.22f, 1.2f, -0.42f), new Vector3(-0.04f, 1.06f, 0f)), See(men, new Vector3(0f, 1.3f, 3.6f), new Vector3(0f, 0.9f, 0f))
        };
        Sheet("Builds/soldier-shots", "field-gear", 4, shots, 640, 520);
        Sheet("Builds/soldier-shots", "field-gear", 4, shots, 640, 520);
        Object.DestroyImmediate(man.root);
    }
}
