using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Putting on the gas mask, moment by moment. Batch: SoldierAnimationSetup.
// MasksFromCommandLine renders Builds/soldier-shots/mask-fp.png (his own view,
// without the blink; a row per side, the last frames are on the way back to the
// gun) and mask.png (what others see: on, then off).
public static partial class SoldierAnimationSetup
{
    public static void MasksFromCommandLine()
    {
        var log = new StringBuilder("[Mask]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.42f, 0.36f) };
        Directory.CreateDirectory("Builds/soldier-shots");

        CutMaskStraps(log);

        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        Transform helmet = soldier.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
        SoldierKit.FitMask(soldier.root, helmet, Team.AlliedPowers, soldier.root.transform, () => false);
        float[] moments = { 0.1f, 0.26f, 0.36f, 0.45f, 0.52f, 0.7f, 0.95f };
        Sheet("Builds/soldier-shots", "mask", moments.Length, new[] { HeldAction.Mask, HeldAction.Unmask }.SelectMany(task => moments.Select(t =>
            ((System.Action)(() =>
            {
                Carry(visuals, soldier, new Loadout { primary = visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers) });
                soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Rifle, 1, task, t);
            }), (System.Func<(Vector3, Vector3)>)(() => (new Vector3(-0.75f, 1.65f, 1.6f), new Vector3(0f, 1.3f, 0.1f)))))).ToArray());
        Object.DestroyImmediate(soldier.root);

        MaskOwnView(visuals);
        Debug.Log(log.ToString());
    }

    // The mask he sees in his hands ends at his ears: what goes round the back
    // of the head comes through the camera as it goes on.
    private static void CutMaskStraps(StringBuilder log)
    {
        const float behind = -0.004f;
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>("Assets/Resources/SoldierKit.asset");

        foreach (SoldierKit.Side side in kit.sides)
        {
            if (side.gasMask == null) continue;

            side.gasMaskInHands = null;
            Transform mask = SoldierKit.MaskInHands(side.team, null);
            mask.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            MeshFilter filter = mask.GetComponentInChildren<LODGroup>().GetLODs()[0].renderers[0].GetComponent<MeshFilter>();
            string path = "Assets/Data/FirstPerson/GasMaskInHands_" + side.team + ".asset";
            Mesh made = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            Mesh cut = Object.Instantiate(filter.sharedMesh);
            cut.name = "GasMaskInHands_" + side.team;
            Vector3[] at = cut.vertices.Select(v => mask.InverseTransformPoint(filter.transform.TransformPoint(v))).ToArray();
            int before = cut.triangles.Length / 3;

            for (int part = 0; part < cut.subMeshCount; part++)
            {
                int[] all = cut.GetTriangles(part);
                cut.SetTriangles(Enumerable.Range(0, all.Length / 3).Where(t => Mathf.Min(at[all[t * 3]].z, Mathf.Min(at[all[t * 3 + 1]].z, at[all[t * 3 + 2]].z)) > behind)
                    .SelectMany(t => new[] { all[t * 3], all[t * 3 + 1], all[t * 3 + 2] }).ToArray(), part);
            }

            if (made == null)
            {
                AssetDatabase.CreateAsset(cut, path);
                made = cut;
            }
            else
            {
                EditorUtility.CopySerialized(cut, made);
                Object.DestroyImmediate(cut);
            }

            side.gasMaskInHands = made;
            log.AppendLine(side.team + " mask in hands: " + made.triangles.Length / 3 + " of " + before + " triangles");
            Object.DestroyImmediate(mask.gameObject);
        }

        EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssets();
    }

    private static void MaskOwnView(WeaponVisuals visuals)
    {
        var eye = new GameObject("Eye");
        eye.transform.position = new Vector3(0f, 1.6f, 0f);
        Camera cam = eye.AddComponent<Camera>();
        cam.nearClipPlane = 0.1f;
        cam.fieldOfView = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
        float[] seconds = { 0.12f, 0.25f, 0.4f, 0.52f, 0.62f, 0.7f, 0.78f, 0.95f, 1.1f };
        const int width = 400, height = 250;
        var sheet = new Texture2D(width * seconds.Length, height * 2, TextureFormat.RGB24, false);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;

        for (int side = 0; side < 2; side++)
        {
            Team team = side == 0 ? Team.AlliedPowers : Team.CentralPowers;
            GameObject armsRoot = Object.Instantiate(side == 0 ? visuals.alliedArms : visuals.centralArms, eye.transform);
            armsRoot.transform.SetLocalPositionAndRotation(visuals.armsPosition, Quaternion.identity);
            FirstPersonView.Arms arms = FirstPersonView.Arms.Wrap(armsRoot);
            foreach (SkinnedMeshRenderer skin in armsRoot.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Transform mask = SoldierKit.MaskInHands(team, eye.transform);

            for (int i = 0; i < seconds.Length; i++)
            {
                MaskMoment moment = GasRules.MaskAt(seconds[i], true);
                SettleArms(arms, moment.Hands > 0.5f ? HeldStance.Kit : HeldStance.Rifle, true);
                // Where the gun has them, down out of the way.
                Vector3 low = eye.transform.TransformPoint(new Vector3(0.15f, -0.6f, 0.3f));
                SoldierAnimationDriver.SolveTwoBone(arms.rightUpper, arms.rightLower, arms.rightHand, low, arms.rightHand.rotation, 1f);
                SoldierAnimationDriver.SolveTwoBone(arms.leftUpper, arms.leftLower, arms.leftHand, low + Vector3.left * 0.25f, arms.leftHand.rotation, 1f);
                mask.gameObject.SetActive(moment.InHands);
                FirstPersonView.PoseMask(arms, mask, moment, eye.transform);
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, width, height), i * width, (1 - side) * height);
            }

            Object.DestroyImmediate(armsRoot);
            Object.DestroyImmediate(mask.gameObject);
        }

        sheet.Apply();
        File.WriteAllBytes("Builds/soldier-shots/mask-fp.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
    }
}
