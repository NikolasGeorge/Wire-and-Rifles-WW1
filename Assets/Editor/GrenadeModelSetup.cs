using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Fills in the grenade models on Resources/GrenadeVisuals.asset (a model
// already set is kept) and renders the grenade in hand to
// Builds/weapon-shots/fp-Grenade-*.png. Batch:
// -executeMethod GrenadeModelSetup.RunFromCommandLine
public static class GrenadeModelSetup
{
    private const string AssetPath = "Assets/Resources/GrenadeVisuals.asset";
    private const string Ww1Weapons = "Assets/Stylized World War 1 - Western front/Prefabs/Weapons/";
    private const string FragPrefab = Ww1Weapons + "Wep_Grenade_Mills_01.prefab";
    private const string StickPrefab = Ww1Weapons + "Wep_Grenade_Stielhandgranate_01.prefab";
    private const string SmokePrefab = "Assets/Low Poly Weapon Series V 4/Prefabs/Previous/Grenades/Smoke Grenade_A.prefab";

    // Where PlayerItemSlots holds a grenade, relative to the camera.
    private static readonly Vector3 HeldPosition = new Vector3(0.28f, -0.24f, 0.55f);
    private static readonly Vector3 HeldEuler = new Vector3(-15f, 30f, 0f);

    [MenuItem("Tools/Wire and Warfare/Set Up Grenade Models", priority = 32)]
    public static void RunFromMenu()
    {
        Debug.Log(SetUp());
    }

    public static void RunFromCommandLine()
    {
        Debug.Log(SetUp());
    }

    private static string SetUp()
    {
        var log = new StringBuilder("[GrenadeModels]\n");
        GrenadeVisuals visuals = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>(AssetPath);

        if (visuals == null)
        {
            return "[GrenadeModels] " + AssetPath + " not found";
        }

        visuals.fragGrenade = Fill(visuals.fragGrenade, FragPrefab, "Frag", log);
        visuals.stickGrenade = Fill(visuals.stickGrenade, StickPrefab, "Stick", log);
        visuals.smokeGrenade = Fill(visuals.smokeGrenade, SmokePrefab, "Smoke", log);

        // It once pointed at one of the parts in the prefab: a few specks and no
        // explosion.
        if (visuals.explosionFx != null && visuals.explosionFx.transform.parent != null)
        {
            log.Append("Explosion: ").Append(visuals.explosionFx.name);
            visuals.explosionFx = visuals.explosionFx.transform.root.gameObject;
            log.Append(" is only a part, set to ").Append(visuals.explosionFx.name).Append('\n');
        }

        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        string folder = Path.GetFullPath("Builds/weapon-shots");
        Directory.CreateDirectory(folder);
        Shot(visuals.fragGrenade, "Frag", folder);
        Shot(visuals.stickGrenade, "Stick", folder);
        Shot(visuals.smokeGrenade, "Smoke", folder);
        return log.ToString();
    }

    private static GameObject Fill(GameObject current, string path, string label, StringBuilder log)
    {
        GameObject model = current;

        if (model == null)
        {
            model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            log.Append(label).Append(": ").Append(model != null ? "set to " + model.name : "MISSING " + path);
        }
        else
        {
            log.Append(label).Append(": ").Append(model.name).Append(" kept");
        }

        if (model != null)
        {
            Bounds bounds = MeshBounds(model);
            log.Append(", size ").Append(bounds.size.ToString("F3")).Append(" m");
        }

        log.Append('\n');
        return model;
    }

    private static Bounds MeshBounds(GameObject prefab)
    {
        GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        var bounds = new Bounds();
        bool any = false;

        foreach (Renderer renderer in instance.GetComponentsInChildren<Renderer>())
        {
            if (any) bounds.Encapsulate(renderer.bounds);
            else { bounds = renderer.bounds; any = true; }
        }

        Object.DestroyImmediate(instance);
        return bounds;
    }

    private static void Shot(GameObject model, string label, string folder)
    {
        if (model == null)
        {
            return;
        }

        GameObject held = (GameObject)PrefabUtility.InstantiatePrefab(model);
        held.transform.SetPositionAndRotation(HeldPosition, Quaternion.Euler(HeldEuler));
        WeaponModelSetup.Shoot(folder, "fp-Grenade-" + label, 80f);
        Object.DestroyImmediate(held);
    }
}
