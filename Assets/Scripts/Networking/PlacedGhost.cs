using System.Collections.Generic;
using UnityEngine;

// The blueprint a joined player has just put down, from the moment he presses until the
// server's own of it is there: without this the spot stood empty for a ping. Look only, no
// collider, in nobody's list; should the server say no, it goes by itself.
public class PlacedGhost : MonoBehaviour
{
    private const float Patience = 1.5f;
    private static readonly List<PlacedGhost> waiting = new List<PlacedGhost>();

    private FortificationType type;
    private float goneAt;

    // ghost: the blueprint in his hand, where it is now.
    public static void Leave(GameObject ghost, FortificationType type)
    {
        if (ghost == null)
        {
            return;
        }

        using FrameCosts.Taken told = FrameCosts.Of("own blueprint");
        GameObject copy = Instantiate(ghost, ghost.transform.position, ghost.transform.rotation);
        copy.name = "Blueprint on its way";

        foreach (Collider solid in copy.GetComponentsInChildren<Collider>(true))
        {
            solid.enabled = false;
        }

        // The look his own blueprints have (FortificationStructure.InitializeAsBlueprint).
        Material look = FortificationManager.Hologram(new Color(0.5f, 0.7f, 1f, 0.5f));

        foreach (Renderer part in copy.GetComponentsInChildren<Renderer>(true))
        {
            FortificationManager.Dress(part, look);
        }

        PlacedGhost placed = copy.AddComponent<PlacedGhost>();
        placed.type = type;
        placed.goneAt = Time.time + Patience;
        waiting.Add(placed);
    }

    // The real one stands there: the nearest of its kind that waited for it goes.
    public static void Arrived(FortificationType type, Vector3 position)
    {
        PlacedGhost nearest = null;

        foreach (PlacedGhost placed in waiting)
        {
            if (placed != null && placed.type == type && (nearest == null
                || (placed.transform.position - position).sqrMagnitude < (nearest.transform.position - position).sqrMagnitude))
            {
                nearest = placed;
            }
        }

        if (nearest != null)
        {
            waiting.Remove(nearest);
            nearest.gameObject.SetActive(false);
            Destroy(nearest.gameObject);
        }
    }

    private void Update()
    {
        if (Time.time >= goneAt)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        waiting.Remove(this);
    }
}
