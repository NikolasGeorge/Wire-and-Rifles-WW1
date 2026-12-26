using UnityEngine;

// Real grenade models (Stylized WW1 pack: Mills bomb, stick grenade; a
// smoke canister from Low Poly Weapon Series V 4) and particle effects (War
// FX) used by the grenade system. Tools > Wire and Warfare > Set Up Grenade
// Models fills in missing models. Loaded from Resources so no scene or
// Inspector wiring is needed; every consumer falls back to primitives if a
// prefab is missing.
public class GrenadeVisuals : ScriptableObject
{
    public GameObject fragGrenade;
    public GameObject stickGrenade;
    public GameObject smokeGrenade;
    public GameObject flareGrenade;
    public GameObject bundleGrenade;
    public GameObject gasGrenade;
    [Tooltip("The tin a flare burns in, in the air and on the ground; its burning end is its middle (FlareFire).")]
    public GameObject flareCandle;
    public GameObject explosionFx;
    public GameObject smokeFx;

    private static GrenadeVisuals cached;

    public static GrenadeVisuals Load()
    {
        if (cached == null)
        {
            cached = Resources.Load<GrenadeVisuals>("GrenadeVisuals");
        }

        return cached;
    }

    public GameObject GetGrenadeModel(GrenadeType type)
    {
        switch (type)
        {
            case GrenadeType.Stick: return stickGrenade;
            case GrenadeType.Smoke: return smokeGrenade != null ? smokeGrenade : fragGrenade;
            case GrenadeType.Bundle: return bundleGrenade != null ? bundleGrenade : stickGrenade;
            case GrenadeType.Gas: return gasGrenade != null ? gasGrenade : smokeGrenade;
            case GrenadeType.Flare: return flareGrenade != null ? flareGrenade : fragGrenade;
            default: return fragGrenade;
        }
    }
}
