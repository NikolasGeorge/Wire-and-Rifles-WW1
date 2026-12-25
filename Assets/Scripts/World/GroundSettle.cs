using System.Collections.Generic;
using UnityEngine;

// Keeps everything under this object (its direct children: trees, rocks, posts,
// fences, wrecks, crates and the teapot on a crate) on the ground when that is dug
// away or blown out beneath it, at once: nothing is left hanging over a hole. What
// is long tips into the hole, what stands on another piece goes with it. Filled in
// again, or in a new match, it comes back up, never higher than the map put it.
// Runs wherever digs are applied (clients, and a dedicated server), so the solid
// parts are in the same place for everyone.
//
// Put it on any group of a map's scenery. Buildings (as large as a hut both ways),
// the boards of a trench, water, and what stands on a bridge or a floor stay.
public class GroundSettle : MonoBehaviour
{
    [Tooltip("Pieces larger than this both ways are buildings and stay where they are (metres).")]
    public float building = 5.5f;

    [Tooltip("Pieces whose name starts like one of these stay where they are.")]
    public string[] stays = { "Bld_", "Trench_" };

    // What one is, worked out when the ground near it is first dug.
    private class Piece
    {
        public Transform transform;
        public Vector3 home;
        public Quaternion turned;
        public bool known, follows, moved;
        public Piece on;            // stands on this one
        public Vector3 middle;      // of its foot, as the map has it
        public float halfX, halfZ;  // where the ground is felt for, along its own sides
        public bool tips;
    }

    private const float CellSize = 8f;
    private const float Largest = 6f;           // from a pivot to the end of the longest piece

    private readonly Dictionary<Vector2Int, List<Piece>> cells = new Dictionary<Vector2Int, List<Piece>>();
    private readonly Dictionary<Transform, Piece> pieces = new Dictionary<Transform, Piece>();
    private static readonly List<GroundSettle> groups = new List<GroundSettle>();
    private static readonly RaycastHit[] hits = new RaycastHit[24];

    private void Awake()
    {
        foreach (Transform child in transform)
        {
            var piece = new Piece { transform = child, home = child.position, turned = child.rotation };
            pieces[child] = piece;
            Vector2Int cell = CellOf(child.position.x, child.position.z);
            if (!cells.TryGetValue(cell, out List<Piece> there)) cells[cell] = there = new List<Piece>();
            there.Add(piece);
        }
    }

    private void OnEnable()
    {
        groups.Add(this);
        TerrainDigManager.Dug += OnDug;
        TerrainDigManager.GroundReset += OnReset;
    }

    private void OnDisable()
    {
        groups.Remove(this);
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= OnReset;
    }

    private static Vector2Int CellOf(float x, float z) => new Vector2Int(Mathf.FloorToInt(x / CellSize), Mathf.FloorToInt(z / CellSize));

    private void OnDug(Vector3 point, float radius)
    {
        float reach = radius + Largest;
        Vector2Int low = CellOf(point.x - reach, point.z - reach), high = CellOf(point.x + reach, point.z + reach);

        for (int x = low.x; x <= high.x; x++)
        {
            for (int z = low.y; z <= high.y; z++)
            {
                if (!cells.TryGetValue(new Vector2Int(x, z), out List<Piece> there))
                {
                    continue;
                }

                foreach (Piece piece in there)
                {
                    float dx = piece.home.x - point.x, dz = piece.home.z - point.z;

                    if (piece.transform != null && dx * dx + dz * dz < reach * reach)
                    {
                        Settle(piece);
                    }
                }
            }
        }
    }

    private void OnReset()
    {
        foreach (Piece piece in pieces.Values)
        {
            if (piece.moved && piece.transform != null)
            {
                piece.moved = false;
                piece.transform.SetPositionAndRotation(piece.home, piece.turned);
            }
        }
    }

    private void Settle(Piece piece)
    {
        Know(piece, 0);

        if (!piece.follows)
        {
            return;
        }

        Lie(piece, out Vector3 at, out Quaternion turned);

        if ((at - piece.transform.position).sqrMagnitude > 0.0001f || Quaternion.Angle(turned, piece.transform.rotation) > 0.2f)
        {
            piece.moved = true;
            piece.transform.SetPositionAndRotation(at, turned);
        }
    }

