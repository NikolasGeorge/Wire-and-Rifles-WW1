using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// One wrecked tank a side, towed back for what can still be used of it, with barrels, tins
// and the tow rope about it. A wreck on purpose: the whole tanks are kept for later (the user). Between the spawn and the front trench, where
// everybody walks by, never in the open before the wire (no new cover there). The same
// spot on both sides. Own dice, planned last.
public static partial class MapBuilder
{
    private const float TankRoom = 4.6f;

    private static void PlaceTankRest(Transform root)
    {
        Transform group = new GameObject("Tank Rest").transform;
        group.SetParent(root, false);
        Physics.SyncTransforms();

        if (!TryTankSpot(out Vector2 spot))
        {
            report.AppendLine("Tanks at rest: no free spot");
            return;
        }

        int laid = 0;

        foreach (int side in new[] { 1, -1 })
        {
            var dice = new System.Random(1923);
            float Rnd(float from, float to) => from + (float)dice.NextDouble() * (to - from);
            Vector3 At(float x, float z) => new Vector3(spot.x + x, 0f, (spot.y + z) * side);
            float ahead = side > 0 ? 180f : 0f;
            if (!LayCases(group, side > 0 ? "Veh_Mark_5_Women_Destroyed_01" : "Veh_A7V_Destroyed_01", At(0f, 0f), ahead + 14f * side, TankRoom, true)) continue;
            laid++;
            if (LayCases(group, "Prop_Barrel_Stak_03", At(-4.4f, 2.6f), Rnd(0f, 360f), 0.9f, true)) laid++;
            if (LayCases(group, "Prop_Tin_Stak_02", At(-3.6f, 0.4f), Rnd(0f, 360f), 0.35f, false)) laid++;
            if (LayCases(group, "Prop_Rope_01", At(-3.3f, -1.3f), Rnd(0f, 360f), 0.3f, false)) laid++;
        }

        report.AppendLine("Tanks at rest: x " + spot.x + ", z +/-" + spot.y + ", " + laid + " of 8 pieces");
    }

    // The nearest to the road that is free and level on both sides.
    private static bool TryTankSpot(out Vector2 spot)
    {
        for (float x = 56f; x <= 84f; x += 2f)
        {
            for (float z = 196f; z >= 172f; z -= 3f)
            {
                spot = new Vector2(x, z);
                if (FreeForTank(spot) && FreeForTank(new Vector2(x, -z))) return true;
            }
        }

        spot = default;
        return false;
    }

    private static bool FreeForTank(Vector2 p)
    {
        if (NearTrench(p, 2f + TankRoom) || LaneDistance(p) < 2.5f + TankRoom) return false;
        float low = float.MaxValue, high = float.MinValue;

        for (float x = -3f; x <= 3f; x += 1.5f)
        {
            for (float z = -4f; z <= 4f; z += 2f)
            {
                float ground = GroundAt(p.x + x, p.y + z);
                low = Mathf.Min(low, ground);
                high = Mathf.Max(high, ground);
            }
        }

        if (high - low > 0.4f) return false;

        foreach (Collider other in Physics.OverlapSphere(new Vector3(p.x, GroundAt(p.x, p.y) + 1.5f, p.y), TankRoom + 0.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!(other is TerrainCollider)) return false;
        }

        return true;
    }

    // Only to look at them: laid in the open scene, nothing of it saved.
    public static void TanksFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath);
        if (!BeginPlan()) return;
        footprints.Clear();
        PlanLayout();
        Transform root = GameObject.Find("Map (generated)").transform;
        Transform old = root.Find("Tank Rest");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        PlaceTankRest(root);
        Debug.Log(report.ToString());
        string folder = Path.GetFullPath("Builds/map-shots");
        int shot = 0;

        foreach (Transform piece in root.Find("Tank Rest"))
        {
            if (!piece.name.StartsWith("Veh_")) continue;
            float side = Mathf.Sign(piece.position.z);

            foreach (Vector3 from in new[] { new Vector3(-9f, 0f, 5f), new Vector3(-6f, 0f, -7f) })
            {
                Vector3 eye = piece.position + new Vector3(from.x, 0f, from.z * side);
                eye.y = GroundAt(eye.x, eye.z) + 1.7f;
                Shoot(folder, "tank-" + ++shot, eye, Quaternion.LookRotation(piece.position + Vector3.up * 0.9f - eye), 0f);
            }
        }
    }
}
