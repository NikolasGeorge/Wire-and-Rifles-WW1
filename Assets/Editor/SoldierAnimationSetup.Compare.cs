using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// How detailed the packs' own things are beside the ones made in code: triangles in the
// log, close up in Builds/soldier-shots/pack-detail.png. Batch PackDetailFromCommandLine.
public static partial class SoldierAnimationSetup
{
    public static void PackDetailFromCommandLine()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        string[] things =
        {
            Ww1 + "Weapons/Wep_Rifle_Gewehr_98_01.prefab", Ww1 + "Weapons/Wep_MG_MG_08_01.prefab", Ww1 + "Weapons/Wep_Pistol_M1911_01.prefab",
            Ww1 + "Weapons/Wep_Melee_Baton_02.prefab", Ww1 + "Weapons/Wep_Smg_MP_18_01.prefab", Ww1 + "Props/Prop_Crate_01_01.prefab",
            Ww1 + "Props/Prop_Crate_03_01.prefab", "Assets/Low Poly ShotGun Weapon Pack 1/Prefabs/Weapons/ShotGun_E.prefab"
        };
        var log = new StringBuilder("[Detail]\n");
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        for (int i = 0; i < things.Length + EliteThings.Length + Gadgets.Length; i++)
        {
            GameObject source = i < things.Length ? AssetDatabase.LoadAssetAtPath<GameObject>(things[i])
                : i < things.Length + EliteThings.Length ? EliteThing(EliteThings[i - things.Length])
                : Gadget(new[] { "Whistle", "Morphine", "FlarePistol", "FlareGrenade" }[i - things.Length - EliteThings.Length]);
            GameObject model = Object.Instantiate(source);
            model.transform.SetPositionAndRotation(new Vector3(i * 40f, 0f, 0f), Quaternion.identity);
            MeshFilter[] all = model.GetComponentsInChildren<MeshFilter>(), near = all.Where(m => m.name.Contains("LOD0")).ToArray();
            if (near.Length == 0) near = all;
            log.AppendFormat("  {0}: {1} triangles, {2} parts, {3}\n", source.name, near.Sum(m => m.sharedMesh.triangles.Length / 3), near.Length,
                string.Join(", ", near.SelectMany(m => m.GetComponent<Renderer>().sharedMaterials).Where(m => m != null).Select(m => m.name + " " + ColorUtility.ToHtmlStringRGB(m.color) + " s" + (m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness") : -1f).ToString("0.00") + " m" + (m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : -1f).ToString("0.0")).Distinct().Take(6)));
            if (i >= things.Length) continue;
            Bounds size = near.Select(m => m.GetComponent<Renderer>().bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            bool along = size.size.x > size.size.z;
            Vector3 from = (along ? new Vector3(0.35f, 0.35f, 0.95f) : new Vector3(0.95f, 0.35f, 0.35f)).normalized;
            Vector3 middle = size.center - (along ? Vector3.right * size.extents.x : Vector3.forward * size.extents.z) * (i < 2 || i == 4 || i == 7 ? 0.35f : 0f);
            float far = size.extents.magnitude * (i < 2 || i == 4 || i == 7 ? 1.3f : 2.6f);
            shots.Add((() => { }, () => (middle + from * far, middle)));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "pack-detail", 4, shots.ToArray());
        Sheet("Builds/soldier-shots", "pack-detail", 4, shots.ToArray());
        Debug.Log(log.ToString());
        Finished();
    }
}
