using UnityEngine;

// The flash of a shot. It hangs on the gun, so it stays at the muzzle however
// fast he runs or turns: the player's own gun, the guns others are seen with,
// the garrison's and those in the film of the last kill all use this.
public static class MuzzleFlash
{
    private const float Seconds = 0.25f;

    // gun: what it moves with. size: of the prefab's own.
    public static GameObject Show(GameObject prefab, Transform gun, Vector3 muzzle, Vector3 ahead, float size = 1f)
    {
        if (prefab == null || gun == null || ahead.sqrMagnitude < 0.0001f)
        {
            return null;
        }

        GameObject flash = Object.Instantiate(prefab, muzzle, Quaternion.LookRotation(ahead));
        flash.transform.SetParent(gun, true);

        foreach (ParticleSystem system in flash.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = system.main;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startSizeMultiplier *= size;
            system.Clear();
            system.Play();
        }

        Object.Destroy(flash, Seconds);
        return flash;
    }

    // The front end of a gun that points `ahead`.
    public static Vector3 TipOf(GameObject gun, Vector3 ahead, Vector3 otherwise)
    {
        if (gun == null)
        {
            return otherwise;
        }

        float farthest = float.MinValue;
        Vector3 best = otherwise;

        foreach (MeshFilter part in gun.GetComponentsInChildren<MeshFilter>())
        {
            // Out of the barrel, not off the point of the bayonet under it.
            if (part.sharedMesh == null || Bayonet.Is(part.transform, gun.transform))
            {
                continue;
            }

            Bounds box = part.sharedMesh.bounds;

            for (int side = 0; side < 6; side++)
            {
                Vector3 face = Vector3.zero;
                face[side / 2] = box.extents[side / 2] * (side % 2 == 0 ? 1f : -1f);
                Vector3 at = part.transform.TransformPoint(box.center + face);
                float reach = Vector3.Dot(at, ahead);

                if (reach > farthest)
                {
                    farthest = reach;
                    best = at;
                }
            }
        }

        return best;
    }
}
