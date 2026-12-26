using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Small things no pack has: the Officer's whistle, the Medic's morphine, a flare
// pistol and a flare grenade of their own (they were a Mauser C96 and a Mills bomb).
// Their shapes are in SoldierAnimationSetup.Models.cs. Batch GadgetsFromCommandLine
// makes them anew (over the old ones), fits only these to the hands and renders Builds/soldier-shots/gadgets.png and gadgets-fp.png.
// The Scout's trench periscope too: periscope.png.
public static partial class SoldierAnimationSetup
{
    private static readonly string[] Gadgets = { "Whistle", "Morphine", "FlareGun", "Grenade.Flare", WeaponVisuals.Periscope };

    private static GameObject Gadget(string name, bool anew = false)
    {
        string path = EquipmentFolder + "/" + name + ".prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null && !anew) return made;

        if (name == WeaponVisuals.Periscope)
        {
            var box = new Facets { fine = true };
            PeriscopeParts(box);
            return SaveForAfar(name, path, box.Stood(Quaternion.Euler(-90f, 0f, 0f), new Vector3(-0.02f, 0.04f, 0f)), Matrix4x4.identity);
        }

        var parts = new Facets();

        switch (name)
        {
            case "Whistle": case "Morphine": case "FlarePistol": return Equipment(name, anew);
            case "FlareGrenade": parts.kit = true; FlareGrenadeParts(parts, 0); parts = parts.Onto(new Vector3(0.03f, 0.07f, 0f)); break;
        }

        return parts.Save(name, path);
    }

    // The whistle and the syringe: between thumb and fingers, pointing past the thumb.
    private static string FitSmall(WeaponVisuals.WorldItem item, Vector3 min, Vector3 max, float scale, Hand hand, out Vector3 position, out Quaternion rotation)
    {
        // The whistle by its far end, so that the mouthpiece comes to his lips.
        rotation = Quaternion.LookRotation(item.id == "Whistle" ? -hand.thumbSide : hand.thumbSide, -hand.fingers);
        position = hand.palm + hand.normal * 0.022f + hand.thumbSide * 0.062f - rotation * ((min + max) * 0.5f * scale);
        item.eyePoint = new Vector3(0f, (min.y + max.y) * 0.5f, min.z);
        return "between his fingers";
    }

    // The periscope: its handle through his fist, the left hand flat along its other side.
    private static string FitPeriscope(WeaponVisuals.WorldItem item, Hand hand, Vector3 leftPalm, Quaternion leftRotation, out Vector3 position, out Quaternion rotation)
    {
        Vector3 fingers = new Vector3(0f, 0.75f, 0.66f), thumb = new Vector3(0f, 0.66f, -0.75f);
        Quaternion flat = Quaternion.LookRotation(thumb, fingers);
        rotation = Quaternion.LookRotation(hand.fingers, hand.thumbSide);
        position = hand.grip - rotation * new Vector3(0f, PeriscopeHandle, 0f);
        item.toEyes = true;
        item.eyePoint = new Vector3(0f, 0f, -PeriscopeEye);
        item.leftHandPosition = new Vector3(-0.052f, 0.02f, 0f) - flat * leftPalm;
        item.leftHandEuler = (flat * leftRotation).eulerAngles;
        return "by the handle";
    }

    public static void GadgetsFromCommandLine()
    {
        var log = new StringBuilder("[Gadgets]\n");
        foreach (string made in new[] { "Whistle", "Morphine", "FlarePistol", "FlareGrenade", WeaponVisuals.Periscope }) Gadget(made, true);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        GrenadeVisuals grenades = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>(GrenadesPath);
        grenades.flareGrenade = Gadget("FlareGrenade");
        grenades.flareCandle = Equipment("FlareCandle");
        EditorUtility.SetDirty(grenades);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        WeaponVisuals before = Object.Instantiate(visuals);
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, player.GetComponent<PlayerNetworkSetup>().soldierAvatar, log);
        visuals.worldItems = visuals.worldItems.Where(i => !Gadgets.Contains(i.id)).ToArray();
        FitItems(visuals, soldier, false, log);
        FitFirstPersonArms(visuals, soldier, log);

