using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Reloading: how the left hand takes hold of what goes into each gun, the parts
// that move (bolt, magazine) and the clip or shell in his hand. Batch:
// SoldierAnimationSetup.SetUpReloadsFromCommandLine changes only that on the
// guns there are, and renders Builds/soldier-shots/reload-fp.png (his own view)
// and reload-world.png (what others see), a row a gun, left to right in time.
public static partial class SoldierAnimationSetup
{
    private const string RifleClipPath = EquipmentFolder + "/RifleClip.prefab";
    private const string Packs4 = "Assets/Low Poly Weapon Series V 4/Prefabs/Low Poly Series V 4 New/Bullets/";
    private const string ShellPath = EquipmentFolder + "/ShotShell.prefab";
    private const string BeltPath = EquipmentFolder + "/LmgBelt.prefab";
    private const string BeltRound = "Assets/Low Poly Weapon Pack 4_WWII_1/Prefabs/Bullets/WWII_LMG_A_Bullet.prefab";

    // The other side's rifle of the same kind: held and loaded alike.
    private static WeaponId AsFitted(WeaponId weapon) => weapon == WeaponId.LeeEnfield ? WeaponId.BoltAction : weapon == WeaponId.ScopedGewehr ? WeaponId.ScopedBoltAction : weapon;

    // model: to measure the parts on; null = keep what there is but the hand.
    private static void FitReload(WeaponVisuals.HandGrips g, WeaponId weapon, float scale, Transform model, StringBuilder log)
    {
        weapon = AsFitted(weapon);
        Quaternion toModel = Quaternion.LookRotation(g.forward, g.up);
        float m = 1f / Mathf.Max(1e-4f, scale);
        bool boltAction = weapon == WeaponId.TankGewehr || weapon == WeaponId.BoltAction || weapon == WeaponId.K98k || weapon == WeaponId.ScopedBoltAction;
        Vector3 fingers, palm, push;
        g.round = null;
        g.boltTravel = g.loadTravel = 0f;
        g.roundEuler = Vector3.zero;
        g.roundOffset = Vector3.zero;
        g.roundScale = 1f;

        switch (weapon)
        {
            case WeaponId.BoltAction:
            case WeaponId.K98k:
                // Over the top, palm down, the thumb behind the clip.
                fingers = new Vector3(0.72f, -0.2f, 0.66f);
                palm = push = Vector3.down;
                g.round = RifleClip();
                g.roundOffset = new Vector3(0f, -0.035f, 0f);
                g.cantMove = new Vector3(-0.05f, 0.01f, -0.02f);
                g.cantTurn = new Vector3(10f, 0f, -20f);
                break;

            case WeaponId.TankGewehr:
                // One long round at a time, under its telescope from the left.
                fingers = new Vector3(0.45f, -0.35f, 0.82f);
                palm = push = new Vector3(0.75f, -0.66f, 0f);
                g.round = EliteThing("TankRound");
                g.roundEuler = Vector3.zero;
                g.roundOffset = push.normalized * 0.035f;
                g.cantMove = new Vector3(-0.05f, 0.02f, -0.02f);
                g.cantTurn = new Vector3(10f, 0f, 14f);

                // Back past the whole of the round, which goes right down into the trough.
                g.boltTravel = 0.125f;
                g.loadTravel = 0.05f;
                break;

            case WeaponId.ScopedBoltAction:
                // The scope is in the way: in from the left of it.
                fingers = new Vector3(0.45f, -0.35f, 0.82f);
                palm = push = new Vector3(0.75f, -0.66f, 0f);
                g.round = RifleClip();
                g.roundEuler = new Vector3(0f, 0f, 48f);
                g.roundOffset = push.normalized * 0.035f;
                g.cantMove = new Vector3(-0.05f, 0.02f, -0.02f);
                g.cantTurn = new Vector3(10f, 0f, 14f);
                break;

            case WeaponId.SemiAutoRifle:
            case WeaponId.Mp40:
            case WeaponId.Thompson:
            case WeaponId.Stg44:
            case WeaponId.Bar:
                // Round the magazine from the left, thumb up.
                fingers = new Vector3(0.3f, 0.25f, 0.92f);
                palm = Vector3.right;
                push = Vector3.up;
                g.cantMove = new Vector3(-0.05f, 0.09f, 0.02f);
                g.cantTurn = new Vector3(16f, 0f, 38f);
                break;

            case WeaponId.Mp18:
                // The drum on its left side: the hand flat against it, pushed in to the right.
                fingers = new Vector3(0.1f, 0.45f, 0.89f);
                palm = push = Vector3.right;
                g.cantMove = new Vector3(-0.02f, 0.03f, 0.03f);
                g.cantTurn = new Vector3(8f, 6f, 12f);
                break;

            case WeaponId.Lmg when model == null || model.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith(LewisMagazine)):
                // The hand flat on top of the pan, which lifts off its post: the
                // gun leans over to him.
                fingers = new Vector3(0.45f, 0f, 0.89f);
                palm = push = Vector3.down;
                g.cantMove = new Vector3(-0.05f, 0.07f, 0.03f);
                g.cantTurn = new Vector3(-6f, 0f, -20f);
                break;

            case WeaponId.Mg08:
                // Its drum hangs on the right side: over the gun, flat on top of it,
                // and the gun leans well over to him.
                fingers = new Vector3(0.62f, 0f, 0.78f);
                palm = push = Vector3.down;
                g.cantMove = new Vector3(0.02f, 0.05f, 0.05f);
                g.cantTurn = new Vector3(-6f, 0f, -28f);
                break;

            case WeaponId.Lmg:
            case WeaponId.Mg42:
                // The belt into the feed, from the left.
                fingers = new Vector3(0.5f, 0.1f, 0.86f);
                palm = new Vector3(0.6f, 0.8f, 0f);
                push = Vector3.right;
                g.round = LmgBelt();
                g.cantMove = new Vector3(0.02f, -0.05f, 0f);
                g.cantTurn = new Vector3(-4f, 0f, 16f);
                break;

            case WeaponId.SawnOff:
                // Shells into the breech from above, the muzzles down.
                fingers = new Vector3(0.72f, -0.2f, 0.66f);
                palm = push = Vector3.down;
                g.round = ShotShell();
                g.roundOffset = new Vector3(0f, -0.03f, 0.012f);
                g.roundEuler = new Vector3(38f, 0f, 0f);
                g.cantMove = new Vector3(-0.03f, 0.03f, 0.03f);
                g.cantTurn = new Vector3(24f, 0f, -12f);
                break;

            case WeaponId.Shotgun:
            case WeaponId.HuntingShotgun:
                // Up into the tube from below, on the flat of the fingers.
                fingers = new Vector3(0.45f, 0.15f, 0.88f);
                palm = Vector3.up;
                push = new Vector3(0f, 0.5f, 0.87f);
                // Between the fingertips, sticking out ahead of them: to be seen.
                g.round = ShotShell();
                g.roundOffset = new Vector3(0.022f, 0.034f, 0.066f);
                g.roundEuler = new Vector3(-24f, 0f, 0f);
                g.cantMove = new Vector3(-0.05f, 0.1f, 0.02f);
                g.cantTurn = new Vector3(16f, 0f, 42f);
                break;

            case WeaponId.C96:
            case WeaponId.Garand:
                // Its magazine stays in: a clip into the open breech from the top.
                fingers = new Vector3(0.72f, -0.2f, 0.66f);
                palm = push = Vector3.down;
                g.round = RifleClip();
                g.roundOffset = new Vector3(0f, -0.035f, 0f);
                g.cantMove = new Vector3(-0.06f, 0.06f, 0f);
                g.cantTurn = new Vector3(8f, -6f, -14f);
                break;

            default:
                fingers = new Vector3(0.45f, 0.15f, 0.88f);
                palm = push = Vector3.up;
                g.cantMove = new Vector3(-0.06f, 0.09f, 0f);
                g.cantTurn = new Vector3(18f, -12f, 24f);
                break;
        }

