using System.Collections.Generic;
using System.Reflection;
using FishNet.Object;
using UnityEditor;
using UnityEngine;

// Garrison posts: soldiers at the bunker windows (GarrisonManager). Every
// bunker on a team's side of the map (4 in the spawn trench, 2 behind the
// front trench, one at each end of the front line, the village pillbox) gets
// a crew. The windows are found from
// the bunker's own collider: rays from the middle of the room at standing
// and crouching heights, and where they get out is a window. Each soldier
// stands half a metre back from his window, facing out, with the arc he can
// see through it.
//
// "Garrison (generated)" sits outside the map root (like the ambience) so
// the hand-edit keeping never treats it as something added by hand. It is
// rebuilt on every run; it holds a scene NetworkObject, so its scene id is
// made here as Fish-Net's Reserialize would.
public static partial class MapBuilder
{
    public const string GarrisonRootName = "Garrison (generated)";

    // Who mans each bunker, best window first (the middle one).
    private static readonly GarrisonRole[] BunkerCrew = { GarrisonRole.Lmg, GarrisonRole.Rifleman, GarrisonRole.Rifleman };

    // Bld_Bunker_01 at 1.5x, from the door (the pivot): the room is x +/-3.5,
    // z 0.6-3.2 (see the dugouts in MapBuilder.TrenchLife).
    private const float RoomMiddleIn = 1.9f;
    private const float BackFromWindow = 0.5f;

    private static void PlaceGarrison(UnityEngine.SceneManagement.Scene scene, Transform mapRoot)
    {
        foreach (GameObject old in scene.GetRootGameObjects())
        {
            if (old.name == GarrisonRootName)
            {
                Object.DestroyImmediate(old);
            }
        }

        GameObject root = new GameObject(GarrisonRootName);
        root.AddComponent<NetworkObject>();
        GarrisonManager manager = root.AddComponent<GarrisonManager>();
        manager.playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player.prefab");

        if (manager.playerPrefab == null)
        {
            report.AppendLine("Garrison: Assets/Prefabs/Player.prefab not found (soldiers will have no animation or sound)");
        }

        Physics.SyncTransforms();
        bool backfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;

        var bunkers = new List<Transform>();

        foreach (Transform t in mapRoot.GetComponentsInChildren<Transform>(false))
        {
            // Bunkers out past the out-of-bounds line (the far front) are scenery.
            if (t.name == "Bld_Bunker_01" && t.gameObject.activeInHierarchy
                && EdgeDistance(new Vector2(t.position.x, t.position.z)) < BoundsEdgeDistance)
            {
                bunkers.Add(t);
            }
        }

        // Allied (north) first, then by x then z, so the post order (and so
        // every post's index) only changes when the bunkers do.
        bunkers.Sort((a, b) =>
        {
            int side = b.position.z.CompareTo(0f) - a.position.z.CompareTo(0f);
            if (side != 0) return side;
            int x = a.position.x.CompareTo(b.position.x);
            return x != 0 ? x : a.position.z.CompareTo(b.position.z);
        });

        garrisonFloorOffset = 0f;
        int alliedPosts = 0;
        int centralPosts = 0;
        int standing = 0;
        int crouched = 0;
        var notes = new List<string>();
        var openings = new List<string>();

        foreach (Transform bunker in bunkers)
        {
            Team team = bunker.position.z > 0f ? Team.AlliedPowers : Team.CentralPowers;
            List<Window> windows = FindWindows(bunker);
            int crewed = 0;
            var placed = new List<Vector3>();

            foreach (Window window in windows)
            {
                if (crewed >= BunkerCrew.Length)
                {
                    break;
                }

                if (placed.Exists(p => Vector3.Distance(p, window.feet) < 0.9f))
                {
                    continue;
                }

                GameObject postObject = new GameObject("Post " + (alliedPosts + centralPosts) + " " + team + " " + BunkerCrew[crewed]);
                postObject.transform.SetParent(root.transform, false);
                postObject.transform.SetPositionAndRotation(window.feet, Quaternion.LookRotation(window.facing, Vector3.up));

                GarrisonPost post = postObject.AddComponent<GarrisonPost>();
                post.team = team;
                post.role = BunkerCrew[crewed];
                post.eyeHeight = window.eyeHeight;
                post.crouch = window.crouch;
                post.windowLow = window.sill;
                post.windowHigh = window.top;

                if (window.crouch) crouched++; else standing++;
                openings.Add(window.sill.ToString("0.00") + "-" + window.top.ToString("0.00") + (window.crouch ? "c" : "s"));
                post.arcLeft = window.arcLeft;
                post.arcRight = window.arcRight;

                placed.Add(window.feet);
                crewed++;

                if (team == Team.AlliedPowers) alliedPosts++; else centralPosts++;
            }

            notes.Add(team == Team.AlliedPowers ? "A" : "C");
            notes[notes.Count - 1] += "(" + bunker.position.x.ToString("0") + "," + bunker.position.z.ToString("0") + ") "
                + windows.Count + "w/" + crewed + "m";
        }

        Physics.queriesHitBackfaces = backfaces;

        int ids = MakeSceneIds(scene);
        EditorUtility.SetDirty(root);

        report.AppendLine("Garrison: " + (alliedPosts + centralPosts) + " posts in " + bunkers.Count + " bunkers (Allied "
            + alliedPosts + ", Central " + centralPosts + "), scene ids made: " + ids);
        report.AppendLine("  bunkers (windows found / men): " + string.Join("; ", notes));
        var spawnPosts = new List<Transform>();
        var frontPosts = new List<Transform>();

        foreach (Transform post in root.transform)
        {
            float back = Mathf.Abs(post.position.z);
            if (back > SpawnZ - 20f) spawnPosts.Add(post); else if (back > FrontZ) frontPosts.Add(post);
        }

        report.AppendLine("  what they see up to 90 m out: front line " + SeenFrom(frontPosts) + ", spawn line " + SeenFrom(spawnPosts));
        report.AppendLine("  floors: up to " + garrisonFloorOffset.ToString("0.00") + " m off the planned ground (feet put on the real floor)");
        report.AppendLine("  stance as a player: " + standing + " standing, " + crouched + " crouched; openings above the feet (m): "
            + string.Join(" ", openings));
    }

