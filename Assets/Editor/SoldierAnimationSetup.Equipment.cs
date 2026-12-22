using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Supply boxes and kit from the Household Items pack (Assets/Kabungus).
public static partial class SoldierAnimationSetup
{
    private const string HouseholdPrefabs = "Assets/Kabungus/HouseholdItems/Prefabs/";
    private const string EquipmentFolder = "Assets/Prefabs/Equipment";

    // Deployed boxes: the pack model stood on its base at the prefab's origin
    // (the toolbox's mesh sits 2.6 m off its own pivot), its longer side
    // scaled to this length. Supply boxes never block players, so only the
    // look counts.
    private static readonly (string name, string model, float length)[] DeployedBoxes =
    {
        ("AmmoBox", "AmmoCase", 0.6f),
        ("MedBox", "Medkit", 0.6f),
        ("Toolbox", "ToolboxRed", 0.7f)
    };

    // The red cross dressing only the medic carries.
    private const string MedicDressing = "Bandages.Medic";

    // The pack's two field glasses: the plain Galilean pair for the British,
    // the prism pair for the Germans (their Fernglas 08).
    private const string AlliedBinoculars = "Prop_Binocular_02";
    private const string CentralBinoculars = "Prop_Binocular_01";

    // Binoculars (lenses +z, eyepieces -z): a hand flat along each side, the
    // fingers up over the top, the thumbs towards the face. The right hand
    // keeps that hold when they hang at his side.
    private static string FitBinoculars(WeaponVisuals.WorldItem item, Vector3 min, Vector3 max, float scale, Hand right, Vector3 leftPalm, Quaternion leftRotation,
        out Vector3 position, out Quaternion rotation)
    {
        Vector3 fingers = new Vector3(0f, 0.6f, 0.8f), thumb = new Vector3(0f, 0.8f, -0.6f);
        Quaternion hold = Quaternion.LookRotation(thumb, fingers);
        float y = (min.y + max.y) * 0.5f, z = Mathf.Lerp(min.z, max.z, 0.5f), clear = 0.01f / scale;

        rotation = Quaternion.LookRotation(right.thumbSide, right.fingers) * Quaternion.Inverse(hold);
        position = right.palm - rotation * (new Vector3(max.x + clear, y, z) * scale);

        item.toEyes = true;
        item.eyePoint = new Vector3((min.x + max.x) * 0.5f, y, min.z);
        item.leftHandPosition = new Vector3(min.x - clear, y, z) - hold * leftPalm / scale;
        item.leftHandEuler = (hold * leftRotation).eulerAngles;
        return "by its right side";
    }

    // First person: held up where he can see it, instead of as it hangs from
    // the hand. The hand follows its grip.
    private static void HoldInView(WeaponVisuals.WorldItem item, float lossy, Vector3 middle, Quaternion rotation)
    {
        List<Vector3> points = Measure(item.model, null);
        Vector3 centre = (points.Aggregate(Vector3.Min) + points.Aggregate(Vector3.Max)) * 0.5f;
        item.fpScale = item.gripScale * lossy;
        item.fpEuler = rotation.eulerAngles;
        item.fpPosition = middle - rotation * (centre * item.fpScale);
    }

    private static GameObject Household(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(HouseholdPrefabs + name + ".prefab");

    // Builds Assets/Prefabs/Equipment/<name>.prefab for each deployed box
    // (rewritten in place, so references hold) and points
    // FortificationVisuals at them.
    private static void SetUpEquipmentModels(StringBuilder log)
    {
        FortificationVisuals forts = AssetDatabase.LoadAssetAtPath<FortificationVisuals>(FortificationsPath);

        if (forts == null)
        {
            log.Append("  equipment: no FortificationVisuals asset\n");
            return;
        }

        if (!AssetDatabase.IsValidFolder(EquipmentFolder))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Equipment");
        }

        var built = new Dictionary<string, GameObject>();

        foreach (var box in DeployedBoxes)
        {
            GameObject model = Household(box.model);

            if (model == null)
            {
                log.Append("  equipment: missing ").Append(HouseholdPrefabs).Append(box.model).Append(".prefab\n");
                continue;
            }

            var root = new GameObject(box.name);
            var child = (GameObject)PrefabUtility.InstantiatePrefab(model);
            child.transform.SetParent(root.transform, false);
            List<Vector3> points = ModelPoints(child);
            Vector3 min = points.Aggregate(Vector3.Min);
            Vector3 max = points.Aggregate(Vector3.Max);
            Vector3 size = max - min;
            float scale = box.length / Mathf.Max(size.x, size.z);
            child.transform.localScale = Vector3.one * scale;
            child.transform.localPosition = -new Vector3((min.x + max.x) * 0.5f, min.y, (min.z + max.z) * 0.5f) * scale;

            built[box.name] = PrefabUtility.SaveAsPrefabAsset(root, EquipmentFolder + "/" + box.name + ".prefab");
            Object.DestroyImmediate(root);
            log.AppendFormat("  equipment: {0} = {1}, {2} m\n", box.name, box.model, (size * scale).ToString("F2"));
        }

        if (built.TryGetValue("AmmoBox", out GameObject ammo))
        {
            forts.ammoCrate = ammo;
        }

        if (built.TryGetValue("MedBox", out GameObject med))
        {
            forts.medCrate = med;
        }

        if (built.TryGetValue("Toolbox", out GameObject toolbox))
        {
            forts.toolbox = toolbox;
        }

        EditorUtility.SetDirty(forts);
        AssetDatabase.SaveAssets();
    }