        Quaternion hand = GunParts.LeftHandTurn(fingers.normalized, palm);
        g.loadPush = toModel * push.normalized;
        g.loadEuler = (toModel * hand).eulerAngles;
        g.loadOffset = toModel * (hand * -GunParts.LeftHold);

        if (model == null)
        {
            return;
        }

        // Every part's corners in the gun's own frame, in metres.
        Quaternion toGun = Quaternion.Inverse(toModel) * Quaternion.Inverse(model.rotation);
        MeshFilter[] parts = model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
        Vector3[] Points(MeshFilter f) => f.sharedMesh.vertices.Select(v => toGun * (f.transform.TransformPoint(v) - model.position) * (model.lossyScale.x > 0f ? scale / model.lossyScale.x : 1f)).ToArray();
        MeshFilter Part(params string[] names) => parts.FirstOrDefault(f => names.Any(n => f.name.EndsWith(n)));
        Vector3 at = Quaternion.Inverse(toModel) * g.loadPoint * scale;
        g.boltPart = g.magPart = "";

        if (boltAction && Part("_Bolt", "_Shutter_01_LOD0") is MeshFilter bolt)
        {
            Vector3[] all = Points(bolt);
            Vector3[] body = all.Where(p => Mathf.Abs(p.x) < 0.011f).ToArray();
            float axis = body.Length > 0 ? (body.Max(p => p.y) + body.Min(p => p.y)) * 0.5f : 0f;
            float front = all.Max(p => p.z);
            g.boltPart = bolt.name.Replace("_LOD0", "");
            g.boltAxis = toModel * new Vector3(0f, axis, 0f) * m;

            // The clip stands in the open breech, where the head of the bolt was.
            at = new Vector3(0f, axis + 0.085f, front - 0.05f);
            if (weapon == WeaponId.ScopedBoltAction || weapon == WeaponId.TankGewehr) at = new Vector3(0f, axis, front - 0.07f) - push.normalized * 0.085f;
        }
        else if (weapon == WeaponId.Garand && Part("_Bolt") is MeshFilter block)
        {
            Vector3[] all = Points(block);
            at = new Vector3(0f, all.Max(p => p.y) + 0.055f, all.Average(p => p.z));
        }
        else if (weapon == WeaponId.Mp18 && Part("_Magazine_01_LOD0") is MeshFilter snail)
        {
            Vector3[] all = Points(snail);
            g.magPart = snail.name.Replace("_LOD0", "");
            at = new Vector3(all.Min(p => p.x) - 0.012f, (all.Min(p => p.y) + all.Max(p => p.y)) * 0.5f, (all.Min(p => p.z) + all.Max(p => p.z)) * 0.5f) - push * 0.03f;
        }
        else if ((weapon == WeaponId.SemiAutoRifle || weapon == WeaponId.Bar || weapon == WeaponId.Mp40 || weapon == WeaponId.Thompson || weapon == WeaponId.Stg44) && Part("_Mag") is MeshFilter box)
        {
            Vector3[] all = Points(box);
            g.magPart = box.name;
            at = new Vector3(0f, all.Min(p => p.y) + 0.035f, (all.Max(p => p.z) + all.Min(p => p.z)) * 0.5f) - push * 0.03f;
        }
        else if (weapon == WeaponId.C96 && Part("_C96_01_LOD0") is MeshFilter frame)
        {
            // Just before the hammer, behind the magazine.
            Vector3[] all = Points(frame);
            float front = all.Where(p => p.y < Mathf.Lerp(all.Min(q => q.y), all.Max(q => q.y), 0.45f)).Max(p => p.z);
            at = new Vector3(0f, all.Max(p => p.y) + 0.05f, front - 0.03f);
        }
        else if (WeaponProfiles.IsPistol(weapon) && Part("_Mag", "_Magazine_01_LOD0") is MeshFilter grip)
        {
            Vector3[] all = Points(grip);
            float low = all.Min(p => p.y);
            Vector3[] foot = all.Where(p => p.y < low + 0.02f).ToArray();
            g.magPart = grip.name.Replace("_LOD0", "");
            at = new Vector3(0f, low - 0.005f, foot.Average(p => p.z)) - push * 0.03f;
        }
        else if (Part(LewisMagazine + "_LOD0") is MeshFilter pan)
        {
            Vector3[] all = Points(pan);
            var middle = new Vector3((all.Min(p => p.x) + all.Max(p => p.x)) * 0.5f, all.Max(p => p.y), (all.Min(p => p.z) + all.Max(p => p.z)) * 0.5f);
            g.magPart = LewisMagazine;
            g.magTurn = 360f / 47f;
            g.magAxis = toModel * middle * m;
            at = middle + new Vector3(-0.045f, 0.012f, 0f) - push * 0.03f;
        }
        else if (weapon == WeaponId.Mg08 && Part("_Magazine_01_LOD0") is MeshFilter drum)
        {
            Vector3[] all = Points(drum);
            g.magPart = drum.name.Replace("_LOD0", "");
            at = new Vector3(Mathf.Lerp(all.Min(p => p.x), all.Max(p => p.x), 0.6f), all.Max(p => p.y) + 0.012f, (all.Min(p => p.z) + all.Max(p => p.z)) * 0.5f) - push * 0.03f;
        }
        else if (Part("_Receiver") is MeshFilter receiver)
        {
            Vector3[] all = Points(receiver);
            float front = all.Max(p => p.z);
            at = WeaponProfiles.IsLmg(weapon)
                ? new Vector3(all.Min(p => p.x) - 0.05f, all.Max(p => p.y) - 0.03f, front - 0.17f)
                : new Vector3(-0.02f, all.Min(p => p.y) - 0.062f, front - 0.165f);
        }

