using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// The flamethrower: its lance anew with the bayonet under it (nothing else of it is fitted again)
// and pictures of it and of its fire on the real map, which is not saved: flamethrower.png,
// flames.png, flamethrower-hip.png, -aim.png, charge-fp.png.
public static partial class SoldierAnimationSetup
{
    public static void FlamethrowerFromCommandLine()
    {
        var log = new StringBuilder("[Flamethrower]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        EliteThingsAnew("Flamethrower");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        BoltActionRifle rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();

        foreach (WeaponVisuals.WeaponModel entry in visuals.models.Where(e => e.weapon == WeaponId.Flamethrower)) FitBayonet(entry.grips, entry.weapon, Measure(entry.model, entry), entry.modelScale, log);

        GameObject bones = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AlliedSoldier));
        float boneScale = bones.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith("RightHand")).lossyScale.x;
        Object.DestroyImmediate(bones);
        foreach (WeaponVisuals.WorldWeapon entry in visuals.worldWeapons.Where(e => e.weapon == WeaponId.Flamethrower)) FitBayonet(entry.grips, entry.weapon, Measure(entry.model, visuals.Get(entry.weapon)), entry.gripScale * boneScale, log);
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();

        showCharge = true;
        ReloadPreviews(visuals, rifle, log, false, WeaponId.Flamethrower);
        showCharge = false;
        Flames(visuals, log);
        Debug.Log(log.ToString());
        Finished();
    }

    private static Vector3 Ground(Vector3 at) => new Vector3(at.x, CloudGround.FloorUnder(new Vector3(at.x, 60f, at.z)), at.z);

    // Only the pictures.
    public static void FlamesFromCommandLine()
    {
        var log = new StringBuilder("[Flames]\n");
        Flames(AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath), log);
        Debug.Log(log.ToString());
        Finished();
    }

    private static void Flames(WeaponVisuals visuals, StringBuilder log)
    {
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        Physics.SyncTransforms();
        FireField.ClearAll();
        System.IO.Directory.CreateDirectory("Builds/soldier-shots");
        var guns = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        var fire = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        var men = new List<GameObject>();

        foreach (bool allied in new[] { true, false })
        {
            Team team = allied ? Team.AlliedPowers : Team.CentralPowers;
            Vector3 feet = Ground(new Vector3(40f, 0f, 84f));
            Soldier man = FlameTrooper(allied, controller, avatar, log);
            men.Add(man.root);
            GameObject lance = man.driver.HeldInstance(1);
            Bayonet.Fix(lance.transform, visuals.GetWorld(WeaponId.Flamethrower, team).grips, team);
            void Stand(bool aim, HeldAction act = HeldAction.None, float at = 0f)
            {
                foreach (GameObject other in men) other.SetActive(other == man.root);
                man.root.transform.position = Vector3.zero;
                man.Pose(act == HeldAction.Charge ? new Vector2(0f, 7f) : Vector2.zero, aim, 0f, 0f, null, 0f, WeaponVisuals.HeldStance.Rifle, 1, act, at);
                man.root.transform.position = feet;
            }
            Vector3 Blade() => lance.transform.Find(Bayonet.Name).position;

            guns.Add((() => Stand(false), () => (feet + new Vector3(2.6f, 1.45f, 1.2f), feet + new Vector3(0f, 1.05f, 0.35f))));
            guns.Add((() => Stand(true), () => (Blade() + new Vector3(0.75f, 0.1f, 0.05f), Blade() + new Vector3(0f, 0.02f, 0.02f))));
            guns.Add((() => Stand(true), () => (Blade() + new Vector3(-0.45f, 0.35f, 0.65f), Blade())));
            guns.Add((() => Stand(false, HeldAction.Charge, 0.45f), () => (feet + new Vector3(2.9f, 1.4f, 1.1f), feet + new Vector3(0f, 1f, 0.45f))));

            // The cone from the side, from his eye, from where it ends.
            Vector3 mouth = feet + new Vector3(0.12f, 1.35f, 1.05f), ahead = (feet + new Vector3(0f, 0.6f, 15f) - mouth).normalized;
            FlameJet jet = null;
            void Burn()
            {
                Stand(true);
                if (jet == null)
                {
                    jet = FlameJet.Feed(new GameObject("Mouth").transform, mouth, ahead, WeaponProfiles.FlameRange, false, team);
                    jet.transform.SetPositionAndRotation(mouth, Quaternion.LookRotation(ahead));
                }
                Clear();
                jet.gameObject.SetActive(true);
                foreach (ParticleSystem stream in jet.GetComponentsInChildren<ParticleSystem>()) stream.Simulate(1.6f, false, true);
            }
            void Clear()
            {
                foreach (FlameBolt bolt in Object.FindObjectsByType<FlameBolt>()) Object.DestroyImmediate(bolt.gameObject);
                foreach (GameObject left in Object.FindObjectsByType<Transform>().Where(t => t != null && t.name == "Mouth" && t.GetComponent<ParticleSystem>() != null).Select(t => t.gameObject).ToArray()) Object.DestroyImmediate(left);
                foreach (FlameCharge old in Object.FindObjectsByType<FlameCharge>()) Object.DestroyImmediate(old.gameObject);
                if (jet != null) jet.gameObject.SetActive(false);
            }
            Vector3 end = mouth + ahead * 14f;
            fire.Add((Burn, () => (feet + new Vector3(13f, 3.2f, 6f), feet + new Vector3(0f, 0.9f, 7.5f))));
            fire.Add((Burn, () => (feet + new Vector3(0f, 1.75f, 1.15f), end)));
            fire.Add((Burn, () => (end + new Vector3(4.5f, 1.2f, 4f), end + Vector3.back * 2f)));

            // The charge swelling, then the shot on its way and where it lands.
            fire.Add((() =>
            {
                Clear();
                Stand(true);
                Vector3 tip = MuzzleFlash.TipOf(lance, Vector3.forward, feet);
                FlameCharge charge = FlameCharge.Feed(new GameObject("Tip").transform, tip, 1f, false, team);
                foreach (ParticleSystem stream in charge.GetComponentsInChildren<ParticleSystem>()) stream.Simulate(0.5f, false, true);
            }, () => (feet + new Vector3(1.7f, 1.6f, 2.1f), feet + new Vector3(0.1f, 1.2f, 0.8f))));
            fire.Add((() => { Clear(); Stand(true); Shot(mouth, mouth + ahead * 22f, 0.5f, team); }, () => (mouth + ahead * 11f + new Vector3(6f, 0.8f, 0f), mouth + ahead * 9.5f)));
        }

        // What it leaves on the ground: in the open, and in the front trench, along which it creeps.
        foreach ((Vector3 at, Team team) in new[] { (new Vector3(64f, 0f, 84f), Team.AlliedPowers), (new Vector3(40f, 0f, 144f), Team.CentralPowers) })
        {
            // In the trench: the lowest there is about there.
            Vector3 floor = team == Team.AlliedPowers ? Ground(at) : Enumerable.Range(-12, 25).Select(i => Ground(at + Vector3.forward * (i * 0.5f))).OrderBy(p => p.y).First();
            fire.Add((() => Pool(floor + Vector3.up * 0.3f, team, log), () => (floor + new Vector3(4.5f, 5.5f, team == Team.AlliedPowers ? -5f : -2.5f), floor)));
        }

        for (int twice = 0; twice < 2; twice++) Sheet("Builds/soldier-shots", "flamethrower", 4, guns.ToArray());
        for (int twice = 0; twice < 2; twice++) Sheet("Builds/soldier-shots", "flames", 4, fire.ToArray(), 640, 420);
    }

    private static void Shot(Vector3 from, Vector3 to, float done, Team team)
    {
        FlameBolt.Fly(from, to, 0.16f, true, team, false);
        FlameBolt bolt = Object.FindObjectsByType<FlameBolt>().OrderBy(b => (b.transform.position - from).sqrMagnitude).First();
        ParticleSystem[] parts = bolt.GetComponentsInChildren<ParticleSystem>();

        for (int i = 0; i <= 20; i++)
        {
            bolt.transform.position = Vector3.Lerp(from, to, done * i / 20f);
            foreach (ParticleSystem part in parts) part.Simulate(0.008f, false, i == 0, false);
        }
    }

    private static void Pool(Vector3 at, Team team, StringBuilder log)
    {
        const BindingFlags inside = BindingFlags.NonPublic | BindingFlags.Instance;
        foreach (FireCreepFx old in Object.FindObjectsByType<FireCreepFx>()) Object.DestroyImmediate(old.gameObject);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        FireCreepFx.Spawn(at, FlameRules.PoolRadius, FlameRules.PoolSeconds, team);
        double took = clock.Elapsed.TotalMilliseconds;
        FireCreepFx pool = Object.FindObjectsByType<FireCreepFx>().First();
        FlowCell[] cells = FireField.Add(at, FlameRules.PoolRadius, FlameRules.PoolSeconds, team).Flow.Cells.ToArray();
        log.AppendFormat("  pool at {0}: {1} cells, {2:0.0} by {3:0.0} m, planned in {4:0.0} ms\n", at.ToString("F0"), cells.Length, cells.Max(c => c.X) - cells.Min(c => c.X), cells.Max(c => c.Z) - cells.Min(c => c.Z), took);
        typeof(FireCreepFx).GetField("age", inside).SetValue(pool, 3f);
        foreach (ParticleSystem part in pool.GetComponentsInChildren<ParticleSystem>().Where(p => p.name is "Glow" or "Flames")) part.Play();
        typeof(FireCreepFx).GetMethod("Draw", inside).Invoke(pool, null);
        foreach (ParticleSystem part in pool.GetComponentsInChildren<ParticleSystem>().Where(p => p.name is "Glow" or "Flames")) part.Simulate(0.001f, false, false, false);
        log.AppendFormat("    drawn: {0}\n", string.Join(", ", pool.GetComponentsInChildren<ParticleSystem>().Select(p => p.name + " " + p.particleCount)));
        foreach (ParticleSystem part in pool.GetComponentsInChildren<ParticleSystem>().Where(p => p.name is "Sparks" or "Smoke Cloud")) part.Simulate(1.5f, false, true);
    }
}
