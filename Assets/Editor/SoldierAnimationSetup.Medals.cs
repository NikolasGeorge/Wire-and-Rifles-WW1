using UnityEditor;
using UnityEngine;

// The two medals under the kill text (KillText): pictures by tools/Badges/medals.js, taken in here as they are,
// sharp and not squeezed. Batch MedalsFromCommandLine.
public static partial class SoldierAnimationSetup
{
    public static void MedalsFromCommandLine()
    {
        AssetDatabase.Refresh();

        foreach (string name in new[] { "Overkill", "Executed" })
        {
            string path = "Assets/Resources/Medals/" + name + ".png";
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            Debug.Log("[Medals] " + name + ": " + (Resources.Load<Texture2D>("Medals/" + name) != null ? "in" : "MISSING"));
        }

        Finished();
    }
}