    // The model-space direction of its green-painted face (the bandage roll's
    // cross), read from the texture across each triangle (the picture can
    // span several palette cells); zero if it has none.
    private static Vector3 GreenFace(GameObject model)
    {
        GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(model);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        probe.transform.localScale = Vector3.one;
        Vector3 face = Vector3.zero;

        foreach (MeshFilter filter in probe.GetComponentsInChildren<MeshFilter>(false))
        {
            Mesh mesh = filter.sharedMesh;
            Renderer renderer = filter.GetComponent<Renderer>();
            Texture texture = renderer != null && renderer.sharedMaterial != null ? renderer.sharedMaterial.mainTexture : null;

            if (mesh == null || texture == null || mesh.uv.Length != mesh.vertexCount)
            {
                continue;
            }

            Texture2D readable = Readable(texture);
            Vector3[] vertices = mesh.vertices;
            Vector2[] uv = mesh.uv;
            int[] triangles = mesh.triangles;
            Matrix4x4 toModel = probe.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;

            for (int i = 0; i < triangles.Length; i += 3)
            {
                Vector2 u0 = uv[triangles[i]], u1 = uv[triangles[i + 1]], u2 = uv[triangles[i + 2]];
                int green = 0, samples = 0;
                const int steps = 8;

                for (int s = 0; s <= steps; s++)
                {
                    for (int t = 0; s + t <= steps; t++)
                    {
                        Vector2 at = u0 + (u1 - u0) * (s / (float)steps) + (u2 - u0) * (t / (float)steps);
                        Color colour = readable.GetPixelBilinear(at.x, at.y);
                        samples++;

                        if (colour.g > colour.r + 0.15f && colour.g > colour.b + 0.15f)
                        {
                            green++;
                        }
                    }
                }

                if (green > 0)
                {
                    Vector3 a = toModel.MultiplyPoint3x4(vertices[triangles[i]]);
                    Vector3 b = toModel.MultiplyPoint3x4(vertices[triangles[i + 1]]);
                    Vector3 c = toModel.MultiplyPoint3x4(vertices[triangles[i + 2]]);
                    face += Vector3.Cross(b - a, c - a) * (green / (float)samples);
                }
            }

            Object.DestroyImmediate(readable);
        }

        Object.DestroyImmediate(probe);
        return face.sqrMagnitude < 1e-12f ? Vector3.zero : face.normalized;
    }

    // Spins an item held in the palm about its long axis so its green face
    // looks back at the first-person eye. Done on the hand pose both views
    // share, so the hand grips the same spot seen from either. The eye is
    // taken from the first-person hand placement of the last run.
    private static Quaternion GreenFaceToEye(WeaponVisuals visuals, GameObject model, Vector3 axis, Quaternion rotation, Quaternion handRotation, StringBuilder log, string id)
    {
        Vector3 green = GreenFace(model);

        if (green == Vector3.zero || visuals.itemHandPosition.sqrMagnitude < 1e-6f)
        {
            log.Append("  ").Append(id).Append(": green face not turned (none found, or no first-person hand yet)\n");
            return rotation;
        }

        Vector3 toEye = handRotation * (Quaternion.Inverse(Quaternion.Euler(visuals.itemHandEuler)) * -visuals.itemHandPosition);
        Vector3 along = rotation * axis;
        float angle = Vector3.SignedAngle(Vector3.ProjectOnPlane(rotation * green, along), Vector3.ProjectOnPlane(toEye, along), along);
        log.AppendFormat("  {0}: green face turned {1:0} deg towards the first-person eye\n", id, angle);
        return Quaternion.AngleAxis(angle, along) * rotation;
    }

    // A CPU copy of a texture that was imported without Read/Write.
    private static Texture2D Readable(Texture texture)
    {
        RenderTexture target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(texture, target);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false);
        copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        copy.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(target);
        return copy;
    }
}
