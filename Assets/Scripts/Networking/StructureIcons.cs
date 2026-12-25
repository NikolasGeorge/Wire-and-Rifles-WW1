using System.Collections.Generic;
using UnityEngine;

// Thumbnails for the build menu, rendered from the real props at runtime.
//
// Authored icon art would mean a texture per buildable that silently goes
// stale the moment a prop is swapped; rendering the actual prefab means the
// icon is always what you will place. Each one is rendered ONCE and cached.
//
// The preview is staged far below the level rather than on a dedicated
// layer: hijacking a layer index risks colliding with whatever the project
// already uses, while empty space is guaranteed to be empty.
public static class StructureIcons
{
    private const int IconSize = 128;
    private static readonly Vector3 StagingPoint = new Vector3(0f, -5000f, 0f);

    private static readonly Dictionary<(FortificationType, float), Texture> cache =
        new Dictionary<(FortificationType, float), Texture>();

    public static readonly Color Background = new Color(0.13f, 0.12f, 0.10f, 1f);

    private static readonly List<(FortificationType type, Vector2 span)> wanted = new List<(FortificationType, Vector2)>();

    // Null until it has been made, a frame or a few later. Asked from OnGUI, and in a build
    // that runs while the screen is being drawn: a camera may not draw in there ("UniversalCameraData
    // has already been created", and the tiles stayed empty).
    public static Texture Get(FortificationType type, Vector2 span = default)
    {
        if (cache.TryGetValue((type, span.x), out Texture cached) && (cached != null || cached is null))
        {
            return cached;
        }

        if (!wanted.Contains((type, span)))
        {
            wanted.Add((type, span));
        }

        return null;
    }

    // From Update: one a frame.
    public static void MakeNext()
    {
        if (wanted.Count == 0)
        {
            return;
        }

        (FortificationType type, Vector2 span) = wanted[0];
        wanted.RemoveAt(0);
        cache[(type, span.x)] = Render(type, span);
    }

    private static Texture Render(FortificationType type, Vector2 span)
    {
        GameObject preview = FortificationManager.BuildVisual(
            type, StagingPoint, Quaternion.Euler(0f, type == FortificationType.Dugout ? -10f : 35f, 0f), span);

        if (preview == null)
        {
            return null;
        }

        // Colliders would be pointless here and could wake physics.
        foreach (Collider collider in preview.GetComponentsInChildren<Collider>(true))
        {
            Object.Destroy(collider);
        }

        Bounds bounds = new Bounds(StagingPoint, Vector3.one);
        bool hasBounds = false;

        foreach (Renderer renderer in preview.GetComponentsInChildren<Renderer>(false))
        {
            if (!hasBounds)
            {
                bounds = renderer.bounds;
                hasBounds = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        // Its door, not the room under the ground.
        if (type == FortificationType.Dugout)
        {
            bounds = new Bounds(preview.transform.TransformPoint(new Vector3(0f, 1.15f, 0.4f)), new Vector3(2.7f, 2.1f, 1.6f));
        }

        RenderTexture target = new RenderTexture(IconSize, IconSize, 16)
        {
            name = "StructureIcon_" + type
        };

        GameObject cameraObject = new GameObject("StructureIconCamera");
        Camera camera = cameraObject.AddComponent<Camera>();

        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Background;
        camera.orthographic = true;
        camera.orthographicSize = Mathf.Max(0.5f, bounds.extents.magnitude * 0.85f);
        camera.nearClipPlane = 0.01f;
        camera.farClipPlane = camera.orthographicSize * 12f;
        camera.targetTexture = target;

        // Three-quarter view, slightly above: reads as a recognisable object
        // rather than a flat elevation.
        Vector3 direction = Quaternion.Euler(22f, -35f, 0f) * Vector3.forward;
        cameraObject.transform.position = bounds.center - direction * (camera.orthographicSize * 4f);
        cameraObject.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

        camera.Render();

        // Render() is synchronous, so tearing down here is safe.
        camera.targetTexture = null;
        Object.Destroy(cameraObject);
        Object.Destroy(preview);

        return target;
    }
}
