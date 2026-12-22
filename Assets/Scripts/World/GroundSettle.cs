using UnityEngine;

// Keeps the map dressing under this object (direct children: duckboards,
// crates, a teapot on a crate) standing on the ground when it is dug away or
// blown out beneath them: each piece keeps its height above the ground under
// its pivot, never rising above where the map put it. A new round puts them
// all back. Runs wherever digs are applied (clients, and a dedicated server,
// so the colliders match).
//
// Put on a group by the map builder (Map (generated)/Trench Life).
public class GroundSettle : MonoBehaviour
{
    [Tooltip("How far past a dig's reach a piece's pivot can be and still follow it down (metres).")]
    public float reachMargin = 0.3f;

    private struct Piece
    {
        public Transform transform;
        public Vector3 home;
        public float above;
    }

    private Piece[] pieces = new Piece[0];
    private Terrain terrain;

    private void Awake()
    {
        terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindAnyObjectByType<Terrain>();
        pieces = new Piece[transform.childCount];

        for (int i = 0; i < pieces.Length; i++)
        {
            Transform child = transform.GetChild(i);
            Vector3 home = child.position;
            pieces[i] = new Piece { transform = child, home = home, above = home.y - Ground(home) };
        }
    }

    private void OnEnable()
    {
        TerrainDigManager.Dug += OnDug;
        TerrainDigManager.GroundReset += OnReset;
    }

    private void OnDisable()
    {
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= OnReset;
    }

    private void OnDug(Vector3 point, float radius)
    {
        if (terrain == null)
        {
            return;
        }

        float reach = radius + reachMargin;

        foreach (Piece piece in pieces)
        {
            if (piece.transform == null)
            {
                continue;
            }

            Vector3 at = piece.transform.position;
            float dx = at.x - point.x;
            float dz = at.z - point.z;

            if (dx * dx + dz * dz > reach * reach)
            {
                continue;
            }

            at.y = Mathf.Min(piece.home.y, Ground(at) + piece.above);
            piece.transform.position = at;
        }
    }

    private void OnReset()
    {
        foreach (Piece piece in pieces)
        {
            if (piece.transform != null)
            {
                piece.transform.position = piece.home;
            }
        }
    }

    private float Ground(Vector3 at)
    {
        return terrain != null ? terrain.SampleHeight(at) + terrain.transform.position.y : at.y;
    }
}
