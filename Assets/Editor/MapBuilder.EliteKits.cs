using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The elites' kits (EliteRules) in wooden boxes, where the user wants them: one on the west
// bridge, where the gunners of both village pillboxes see whoever stands at it (the main
// bridge neither of them sees), and one in the middle of each side's spawn trench, against
// the back wall, across from the ramp out. No dice, planned last.
public static partial class MapBuilder
{
    // On the bridge: along its west side, open to the roadway. Searched for: this near the
    // middle, both sides see most of the places to stand at it, and there is room to pass.
    private static readonly Vector2 EliteOnBridge = new Vector2(22.25f, 1.5f);
    private const float EliteStandShows = 0.12f;    // of the planks it stands on, the feet are in the ground
    private const float EliteLidBehind = 0.8f;      // from its middle to the edge of the open lid

    private static void PlaceEliteKits(Transform root)
    {
        Transform group = new GameObject("Elite Kits").transform;
        group.SetParent(root, false);
        Physics.SyncTransforms();
        PlaceEliteKit(group, 0, "Bridge", EliteOnBridge, 90f, 30f);

        foreach (int side in new[] { 1, -1 })
        {
            // Its back wall, felt for over the floor.
            float inside = GroundAt(MainBridgeX, SpawnZ * side) + 0.6f, z = SpawnZ * side + 0.76f * side;

            if (Physics.Raycast(new Vector3(MainBridgeX, inside, SpawnZ * side), Vector3.forward * side, out RaycastHit wall, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                z = wall.point.z - (EliteLidBehind + 0.04f) * side;
            }

            PlaceEliteKit(group, side > 0 ? 1 : 2, side > 0 ? "Allied Spawn" : "Central Spawn", new Vector2(MainBridgeX, z), side > 0 ? 180f : 0f, inside + 1f);
        }

        group.gameObject.AddComponent<GroundSettle>();
    }

    // from: the height the floor is felt for from.
    private static void PlaceEliteKit(Transform group, int number, string where, Vector2 at, float yaw, float from)
    {
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        float low = float.MaxValue, floor = float.MinValue;

        foreach (Vector2 corner in new[] { Vector2.zero, new Vector2(-0.85f, -0.4f), new Vector2(0.85f, -0.4f), new Vector2(-0.85f, 0.4f), new Vector2(0.85f, 0.4f) })
        {
            Vector3 there = new Vector3(at.x, from, at.y) + turn * new Vector3(corner.x, 0f, corner.y);

            if (Physics.Raycast(there, Vector3.down, out RaycastHit below, 60f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                low = Mathf.Min(low, below.point.y);
                floor = Mathf.Max(floor, below.point.y);
            }
        }

        var foot = new Vector3(at.x, floor, at.y);
        string[] inTheWay = Physics.OverlapBox(foot + Vector3.up * 0.65f + turn * new Vector3(0f, 0f, (0.46f - EliteLidBehind) * 0.5f), new Vector3(0.93f, 0.45f, (0.46f + EliteLidBehind) * 0.5f), turn,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Select(c => c.name).Distinct().ToArray();
        var piece = (GameObject)PrefabUtility.InstantiatePrefab(SoldierAnimationSetup.EliteKitBox(), group);
        piece.name = "Elite Kit " + where;
        piece.transform.SetPositionAndRotation(foot + Vector3.up * (EliteStandShows - SoldierAnimationSetup.StandHigh), turn);
        piece.GetComponent<EliteCrate>().number = number;
        report.AppendLine("Elite kit " + number + " (" + where + "): " + foot.ToString("0.00") + ", floor uneven by " + (floor - low).ToString("0.00") + " m, in the way: " + (inTheWay.Length == 0 ? "nothing" : string.Join(", ", inTheWay)));
    }

    // Once the garrison is there: how much of the room at the bridge's box each side's men see.
    private static void CheckEliteKits(Transform root)
    {
        Physics.SyncTransforms();

        foreach (EliteCrate kit in root.GetComponentsInChildren<EliteCrate>().Where(k => k.number == 0))
        {
            int places = 0, allied = 0, central = 0;

            for (float x = -2.25f; x <= 2.3f; x += 0.25f)
            for (float z = 0.5f; z <= 2.3f; z += 0.25f)
            {
                Vector3 at = kit.transform.TransformPoint(new Vector3(x, 0f, z));

                if (x * x + z * z > 5.1f || !Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out RaycastHit below, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || Mathf.Abs(below.point.y - at.y) > 0.4f
                    || Physics.CheckCapsule(below.point + Vector3.up * 0.65f, below.point + Vector3.up * 1.5f, 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;

                places++;
                if (GarrisonSees(Team.AlliedPowers, below.point)) allied++;
                if (GarrisonSees(Team.CentralPowers, below.point)) central++;
            }

            report.AppendLine("Elite kit on the bridge: of " + places + " places to stand at it the Allied garrison sees " + allied + ", the Central one " + central);
        }
    }

    private static bool GarrisonSees(Team team, Vector3 feet)
    {
        foreach (GarrisonPost post in Object.FindObjectsByType<GarrisonPost>())
        {
            bool crouch = GarrisonRules.ChooseCrouch(post.windowLow, post.windowHigh, GarrisonRules.PlayerStandEye, GarrisonRules.PlayerCrouchEye);
            Vector3 eye = post.transform.position + Vector3.up * GarrisonRules.EyeAt(crouch, GarrisonRules.PlayerStandEye, GarrisonRules.PlayerCrouchEye, post.windowLow, post.windowHigh);
            Vector3 way = feet - eye;
            way.y = 0f;

            if (post.team == team && way.magnitude < GarrisonRules.Range(post.role) && GarrisonRules.InArc(Vector3.SignedAngle(post.transform.forward, way, Vector3.up), post.arcLeft, post.arcRight)
                && (ServerValidation.HasLineOfSight(eye, feet + Vector3.up * GarrisonRules.ChestHeight) || ServerValidation.HasLineOfSight(eye, feet + Vector3.up * 1.55f))) return true;
        }

        return false;
    }

    // Only takes pictures of them as they stand in the scene: elite-1..3 as one comes up to them,
    // elite-4 and 5 what the two gunners see of the bridge, elite-6 the bridge from above.
    public static void EliteKitsFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath);
        ShootEliteKits(Path.GetFullPath("Builds/map-shots"));
    }

    // The whole map anew, with pictures of the boxes only.
    public static void BuildAndShootKitsFromCommandLine()
    {
        Build();
        ShootEliteKits(Path.GetFullPath("Builds/map-shots"));
    }

    private static void ShootEliteKits(string folder)
    {
        Vector3 bridge = Vector3.zero;

        foreach (EliteCrate kit in Object.FindObjectsByType<EliteCrate>())
        {
            Vector3 eye = kit.transform.TransformPoint(new Vector3(1.1f, 1.8f, 3f)), look = kit.transform.position + Vector3.up * 0.6f;
            for (int twice = 0; twice < 2; twice++) Shoot(folder, "elite-" + (kit.number + 1), eye, Quaternion.LookRotation(look - eye), 0f);
            if (kit.number == 0) bridge = look;
        }

        foreach (GarrisonPost post in Object.FindObjectsByType<GarrisonPost>())
        {
            if (post.role != GarrisonRole.Lmg || Mathf.Abs(post.transform.position.z) > 80f) continue;
            Vector3 window = post.transform.position + Vector3.up * 1.55f + post.transform.forward * 1.2f;
            Shoot(folder, post.team == Team.AlliedPowers ? "elite-4" : "elite-5", window, Quaternion.LookRotation(bridge - window), 0f);
        }

        Vector3 above = bridge + new Vector3(9f, 9f, -9f);
        Shoot(folder, "elite-6", above, Quaternion.LookRotation(bridge - above), 0f);
    }
}
