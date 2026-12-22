using System;
using System.Linq;
using System.Reflection;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

// Makes the TextMeshPro font assets for the period fonts in
// Assets/Resources/Fonts (GuiFonts loads them). Runs TMP's own
// "Create > TextMeshPro > Font Asset > SDF" for each .ttf that has no
// "<name> SDF.asset" yet, so an existing asset (and any tuning on it) is
// kept. Batch: -executeMethod FontSetup.RunFromCommandLine
public static class FontSetup
{
    public const string Folder = "Assets/Resources/Fonts";

    [MenuItem("Tools/Wire and Warfare/Set Up Fonts")]
    public static void Run()
    {
        Debug.Log("[Fonts] " + MakeFontAssets());
    }

    public static void RunFromCommandLine()
    {
        string report = MakeFontAssets();
        Debug.Log("[Fonts] " + report);
        EditorApplication.Exit(report.Contains("FAILED") ? 1 : 0);
    }

    private static string MakeFontAssets()
    {
        MethodInfo create = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("TMPro.TMP_FontAsset_CreationMenu"))
            .FirstOrDefault(type => type != null)
            ?.GetMethod("CreateFontAssetFromSelectedObject", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);

        if (create == null)
        {
            return "FAILED: TMP's font asset maker was not found";
        }

        string report = "";

        foreach (string guid in AssetDatabase.FindAssets("t:Font", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (!path.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) && !path.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            string assetPath = Folder + "/" + name + " SDF.asset";

            if (AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath) != null)
            {
                report += name + " kept; ";
                continue;
            }

            var importer = (TrueTypeFontImporter)AssetImporter.GetAtPath(path);

            if (!importer.includeFontData)
            {
                importer.includeFontData = true;
                importer.SaveAndReimport();
            }

            Font font = AssetDatabase.LoadAssetAtPath<Font>(path);
            create.Invoke(null, new object[] { font, GlyphRenderMode.SDFAA });
            TMP_FontAsset made = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);

            if (made == null)
            {
                report += name + " FAILED; ";
                continue;
            }

            // Dynamic: glyphs are added from the .ttf as text needs them.
            report += name + " made; ";
        }

        AssetDatabase.SaveAssets();
        return report.Length > 0 ? report : "no fonts in " + Folder;
    }
}
