using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// What the elites carry and wear that no pack has (EliteRules): the Tank Hunter's
// Tankgewehr, the Flame Trooper's lance and the ring-shaped Wex tank on his back, the
// Infiltrator's sawn-off shotgun (shapes in Models.cs); the box their kits lie in is in EliteBox.cs,
// what they wear is in EliteWear.cs. Batch EliteLooksFromCommandLine only takes a picture:
// elites.png; SetUpEliteGunsFromCommandLine and SetUpEliteWearFromCommandLine make them
// anew, over the old ones.
public static partial class SoldierAnimationSetup
{
    public const string TankGewehrPath = EquipmentFolder + "/TankGewehr.prefab";
    public const string FlamethrowerPath = EquipmentFolder + "/Flamethrower.prefab";
    public const string SawnOffPath = EquipmentFolder + "/SawnOff.prefab";
    private static readonly string[] EliteThings = { "TankGewehr", "Flamethrower", "SawnOff", "WexTank", "EliteCrate", "EliteStand", "TankRound" };

    private static GameObject EliteThing(string name)
    {
        string path = EquipmentFolder + "/" + name + ".prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        return made != null ? made : EliteParts(name).Save(name, path);
    }

    // All of them once more, over the old ones: what refers to them stays as it is.
    private static void EliteThingsAnew(params string[] names)
    {
        foreach (string name in names)
        {
            Facets shape = EliteParts(name);
            string path = EquipmentFolder + "/" + name + ".prefab";
            // What he wears and shoots with has a plain copy for afar.
            if (name is "WexTank" or "TankGewehr" or "Flamethrower" or "EliteCrate") SaveForAfar(name, path, shape, Matrix4x4.identity); else shape.Save(name, path);
        }
    }

    public static void EliteGuns()
    {
        foreach (string gun in new[] { "TankGewehr", "Flamethrower", "SawnOff" }) EliteThing(gun);
    }

    private static Facets EliteParts(string name)
    {
        var parts = new Facets { fine = name is "TankGewehr" or "SawnOff" or "TankRound", kit = name == "Flamethrower" }; // the paint of the rest (PackGuns.cs)

        switch (name)
        {
            case "TankGewehr": TankGewehrParts(parts); break;
            case "Flamethrower": LanceParts(parts); break;
            case "SawnOff": SawnOffParts(parts); break;
            case "WexTank": WexParts(parts); break;
            case "EliteCrate": CrateParts(parts); break;
            case "EliteStand": StandParts(parts); break;
            case "TankRound": TankRoundParts(parts); break;
        }

        return parts.kit ? parts.Onto(new Vector3(0.04f, 0.09f, 0f)) : parts;
    }

    private static void FlameSounds(WeaponSounds.Gun sound)
    {
        AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/MaGuns/" + name + ".wav");
        sound.fire = new[] { Clip("FlameThrower_Start"), Clip("FlameThrower_Loop"), Clip("FlameThrower_End") };
        sound.fireFar = new AudioClip[0];
        sound.brass = null;
        sound.volume = 0.7f;
        sound.pitch = 1f;
    }

