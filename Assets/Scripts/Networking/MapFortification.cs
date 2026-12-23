using UnityEngine;

// A structure that belongs to the map (Build Western Front Map places these
// for the barbed wire belts). The server builds it, already finished, at the
// start of every round, and from then on it is the same as one a player
// built: it hurts and slows the other team, can be blown up or cut, and is
// repaired by its own team. Tearing it down gives no supplies back.
//
// The marker's children are an editor-only preview of the model (tagged
// EditorOnly, so builds never contain them); they are removed when the game
// runs, so only the server-built wire exists in play.
public class MapFortification : MonoBehaviour
{
    public FortificationType type = FortificationType.LowWire;
    public Team team = Team.AlliedPowers;
    [Tooltip("Sandbags: only half of them, high at the left (its -x)")]
    public bool half;

    private void Awake()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
        {
            Destroy(transform.GetChild(i).gameObject);
        }
    }

    private void OnDrawGizmos()
    {
        Gizmos.color = team == Team.CentralPowers ? new Color(1f, 0.3f, 0.3f, 0.8f) : new Color(0.3f, 0.5f, 1f, 0.8f);
        Gizmos.matrix = Matrix4x4.TRS(transform.position, Quaternion.Euler(0f, transform.eulerAngles.y, 0f), Vector3.one);
        float height = type == FortificationType.HighWire ? 1.1f : 0.4f;
        Gizmos.DrawWireCube(new Vector3(0f, height * 0.5f, 0f), new Vector3(3f, height, 1.2f));
    }
}