    // Where it lies on the ground as it is now.
    private static void Lie(Piece piece, out Vector3 at, out Quaternion turned)
    {
        if (piece.on != null)
        {
            Lie(piece.on, out Vector3 under, out Quaternion tipped);
            Quaternion by = tipped * Quaternion.Inverse(piece.on.turned);
            at = under + by * (piece.home - piece.on.home);
            turned = by * piece.turned;
            return;
        }

        TerrainDigManager ground = TerrainDigManager.Instance;
        at = piece.home;
        turned = piece.turned;

        if (ground == null)
        {
            return;
        }

        Quaternion level = Quaternion.Euler(0f, piece.turned.eulerAngles.y, 0f);
        Vector3 right = level * Vector3.right, front = level * Vector3.forward;
        float Drop(float x, float z)
        {
            Vector3 spot = piece.middle + right * (x * piece.halfX) + front * (z * piece.halfZ);
            return ground.DroppedAt(spot.x, spot.z);
        }

        float middle = Drop(0f, 0f), toRight = Drop(1f, 0f), toLeft = Drop(-1f, 0f), toFront = Drop(0f, 1f), toBack = Drop(0f, -1f);

        if (!piece.tips)
        {
            // A tree, a post, a stone: down to the lowest of it.
            at.y -= Mathf.Max(middle, Mathf.Max(Mathf.Max(toRight, toLeft), Mathf.Max(toFront, toBack)));
            return;
        }

        float slopeX = BuildRules.LieSlope(toRight - toLeft, 2f * piece.halfX), slopeZ = BuildRules.LieSlope(toFront - toBack, 2f * piece.halfZ);
        float down = (middle + toRight + toLeft + toFront + toBack) / 5f, hangs = middle - down;
        float x1 = slopeX * piece.halfX, z1 = slopeZ * piece.halfZ;
        hangs = Mathf.Max(hangs, Mathf.Max(Mathf.Max(toRight - down - x1, toLeft - down + x1), Mathf.Max(toFront - down - z1, toBack - down + z1)));
        down += Mathf.Max(0f, hangs) * 0.85f;

        Quaternion tip = Quaternion.FromToRotation(Vector3.up, (Vector3.up + right * slopeX + front * slopeZ).normalized);
        at = piece.middle + Vector3.down * down + tip * (piece.home - piece.middle);
        turned = tip * piece.turned;
    }

    // What sort of thing it is, and what it stands on.
    private void Know(Piece piece, int storeys)
    {
        if (piece.known)
        {
            return;
        }

        piece.known = true;

        // A whole group, with one of these of its own or none on purpose.
        if (piece.transform.childCount > 60 || piece.transform.GetComponent<GroundSettle>() != null)
        {
            return;
        }

        foreach (string name in stays)
        {
            if (piece.transform.name.StartsWith(name))
            {
                return;
            }
        }

        if (piece.transform.name.Contains(" Water") || piece.transform.GetComponentInChildren<MapFortification>(true) != null
            || piece.transform.GetComponentInChildren<TrenchBoards>(true) != null)
        {
            return;
        }

        Bounds size = FortificationManager.SizeOf(piece.transform);

        if (size.size.x > building && size.size.z > building && size.size.y < 1.6f * Mathf.Min(size.size.x, size.size.z))
        {
            return;
        }

        // Its branches are no part of a tree's foot.
        bool tall = piece.transform.name.StartsWith("Env_Tree_Dead") || size.size.y > 1.4f * Mathf.Max(size.size.x, size.size.z);
        Vector3 middle = tall ? Vector3.zero : new Vector3(size.center.x, 0f, size.center.z);
        piece.middle = piece.home + Quaternion.Euler(0f, piece.turned.eulerAngles.y, 0f) * middle;
        piece.halfX = tall ? 0.35f : Mathf.Max(0.05f, size.extents.x * 0.85f);
        piece.halfZ = tall ? 0.35f : Mathf.Max(0.05f, size.extents.z * 0.85f);
        piece.tips = !tall && Mathf.Max(size.extents.x, size.extents.z) > 0.8f;

        // The first solid thing under it that is not itself.
        int count = Physics.RaycastNonAlloc(piece.middle + Vector3.up * 0.25f, Vector3.down, hits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        Collider under = null;

        for (int i = 0; i < count; i++)
        {
            Collider solid = hits[i].collider;

            if (hits[i].distance < nearest && !solid.transform.IsChildOf(piece.transform) && !(solid is CharacterController)
                && solid.GetComponentInParent<FortificationStructure>() == null && solid.GetComponentInParent<PlayerNetworkSetup>() == null)
            {
                nearest = hits[i].distance;
                under = solid;
            }
        }

        if (under == null || under is TerrainCollider)
        {
            piece.follows = true;
            return;
        }

        for (Transform t = under.transform; t != null && storeys < 4; t = t.parent)
        {
            foreach (GroundSettle group in groups)
            {
                if (group.pieces.TryGetValue(t, out Piece below))
                {
                    group.Know(below, storeys + 1);
                    piece.follows = below.follows;
                    piece.on = below.follows ? below : null;
                    return;
                }
            }
        }
    }
}