    // The raider's club in the hand and what the elites wear; everything else stays as it
    // is. Renders elite-men.png.
    public static void SetUpEliteWearFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Elites]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        WeaponVisuals before = Object.Instantiate(visuals);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, avatar, log);
        visuals.worldItems = visuals.worldItems.Where(i => i.id != "Raider Club").ToArray();
        FitItems(visuals, soldier, false, log);
        FitFirstPersonArms(visuals, soldier, log);
        visuals.itemHandPosition = before.itemHandPosition;
        visuals.itemHandEuler = before.itemHandEuler;
        visuals.armsPosition = before.armsPosition;
        visuals.worldItems = visuals.worldItems.Select(i => i.id == "Raider Club" ? i : before.worldItems.First(b => b.id == i.id)).ToArray();
        EditorUtility.SetDirty(visuals);
        Object.DestroyImmediate(soldier.root);

        EliteThingsAnew("WexTank");
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);

        foreach ((int s, Team team, string body, string tag) in new[] { (0, Team.AlliedPowers, AlliedSoldier, "Eng"), (1, Team.CentralPowers, CentralSoldier, "Ger") })
        {
            SoldierKit.Side made = Side(team, body, tag, avatar);
            kit.sides[s].elites = made.elites;
            kit.sides[s].net = made.net;
            kit.sides[s].cap = made.cap;
            kit.sides[s].underCap = made.underCap;
        }

        kit.sides[0].gasMask = MaskOf(Team.AlliedPowers);
        kit.sides[1].gasMask = MaskOf(Team.CentralPowers);
        TuckMask(kit, log);
        EditorUtility.SetDirty(kit);

        // The cloak that took on the colours behind him is off again (the user's wish): each side's own
        // cloth. SetUpOctopus(kit, avatar, controller, log) puts it back.
        kit.octopus = null;
        EditorUtility.SetDirty(kit);

        // Pieces nobody wears any more. The guns of four of them are in the same folder.
        var worn = new HashSet<string>(kit.sides.SelectMany(s => s.elites).Where(i => i.prefab != null).Select(i => Path.GetFileNameWithoutExtension(AssetDatabase.GetAssetPath(i.prefab))));
        foreach (string path in AssetDatabase.FindAssets("", new[] { EliteFolder }).Select(AssetDatabase.GUIDToAssetPath).Distinct().ToArray())
            if (!worn.Contains(Path.GetFileNameWithoutExtension(path)) && !Hybrids.Any(gun => Path.GetFileName(path).StartsWith(gun.Name))) AssetDatabase.DeleteAsset(path);

        AssetDatabase.SaveAssets();

        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        // The light in their faces: before, close with empty hands (one side, then the other),
        // and from behind.
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);

        for (int row = 0; row < 4; row++)
        for (int i = 0; i < 6; i++)
        {
            var who = (PlayerClass)System.Enum.GetValues(typeof(PlayerClass)).GetValue(i);
            EliteKind kind = EliteRules.For(who);
            EliteKit theirs = EliteRules.Get(kind);
            bool theAllied = i % 2 == (row == 2 ? 1 : 0), close = row == 1 || row == 2;
            Team team = theAllied ? Team.AlliedPowers : Team.CentralPowers;
            Soldier man = Soldier.Spawn(theAllied ? AlliedSoldier : CentralSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(who, 7, true), man.driver);
            SoldierKit.FitMask(man.root, helmet, team, man.root, () => theirs.GasProof);
            SoldierKit.DressElite(man.root, man.animator, helmet, team, kind, man.driver);
            WornMask face = man.root.GetComponent<WornMask>();
            face.mask.SetActive(theirs.GasProof);
            face.Settle();
            WeaponId gun = EliteRules.Gun(theirs, team) ?? PlayerClasses.Options(who, team)[0];
            if (!close) man.driver.SetPrimary(visuals.GetWorld(gun, team));
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 at = new Vector3(i * 40f, 0f, row * 40f);
            float ahead = row < 3 ? 1f : -1f, near = close ? 0.52f : 1f;
            HeldStance stance = close || WeaponProfiles.IsPistol(gun) ? HeldStance.Pistol : HeldStance.Rifle;
            System.Action pose = () =>
            {
                man.Pose(Vector2.zero, false, 0f, near < 1f ? 0f : -4f, null, 0f, stance, 1);
                man.root.transform.position = at;
            };
            System.Func<(Vector3 position, Vector3 target)> view = () => (at + new Vector3(0.9f * ahead * near, 1.6f, 2.6f * ahead * near), at + Vector3.up * (near < 1f ? 1.38f : 1f));
            shots.Add((pose, view));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "elite-men", 6, shots.ToArray());
        Sheet("Builds/soldier-shots", "elite-men", 6, shots.ToArray());
        LensPictures(controller, avatar, log);
        Debug.Log(log.ToString());
        Finished();
    }

    public static void EliteLooksFromCommandLine()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        for (int i = 0; i < EliteThings.Length; i++)
        {
            GameObject model = EliteParts(EliteThings[i]).Show(EliteThings[i]);
            Bounds size = model.GetComponent<MeshFilter>().sharedMesh.bounds;
            model.transform.position = new Vector3(i * 40f, 0f, 0f);
            Vector3 middle = model.transform.position + size.center;
            Vector3 from = i < 3 ? new Vector3(0.95f, 0.3f, 0.35f) : i == 3 ? new Vector3(0.5f, 0.25f, -1f) : new Vector3(0.45f, 0.7f, 1f);
            float far = size.extents.magnitude * (i < 3 ? 2.1f : 2.5f);
            shots.Add((() => { }, () => (middle + from.normalized * far, middle)));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "elites", 3, shots.ToArray());
        Sheet("Builds/soldier-shots", "elites", 3, shots.ToArray());
        Finished();
    }
}
