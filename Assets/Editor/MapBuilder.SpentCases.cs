using System.Collections.Generic;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;

// What a battery leaves behind: the brass of a week's firing, stacked and thrown on a
// heap behind each gun in reach of the players, and logs for the sleepers at the dump
// of the light railway. Only behind the lines and at the lost battery's guns, never in
// a trench, on a way or before a window. Own dice, planned last.
public static partial class MapBuilder
{
    private static readonly string[] GunNames = { "Veh_BL-9.2", "Veh_QF-18", "Veh_21-CM", "Veh_FK-96", "Veh_BL_92_Destroyed" };

    private static void PlaceSpentCases(Transform root)
    {
        Transform group = new GameObject("Spent Cases").transform;
        group.SetParent(root, false);
        Physics.SyncTransforms();
        var dice = new System.Random(1922);
        float Rnd(float from, float to) => from + (float)dice.NextDouble() * (to - from);
        var guns = new List<Transform>();

        foreach (Transform of in root)
        {
            foreach (Transform piece in of)
            {
                Vector3 at = piece.position;
                bool near = at.x > PlayArea.xMin && at.x < PlayArea.xMax && at.z > PlayArea.yMin && at.z < PlayArea.yMax;
                if (near && piece.gameObject.activeInHierarchy && System.Array.Exists(GunNames, piece.name.StartsWith)) guns.Add(piece);
            }
        }

        guns.Sort((a, b) => a.position.z != b.position.z ? a.position.z.CompareTo(b.position.z) : a.position.x.CompareTo(b.position.x));
        int stacks = 0, loose = 0;

        foreach (Transform gun in guns)
        {
            Vector3 back = -Vector3.ProjectOnPlane(gun.forward, Vector3.up).normalized;
            Bounds size = FortificationManager.SizeOf(gun);
            float behind = size.extents.z - size.center.z;

            // Behind it, to one side: the crew has to get at the breech.
            foreach (float hand in new[] { 1f, -1f })
            {
                Vector3 spot = gun.position + back * (behind + Rnd(0.7f, 1.6f)) + Vector3.Cross(Vector3.up, back) * hand * Rnd(1.4f, 2.1f);

                if (hand > 0f || dice.NextDouble() < 0.4)
                {
                    if (LayCases(group, "Prop_Shell_Sleeve_Stak_01", spot, Rnd(0f, 360f), 0.75f, true)) stacks++;
                }

                int heap = dice.Next(4, 8);

                for (int i = 0; i < heap; i++)
                {
                    Vector3 off = Quaternion.Euler(0f, Rnd(0f, 360f), 0f) * Vector3.forward * Rnd(0.5f, 1.5f);
                    if (LayCases(group, "Prop_Shell_Sleeve_0" + dice.Next(1, 4), spot + off, Rnd(0f, 360f), 0.2f, false)) loose++;
                }
            }
        }

        int logs = 0;

        foreach (int side in new[] { 1, -1 })
        {
            var at = new Vector3(RailX - 2.6f, 0f, 221f * side);
            if (PileLogs(group, at, side > 0 ? 6f : 174f, dice)) logs++;
        }

        report.AppendLine("Spent cases: " + stacks + " stacks and " + loose + " loose behind " + guns.Count + " guns; log piles " + logs + " of 2");
    }

    // Six thin ones, three below: the pack's log is one thick trunk.
    private static bool PileLogs(Transform group, Vector3 at, float yaw, System.Random dice)
    {
        const float thin = 0.36f;
        if (!LayCases(group, "Prop_LogPile_01", at, yaw, 1.3f, true)) return false;
        Transform first = group.GetChild(group.childCount - 1);
        Bounds size = FortificationManager.SizeOf(first);
        bool lengthways = size.size.z > size.size.x;
        float wide = Mathf.Min(size.size.x, size.size.z) * thin, ground = GroundAt(at.x, at.z);
        Quaternion lies = Quaternion.Euler(0f, yaw, 0f);
        Vector3 across = lies * (lengthways ? Vector3.right : Vector3.forward), along = Vector3.Cross(across, Vector3.up);
        int n = 0;

        for (int row = 0; row < 3; row++)
        {
            for (int i = 0; i < 3 - row; i++, n++)
            {
                Transform log = n == 0 ? first : Put(group, "Prop_LogPile_01", at, yaw).transform;
                log.localScale = Vector3.one * thin;
                log.rotation = Quaternion.Euler(0f, yaw + ((float)dice.NextDouble() - 0.5f) * 3f, 0f);
                Vector3 middle = new Vector3(at.x, ground, at.z) + across * ((i - (2 - row) * 0.5f) * wide * 1.02f) + along * (((float)dice.NextDouble() - 0.5f) * 0.3f)
                    + Vector3.up * (wide * (0.46f + row * 0.86f));
                log.position = middle - log.rotation * (size.center * thin);
            }
        }

        Physics.SyncTransforms();
        return true;
    }