        // Everything else as it was.
        visuals.itemHandPosition = before.itemHandPosition;
        visuals.itemHandEuler = before.itemHandEuler;
        visuals.armsPosition = before.armsPosition;
        visuals.worldItems = visuals.worldItems.Select(i => Gadgets.Contains(i.id) ? i : before.worldItems.First(b => b.id == i.id)).ToArray();
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        GadgetPictures(visuals, soldier, log);
        PeriscopePictures(visuals, soldier, log);
        Object.DestroyImmediate(soldier.root);
        GadgetsOwnView(visuals, log);
        FlareLooks();
        Debug.Log(log.ToString());
        Finished();
    }

    private static readonly (string id, int slot, HeldAction task, float t)[] GadgetMoments =
    {
        ("Whistle", 4, HeldAction.None, 0f), ("Whistle", 4, HeldAction.Whistle, 0.5f), ("Morphine", 6, HeldAction.None, 0f),
        ("Morphine", 6, HeldAction.Inject, 0.5f), ("Morphine", 6, HeldAction.InjectMate, 0.5f), ("FlareGun", 4, HeldAction.None, 0f), ("Grenade.Flare", 2, HeldAction.None, 0f),
        (WeaponVisuals.Periscope, 6, HeldAction.None, 0f)
    };

    // periscope.png: by itself from before and behind, carried, up at his eyes (from the side, from
    // before, crouched) and close by.
    private static void PeriscopePictures(WeaponVisuals visuals, Soldier soldier, StringBuilder log)
    {
        WeaponVisuals.WorldItem item = visuals.GetItem(WeaponVisuals.Periscope);
        GameObject Alone() => (GameObject)PrefabUtility.InstantiatePrefab(item.model);
        Vector3 aside = new Vector3(30f, 1f, 0f);
        GameObject alone = Alone();
        alone.transform.position = aside;
        Vector3 middle = aside + Vector3.up * 0.32f;
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>
        {
            (() => { }, () => (middle + new Vector3(0.75f, 0.35f, 1.4f), middle)), (() => { }, () => (middle + new Vector3(-0.7f, 0.2f, -1.45f), middle)),
            (() => { }, () => (aside + new Vector3(0.28f, 0.86f, 0.42f), aside + Vector3.up * 0.72f)), (() => { }, () => (aside + new Vector3(-0.22f, 0.12f, -0.45f), aside + Vector3.down * 0.02f))
        };

        foreach ((float crouch, bool up, Vector3 from, float at) in new[] { (0f, false, new Vector3(1.6f, 1.5f, 2.4f), 1.1f), (0f, true, new Vector3(2.7f, 1.7f, 1.3f), 1.45f), (0f, true, new Vector3(0.75f, 1.78f, 0.75f), 1.62f), (1f, true, new Vector3(2.7f, 1.4f, 1.6f), 1.15f) })
        {
            shots.Add((() =>
            {
                Carry(visuals, soldier, new Loadout { primary = visuals.GetWorld(WeaponId.ScopedBoltAction, Team.AlliedPowers) });
                for (int s = 2; s <= SoldierPoseRules.MaxSlot; s++) soldier.driver.SetItem(s, s == 5 ? item : null);
                soldier.Pose(Vector2.zero, up, crouch, 0f, null, 0f, item.stance, 5);
            }, () => (from, new Vector3(0f, at, 0.1f))));
        }

        Sheet("Builds/soldier-shots", "periscope", 4, shots.ToArray());
        Sheet("Builds/soldier-shots", "periscope", 4, shots.ToArray());
        Object.DestroyImmediate(alone);
    }

    private static void GadgetPictures(WeaponVisuals visuals, Soldier soldier, StringBuilder log)
    {
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach (bool close in new[] { false, true })
        foreach ((string id, int slot, HeldAction task, float t) in GadgetMoments)
        {
            WeaponVisuals.WorldItem item = visuals.GetItem(id);

            shots.Add((() =>
            {
                var loadout = new Loadout { primary = visuals.GetWorld(WeaponId.Pistol, Team.AlliedPowers) };
                Carry(visuals, soldier, loadout);
                for (int s = 2; s <= SoldierPoseRules.MaxSlot; s++) soldier.driver.SetItem(s, s == slot ? item : null);
                soldier.Pose(Vector2.zero, id == "FlareGun", 0f, 0f, null, 0f, item.stance, slot, task, t);
            }, () =>
            {
                Vector3 hand = soldier.Bone(HumanBodyBones.RightHand).position;
                return close ? (hand + new Vector3(0.35f, 0.18f, 0.5f), hand) : (new Vector3(1.5f, 1.6f, 1.9f), new Vector3(0f, 1.2f, 0.1f));
            }));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "gadgets", GadgetMoments.Length, shots.ToArray());
        Sheet("Builds/soldier-shots", "gadgets", GadgetMoments.Length, shots.ToArray());
    }

    // gadgets-fp.png: the same moments as he sees them himself.
    private static void GadgetsOwnView(WeaponVisuals visuals, StringBuilder log) => OwnView(visuals, GadgetMoments, "gadgets-fp", log);

    private static void OwnView(WeaponVisuals visuals, (string id, int slot, HeldAction task, float t)[] moments, string name, StringBuilder log)
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        var eye = new GameObject("Eye");
        eye.transform.position = new Vector3(0f, 1.6f, 0f);
        Camera cam = eye.AddComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.fieldOfView = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
        var motion = new GameObject("ViewMotion").transform;
        motion.SetParent(eye.transform, false);
        const int width = 480, height = 300, columns = 4;
        int rows = Mathf.CeilToInt(moments.Length / (float)columns);
        var sheet = new Texture2D(width * columns, height * rows, TextureFormat.RGB24, false);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;

        for (int i = 0; i < moments.Length; i++)
        {
            (string id, _, HeldAction task, float t) = moments[i];
            WeaponVisuals.WorldItem item = visuals.GetItem(id);
            motion.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            GameObject shown = Object.Instantiate(item.model, motion);
            shown.transform.SetLocalPositionAndRotation(item.fpPosition, Quaternion.Euler(item.fpEuler));
            shown.transform.localScale = Vector3.one * item.fpScale;
            GameObject armsRoot = Object.Instantiate(visuals.alliedArms, eye.transform);
            armsRoot.transform.SetLocalPositionAndRotation(visuals.armsPosition, Quaternion.identity);
            FirstPersonView.Arms arms = FirstPersonView.Arms.Wrap(armsRoot);
            foreach (SkinnedMeshRenderer skin in armsRoot.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var held = new FirstPersonView.Held { model = shown.transform, grips = item.grips, stance = item.stance, weapon = false };
            HeldPose pose = t < 0f ? HeldActionRules.Cook : HeldActionRules.Evaluate(task, t); // below 0: wound up
            FirstPersonView.PlaceMotionRoot(motion, held, pose, Vector3.zero, Vector3.zero);
            SettleArms(arms, held.stance, held.grips.leftHand || Mathf.Max(pose.wrap, pose.reach) > 0f);
            FirstPersonView.PoseArms(arms, held, pose, cam.transform, 0.085f, 0.03f);
            Vector3 at = cam.transform.InverseTransformPoint(shown.transform.position);
            log.AppendFormat("  {0} {1}: {2} from the eye\n", id, task, at.ToString("F2"));
            cam.Render();
            cam.Render();
            RenderTexture.active = rt;
            sheet.ReadPixels(new Rect(0, 0, width, height), i % columns * width, (rows - 1 - i / columns) * height);
            Object.DestroyImmediate(armsRoot);
            Object.DestroyImmediate(shown);
        }

        sheet.Apply();
        File.WriteAllBytes("Builds/soldier-shots/" + name + ".png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
    }

    // flares.png: the six flare pistols, and the six flare grenades under them.
    private static void FlareLooks()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        for (int row = 0; row < 2; row++)
        for (int look = 0; look < 6; look++)
        {
            var parts = new Facets();
            if (row == 0) FlarePistolParts(parts, look); else FlareGrenadeParts(parts, look);
            Vector3 at = new Vector3(look * 3f, row * 3f, 0f);
            GameObject model = parts.Show("Look");
            model.transform.position = at;
            Vector3 middle = row == 0 ? at + new Vector3(0f, -0.02f, 0.06f) : at + Vector3.down * (look == 4 ? 0.055f : 0f);
            float far = row == 0 ? 0.5f : look == 4 ? 0.42f : 0.31f;
            shots.Add((() => { }, () => (middle + new Vector3(0.95f, 0.3f, 0.42f).normalized * far, middle)));
        }

        Sheet("Builds/soldier-shots", "flares", 6, shots.ToArray());
        Sheet("Builds/soldier-shots", "flares", 6, shots.ToArray());
    }
}
