using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Every player there is, as he is in the game now: pictures only, changes nothing.
// line-up.png (whole, with his gun) and line-up-close.png: by class, the rows are Allied
// soldiers, Allied elites, Central soldiers, Central elites.
public static partial class SoldierAnimationSetup
{
    // portrait.png: from six sides whoever the environment variable PORTRAIT names, for
    // example "Allied Support Elite,Central Medic". PORTRAITMASK=1: with their gas masks on.
    public static void PortraitFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Portrait]\n");
        string[] named = (System.Environment.GetEnvironmentVariable("PORTRAIT") ?? "Allied Assault").Split(',');
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        Vector3 head = new Vector3(0f, 1.68f, 0.05f), body = Vector3.up * 0.97f;
        (Vector3 from, Vector3 at)[] views =
        {
            (new Vector3(0.3f, 1.76f, 0.85f), head), (new Vector3(-0.05f, 1.7f, 0.95f), head), (new Vector3(-0.85f, 1.74f, 0.12f), head),
            (new Vector3(0.45f, 1.85f, -0.7f), head), (new Vector3(0.95f, 1.55f, 2.95f), body), (new Vector3(-1.3f, 1.6f, -2.8f), body),
        };

        // PORTRAITHAT=1: only what he has on his head, close.
        if (System.Environment.GetEnvironmentVariable("PORTRAITHAT") == "1")
        {
            var hat = new Vector3(0f, 1.655f, 0.16f);
            views = new[] { (hat + new Vector3(-0.36f, 0.34f, 0.44f), hat), (hat + new Vector3(0.05f, 0.14f, 0.64f), hat), (hat + new Vector3(-0.65f, 0.08f, 0f), hat), (hat + new Vector3(0.34f, 0.12f, 0.54f), hat), (hat + new Vector3(0.36f, 0.34f, -0.42f), hat), (hat + new Vector3(0.24f, -0.02f, 0.6f), hat) };
        }

        // PORTRAITBODY=1 (2 = his legs): whole, from six sides; the third and fourth looking up with PORTRAITUP=1, the fourth with his gun slung, the last two crouched and at a run.
        bool body2 = System.Environment.GetEnvironmentVariable("PORTRAITBODY") is "1" or "2";
        if (body2) views = new[] { new Vector3(0.7f, 1.35f, 1.55f), new Vector3(-0.5f, 1.35f, 1.65f), new Vector3(-1.7f, 1.35f, 0.1f), new Vector3(0.7f, 1.4f, -1.55f), new Vector3(0.7f, 1f, 1.7f), new Vector3(1.6f, 1.2f, 1.1f) }.Select((from, i) => (from, Vector3.up * (i < 4 ? 1.22f : 0.95f))).ToArray();

        if (System.Environment.GetEnvironmentVariable("PORTRAITBODY") == "2") views = views.Select((v, i) => (v.from + Vector3.down * (i < 4 ? 0.45f : 0.2f), v.at + Vector3.down * (i < 4 ? 0.5f : 0.3f))).ToArray();

        for (int n = 0; n < named.Length; n++)
        for (int i = 0; i < views.Length; i++)
        {
            bool allied = !named[n].Contains("Central"), elite = named[n].Contains("Elite");
            PlayerClass who = System.Enum.GetValues(typeof(PlayerClass)).Cast<PlayerClass>().First(c => named[n].Contains(c.ToString()));
            Team team = allied ? Team.AlliedPowers : Team.CentralPowers;
            EliteKit theirs = EliteRules.Get(EliteRules.For(who));
            bool masked = EliteRules.MaskSeen(elite ? EliteRules.For(who) : EliteKind.None, System.Environment.GetEnvironmentVariable("PORTRAITMASK") == "1");
            WeaponId gun = (elite ? EliteRules.Gun(theirs, team) : null) ?? PlayerClasses.Options(who, team)[0];
            Soldier man = Soldier.Spawn(allied ? AlliedSoldier : CentralSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(who, 11, true), man.driver);
            SoldierKit.FitMask(man.root, helmet, team, man.root, () => masked);
            if (elite) SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteRules.For(who), man.driver);
            WornMask face = man.root.GetComponent<WornMask>();
            face.mask.SetActive(masked);
            face.Settle();
            if (i > 3 || body2) man.driver.SetPrimary(visuals.GetWorld(gun, team));
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 at = new Vector3(i * 40f + n * 13f, 0f, i * 60f + n * 400f);
            var view = views[i];
            int moving = i;
            HeldStance stance = (i < 4 && !body2) || WeaponProfiles.IsPistol(gun) ? HeldStance.Pistol : HeldStance.Rifle;
            shots.Add((() => { man.Pose(body2 && moving == 5 ? new Vector2(0f, 5.5f) : Vector2.zero, false, body2 && moving == 4 ? 1f : 0f, body2 && moving is 2 or 3 && System.Environment.GetEnvironmentVariable("PORTRAITUP") == "1" ? -35f : 0f, null, 0f, body2 && moving == 3 ? HeldStance.Pistol : stance, body2 && moving == 3 ? 2 : 1); man.root.transform.position = at; }, () => (at + view.from, at + view.at)));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "portrait", named.Length > 1 ? views.Length : 3, shots.ToArray());
        Sheet("Builds/soldier-shots", "portrait", named.Length > 1 ? views.Length : 3, shots.ToArray());
        Debug.Log(log.ToString());
        Finished();
    }

    // The same, all black on white: silhouette.png, -close and -back, or with SQUARE=1 straight
    // from the front, his left side and behind (-square-front, -side, -back). The log says who
    // looks most like whom (the share of the two shapes that is the same).
    public static void SilhouettesFromCommandLine()
    {
        silhouettes = true;
        sheetBack = Color.white;
        LineUpFromCommandLine();
    }

    private static bool silhouettes;

    private static void Alike(string name, System.Text.StringBuilder log)
    {
        var sheet = new Texture2D(2, 2);
        sheet.LoadImage(File.ReadAllBytes("Builds/soldier-shots/" + name + ".png"));
        Color32[] all = sheet.GetPixels32();
        int wide = sheet.width / 6, high = sheet.height / 4;
        string Who(int i) => new[] { "Allied ", "Allied elite ", "Central ", "Central elite " }[i / 6] + (PlayerClass)(i % 6);
        bool[][] men = Enumerable.Range(0, 24).Select(i => Enumerable.Range(0, wide * high).Select(p => all[((3 - i / 6) * high + p / wide) * sheet.width + i % 6 * wide + p % wide].r < 128).ToArray()).ToArray();
        var pairs = new List<(float same, int a, int b)>();

        for (int a = 0; a < 24; a++)
        for (int b = a + 1; b < 24; b++)
        {
            int both = 0, any = 0;
            for (int p = 0; p < men[a].Length; p++) { if (men[a][p] && men[b][p]) both++; if (men[a][p] || men[b][p]) any++; }
            pairs.Add((both / (float)Mathf.Max(1, any), a, b));
        }

        log.AppendLine(name);
        foreach ((float same, int a, int b) in pairs.OrderByDescending(p => p.same).Take(22)) log.AppendFormat("  {0:0.0}% {1} = {2}\n", same * 100f, Who(a), Who(b));
        Object.DestroyImmediate(sheet);
    }

    public static void LineUpFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Line-up]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Directory.CreateDirectory("Builds/soldier-shots");

        bool square = silhouettes && System.Environment.GetEnvironmentVariable("SQUARE") == "1";

        foreach (int pass in square ? new[] { 3, 4, 5 } : silhouettes ? new[] { 0, 1, 2 } : new[] { 0, 1 })
        {
            bool close = pass == 1;
            var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
            var men = new List<GameObject>();

            for (int row = 0; row < 4; row++)
            for (int i = 0; i < 6; i++)
            {
                var who = (PlayerClass)i;
                bool elite = row % 2 == 1, allied = row < 2;
                Team team = allied ? Team.AlliedPowers : Team.CentralPowers;
                EliteKind kind = EliteRules.For(who);
                EliteKit theirs = EliteRules.Get(kind);
                bool masked = elite && theirs.GasProof;
                Soldier man = Soldier.Spawn(allied ? AlliedSoldier : CentralSoldier, controller, avatar, log);
                men.Add(man.root);
                Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
                SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(who, 11 + i * 5 + row, true), man.driver);
                SoldierKit.FitMask(man.root, helmet, team, man.root, () => masked);
                if (elite) SoldierKit.DressElite(man.root, man.animator, helmet, team, kind, man.driver);
                WornMask face = man.root.GetComponent<WornMask>();
                face.mask.SetActive(masked);
                face.Settle();
                WeaponId gun = (elite ? EliteRules.Gun(theirs, team) : null) ?? PlayerClasses.Options(who, team)[0];
                if (!close) man.driver.SetPrimary(visuals.GetWorld(gun, team));
                foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;

                if (silhouettes)
                {
                    var black = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.black };
                    foreach (Renderer part in man.root.GetComponentsInChildren<Renderer>()) part.sharedMaterials = part.sharedMaterials.Select(_ => black).ToArray();
                }

                // Nobody behind anybody.
                Vector3 at = new Vector3(i * 40f + row * 9f, 0f, row * 60f + i * 7f);
                HeldStance stance = close || WeaponProfiles.IsPistol(gun) ? HeldStance.Pistol : HeldStance.Rifle;
                Vector3 from = close ? new Vector3(0.4f, 1.66f, 1.1f) : new Vector3(0.95f, 1.55f, 2.95f), aim = Vector3.up * (close ? 1.62f : 0.97f);
                if (pass == 2) from = new Vector3(-0.95f, 1.55f, -2.95f);
                if (pass > 2) from = Quaternion.Euler(0f, (pass - 3) * -90f, 0f) * new Vector3(0f, 1.25f, 3.1f);
                shots.Add((() => { man.Pose(Vector2.zero, false, 0f, close ? 0f : -4f, null, 0f, stance, 1); man.root.transform.position = at; foreach (GameObject other in men) foreach (Renderer part in other.GetComponentsInChildren<Renderer>()) part.forceRenderingOff = other != man.root; }, () => (at + from, at + aim)));
            }

            string name = (silhouettes ? "silhouette" : "line-up") + (new[] { "", "-close", "-back", "-square-front", "-square-side", "-square-back" })[pass];
            Sheet("Builds/soldier-shots", name, 6, shots.ToArray());
            Sheet("Builds/soldier-shots", name, 6, shots.ToArray());
            if (silhouettes) Alike(name, log);
            foreach (GameObject man in men) Object.DestroyImmediate(man);
        }

        Debug.Log(log.ToString());
        Finished();
    }
}
