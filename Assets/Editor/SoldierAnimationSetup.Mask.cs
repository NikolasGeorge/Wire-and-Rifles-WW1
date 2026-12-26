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

    // Only the British mask, and whoever PORTRAIT names with his on (portrait.png).
    public static void TuckMaskFromCommandLine()
    {
        var log = new StringBuilder("[Mask]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        kit.Get(Team.AlliedPowers).gasMask = MaskOf(Team.AlliedPowers);
        CutMaskStraps(log);
        TuckMask(kit, log);
        Debug.Log(log.ToString());
        PortraitFromCommandLine();
    }

    // The pack's British mask stood out like wings beside his cheeks, up to 3.5 cm (the user): each height of it is
    // drawn in to a little more than his face is wide there, never into it; the glasses go in as they are, a little smaller.
    private const float MaskStandsOff = 0.009f, GlassSize = 0.88f, GlassIn = 0.0045f;

    // How much of all that: 0 = the pack's mask, 1 = close to his face. Half way is the user's pick.
    private const float MaskDrawnIn = 0.5f;

    private static void SlimMask(GameObject mask)
    {
        GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AlliedSoldier));
        man.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var head = new System.Collections.Generic.List<MeshCollider>();

        foreach (SkinnedMeshRenderer skin in man.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s => s.name.Contains("LOD0")))
        {
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            MeshCollider solid = new GameObject("Surface").AddComponent<MeshCollider>();
            solid.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            solid.transform.localScale = skin.transform.lossyScale;
            solid.sharedMesh = baked;
            head.Add(solid);
        }

        Transform helmet = man.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
        mask.transform.SetPositionAndRotation(helmet.position, helmet.rotation);
        mask.transform.localScale = helmet.lossyScale;
        Physics.SyncTransforms();

        // How far his head reaches to the side at this height and depth, 0 = there is nothing of him.
        float Side(float y, float z, float side)
        {
            float most = 0f;
            foreach (MeshCollider solid in head)
                if (solid.Raycast(new Ray(new Vector3(side * 0.4f, y, z), Vector3.left * side), out RaycastHit hit, 0.4f)) most = Mathf.Max(most, hit.point.x * side);
            return most;
        }

        MeshFilter[] levels = mask.GetComponentsInChildren<MeshFilter>(true);
        Vector3[] near = levels[0].sharedMesh.vertices.Select(v => levels[0].transform.TransformPoint(v)).ToArray();
        const int rows = 32;
        float low = near.Min(p => p.y), high = near.Max(p => p.y);
        float RowY(int r) => Mathf.Lerp(low, high, r / (rows - 1f));
        var his = new float[rows];
        var its = new float[rows];

        for (int r = rows - 1; r >= 0; r--)
        {
            // His cheek, before the ear.
            for (int k = 0; k < 6; k++) his[r] = Mathf.Max(his[r], Mathf.Max(Side(RowY(r), 0.05f + k * 0.01f, 1f), Side(RowY(r), 0.05f + k * 0.01f, -1f)));
            float reach = (high - low) / (rows - 1f) * 1.2f;
            its[r] = near.Where(p => Mathf.Abs(p.y - RowY(r)) <= reach).Select(p => Mathf.Abs(p.x)).DefaultIfEmpty(0f).Max();
        }

        var share = new float[rows];
        for (int r = 0; r < rows; r++) share[r] = its[r] > 0f ? Mathf.Clamp((his[r] + MaskStandsOff) / its[r], 0.72f, 1f) : 1f;
        for (int pass = 0; pass < 3; pass++) share = share.Select((s, r) => (share[Mathf.Max(0, r - 1)] + s * 2f + share[Mathf.Min(rows - 1, r + 1)]) / 4f).ToArray();

        float At(float[] of, float y) { float r = Mathf.Clamp01((y - low) / (high - low)) * (rows - 1); int a = Mathf.Min(rows - 2, (int)r); return Mathf.Lerp(of[a], of[a + 1], r - a); }
        var log = new StringBuilder("[Mask] slimmer, by height: ");
        for (int r = 0; r < rows; r += 3) log.AppendFormat("{0:0.000} m head {1:0.000} mask {2:0.000} x {3:0.00}; ", RowY(r), his[r], its[r], share[r]);

        Vector3[] glass = levels[0].sharedMesh.GetTriangles(1).Distinct().Select(i => near[i]).Where(p => p.x > 0f).ToArray();
        var pane = new Bounds(glass[0], Vector3.zero);
        foreach (Vector3 p in glass) pane.Encapsulate(p);

        for (int level = 0; level < levels.Length; level++)
        {
            Mesh slim = Object.Instantiate(levels[level].sharedMesh);
            slim.name = "GasMaskSlim_AlliedPowers_" + level;
            Vector3[] at = slim.vertices;

            for (int v = 0; v < at.Length; v++)
            {
                Vector3 p = levels[level].transform.TransformPoint(at[v]);
                float wide = Mathf.Abs(p.x), side = Mathf.Sign(p.x), all = Mathf.Max(0.001f, At(its, p.y));
                float drawn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.1f, 0.8f, wide / all)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.045f, p.z));
                float narrow = wide * Mathf.Lerp(1f, At(share, p.y), drawn), up = p.y;

                // The glasses and their rims keep their shape.
                float off = p.z > 0.09f ? new Vector2(wide - pane.center.x, p.y - pane.center.y).magnitude / pane.extents.x : 9f;
                float rigid = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.32f, 1.9f, off));
                narrow = Mathf.Lerp(narrow, pane.center.x - GlassIn + (wide - pane.center.x) * GlassSize, rigid);
                up = Mathf.Lerp(up, pane.center.y + (p.y - pane.center.y) * GlassSize, rigid);

                float skin = Side(p.y, p.z, side);
                if (wide >= skin) narrow = Mathf.Max(narrow, Mathf.Min(wide, skin + 0.004f));
                p.x = side * Mathf.Lerp(wide, narrow, MaskDrawnIn);
                p.y = Mathf.Lerp(p.y, up, MaskDrawnIn);
                at[v] = levels[level].transform.InverseTransformPoint(p);
            }

            slim.vertices = at;
            slim.RecalculateBounds();
            string path = "Assets/Data/FirstPerson/" + slim.name + ".asset";
            Mesh made = AssetDatabase.LoadAssetAtPath<Mesh>(path);

            if (made == null)
            {
                AssetDatabase.CreateAsset(slim, path);
                made = slim;
            }
            else
            {
                MoveInto(made, slim);
                Object.DestroyImmediate(slim);
            }

            levels[level].sharedMesh = made;
        }

        mask.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        mask.transform.localScale = Vector3.one;
        foreach (MeshCollider solid in head) Object.DestroyImmediate(solid.gameObject);
        Object.DestroyImmediate(man);
        Debug.Log(log.ToString());
    }

    // The same mesh with its points elsewhere. CopySerialized alone leaves the old one on the screen till the next start.
    private static void MoveInto(Mesh made, Mesh from)
    {
        if (made.vertexCount != from.vertexCount) EditorUtility.CopySerialized(from, made);
        made.vertices = from.vertices;
        made.RecalculateBounds();
        EditorUtility.SetDirty(made);
    }

    // The British elites' brims sit lower than the pack's helmet, and the top corners of the mask came up
    // through them: whatever is above a brim is drawn down to just under it, one mask for all three hats.
    private static void TuckMask(SoldierKit kit, StringBuilder log)
    {
        const float under = 0.003f;
        SoldierKit.Side side = kit.Get(Team.AlliedPowers);
        var hats = new System.Collections.Generic.List<(string name, MeshCollider solid)>();

        // In the helmet's own axes, which are the mask's too (SoldierKit.FitMask).
        foreach (SoldierKit.Item item in side.elites.Where(i => i.place == SoldierKit.Place.ForHelmet && i.prefab != null && EliteRules.MaskOf(i.elite) == MaskUse.Own))
        {
            GameObject hat = Object.Instantiate(item.prefab);
            hat.transform.SetPositionAndRotation(item.position, Quaternion.Euler(item.euler));
            hat.transform.localScale = Vector3.one * item.scale;
            LODGroup levels = hat.GetComponentInChildren<LODGroup>();
            foreach (MeshFilter part in levels != null ? levels.GetLODs()[0].renderers.Where(r => r != null).Select(r => r.GetComponent<MeshFilter>()) : hat.GetComponentsInChildren<MeshFilter>())
            {
                MeshCollider solid = part.gameObject.AddComponent<MeshCollider>();
                solid.sharedMesh = part.sharedMesh;
                hats.Add((item.elite + " " + item.name, solid));
            }
        }

        Physics.SyncTransforms();
        GameObject mask = Object.Instantiate(side.gasMask);
        mask.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        MeshFilter[] all = mask.GetComponentsInChildren<MeshFilter>(true);
        side.gasMaskLow = new Mesh[all.Length];

        for (int level = 0; level < all.Length; level++)
        {
            Mesh low = Object.Instantiate(all[level].sharedMesh);
            low.name = "GasMaskLow_" + side.team + "_" + level;
            Vector3[] at = low.vertices;
            int moved = 0;
            float most = 0f;

            for (int v = 0; v < at.Length; v++)
            {
                Vector3 p = all[level].transform.TransformPoint(at[v]);
                Vector3 outward = new Vector3(p.x, 0f, p.z).normalized;
                float ceiling = float.MaxValue;

                foreach ((string _, MeshCollider solid) in hats)
                foreach (float further in new[] { 0f, 0.006f, 0.014f })
                {
                    Vector3 from = new Vector3(p.x, solid.bounds.min.y - 0.05f, p.z) + outward * further;
                    if (solid.Raycast(new Ray(from, Vector3.up), out RaycastHit brim, 0.5f)) ceiling = Mathf.Min(ceiling, brim.point.y - under);
                }

                if (p.y <= ceiling) continue;

                moved++;
                most = Mathf.Max(most, p.y - ceiling);
                p.y = ceiling;
                at[v] = all[level].transform.InverseTransformPoint(p);
            }

            low.vertices = at;
            low.RecalculateBounds();
            log.AppendFormat("{0}: {1} of {2} points drawn down, {3:0.0} cm at most, under {4}\n", low.name, moved, at.Length, most * 100f, string.Join(", ", hats.Select(h => h.name)));
            string path = "Assets/Data/FirstPerson/" + low.name + ".asset";
            Mesh made = AssetDatabase.LoadAssetAtPath<Mesh>(path);

            if (made == null)
            {
                AssetDatabase.CreateAsset(low, path);
                made = low;
            }
            else
            {
                MoveInto(made, low);
                Object.DestroyImmediate(low);
            }

            side.gasMaskLow[level] = made;
        }

        Object.DestroyImmediate(mask);
        foreach (GameObject hat in hats.Select(h => h.solid.transform.root.gameObject).Distinct().ToArray()) Object.DestroyImmediate(hat);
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