    private struct Window
    {
        public float angle;      // from the bunker's inward axis, degrees
        public Vector3 feet;
        public Vector3 facing;
        public float sill;       // the opening above his feet
        public float top;
        public float eyeHeight;
        public bool crouch;
        public float arcLeft;
        public float arcRight;
    }

    // The bunker's windows, middle first.
    private static List<Window> FindWindows(Transform bunker)
    {
        var windows = new List<Window>();
        Collider[] colliders = bunker.GetComponentsInChildren<Collider>(false);

        if (colliders.Length == 0)
        {
            return windows;
        }

        Vector3 inward = Flat(bunker.forward);
        Vector3 middle = bunker.position + inward * RoomMiddleIn;
        float floor = GroundAt(middle.x, middle.z);

        // Which heights see out at each angle across the front.
        const int minAngle = -85;
        const int maxAngle = 85;
        var heightList = new List<float>();

        for (float h = 0.5f; h <= 2.25f; h += 0.1f)
        {
            heightList.Add(h);
        }

        float[] heights = heightList.ToArray();
        int columns = maxAngle - minAngle + 1;
        var open = new bool[columns, heights.Length];
        var anyOpen = new bool[columns];

        for (int a = 0; a < columns; a++)
        {
            Vector3 direction = Quaternion.Euler(0f, minAngle + a, 0f) * inward;
            int count = 0;

            for (int h = 0; h < heights.Length; h++)
            {
                Vector3 origin = new Vector3(middle.x, floor + heights[h], middle.z);
                open[a, h] = !HitsAny(colliders, origin, direction, 7f, out _);
                count += open[a, h] ? 1 : 0;
            }

            anyOpen[a] = count >= 2;
        }

        // Runs of open angles are windows.
        for (int a = 0; a < columns; a++)
        {
            if (!anyOpen[a])
            {
                continue;
            }

            int start = a;

            while (a + 1 < columns && anyOpen[a + 1])
            {
                a++;
            }

            int end = a;

            if (end - start + 1 < 3)
            {
                continue;
            }

            int centre = (start + end) / 2;
            float low = float.MaxValue;
            float high = float.MinValue;

            for (int h = 0; h < heights.Length; h++)
            {
                if (open[centre, h])
                {
                    low = Mathf.Min(low, heights[h]);
                    high = Mathf.Max(high, heights[h]);
                }
            }

            if (low > high)
            {
                continue;
            }

            float angle = minAngle + centre;
            Vector3 direction = Quaternion.Euler(0f, angle, 0f) * inward;

            // The wall under the window: how far out it is from the middle.
            float wall = 1.3f;

            foreach (float below in new[] { low - 0.12f, low - 0.3f, 0.5f })
            {
                if (HitsAny(colliders, new Vector3(middle.x, floor + below, middle.z), direction, 6f, out float distance))
                {
                    wall = distance;
                    break;
                }
            }

            Vector3 feet = middle + direction * Mathf.Max(0.25f, wall - BackFromWindow);
            float planned = GroundAt(feet.x, feet.z);
            feet.y = FloorUnder(feet.x, feet.z, floor + 1f, planned);
            garrisonFloorOffset = Mathf.Max(garrisonFloorOffset, Mathf.Abs(feet.y - planned));

            // The opening above his feet (the rays are 0.1 m apart: the sill
            // and top are half way to the next closed one). He stands or
            // crouches there as a player would (GarrisonPost.ApplyStance,
            // redone at runtime with the Player prefab's own heights).
            float sill = floor + low - 0.05f - feet.y;
            float top = floor + high + 0.05f - feet.y;
            bool crouch = GarrisonRules.ChooseCrouch(sill, top, GarrisonRules.PlayerStandEye, GarrisonRules.PlayerCrouchEye);
            float eyeHeight = GarrisonRules.EyeAt(crouch, GarrisonRules.PlayerStandEye, GarrisonRules.PlayerCrouchEye, sill, top);

            if (!ArcFrom(colliders, feet + Vector3.up * eyeHeight, direction, out Vector3 facing, out float arcLeft, out float arcRight))
            {
                continue;
            }

            windows.Add(new Window
            {
                angle = angle,
                feet = feet,
                facing = facing,
                sill = sill,
                top = top,
                eyeHeight = eyeHeight,
                crouch = crouch,
                arcLeft = arcLeft,
                arcRight = arcRight
            });
        }

        windows.Sort((x, y) => Mathf.Abs(x.angle).CompareTo(Mathf.Abs(y.angle)));
        return windows;
    }

