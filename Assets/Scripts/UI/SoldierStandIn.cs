using System.Collections.Generic;
using UnityEngine;

// Plays a man in the kill film: his uniform, kit and weapons on a copy of the
// soldier rig, moved and animated from what was recorded (SoldierTrack). Made
// as a garrison soldier is (GarrisonSoldierView). Nothing to hit, walk into or
// capture with, and never drawn but for the film's own camera (KillFilm).
public sealed class SoldierStandIn
{
    private const float FallTurnSeconds = 0.45f; // as PlayerNetworkHealth

    public readonly SoldierTrack Man;
    public readonly List<Renderer> Parts = new List<Renderer>();
    public readonly List<Renderer> HelmetParts = new List<Renderer>();

    public float LastShot { get; private set; } = float.MinValue;
    public Transform Head { get; private set; }
    public Transform Hips { get; private set; }

    private readonly GameObject root;
    private readonly Transform rig;
    private readonly HelmetPopOff helmet;
    private readonly SoldierAnimationDriver driver;
    private readonly List<Material> dyed = new List<Material>(); // his own copies (SoldierKit)

    private ushort pose;
    private int nextAct;
    private float fellAt = float.MaxValue;
    private Quaternion fallTurn = Quaternion.identity;
    private bool limp;

    public static SoldierStandIn Make(SoldierTrack man, Transform parent, float time)
    {
        HealthComponent source = GarrisonSoldierView.FindDummySource(man.Team);

        if (source == null || man.Avatar == null || man.Controller == null)
        {
            return null;
        }

        var standIn = new SoldierStandIn(man, source, parent, time);

        if (standIn.Head != null && standIn.Hips != null)
        {
            return standIn;
        }

        standIn.Remove();
        return null;
    }

    private SoldierStandIn(SoldierTrack man, HealthComponent source, Transform parent, float time)
    {
        Man = man;
        man.Rewind();
        SoldierTrack.Sample now = man.At(time);
        pose = now.Pose;

        root = new GameObject("Film " + man.Team + " " + man.Class);
        root.transform.SetParent(parent, false);
        root.transform.SetPositionAndRotation(now.Position, Quaternion.Euler(0f, now.Yaw, 0f));

        // Copied while switched off, so none of the dummy's scripts wake up.
        root.SetActive(false);
        GameObject clone = Object.Instantiate(source.gameObject, root.transform);
        clone.name = "SoldierRig";
        clone.SetActive(true);
        Object.DestroyImmediate(clone.GetComponent<HealthComponent>());

        foreach (PlayerTeam team in clone.GetComponentsInChildren<PlayerTeam>(true))
        {
            Object.DestroyImmediate(team);
        }

        foreach (DownedWorldMarker marker in clone.GetComponentsInChildren<DownedWorldMarker>(true))
        {
            Object.DestroyImmediate(marker.gameObject);
        }

        foreach (ReviveInteractor leftOver in clone.GetComponentsInChildren<ReviveInteractor>(true))
        {
            Object.DestroyImmediate(leftOver);
        }

        helmet = clone.GetComponentInChildren<HelmetPopOff>(true);

        if (helmet != null)
        {
            helmet.autoReset = false;
            helmet.looseHelmetSeconds = 0f;
        }

        Transform loose = helmet != null ? helmet.helmet : null;

        foreach (Rigidbody body in clone.GetComponentsInChildren<Rigidbody>(true))
        {
            if (body.transform != loose)
            {
                Object.DestroyImmediate(body);
            }
        }

        foreach (Collider part in clone.GetComponentsInChildren<Collider>(true))
        {
            if (part.transform != loose)
            {
                Object.DestroyImmediate(part);
            }
        }

        rig = clone.transform;
        rig.localScale = source.transform.lossyScale;
        rig.SetPositionAndRotation(root.transform.position, root.transform.rotation);
        root.SetActive(true);

        Animator animator = clone.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            SkinnedMeshRenderer mesh = clone.GetComponentInChildren<SkinnedMeshRenderer>(true);
            Transform bones = mesh.rootBone != null ? mesh.rootBone : mesh.transform;

            while (bones.parent != null && bones.parent != rig)
            {
                bones = bones.parent;
            }

            animator = bones.gameObject.AddComponent<Animator>();
        }