    // A shell or a case by itself: nobody is to catch his foot on it (the user's wish).
    // What is stacked stays solid, but for the lowest: 34 cm, a little more than he steps over.
    private static bool IsLooseShell(string name) => name.StartsWith("Prop_Shell_0") || name.StartsWith("Prop_Shell_Sleeve_0") || name.StartsWith("Prop_Bullet_Casing") || name.StartsWith("Prop_Shell_Sleeve_Stak_01");

    private static void WalkOverLooseShells(Transform root)
    {
        int over = 0;

        foreach (Transform group in root)
        {
            foreach (Transform piece in group)
            {
                if (!IsLooseShell(piece.name)) continue;
                over++;
                foreach (Collider part in piece.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(part);
            }
        }

        report.AppendLine("Loose shells and cases to walk over: " + over);
    }

    // On free, fairly level ground, as it lies there; what is loose is on its side.
    private static bool LayCases(Transform group, string prefab, Vector3 at, float yaw, float room, bool solid)
    {
        var p = new Vector2(at.x, at.z);
        if (NearTrench(p, 0.8f + room) || LaneDistance(p) < 1.6f + room) return false;
        float ground = GroundAt(at.x, at.z), low = ground, high = ground;

        foreach (Vector2 off in new[] { Vector2.right, Vector2.left, Vector2.up, Vector2.down })
        {
            float there = GroundAt(at.x + off.x * room, at.z + off.y * room);
            low = Mathf.Min(low, there);
            high = Mathf.Max(high, there);
        }

        if (high - low > 0.5f * room + 0.06f) return false;

        foreach (Collider other in Physics.OverlapSphere(new Vector3(at.x, ground + room * 0.5f, at.z), room, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (!(other is TerrainCollider)) return false;
        }

        GameObject piece = Put(group, prefab, new Vector3(at.x, ground, at.z), yaw);
        if (piece == null) return false;

        if (!solid)
        {
            foreach (Collider part in piece.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(part);
            Bounds upright = FortificationManager.SizeOf(piece.transform);
            bool stands = upright.size.y > Mathf.Max(upright.size.x, upright.size.z) * 1.3f;
            piece.transform.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(stands ? 90f : 0f, 0f, 0f);
        }

        Physics.SyncTransforms();
        float foot = float.MaxValue;
        foreach (Renderer part in piece.GetComponentsInChildren<Renderer>()) foot = Mathf.Min(foot, part.bounds.min.y);
        piece.transform.position += Vector3.up * ((solid ? low : ground) - foot - 0.015f);
        return true;
    }

    // Only to look at them: laid in the open scene, nothing of it saved.
    public static void CasesFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath);
        if (!BeginPlan()) return;
        footprints.Clear();
        PlanLayout();
        Transform root = GameObject.Find("Map (generated)").transform;
        Transform old = root.Find("Spent Cases");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        PlaceSpentCases(root);
        Debug.Log(report.ToString());
        string folder = Path.GetFullPath("Builds/map-shots");
        var seen = new List<Vector3>();
        int shot = 0;

        foreach (Transform piece in root.Find("Spent Cases"))
        {
            if (!piece.name.Contains("Stak") && !piece.name.Contains("LogPile") || seen.Exists(s => (s - piece.position).sqrMagnitude < 100f) || shot >= 12) continue;
            seen.Add(piece.position);
            Vector3 eye = piece.position + new Vector3(3.2f, 1.7f, 3.6f * Mathf.Sign(piece.position.z));
            eye.y = GroundAt(eye.x, eye.z) + 1.7f;
            Shoot(folder, "cases-" + ++shot, eye, Quaternion.LookRotation(piece.position + Vector3.up * 0.2f - eye), 0f);
        }
    }
}
