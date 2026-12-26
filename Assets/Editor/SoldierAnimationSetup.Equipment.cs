using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// How supply boxes, dressings and field glasses are held.
public static partial class SoldierAnimationSetup
{
    private const string EquipmentFolder = "Assets/Prefabs/Equipment";

    // The red cross dressing only the medic carries.
    private const string MedicDressing = "Bandages.Medic";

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

    // Points FortificationVisuals at our own boxes (SoldierAnimationSetup.Equip.cs).
    private static void SetUpEquipmentModels(StringBuilder log)
    {
        FortificationVisuals forts = AssetDatabase.LoadAssetAtPath<FortificationVisuals>(FortificationsPath);

        if (forts == null)
        {
            log.Append("  equipment: no FortificationVisuals asset\n");
            return;
        }

        forts.ammoCrate = Equipment("AmmoBox");
        forts.medCrate = Equipment("MedBox");
        forts.toolbox = Equipment("Toolbox");
        forts.ammoShut = Equipment("AmmoBox_Shut");
        forts.medShut = Equipment("MedBox_Shut");
        forts.mortar = AssetDatabase.LoadAssetAtPath<GameObject>(EquipmentFolder + "/Mortar.prefab");
        forts.mortarBomb = Equipment("Mortar_Bomb");
        EditorUtility.SetDirty(forts);
        AssetDatabase.SaveAssets();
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
