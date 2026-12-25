using UnityEngine;

// The bayonet under the muzzle of every rifle, shotgun and submachine gun, each side's
// own (WeaponVisuals.alliedBayonet, centralBayonet; HandGrips.bayonetPoint). In his own
// view and in the hands others see alike.
public static class Bayonet
{
    public const string Name = "Bayonet";

    // How long the German one is drawn, the pack's being 0.38 m; the British one is ours, made
    // to measure (SoldierAnimationSetup.BritishBayonet).
    private const float CentralScale = 1.1f;

    public static bool Is(Transform part, Transform gun)
    {
        for (; part != null && part != gun; part = part.parent)
        {
            if (part.name == Name) return true;
        }

        return false;
    }

    public static GameObject Fix(Transform gun, WeaponVisuals.HandGrips grips, Team team)
    {
        WeaponVisuals visuals = WeaponVisuals.Load();
        GameObject own = grips != null ? grips.bayonetModel : null;
        GameObject blade = own != null ? own : visuals == null ? null : team == Team.CentralPowers ? visuals.centralBayonet : visuals.alliedBayonet;

        if (gun == null || blade == null || grips == null || !grips.valid || !grips.bayonet || gun.Find(Name) != null)
        {
            return null;
        }

        GameObject made = Object.Instantiate(blade, gun);
        made.name = Name;
        bool ours = own != null || team != Team.CentralPowers;

        // The packs' stands on its handle, blade up; its size is in metres whatever the gun's.
        made.transform.SetLocalPositionAndRotation(grips.bayonetPoint, Quaternion.LookRotation(grips.forward, grips.up) * (ours ? Quaternion.identity : Quaternion.Euler(90f, 0f, 0f)));
        made.transform.localScale = Vector3.one * ((ours ? 1f : CentralScale) / Mathf.Max(1e-4f, gun.lossyScale.x));

        foreach (Collider solid in made.GetComponentsInChildren<Collider>(true))
        {
            Object.Destroy(solid);
        }

        SoldierKit.KeepVisible(made);
        return made;
    }
}
