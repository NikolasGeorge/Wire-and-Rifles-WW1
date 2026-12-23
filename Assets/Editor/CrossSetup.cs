using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Wire and Warfare > Set Up Crosses: builds the crosses that stand
// where men fell (FallenCrosses), Resources/Fallen/Cross_<team>_<1|2>: the
// WW1 pack's grave cross in rough wood (the pack's is stone, and its second
// "cross" is a carved headstone) with the side's helmet on the post, nothing
// solid. Batch: CrossSetup.RunFromCommandLine, which also renders
// Builds/cross-shots.
public static class CrossSetup
{
    private const string Pack = "Assets/Stylized World War 1 - Western front/Prefabs/";
    private const string Folder = "Assets/Resources/Fallen";
    private const string WoodPath = "Assets/Data/Map/Cross Wood.mat";
    private const float InTheGround = 0.08f;

    // How far the crown of the helmet stands over the top of the post.
    private const float CrownOverPost = 0.09f;

    [MenuItem("Tools/Wire and Warfare/Set Up Crosses", priority = 35)]
    public static void RunFromMenu() => SetUp();

    public static void RunFromCommandLine()
    {
        SetUp();
        Render();
    }

    // What the dead are buried in (FallenBodies).
    public static Material Mud()
    {
        Material mud = AssetDatabase.LoadAssetAtPath<Material>(Folder + "/Mud.mat");

        if (mud == null)
        {
            mud = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.205f, 0.165f, 0.13f) };
            mud.SetFloat("_Smoothness", 0.3f);
            AssetDatabase.CreateAsset(mud, Folder + "/Mud.mat");
        }

        return mud;
    }

    private static void SetUp()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets/Resources", "Fallen");
        }

        Mud();
        Material wood = AssetDatabase.LoadAssetAtPath<Material>(WoodPath);

        if (wood == null)
        {
            wood = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.3f, 0.255f, 0.2f) };
            wood.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(wood, WoodPath);
        }

        foreach ((Team team, string helmet) in new[] { (Team.AlliedPowers, "Chr_Attach_Eng_Helmet_01"), (Team.CentralPowers, "Chr_Attach_Ger_Helmet_01") })
        {
            for (int look = 1; look <= 2; look++)
            {
                var root = new GameObject("Cross_" + team + "_" + look);
                GameObject cross = Add("Props/Prop_Grave_Cross_01", root.transform);

                foreach (Renderer part in cross.GetComponentsInChildren<Renderer>())
                {
                    part.sharedMaterials = part.sharedMaterials.Select(_ => wood).ToArray();
                }

                // The second is taller, on a thinner post.
                cross.transform.localScale = Vector3.Scale(cross.transform.localScale, look == 1 ? new Vector3(1.05f, 1.15f, 1f) : new Vector3(0.95f, 1.35f, 0.85f));
                Bounds bounds = Measure(cross);
                cross.transform.position += new Vector3(-bounds.center.x, -bounds.min.y - InTheGround, -bounds.center.z);
                bounds = Measure(cross);

                // Hung on the top of the post, a little to one side.
                GameObject hat = Add("Characters/" + helmet, root.transform);
                hat.transform.rotation = Quaternion.Euler(look == 1 ? -10f : 6f, 0f, look == 1 ? 9f : -13f) * hat.transform.rotation;
                Bounds hatBounds = Measure(hat);
                hat.transform.position += new Vector3(bounds.center.x - hatBounds.center.x,
                    bounds.max.y + CrownOverPost - hatBounds.max.y, bounds.center.z - hatBounds.center.z);

                PrefabUtility.SaveAsPrefabAsset(root, Folder + "/" + root.name + ".prefab");
                Debug.Log("[Crosses] " + root.name + ": cross " + bounds.size.ToString("0.00") + ", helmet " + hatBounds.size.ToString("0.00"));
                Object.DestroyImmediate(root);
            }
        }

        AssetDatabase.SaveAssets();
    }

    private static GameObject Add(string path, Transform parent)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + path + ".prefab");
        GameObject piece = Object.Instantiate(prefab, parent);
        piece.name = prefab.name;

        foreach (Component part in piece.GetComponentsInChildren<Component>(true).Where(c => c is Collider || c is Joint || c is Rigidbody || c is MonoBehaviour).ToArray())
        {
            Object.DestroyImmediate(part);
        }

        return piece;
    }

    private static Bounds Measure(GameObject piece)
    {
        Renderer[] parts = piece.GetComponentsInChildren<Renderer>();
        Bounds bounds = parts[0].bounds;

        foreach (Renderer part in parts)
        {
            bounds.Encapsulate(part.bounds);
        }

        return bounds;
    }

    // The four crosses beside a two-metre post and a soldier for size.
    private static void Render()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
        ground.transform.localScale = new Vector3(12f, 0.1f, 12f);
        ground.transform.position = Vector3.down * 0.05f;
        float x = -1.8f;

        foreach (string name in new[] { "AlliedPowers_1", "AlliedPowers_2", "CentralPowers_1", "CentralPowers_2" })
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/Cross_" + name + ".prefab");
            Object.Instantiate(prefab, new Vector3(x, 0f, 0f), Quaternion.Euler(3f, 200f, -4f));
            x += 0.95f;
        }

        GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(Pack + "Characters/Cha_Soldier_Eng_01.prefab"));
        Bounds size = Measure(man);
        man.transform.SetPositionAndRotation(new Vector3(2.4f, -size.min.y, 0.4f), Quaternion.Euler(0f, 215f, 0f));

        var holder = new GameObject("Camera");
        Camera camera = holder.AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 1.3f, -2.9f);
        camera.transform.LookAt(new Vector3(0.2f, 0.75f, 0f));
        camera.fieldOfView = 55f;
        var target = new RenderTexture(1280, 720, 24);
        camera.targetTexture = target;
        camera.Render();
        camera.Render();
        RenderTexture.active = target;
        var picture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        picture.Apply();
        Directory.CreateDirectory("Builds/cross-shots");
        File.WriteAllBytes("Builds/cross-shots/crosses.png", picture.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
    }
}