        // Always the soldier's own avatar (see GarrisonSoldierView).
        animator.avatar = man.Avatar;
        animator.runtimeAnimatorController = man.Controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.enabled = true;
        animator.Rebind();

        driver = animator.gameObject.AddComponent<SoldierAnimationDriver>();
        driver.animator = animator;
        driver.alwaysShown = true;
        driver.movementRoot = root.transform;
        driver.poseSource = () => pose;
        driver.crouchDrop = man.CrouchDrop;
        driver.groundOffset = man.GroundOffset;
        driver.CacheRig();

        SoldierLooks looks = SoldierLookRules.Get(man.Class, man.Seed, true);
        looks.Tool = man.DigTool;
        SoldierKit.Dress(clone, animator, loose, man.Team, looks, driver);
        SoldierKit.FitMask(clone, loose, man.Team, animator, () => SoldierPoseRules.IsMasked(pose) || EliteRules.Get(man.Elite).GasProof);

        if (man.Elite != EliteKind.None)
        {
            SoldierKit.DressElite(clone, animator, loose, man.Team, man.Elite, driver);
        }

        foreach (Renderer part in clone.GetComponentsInChildren<Renderer>(true))
        {
            foreach (Material material in part.sharedMaterials)
            {
                if (material != null && material.name.EndsWith("(Instance)"))
                {
                    dyed.Add(material);
                }
            }
        }

        Arm();

        if (animator.isHuman)
        {
            Head = animator.GetBoneTransform(HumanBodyBones.Head);
            Hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        }

        root.GetComponentsInChildren(true, Parts);

        if (loose != null)
        {
            loose.GetComponentsInChildren(true, HelmetParts);
        }

        foreach (Renderer part in Parts)
        {
            part.forceRenderingOff = true;
        }