        if (weapon == WeaponId.SawnOff) at = new Vector3(0f, 0.075f, 0.008f);
        g.load = true;
        g.loadPoint = toModel * at * m;
        log.AppendFormat("  {0} ({1}): bolt '{2}' about {3}, magazine '{4}', carries {5}, load at {6}\n", weapon, model.name, g.boltPart, g.boltAxis.ToString("F3"), g.magPart,
            g.round != null ? g.round.name : "nothing", at.ToString("F3"));
    }

    // Where the hands belong on the guns whose parts say so: round the pump of the
    // shotgun, on the wood ahead of the semi-auto's magazine, and high up on the
    // pistol's grip, just under its slide. Says how far the grips have moved (in
    // the model's own space).
    private static void FitHold(WeaponVisuals.HandGrips g, WeaponId weapon, float scale, Transform model, StringBuilder log, out Vector3 rightMoved, out Vector3 leftMoved)
    {
        rightMoved = leftMoved = Vector3.zero;
        weapon = AsFitted(weapon);
        g.pumpPart = "";
        Quaternion toModel = Quaternion.LookRotation(g.forward, g.up);
        Quaternion toGun = Quaternion.Inverse(toModel) * Quaternion.Inverse(model.rotation);
        MeshFilter[] parts = model.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null).ToArray();
        MeshFilter Part(params string[] names) => parts.FirstOrDefault(f => names.Any(n => f.name.EndsWith(n)));

        // The triangles' corners in the gun's own frame, in the model's units.
        Vector3[] Corners(MeshFilter f)
        {
            Vector3[] all = f.sharedMesh.vertices.Select(v => toGun * (f.transform.TransformPoint(v) - model.position) / Mathf.Max(1e-4f, model.lossyScale.x)).ToArray();
            return f.sharedMesh.triangles.Select(i => all[i]).ToArray();
        }

        // Where a plane across it cuts it.
        List<Vector3> Cut(MeshFilter f, int axis, float at)
        {
            var cut = new List<Vector3>();
            Vector3[] c = Corners(f);

            for (int i = 0; i < c.Length; i++)
            {
                Vector3 a = c[i], b = c[i % 3 == 2 ? i - 2 : i + 1];
                if (a[axis] < at != b[axis] < at) cut.Add(Vector3.Lerp(a, b, (at - a[axis]) / (b[axis] - a[axis])));
            }

            return cut;
        }

        Vector3 Middle(List<Vector3> points) => new Vector3((points.Min(p => p.x) + points.Max(p => p.x)) * 0.5f, (points.Min(p => p.y) + points.Max(p => p.y)) * 0.5f, (points.Min(p => p.z) + points.Max(p => p.z)) * 0.5f);

        if (WeaponProfiles.IsShotgun(weapon) && Part("_BarrelGuard") is MeshFilter pump)
        {
            g.pumpPart = pump.name;
            leftMoved = toModel * Middle(Corners(pump).ToList()) - g.leftGrip;
        }
        else if (weapon == WeaponId.SemiAutoRifle && Part("_Mag") is MeshFilter box && Part("_Receiver") is MeshFilter stock)
        {
            float z = Corners(box).Max(p => p.z) + 0.105f / scale;
            leftMoved = toModel * Middle(Cut(stock, 2, z)) - g.leftGrip;
        }
        else if (weapon == WeaponId.Pistol && Part("_Mag") is MeshFilter inGrip && Part("_Barrel") is MeshFilter slide)
        {
            // The hand is 8 cm wide: its middle half of that under the slide.
            float y = Corners(slide).Min(p => p.y) - 0.058f / scale;
            rightMoved = toModel * Middle(Cut(inGrip, 1, y)) - g.rightGrip;
        }

        // The palm against the underside of the longest part, the wood of a rifle or the jacket of
        // the Lewis gun: measured with its rear sight a rifle was held above its middle, and the
        // jacket is thicker than a hand.
        else if (weapon == WeaponId.BoltAction || weapon == WeaponId.K98k || weapon == WeaponId.Lmg || (weapon == WeaponId.Thompson && Part("_BarrelGuard") != null))
        {
            bool wood = weapon == WeaponId.Thompson;
            MeshFilter longest = wood ? Part("_BarrelGuard") : parts.Where(f => !System.Text.RegularExpressions.Regex.IsMatch(f.name, "_LOD[1-9]")).OrderByDescending(f => { Vector3[] c = Corners(f); return c.Max(p => p.z) - c.Min(p => p.z); }).First();
            float z = wood ? Corners(longest).Min(p => p.z) + 0.055f / scale : (Quaternion.Inverse(toModel) * g.leftGrip).z;
            List<Vector3> there = Cut(longest, 2, z);

            if (there.Count > 0)
            {
                float low = there.Min(p => p.y), high = there.Max(p => p.y);
                leftMoved = toModel * new Vector3((Quaternion.Inverse(toModel) * g.leftGrip).x, low + Mathf.Min((high - low) * 0.5f, GripDepth / scale), z) - g.leftGrip;
            }
        }

        else if (weapon == WeaponId.Mp18 && Part("_MP_18_01_LOD0") is MeshFilter body)
        {
            // On the wood, just behind where it ends and the barrel's jacket begins (the user):
            // there the underside steps up.
            float Under(float at) => Cut(body, 2, at).Select(p => p.y).DefaultIfEmpty(10f).Min();
            float z = (Quaternion.Inverse(toModel) * g.rightGrip).z + 0.16f / scale, wood = Under(z), end = z;
            while (end < z + 0.3f / scale && Under(end) < wood + 0.012f / scale) end += 0.004f / scale;
            float hold = end - 0.055f / scale;
            leftMoved = toModel * Middle(Cut(body, 2, hold)) - g.leftGrip;
            log.AppendFormat("  {0}: wood ends {1:0.000} m ahead of the right hand, left hand {2:0.000} m, moved {3}\n", weapon, (end - z) * scale + 0.16f, (hold - z) * scale + 0.16f, leftMoved.ToString("F3"));
        }

        else if (weapon == WeaponId.Thompson && Part("_Grip") is MeshFilter own)
        {
            float y = Corners(own).Max(p => p.y) - 0.05f / scale;
            rightMoved = toModel * Middle(Cut(own, 1, y)) - g.rightGrip;
        }

        g.leftGrip += leftMoved;
        g.rightGrip += rightMoved;

        // What moves by itself.
        var moving = new List<WeaponVisuals.MovingPart>();
        string Whole(MeshFilter f) => f.name.Replace("_LOD0", "");
        Bounds Box(MeshFilter f) { Vector3[] c = Corners(f); var box = new Bounds(c[0], Vector3.zero); foreach (Vector3 p in c) box.Encapsulate(p); return box; }

        if (parts.FirstOrDefault(f => f.name.EndsWith("_Trigger") || f.name.EndsWith("_Trigger_01_LOD0")) is MeshFilter trigger)
        {
            moving.Add(new WeaponVisuals.MovingPart { name = Whole(trigger), move = WeaponVisuals.PartMove.Trigger, back = 0.007f });
        }

        if ((WeaponProfiles.KindOf(weapon) == WeaponId.SemiAutoRifle || WeaponProfiles.IsSmg(weapon)) && Part("_Bolt", "_Slider_01_LOD0") is MeshFilter bolt)
        {
            moving.Add(new WeaponVisuals.MovingPart { name = Whole(bolt), move = WeaponVisuals.PartMove.Slide, back = WeaponProfiles.IsSmg(weapon) ? 0.05f : 0.075f });
        }
        else if (weapon == WeaponId.Pistol && Part("_Bolt") is MeshFilter knob && Part("_Bolt_Part") is MeshFilter block && Part("_Bolt_Part_2") is MeshFilter link)
        {
            Bounds a = Box(knob), b = Box(link), c = Box(block);
            float y = b.center.y;
            Vector3 At(float z) => toModel * new Vector3(0f, y, z);

            foreach ((MeshFilter part, WeaponVisuals.PartMove move) in new[] { (knob, WeaponVisuals.PartMove.ToggleKnob), (link, WeaponVisuals.PartMove.ToggleLink), (block, WeaponVisuals.PartMove.ToggleBlock) })
            {
                moving.Add(new WeaponVisuals.MovingPart { name = Whole(part), move = move, degrees = 68f, pivot = At(a.min.z + 0.01f), knee = At((a.max.z + b.min.z) * 0.5f), block = At((b.max.z + c.min.z) * 0.5f) });
            }
        }
        else if (weapon == WeaponId.M1911 && Part("_Slider_01_LOD0") is MeshFilter slider)
        {
            moving.Add(new WeaponVisuals.MovingPart { name = Whole(slider), move = WeaponVisuals.PartMove.Slide, back = 0.042f });
        }
        else if (weapon == WeaponId.C96)
        {
            foreach (string name in new[] { "_Slider_01_LOD0" })     // 02 is its hammer
            {
                if (!(Part(name) is MeshFilter piece)) continue;
                Bounds box = Box(piece);
                log.AppendFormat("    {0}: {1} long, at {2}\n", piece.name, (box.size * scale).ToString("F3"), (box.center * scale).ToString("F3"));
                moving.Add(new WeaponVisuals.MovingPart { name = Whole(piece), move = WeaponVisuals.PartMove.Slide, back = 0.03f });
            }
        }
        else if (WeaponProfiles.IsLmg(weapon))
        {
            if (Part("_Bolt") is MeshFilter handle) moving.Add(new WeaponVisuals.MovingPart { name = Whole(handle), move = WeaponVisuals.PartMove.Slide, back = 0.05f });

            if (Part("_Cover") is MeshFilter cover)
            {
                Bounds box = Box(cover);
                moving.Add(new WeaponVisuals.MovingPart { name = Whole(cover), move = WeaponVisuals.PartMove.Cover, degrees = 40f, pivot = toModel * new Vector3(0f, box.max.y - 0.03f, box.max.z - 0.01f) });
            }

            LewisParts(g, model, moving);

            foreach (string side in new[] { "_Bipod_Left", "_Bipod_Right" })
            {
                if (Part(side) is MeshFilter leg)
                {
                    Bounds box = Box(leg);
                    moving.Add(new WeaponVisuals.MovingPart { name = Whole(leg), move = WeaponVisuals.PartMove.Leg, degrees = 82f, pivot = toModel * new Vector3(0f, box.center.y, box.max.z - 0.02f) });
                }
            }
        }

        g.moving = moving.ToArray();
        log.AppendFormat("  {0} ({1}): moves {2}\n", weapon, model.name, string.Join(", ", moving.Select(part => part.name + " " + part.move)));

        if (leftMoved != Vector3.zero || rightMoved != Vector3.zero)
        {
            log.AppendFormat("  {0} ({1}): left hand moved {2} cm, right hand {3} cm, pump '{4}'\n", weapon, model.name,
                (Quaternion.Inverse(toModel) * leftMoved * scale * 100f).ToString("F1"), (Quaternion.Inverse(toModel) * rightMoved * scale * 100f).ToString("F1"), g.pumpPart);
        }
    }

    // Where a gun is carried at the hip, from its model's own place (the aim stays
    // exactly as tuned): the pistol lower, and these two near enough for the left
    // hand to reach the pump and the wood.
    private static void CarryAt(WeaponVisuals.WeaponModel entry)
    {
        Vector3 at = entry.modelOffset;

        switch (entry.weapon)
        {
            case WeaponId.Pistol: at.y = -0.03f; break;     // the other two: HoldLikeThePistol
            case WeaponId.Shotgun: at.z = -0.335f; break;
            case WeaponId.SemiAutoRifle: at.z = -0.22f; break;
            default: return;
        }

        // Out in front of him again to be loaded: not with its stock in his eye.
        if (entry.weapon == WeaponId.Shotgun) entry.grips.cantMove.z += 0.1f;

        entry.aimPosition -= Quaternion.Euler(entry.aimEuler) * (at - entry.modelOffset);
        entry.modelOffset = at;
    }

    // A shell in red paper with a brass foot, pointing forward: the pack's own is
    // black, and not to be seen against the gun.
    private static GameObject ShotShell()
    {
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(ShellPath);
        if (made != null) return made;

        Material Paint(string name, Color colour, float metal)
        {
            string path = "Assets/Data/Weapons/" + name + ".mat";
            Material paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (paint != null) return paint;
            paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
            paint.SetFloat("_Metallic", metal);
            paint.SetFloat("_Smoothness", metal > 0f ? 0.45f : 0.15f);
            AssetDatabase.CreateAsset(paint, path);
            return paint;
        }

        var root = new GameObject("ShotShell");

        void Tube(string name, Material paint, float from, float to, float across)
        {
            GameObject tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(tube.GetComponent<Collider>());
            tube.name = name;
            tube.transform.SetParent(root.transform, false);
            tube.transform.SetLocalPositionAndRotation(new Vector3(0f, 0f, (from + to) * 0.5f), Quaternion.Euler(90f, 0f, 0f));
            tube.transform.localScale = new Vector3(across, (to - from) * 0.5f, across);
            tube.GetComponent<Renderer>().sharedMaterial = paint;
        }

        Tube("Paper", Paint("Shell Paper", new Color(0.52f, 0.1f, 0.07f), 0f), -0.018f, 0.04f, 0.021f);
        Tube("Foot", Paint("Shell Brass", new Color(0.72f, 0.54f, 0.24f), 0.7f), -0.04f, -0.018f, 0.0225f);
        made = PrefabUtility.SaveAsPrefabAsset(root, ShellPath);
        Object.DestroyImmediate(root);
        return made;
    }

    // The end of a belt: a few rounds level from the hand to the feed, the rest
    // hanging from it, bullets forward.
    private static GameObject LmgBelt()
    {
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(BeltPath);
        if (made != null) return made;

        GameObject bullet = AssetDatabase.LoadAssetAtPath<GameObject>(BeltRound);
        var root = new GameObject("LmgBelt");
        Bounds round = bullet.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
        Quaternion forwards = round.size.y > round.size.z ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
        float width = round.size.x * 1.12f;
        Vector3 at = new Vector3(width * 3.5f, 0.02f, 0f);

        for (int i = 0; i < 18; i++)
        {
            GameObject one = Object.Instantiate(bullet, root.transform);
            one.name = "Round " + (i + 1);
            one.transform.SetLocalPositionAndRotation(at - forwards * round.center, forwards);
            float droop = Mathf.Clamp01((i - 4) / 5f) * 88f * Mathf.Deg2Rad;
            at += new Vector3(-Mathf.Cos(droop), -Mathf.Sin(droop), 0f) * width;
        }

        foreach (Collider solid in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(solid);

        made = PrefabUtility.SaveAsPrefabAsset(root, BeltPath);
        Object.DestroyImmediate(root);
        return made;
    }

    // Five rounds on a stripper clip, bullets forward: the pack's own pieces.
    private static GameObject RifleClip()
    {
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(RifleClipPath);
        if (made != null) return made;

        GameObject strip = AssetDatabase.LoadAssetAtPath<GameObject>(Packs4 + "WWII_Recon_B_Bullet Clip.prefab");
        GameObject bullet = AssetDatabase.LoadAssetAtPath<GameObject>(Packs4 + "WWII_Bullet_Recon_B.prefab");
        var root = new GameObject("RifleClip");
        Bounds round = bullet.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
        Quaternion forwards = round.size.y > round.size.z ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
        float length = Mathf.Max(round.size.y, round.size.z);
        Object.Instantiate(strip, new Vector3(0f, 0f, -length * 0.5f), Quaternion.identity, root.transform).name = "Strip";

        for (int i = 0; i < 5; i++)
        {
            GameObject one = Object.Instantiate(bullet, root.transform);
            one.name = "Round " + (i + 1);
            one.transform.SetLocalPositionAndRotation(new Vector3(0f, (i - 2) * 0.0145f, 0f) - forwards * round.center, forwards);
        }

        foreach (Collider solid in root.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(solid);

        made = PrefabUtility.SaveAsPrefabAsset(root, RifleClipPath);
        Object.DestroyImmediate(root);
        return made;
    }

    // Just the hands: fits them, and renders hold-fp.png and reload-world.png.
    public static void SetUpHoldFromCommandLine()
    {
        var log = new StringBuilder("[Reload]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        BoltActionRifle rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();
        FitReloads(visuals, rifle, log);
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        ReloadPreviews(visuals, rifle, log, true);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        FirstPersonPreviews(visuals, log, true);
        Debug.Log(log.ToString());
    }

    // How he carries each gun while he runs and climbs (FirstPersonView.Carry): carry-fp.png.
    public static void CarryFromCommandLine()
    {
        var log = new StringBuilder("[Carry]\n");
        showCarry = true;
        ReloadPreviews(AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath), AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>(), log, false,
            WeaponId.BoltAction, WeaponId.ScopedBoltAction, WeaponId.SemiAutoRifle, WeaponId.Shotgun, WeaponId.Lmg, WeaponId.Mg08, WeaponId.Mg42, WeaponId.Pistol);
        showCarry = false;
        Debug.Log(log.ToString());
    }

    private static bool showCarry, showCharge; // showCharge: at rest, running with the bayonet, into the man, out again

    // Only the guns the environment variable GUN names (Mp18,Thompson): where the hands hold
    // them, every other one stays exactly as it is. <gun>-hip.png and -aim.png are what he sees
    // himself, with -before as it was.
    public static void HoldOneFromCommandLine()
    {
        var log = new StringBuilder("[Hold]\n");
        WeaponId[] guns = System.Environment.GetEnvironmentVariable("GUN").Split(',').Select(n => (WeaponId)System.Enum.Parse(typeof(WeaponId), n)).ToArray();
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        BoltActionRifle rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();
        ReloadPreviews(visuals, rifle, new StringBuilder(), false, guns);
        foreach (WeaponId gun in guns) foreach (string how in new[] { "-hip", "-aim" }) File.Copy("Builds/soldier-shots/" + gun.ToString().ToLowerInvariant() + how + ".png", "Builds/soldier-shots/" + gun.ToString().ToLowerInvariant() + how + "-before.png", true);

        // A new scene throws away what nothing refers to.
        visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();
        WeaponVisuals anew = Object.Instantiate(visuals);
        FitReloads(anew, rifle, log);
        visuals.models = visuals.models.Select(e => guns.Contains(e.weapon) ? anew.Get(e.weapon) : e).ToArray();
        visuals.worldWeapons = visuals.worldWeapons.Select(e => guns.Contains(e.weapon) ? anew.worldWeapons.First(n => n.weapon == e.weapon && n.team == e.team) : e).ToArray();
        if (guns.Contains(WeaponId.BoltAction)) visuals.defaultGrips = anew.defaultGrips;
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        ReloadPreviews(visuals, rifle, log, false, guns);
        Debug.Log(log.ToString());
        Finished();
    }

    public static void SetUpReloadsFromCommandLine()
    {
        var log = new StringBuilder("[Reload]\n");
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        BoltActionRifle rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();

        FitReloads(visuals, rifle, log);
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        ReloadPreviews(visuals, rifle, log);
        Debug.Log(log.ToString());
    }

    // After the grips: where each gun is loaded, and what moves on it.
    private static void FitReloads(WeaponVisuals visuals, BoltActionRifle rifle, StringBuilder log)
    {
        // The LMGs in the hands others see.
        foreach (WeaponId gun in ((WeaponId[])System.Enum.GetValues(typeof(WeaponId))).Where(WeaponProfiles.IsLmg))
        {
            WeaponVisuals.WeaponModel lmg = visuals.Get(gun);
            WeaponVisuals.WorldWeapon seen = visuals.GetWorld(gun, Team.AlliedPowers);

            if (lmg == null || seen == null || lmg.model != seen.model)
            {
                continue;
            }

            lmg.grips.rightGrip = seen.grips.rightGrip;
            lmg.grips.rightOffset = seen.grips.rightOffset;
            lmg.grips.rightEuler = seen.grips.rightEuler;
            lmg.grips.leftHand = seen.grips.leftHand;
            lmg.grips.leftGrip = seen.grips.leftGrip;
            lmg.grips.leftOffset = seen.grips.leftOffset;
            lmg.grips.leftEuler = seen.grips.leftEuler;
        }

        foreach (WeaponVisuals.WeaponModel entry in visuals.models)
        {
            if (entry != null && entry.model != null && entry.grips != null && entry.grips.valid)
            {
                FitHold(entry.grips, entry.weapon, entry.modelScale, entry.model.transform, log, out _, out _);
                FitReload(entry.grips, entry.weapon, entry.modelScale, entry.model.transform, log);
                CarryAt(entry);
            }
        }

        FitHold(visuals.defaultGrips, WeaponId.BoltAction, 1f, rifle.weaponHolder, log, out _, out _);
        FitReload(visuals.defaultGrips, WeaponId.BoltAction, 1f, rifle.weaponHolder, log);

        // How big his hand bones are drawn.
        GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AlliedSoldier));
        Transform handBone = man.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith("RightHand"));
        float boneScale = handBone.lossyScale.x;
        Object.DestroyImmediate(man);
        log.AppendFormat("  hand bones at scale {0:0.000}\n", boneScale);

        foreach (WeaponVisuals.WorldWeapon entry in visuals.worldWeapons)
        {
            if (entry != null && entry.model != null && entry.grips != null && entry.grips.valid)
            {
                // Its size in the world: gripScale is in the hand bone's units.
                float size = entry.gripScale * boneScale;
                FitHold(entry.grips, entry.weapon, size, entry.model.transform, log, out Vector3 right, out Vector3 left);
                entry.leftHandPosition += left;
                entry.gripPosition -= Quaternion.Euler(entry.gripEuler) * right * entry.gripScale;
                FitReload(entry.grips, entry.weapon, 1f, entry.model.transform, log);
            }
        }

        FitBayonets(visuals, rifle, log);
    }

    // hold: only what others see of the guns SetUpHold is about, and the pump. only:
    // just these guns.
    private static void ReloadPreviews(WeaponVisuals visuals, BoltActionRifle rifle, StringBuilder log, bool hold = false, params WeaponId[] only)
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = Vector3.one * 100f;
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.42f, 0.36f) };

        float[] times = showCharge ? new[] { 0f, 0.5f, 1.05f, 1.3f, 1.75f } : showCarry ? new[] { 0f, 0.5f, 1f, 1.5f, 2f } : new[] { 0.16f, 0.32f, 0.46f, 0.56f, 0.63f, 0.86f };
        WeaponId[] weapons = { WeaponId.BoltAction, WeaponId.ScopedBoltAction, WeaponId.SemiAutoRifle, WeaponId.Shotgun, WeaponId.Lmg, WeaponId.Pistol };
        if (hold) weapons = new[] { WeaponId.SemiAutoRifle, WeaponId.Shotgun, WeaponId.Pistol };
        if (only.Length > 0) weapons = only;

        // What others see.
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);

        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            skin.forceMatrixRecalculationPerRender = true;
        }

        var shots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();

        foreach (WeaponId weapon in weapons)
        {
            WeaponProfile profile = WeaponProfiles.Get(weapon);
            float worst = 0f, worstAt = 0f;

            foreach (float t in times)
            {
                shots.Add((() =>
                {
                    WeaponVisuals.WorldWeapon world = visuals.GetWorld(weapon, Team.AlliedPowers);
                    if (t == times[0]) Carry(visuals, soldier, new Loadout { primary = world });

                    for (float at = t == times[0] ? 0.02f : t; at <= (t == times[0] ? 0.98f : t); at += 0.04f)
                    {
                        PoseReload(at);
                        float bend = WristBend(soldier.animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), soldier.animator.GetBoneTransform(HumanBodyBones.LeftHand));
                        if (bend > worst) { worst = bend; worstAt = at; }
                    }

                    PoseReload(t);
                    if (t == times[0]) log.AppendFormat("  {0}, world: left wrist bent at most {1:0} degrees (at {2:0.00})\n", weapon, worst, worstAt);

                    void PoseReload(float at) => soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, world.stance, 1, HeldAction.Reload, at,
                        HeldActionRules.ReloadStrokes(3, profile.shellByShellReload), profile.fireMode == WeaponFireMode.BoltAction);
                }, () => (new Vector3(0.35f, 1.5f, 1.75f), new Vector3(0f, 1.15f, 0.2f))));
            }
        }

        foreach ((WeaponId weapon, bool aim, HeldAction act, float t) in only.Length > 0 ? only.SelectMany(o => new[] { (o, false, HeldAction.None, 0f), (o, true, HeldAction.None, 0f) }).ToArray() : new[] { (WeaponId.SemiAutoRifle, false, HeldAction.None, 0f), (WeaponId.SemiAutoRifle, true, HeldAction.None, 0f),
            (WeaponId.Shotgun, true, HeldAction.None, 0f), (WeaponId.Shotgun, true, HeldAction.Pump, 0.45f), (WeaponId.Pistol, true, HeldAction.None, 0f), (WeaponId.Pistol, false, HeldAction.None, 0f) })
        {
            shots.Add((() =>
            {
                WeaponVisuals.WorldWeapon world = visuals.GetWorld(weapon, Team.AlliedPowers);
                Carry(visuals, soldier, new Loadout { primary = world });
                soldier.Pose(Vector2.zero, aim, 0f, 0f, null, 0f, world.stance, 1, act, t);
            }, () => only.Length > 0 ? (new Vector3(-2.6f, 1.6f, 1.6f), new Vector3(0f, 1.15f, 0.4f)) : (new Vector3(-1.5f, 1.55f, 1.1f), new Vector3(0f, 1.25f, 0.3f))));
        }

        // On his back.
        foreach (WeaponId weapon in only)
        {
            foreach (float side in new[] { -0.5f, 1.4f })
            {
                shots.Add((() =>
                {
                    Carry(visuals, soldier, new Loadout { primary = visuals.GetWorld(weapon, Team.AlliedPowers) });
                    soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Kit, 4);
                }, () => (new Vector3(side, 1.7f, -2.4f), new Vector3(0f, 1.1f, 0f))));
            }
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        if (!showCarry && !showCharge) Sheet("Builds/soldier-shots", hold ? "hold-world" : "reload-world", times.Length, shots.ToArray());
        Object.DestroyImmediate(soldier.root);
        if (hold) return;

        // His own view.
        var eye = new GameObject("Eye");
        eye.transform.position = new Vector3(0f, 1.6f, 0f);
        Camera cam = eye.AddComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
        var motion = new GameObject("ViewMotion").transform;
        motion.SetParent(eye.transform, false);
        const int width = 480, height = 300;
        var sheet = new Texture2D(width * times.Length, height * weapons.Length, TextureFormat.RGB24, false);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;

        for (int w = 0; w < weapons.Length; w++)
        {
            WeaponProfile profile = WeaponProfiles.Get(weapons[w]);
            WeaponVisuals.WeaponModel entry = visuals.Get(weapons[w]);
            GameObject holder = Object.Instantiate(rifle.weaponHolder.gameObject, motion);
            holder.transform.SetLocalPositionAndRotation(rifle.weaponHolder.localPosition, rifle.weaponHolder.localRotation);
            Vector3 cameraScale = rifle.playerCamera.transform.lossyScale;
            holder.transform.localScale = new Vector3(rifle.weaponHolder.lossyScale.x / cameraScale.x, rifle.weaponHolder.lossyScale.y / cameraScale.y, rifle.weaponHolder.lossyScale.z / cameraScale.z);
            Transform model = holder.transform;

            if (entry != null && entry.model != null)
            {
                foreach (Renderer part in holder.GetComponentsInChildren<Renderer>()) part.enabled = false;
                model = Object.Instantiate(entry.model, holder.transform).transform;
                model.SetLocalPositionAndRotation(entry.modelOffset, Quaternion.identity);
                model.localScale = Vector3.one * entry.modelScale;
                WeaponVisuals.Dress(model.gameObject, entry);
            }

            Bayonet.Fix(model, entry != null && entry.model != null ? entry.grips : visuals.defaultGrips, w % 2 == 0 ? Team.AlliedPowers : Team.CentralPowers);
            GameObject armsRoot = Object.Instantiate(visuals.alliedArms, eye.transform);
            armsRoot.transform.SetLocalPositionAndRotation(visuals.armsPosition, Quaternion.identity);
            FirstPersonView.Arms arms = FirstPersonView.Arms.Wrap(armsRoot);
            var held = new FirstPersonView.Held
            {
                model = model, weapon = true,
                grips = entry != null && entry.model != null ? entry.grips : visuals.defaultGrips,
                stance = WeaponProfiles.IsPistol(weapons[w]) ? HeldStance.Pistol : HeldStance.Rifle
            };

            foreach (SkinnedMeshRenderer skin in armsRoot.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;

            cam.fieldOfView = profile.hipFieldOfView > 0f ? profile.hipFieldOfView : rifle.hipFieldOfView;
            float worst = 0f, worstAt = 0f;

            void PoseAt(float t)
            {
                motion.localPosition = Vector3.zero;
                motion.localRotation = Quaternion.identity;
                HeldPose pose = HeldActionRules.Evaluate(HeldAction.Reload, t, HeldActionRules.ReloadStrokes(3, profile.shellByShellReload),
                    profile.fireMode == WeaponFireMode.BoltAction, held.grips.HasMagazine);
                pose = held.grips.Canted(pose);
                Vector3 shift = Vector3.zero, turned = Vector3.zero;

                if (showCharge)
                {
                    pose = t > 1f ? HeldActionRules.Evaluate(HeldAction.Thrust, t - 1f) : HeldActionRules.Evaluate(HeldAction.Charge, t);
                    shift = (FirstPersonView.ChargeShift + Vector3.forward * pose.z) * pose.level;
                    turned = FirstPersonView.ChargeAngles * pose.level;
                }
                else if (showCarry)
                {
                    pose = default;
                    FirstPersonView.Carry(held.stance, Mathf.Clamp01(t), Mathf.Clamp01(t - 1f), out shift, out turned);
                    if (t > 1f) FirstPersonView.Carry(held.stance, 0f, t - 1f, out shift, out turned);
                }

                FirstPersonView.PlaceMotionRoot(motion, held, pose, shift, turned);
                SettleArms(arms, held.stance, held.grips.leftHand || Mathf.Max(pose.leftToLoad, pose.leftToPouch) > 0.5f);
                FirstPersonView.PoseArms(arms, held, pose, cam.transform, 0.085f, 0.03f);
            }

            for (float t = 0.02f; t < 1f; t += 0.06f)
            {
                PoseAt(t);
                float bend = WristBend(arms.leftLower, arms.leftHand);
                if (bend > worst) { worst = bend; worstAt = t; }
            }

            log.AppendFormat("  {0}, own view: left wrist bent at most {1:0} degrees (at {2:0.00})\n", weapons[w], worst, worstAt);

            foreach (bool aim in new[] { true, false })
            {
                holder.transform.localPosition = aim ? (entry != null ? entry.aimPosition : rifle.aimWeaponLocalPosition) : rifle.weaponHolder.localPosition;
                holder.transform.localRotation = aim ? Quaternion.Euler(entry != null ? entry.aimEuler : rifle.aimWeaponLocalRotation) : rifle.weaponHolder.localRotation;
                // The Sentry's, held low, are the ones whose place in his view counts as he aims.
                cam.fieldOfView = aim && held.grips.fromAbove ? EliteRules.Get(EliteKind.Sentry).GunView : profile.hipFieldOfView > 0f ? profile.hipFieldOfView : rifle.hipFieldOfView;
                PoseAt(0f);
                log.AppendFormat("    {0}:{1}{2}\n", aim ? "aimed" : "at rest", Reach(arms, held), Miss(arms, held, default));
                if (held.grips.fromAbove) log.AppendFormat("      left shoulder {0}, elbow {1}, hand {2}\n", cam.transform.InverseTransformPoint(arms.leftUpper.position).ToString("F2"), cam.transform.InverseTransformPoint(arms.leftLower.position).ToString("F2"), cam.transform.InverseTransformPoint(arms.leftHand.position).ToString("F2"));

                if ((WeaponProfiles.IsLmg(weapons[w]) || only.Length > 0) && !showCarry)
                {
                    cam.Render();
                    RenderTexture.active = rt;
                    var one = new Texture2D(width, height, TextureFormat.RGB24, false);
                    one.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    File.WriteAllBytes("Builds/soldier-shots/" + weapons[w].ToString().ToLowerInvariant() + "-" + (aim ? "aim" : "hip") + ".png", one.EncodeToPNG());
                    Object.DestroyImmediate(one);
                }
            }

            PoseAt(0.68f);
            float arm = Vector3.Distance(arms.leftUpper.position, arms.leftLower.position) + Vector3.Distance(arms.leftLower.position, arms.leftHand.position);
            WeaponVisuals.HandGrips.Hand(held.grips.loadPoint, held.grips.loadOffset, held.grips.loadEuler, model.position, model.rotation, model.lossyScale.x, out Vector3 wrist, out _);
            log.AppendFormat("    loading point from the eye {0}, reach {1:0.00}\n", cam.transform.InverseTransformPoint(wrist).ToString("F2"), Vector3.Distance(arms.leftUpper.position, wrist) / arm);

            for (int i = 0; i < times.Length; i++)
            {
                PoseAt(times[i]);
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, width, height), i * width, (weapons.Length - 1 - w) * height);
            }

            Object.DestroyImmediate(armsRoot);
            Object.DestroyImmediate(holder);
        }

        sheet.Apply();
        File.WriteAllBytes("Builds/soldier-shots/" + (showCharge ? "charge" : showCarry ? "carry" : "reload") + "-fp.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
    }

    // Between the forearm and the fingers: a wrist gives about 70 degrees.
    private static float WristBend(Transform forearm, Transform hand)
    {
        return Vector3.Angle(hand.position - forearm.position, hand.rotation * Vector3.up);
    }
}
