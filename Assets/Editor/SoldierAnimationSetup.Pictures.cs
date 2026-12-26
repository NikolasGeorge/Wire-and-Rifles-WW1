using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Pictures of every gun and item for the deploy screen (ClassSelectHud.Panel), taken of
// the real models with nothing behind them: Assets/Resources/KitPictures/<id>.png. Run it
// again after a new gun or a changed model. Batch PicturesFromCommandLine also puts them
// all in Builds/soldier-shots/kit-pictures.png and the class signs in class-icons.png.
public static partial class SoldierAnimationSetup
{
    private const string PictureFolder = "Assets/Resources/KitPictures";

    [MenuItem("Tools/Wire and Warfare/Set Up Kit Pictures", priority = 36)]
    public static void PicturesFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        string scene = EditorSceneManager.GetActiveScene().path;
        Debug.Log(TakePictures());
        if (!string.IsNullOrEmpty(scene)) EditorSceneManager.OpenScene(scene);
    }

    public static void PicturesFromCommandLine()
    {
        Debug.Log(TakePictures());
        PictureSheets();
        Finished();
    }

    // The camera looks along -x, so +z is to the right.
    private static readonly Quaternion FromTheEye = Quaternion.LookRotation(Vector3.left, Vector3.up);

    private static string TakePictures()
    {
        var log = new StringBuilder("[Pictures]\n");
        EnsureFolder(PictureFolder);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.62f, 0.62f);
        RenderSettings.fog = false;
        Light sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.9f;
        sun.transform.forward = new Vector3(-0.75f, -0.8f, 0.35f);
        Camera cam = new GameObject("Lens").AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.nearClipPlane = 0.01f;
        var taken = new List<string>();

        void Take(string id, GameObject prefab, Quaternion turn, WeaponVisuals.WeaponModel dress, int width)
        {
            GameObject shown = Object.Instantiate(prefab, Vector3.zero, turn);
            if (dress != null) WeaponVisuals.Dress(shown, dress);
            Picture(id, cam, Measure(prefab, dress).Select(p => turn * p), width, 160);
            Object.DestroyImmediate(shown);
            taken.Add(id);
        }

        foreach (WeaponId weapon in System.Enum.GetValues(typeof(WeaponId)))
        {
            Team team = WeaponProfiles.SideOf(weapon) == Team.CentralPowers ? Team.CentralPowers : Team.AlliedPowers;
            WeaponVisuals.WeaponModel dress = visuals.Get(weapon);
            GameObject model = dress != null ? dress.model : visuals.GetWorld(weapon, team)?.model;
            if (model == null) { log.Append("  no model for ").Append(weapon).Append('\n'); continue; }
            Shape shape = MeasureGun(Measure(model, dress), dress != null, log, weapon + " (" + model.name + ")");
            Take("Weapon." + weapon, model, shape.toHolder, dress, 512);
        }

        foreach (WeaponVisuals.WorldItem item in visuals.worldItems)
        {
            if (item == null || item.model == null) continue;
            Quaternion turn = FromTheEye * Quaternion.Euler(item.fpEuler); // as he holds it himself

            if (item.id == "FlareGun")
            {
                turn = Quaternion.identity;
            }
            else if (item.stance == HeldStance.Kit)
            {
                turn = Quaternion.Euler(0f, 0f, 22f) * Quaternion.Euler(0f, 125f, 0f);
            }
            else if (item.OneHanded)
            {
                turn = Quaternion.Euler(-18f, 0f, 0f); // ours: the blade along +z
            }
            else if (item.stance == HeldStance.Tool)
            {
                // Lying, its head to the right and a little up.
                ItemShape shape = MeasureItem(Measure(item.model, null));
                turn = Quaternion.Euler(-18f, 0f, 0f) * Quaternion.Inverse(Quaternion.LookRotation(shape.axis, shape.side));
            }

            if (item.id == "Mortar")
            {
                // As it stands on the ground, loaded.
                GameObject whole = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(EquipmentFolder + "/Mortar.prefab"), Vector3.zero, Quaternion.Euler(0f, 0f, -20f) * Quaternion.Euler(0f, 148f, 0f));
                Picture(item.id, cam, whole.GetComponentsInChildren<MeshFilter>().SelectMany(f => f.sharedMesh.vertices.Select(f.transform.TransformPoint)).ToList(), 256, 160);
                Object.DestroyImmediate(whole);
                taken.Add(item.id);
                continue;
            }

            Take(item.id, item.model, turn, null, 256);
        }

        foreach ((Team team, string tag) in new[] { (Team.AlliedPowers, "Eng"), (Team.CentralPowers, "Ger") })
        {
            GameObject helmet = AssetDatabase.LoadAssetAtPath<GameObject>(Ww1 + "Characters/Chr_Attach_" + tag + "_Helmet_01.prefab");
            Take("Helmet." + (team == Team.AlliedPowers ? "Allied" : "Central"), helmet, Quaternion.Euler(0f, -28f, 0f), null, 256);
        }

        foreach (string old in Directory.GetFiles(PictureFolder, "*.png").Where(f => !taken.Contains(Path.GetFileNameWithoutExtension(f)))) AssetDatabase.DeleteAsset(old.Replace('\\', '/'));
        AssetDatabase.Refresh();

        foreach (string id in taken)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(PictureFolder + "/" + id + ".png");
            if (importer.alphaIsTransparency && importer.npotScale == TextureImporterNPOTScale.None) continue;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        return log.Append("  ").Append(taken.Count).Append(" pictures: ").Append(string.Join(", ", taken)).ToString();
    }

    // Taken before black and before white: what differs is what one sees through.
    private static void Picture(string id, Camera cam, IEnumerable<Vector3> points, int width, int height)
    {
        const int fine = 3;
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        foreach (Vector3 p in points) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        Vector3 middle = (min + max) * 0.5f, size = max - min;
        cam.orthographicSize = Mathf.Max(size.y, size.z * height / width) * 0.5f * 1.04f;
        cam.farClipPlane = size.x + 2f;
        cam.transform.SetPositionAndRotation(middle + Vector3.right * (size.x * 0.5f + 1f), FromTheEye);
        var rt = new RenderTexture(width * fine, height * fine, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        cam.targetTexture = rt;
        var read = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);

        Color[] Before(Color behind)
        {
            cam.backgroundColor = behind;
            cam.Render();
            cam.Render(); // the very first comes out in one colour
            RenderTexture.active = rt;
            read.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = null;
            return read.GetPixels();
        }

        Color[] black = Before(Color.black), white = Before(Color.white);
        var pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            Color sum = Color.clear;

            for (int j = 0; j < fine; j++)
            for (int i = 0; i < fine; i++)
            {
                int at = (y * fine + j) * rt.width + x * fine + i;
                float through = Mathf.Clamp01(white[at].g - black[at].g);
                Color seen = black[at];
                sum += new Color(seen.r, seen.g, seen.b, 1f - through);
            }

            sum /= fine * fine;
            pixels[y * width + x] = sum.a > 0.004f ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a) : Color.clear;
        }

        var picture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        picture.SetPixels(pixels);
        File.WriteAllBytes(PictureFolder + "/" + id + ".png", picture.EncodeToPNG());
        cam.targetTexture = null;
        Object.DestroyImmediate(picture);
        Object.DestroyImmediate(read);
        Object.DestroyImmediate(rt);
    }

    private static void PictureSheets()
    {
        Texture2D[] all = Directory.GetFiles(PictureFolder, "*.png").OrderBy(f => f).Select(f => AssetDatabase.LoadAssetAtPath<Texture2D>(f.Replace('\\', '/'))).ToArray();
        DrawSheet("kit-pictures", 4, 264, 88, all.Length, new Color(0.8f, 0.74f, 0.6f), (i, cell) =>
        {
            float wide = Mathf.Min(cell.width, cell.height * all[i].width / all[i].height), high = wide * all[i].height / all[i].width;
            Graphics.DrawTexture(new Rect(cell.center.x - wide * 0.5f, cell.center.y - high * 0.5f, wide, high), all[i]);
        });
        DrawSheet("class-icons", 6, 160, 160, 12, new Color(0.16f, 0.15f, 0.12f), (i, cell) =>
        {
            float size = i < 6 ? 128f : 52f;
            Graphics.DrawTexture(new Rect(cell.center.x - size * 0.5f, cell.center.y - size * 0.5f, size, size), ClassIcons.Get((PlayerClass)(i % 6)), new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(0.93f, 0.88f, 0.76f) * 0.5f);
        });
    }

    private static void DrawSheet(string name, int columns, int wide, int high, int count, Color behind, System.Action<int, Rect> draw)
    {
        int rows = Mathf.CeilToInt(count / (float)columns);
        var rt = new RenderTexture(columns * wide, rows * high, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        RenderTexture.active = rt;
        GL.Clear(true, true, behind.linear);
        GL.PushMatrix();
        GL.LoadPixelMatrix(0f, rt.width, rt.height, 0f);
        for (int i = 0; i < count; i++) draw(i, new Rect(i % columns * wide + 6, i / columns * high + 6, wide - 12, high - 12));
        GL.PopMatrix();
        var sheet = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        sheet.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
        RenderTexture.active = null;
        Directory.CreateDirectory("Builds/soldier-shots");
        File.WriteAllBytes("Builds/soldier-shots/" + name + ".png", sheet.EncodeToPNG());
    }
}