        while (nextAct < man.Acts.Count && man.Acts[nextAct].Time < time)
        {
            SoldierAct before = man.Acts[nextAct];

            if (before.Kind == SoldierActKind.Burn)
            {
                Burn(before.Time + before.Seconds - time, before.Flag);
            }

            nextAct++;
        }
    }

    // As PlayerNetworkSetup.ApplyWorldWeapon.
    private void Arm()
    {
        WeaponVisuals visuals = WeaponVisuals.Load();

        if (visuals == null)
        {
            return;
        }

        WeaponVisuals.WorldWeapon world = visuals.GetWorld(Man.Weapon, Man.Team);
        GameObject model = driver.SetPrimary(world);
        WeaponVisuals.WeaponModel firstPerson = model != null ? visuals.Get(world.weapon) : null;

        if (firstPerson != null && firstPerson.model == world.model)
        {
            WeaponVisuals.Dress(model, firstPerson);
        }

        if (model != null)
        {
            if (PlayerClasses.HasBayonet(Man.Class, Man.Weapon)) Bayonet.Fix(model.transform, world.grips, Man.Team);
        }

        // The clip for his hand now, not at his first reload: it has to be
        // among the parts that are hidden from the world of today.
        if (model != null && world.grips != null && world.grips.valid && world.grips.load)
        {
            GunParts.Of(model.transform, world.grips);
        }

        driver.SetItem(2, visuals.GetItem(WeaponVisuals.GrenadeItemId(Man.Grenade)));
        driver.SetItem(3, visuals.GetItem(WeaponVisuals.ToolItemId(Man.DigTool, Man.Team)));
        driver.SetItem(4, visuals.GetItem(WeaponVisuals.EquipmentItemId(Man.Equipment1, Man.Team, Man.Class)));
        driver.SetItem(5, visuals.GetItem(WeaponVisuals.EquipmentItemId(Man.Equipment2, Man.Team, Man.Class)));
    }

    // To where he was then. True = he fired.
    public bool Play(float time, out SoldierTrack.Sample now)
    {
        now = Man.At(time);
        pose = now.Pose;

        // Gone limp he lies where he is thrown.
        if (!limp)
        {
            root.transform.SetPositionAndRotation(now.Position, Quaternion.Euler(0f, now.Yaw, 0f));
        }

        bool fired = false;

        while (nextAct < Man.Acts.Count && Man.Acts[nextAct].Time <= time)
        {
            SoldierAct act = Man.Acts[nextAct++];

            switch (act.Kind)
            {
                case SoldierActKind.Shot:
                    driver.PlayFire(act.Flag, act.Seconds);
                    LastShot = time;
                    fired = true;
                    break;
                case SoldierActKind.Reload:
                    driver.PlayReload(act.Seconds, act.Number, act.Flag);
                    break;
                case SoldierActKind.ReloadStopped:
                    driver.StopReload();
                    break;
                case SoldierActKind.Throw:
                    driver.PlayThrow();
                    break;
                case SoldierActKind.Swing:
                    driver.PlaySwing();
                    break;
                case SoldierActKind.Hands:
                    driver.PlayHands((HeldAction)act.Number);
                    break;
                case SoldierActKind.Burn:
                    Burn(act.Seconds, act.Flag);
                    break;
                case SoldierActKind.Fall:
                    Fall(act.Number, act.Turn, time);
                    break;
                case SoldierActKind.Ragdoll:
                    limp |= SoldierRagdoll.Go(driver.animator, act.Walking, act.Away, act.Flag, act.Number, true) != null;
                    break;
                case SoldierActKind.Helmet:
                    if (helmet != null && !helmet.IsOff)
                    {
                        helmet.PopOff(act.Away);
                    }

                    break;
            }
        }

        if (time >= fellAt && !limp)
        {
            float t = Mathf.Clamp01((time - fellAt) / FallTurnSeconds);
            rig.rotation = Quaternion.Slerp(Quaternion.identity, fallTurn, t * t * (3f - 2f * t)) * root.transform.rotation;
        }

        return fired;
    }

    public bool HasFallen => limp || fellAt < float.MaxValue;

    public void Fall(int fall, Quaternion turn, float time)
    {
        if (!HasFallen && driver.PlayFall(fall, false))
        {
            fellAt = time;
            fallTurn = turn;
        }
    }

    // The front end of what he shoots with, seen the way he looks.
    public Vector3 Muzzle(Vector3 ahead)
    {
        GameObject gun = driver.HeldInstance(SoldierPoseRules.HeldSlot(pose));
        return MuzzleFlash.TipOf(gun, ahead, Head.position + ahead * 0.8f);
    }

    // Flames, his flamethrower's and those on him: drawn with him, in the film alone.
    public void Flame(Vector3 ahead)
    {
        Vector3 mouth = Muzzle(ahead);
        bool stopped = Physics.Raycast(mouth, ahead, out RaycastHit wall, WeaponProfiles.FlameRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        FlameJet jet = FlameJet.Feed(Gun, mouth, ahead, stopped ? wall.distance : WeaponProfiles.FlameRange, false, Man.Team, true);

        if (jet != null)
        {
            foreach (Renderer part in jet.GetComponentsInChildren<Renderer>(true)) OnFilm(part);
        }
    }

    private void Burn(float seconds, bool allied)
    {
        OnFilm(BodyFireFx.Attach(root.transform, seconds, allied ? Team.AlliedPowers : Team.CentralPowers, () => !HasFallen, true));
    }

    private void OnFilm(Renderer part)
    {
        if (part != null)
        {
            part.forceRenderingOff = true;
            Parts.Add(part);
        }
    }

    // What his flash hangs on.
    public Transform Gun
    {
        get
        {
            GameObject gun = driver.HeldInstance(SoldierPoseRules.HeldSlot(pose));
            return gun != null ? gun.transform : Head;
        }
    }

    public void Remove()
    {
        if (root != null)
        {
            Object.Destroy(root);
        }

        foreach (Material material in dyed)
        {
            Object.Destroy(material);
        }

        dyed.Clear();
    }
}