    // What the soldier sees from his eye: the open run of angles round the
    // window's direction. The facing goes to the middle of it.
    private static bool ArcFrom(Collider[] colliders, Vector3 eye, Vector3 direction, out Vector3 facing,
        out float arcLeft, out float arcRight)
    {
        const int reach = 80;
        int best = int.MaxValue;
        int bestStart = 0;
        int bestEnd = -1;
        int runStart = int.MinValue;

        for (int a = -reach; a <= reach + 1; a++)
        {
            bool isOpen = a <= reach && !HitsAny(colliders, eye, Quaternion.Euler(0f, a, 0f) * direction, 7f, out _);

            if (isOpen && runStart == int.MinValue)
            {
                runStart = a;
            }
            else if (!isOpen && runStart != int.MinValue)
            {
                int runEnd = a - 1;
                int offCentre = runStart <= 0 && runEnd >= 0 ? 0 : Mathf.Min(Mathf.Abs(runStart), Mathf.Abs(runEnd));

                if (offCentre < best)
                {
                    best = offCentre;
                    bestStart = runStart;
                    bestEnd = runEnd;
                }

                runStart = int.MinValue;
            }
        }

        facing = direction;
        arcLeft = 0f;
        arcRight = 0f;

        if (bestEnd - bestStart + 1 < 4 || best > 20)
        {
            return false;
        }

        float centre = (bestStart + bestEnd) * 0.5f;
        facing = Flat(Quaternion.Euler(0f, centre, 0f) * direction);
        float half = (bestEnd - bestStart) * 0.5f;
        arcLeft = Mathf.Min(GarrisonRules.MaxArcDegrees, half);
        arcRight = Mathf.Min(GarrisonRules.MaxArcDegrees, half);
        return true;
    }

    private static float garrisonFloorOffset;

    // The floor he actually stands on: the first solid surface under him
    // (terrain or the bunker's own floor), not the planned ground height.
    private static float FloorUnder(float x, float z, float fromY, float fallback)
    {
        float nearest = float.MaxValue;
        float floorY = fallback;

        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(x, fromY, z), Vector3.down, 4f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance < nearest)
            {
                nearest = hit.distance;
                floorY = hit.point.y;
            }
        }

        return floorY;
    }

    private static bool HitsAny(Collider[] colliders, Vector3 origin, Vector3 direction, float maxDistance, out float distance)
    {
        distance = maxDistance;
        bool hit = false;
        Ray ray = new Ray(origin, direction);

        foreach (Collider c in colliders)
        {
            if (c != null && c.enabled && c.Raycast(ray, out RaycastHit h, maxDistance) && h.distance < distance)
            {
                distance = h.distance;
                hit = true;
            }
        }

        return hit;
    }

    private static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward;
    }

    // Fish-Net gives scene NetworkObjects their ids in the editor (its
    // Reserialize tool, or when one is added by hand); a batch build has to
    // ask for them. Only missing or clashing ids are made.
    private static int MakeSceneIds(UnityEngine.SceneManagement.Scene scene)
    {
        MethodInfo create = typeof(NetworkObject).GetMethod("CreateSceneId",
            BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public, null,
            new[] { typeof(UnityEngine.SceneManagement.Scene), typeof(bool), typeof(int).MakeByRefType() }, null);

        if (create == null)
        {
            report.AppendLine("Garrison: could not make scene ids (Fish-Net changed?). Run Fish-Networking > Utility > Reserialize NetworkObjects > Reserialize Scenes.");
            return -1;
        }

        object[] args = { scene, false, 0 };
        create.Invoke(null, args);
        return (int)args[2];
    }
}
