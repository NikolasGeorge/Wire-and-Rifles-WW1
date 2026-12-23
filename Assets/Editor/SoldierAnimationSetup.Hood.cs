using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The sniper's hood (Scout): sacking pulled over his head and down onto his
// collar, sewn over with bits of rag, open from his brow to his chin so that the
// gas mask goes on under it. None of the packs has one, so it is made here, round the
// soldier's own head: Assets/Prefabs/Equipment/SniperHood_<tag>. Its colours are
// the three materials beside it: the uniform's own cloth, and rags a shade darker and
// lighter; made once, after that yours to change. It goes over his hat (ScoutHat).
public static partial class SoldierAnimationSetup
{
    private const int HoodRound = 16;   // sides
    private const int HoodOpen = 2;     // of them left open either side of his nose
    private const float HoodLoose = 0.02f;

    private static GameObject SniperHood(Team team, string tag, GameObject man, Animator animator, GameObject hat)
    {
        Transform helmet = man.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
        float neck = animator.GetBoneTransform(HumanBodyBones.Neck).position.y;
        var points = new List<Vector3>();

        foreach (SkinnedMeshRenderer skin in man.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s => s.name.Contains("LOD0")))
        {
            var baked = new Mesh();
            skin.BakeMesh(baked);
            Matrix4x4 world = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            points.AddRange(baked.vertices.Select(v => world.MultiplyPoint3x4(v)).Where(p => p.y > neck - 0.12f && Mathf.Abs(p.x) < 0.24f));
            Object.DestroyImmediate(baked);
        }

        Vector3[] head = points.Where(p => p.y > neck + 0.05f).ToArray();
        float top = head.Max(p => p.y);
        var centre = new Vector3(0f, top - 0.125f, (head.Min(p => p.z) + head.Max(p => p.z)) * 0.5f);
        // What it is pulled over: his head and the woollen cap on it.
        Vector3[] under = head.Concat(hat.GetComponentInChildren<MeshFilter>().sharedMesh.vertices.Select(v => helmet.TransformPoint(v))).ToArray();
        var random = new System.Random(1917);
        float Rand(float from, float to) => from + (float)random.NextDouble() * (to - from);

        // How far his head reaches this way.
        float Reach(Vector3 way)
        {
            float far = 0.08f;

            foreach (Vector3 p in under)
            {
                Vector3 from = p - centre;
                if (Vector3.Dot(from.normalized, way) > 0.86f) far = Mathf.Max(far, Vector3.Dot(from, way));
            }

            return Mathf.Min(far, 0.17f) + HoodLoose;
        }

        // From the top down: over the crown, then hanging past his ears and
        // spreading over his collar.
        float[] up = { 90f, 62f, 34f, 8f };
        float[] hang = { 0.35f, 0.7f, 1f };
        int rows = up.Length + hang.Length;
        var at = new Vector3[rows, HoodRound];
        float bottom = neck - 0.045f;

        for (int c = 0; c < HoodRound; c++)
        {
            float round = c * 360f / HoodRound;
            Vector3 out1 = Quaternion.Euler(0f, round, 0f) * Vector3.forward;
            float behind = 0.5f - 0.5f * out1.z;

            for (int r = 0; r < up.Length; r++)
            {
                Vector3 way = Quaternion.Euler(0f, round, 0f) * Quaternion.Euler(-up[r], 0f, 0f) * Vector3.forward;
                at[r, c] = centre + way * Reach(way);
            }

            // It comes to a blunt point at the back, and stands off his brow.
            at[0, c] += new Vector3(0f, 0.006f, -0.035f);
            at[1, c] += Vector3.back * 0.018f * behind;
            at[2, c] += out1 * (c <= HoodOpen || c >= HoodRound - HoodOpen ? 0.022f : 0f);

            Vector3 side = at[up.Length - 1, c];
            float from = new Vector2(side.x - centre.x, side.z - centre.z).magnitude;

            for (int r = 0; r < hang.Length; r++)
            {
                float y = Mathf.Lerp(side.y, bottom, hang[r]) + (r == hang.Length - 1 ? Rand(-0.022f, 0.016f) : 0f);
                float body = 0.08f;

                foreach (Vector3 p in points)
                {
                    Vector3 off = new Vector3(p.x - centre.x, 0f, p.z - centre.z);
                    if (Mathf.Abs(p.y - y) < 0.03f && Vector3.Dot(off.normalized, out1) > 0.9f) body = Mathf.Max(body, Vector3.Dot(off, out1));
                }

                // Gathered in at his neck.
                float wide = Mathf.Clamp(body + HoodLoose, from * (r == 1 ? 0.86f : 0.95f), r == 1 ? 0.135f : 0.185f);
                at[up.Length + r, c] = new Vector3(centre.x, y, centre.z) + out1 * wide;
            }
        }

        var corners = new List<Vector3>();
        var faces = new[] { new List<int>(), new List<int>(), new List<int>() };

        // Flat, and seen from both sides.
        void Face(int material, params Vector3[] p)
        {
            foreach (bool back in new[] { false, true })
            {
                int first = corners.Count;
                corners.AddRange(back ? p.Reverse() : p);
                for (int i = 2; i < p.Length; i++) faces[material].AddRange(new[] { first, first + i - 1, first + i });
            }
        }

        bool Open(int r, int c) => r >= 2 && r < rows - 2 && (c < HoodOpen || c >= HoodRound - HoodOpen);

        for (int r = 0; r + 1 < rows; r++)
        {
            for (int c = 0; c < HoodRound; c++)
            {
                if (Open(r, c)) continue;
                int next = (c + 1) % HoodRound;

                if (r == 0)
                {
                    Vector3 point = Enumerable.Range(0, HoodRound).Select(i => at[0, i]).Aggregate((a, b) => a + b) / HoodRound;
                    Face(0, point, at[1, next], at[1, c]);
                }
                else
                {
                    Face(0, at[r, c], at[r, next], at[r + 1, next]);
                    Face(0, at[r, c], at[r + 1, next], at[r + 1, c]);
                }
            }
        }

        // Rags, sewn on in rows like shingles, each over the next.
        for (int i = 0; i < 110; i++)
        {
            int r = 1 + i % 5, c = random.Next(HoodRound);
            if (Open(r, c)) continue;
            int next = (c + 1) % HoodRound;
            float across = Rand(0.15f, 0.85f), along = Rand(0f, 0.95f);
            Vector3 On(float a, float down)
            {
                int row = Mathf.Min(r + Mathf.FloorToInt(down), rows - 2);
                float share = r + down - row;
                Vector3 p = Vector3.LerpUnclamped(Vector3.Lerp(at[row, c], at[row, next], a), Vector3.Lerp(at[row + 1, c], at[row + 1, next], a), share);
                return p;
            }

            float wide = Rand(0.26f, 0.42f), length = Rand(0.5f, 0.85f);
            Vector3 middle = On(across, along);
            Vector3 off = new Vector3(middle.x - centre.x, Mathf.Max(0f, middle.y - centre.y), middle.z - centre.z).normalized;
            float sway = Rand(-0.16f, 0.16f);
            Vector3 a0 = On(across - wide, along) + off * 0.004f, a1 = On(across + wide, along) + off * 0.004f;
            Vector3 b0 = On(across - wide * 0.9f + sway, along + length * 0.55f) + off * Rand(0.01f, 0.018f), b1 = On(across + wide * 0.8f + sway, along + length * 0.55f) + off * Rand(0.01f, 0.018f);
            Vector3 c0 = On(across + sway * 2f, along + length) + off * Rand(0.006f, 0.02f);
            int cloth = 1 + i % 2;
            Face(cloth, a0, a1, b1);
            Face(cloth, a0, b1, b0);
            Face(cloth, b0, b1, c0);
        }

        // Kept where the helmet is: the same pivot on his head.
        const string folder = "Assets/Prefabs/Equipment/";
        string name = "SniperHood_" + tag;
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + name + ".asset");
        bool isNew = mesh == null;
        mesh = isNew ? new Mesh() : mesh;
        mesh.Clear();
        mesh.name = name;
        mesh.vertices = corners.Select(p => helmet.InverseTransformPoint(p)).ToArray();
        mesh.subMeshCount = faces.Length;
        for (int i = 0; i < faces.Length; i++) mesh.SetTriangles(faces[i], i);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, folder + name + ".asset"); else EditorUtility.SetDirty(mesh);

        bool allied = team == Team.AlliedPowers;
        Color[] cloths = allied
            ? new[] { new Color(0.306f, 0.278f, 0.224f), new Color(0.250f, 0.228f, 0.180f), new Color(0.385f, 0.345f, 0.275f) }
            : new[] { new Color(0.216f, 0.220f, 0.216f), new Color(0.160f, 0.164f, 0.160f), new Color(0.300f, 0.305f, 0.297f) };
        var root = new GameObject(name);
        var model = new GameObject("Hood", typeof(MeshFilter), typeof(MeshRenderer));
        model.transform.SetParent(root.transform, false);
        model.GetComponent<MeshFilter>().sharedMesh = mesh;
        model.GetComponent<MeshRenderer>().sharedMaterials = cloths.Select((colour, i) => HoodCloth(folder + name + "_" + (i + 1) + ".mat", colour)).ToArray();
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, folder + name + ".prefab");
        Object.DestroyImmediate(root);
        Debug.Log("[Kit] hood " + tag + ": " + corners.Count / 3 + " faces, " + mesh.bounds.size.ToString("0.00") + " m, head " + (top - neck).ToString("0.00") + " m over the neck");
        return saved;
    }

    // The scout's hat (the user's choice): the woollen cap British soldiers have under
    // their helmets, for both sides, in the cloth of his own uniform. The hood goes over
    // it, and stays on when a headshot knocks the cap out from under it. Assets/Prefabs/
    // Equipment/ScoutHat_<tag>, same pivot as the helmet.
    private static GameObject ScoutHat(string tag, GameObject cap)
    {
        // The cloth: the top of his side's officer's cap.
        MeshFilter officers = cap.GetComponentsInChildren<MeshFilter>().First(m => m.name.Contains("LOD0"));
        Mesh model = officers.sharedMesh;
        Vector2 cloth = model.uv[System.Array.IndexOf(model.vertices, model.vertices.OrderByDescending(v => v.y).First())];

        GameObject woollen = AssetDatabase.LoadAssetAtPath<GameObject>(Ww1 + "Characters/Chr_Attach_Eng_Cap_02.prefab");
        MeshFilter source = woollen.GetComponentsInChildren<MeshFilter>().First(m => m.name.Contains("LOD0"));
        Matrix4x4 toHat = woollen.transform.worldToLocalMatrix * source.transform.localToWorldMatrix;
        Vector3[] at = source.sharedMesh.vertices.Select(v => toHat.MultiplyPoint3x4(v)).ToArray();

        const string folder = "Assets/Prefabs/Equipment/";
        string name = "ScoutHat_" + tag;
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(folder + name + ".asset");
        bool isNew = mesh == null;
        mesh = isNew ? new Mesh() : mesh;
        mesh.Clear();
        mesh.name = name;
        mesh.vertices = at;
        mesh.uv = at.Select(p => cloth).ToArray();
        mesh.triangles = source.sharedMesh.triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        if (isNew) AssetDatabase.CreateAsset(mesh, folder + name + ".asset"); else EditorUtility.SetDirty(mesh);

        var root = new GameObject(name);
        var hat = new GameObject("Hat", typeof(MeshFilter), typeof(MeshRenderer));
        hat.transform.SetParent(root.transform, false);
        hat.GetComponent<MeshFilter>().sharedMesh = mesh;
        hat.GetComponent<MeshRenderer>().sharedMaterial = officers.GetComponent<Renderer>().sharedMaterial;
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, folder + name + ".prefab");
        Object.DestroyImmediate(root);
        Debug.Log("[Kit] scout's hat " + tag + ": " + mesh.bounds.size.ToString("0.00") + " m");
        return saved;
    }

    private static Material HoodCloth(string path, Color colour)
    {
        Material cloth = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (cloth == null)
        {
            cloth = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            cloth.SetColor("_BaseColor", colour);
            cloth.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(cloth, path);
        }

        return cloth;
    }

    // Builds/soldier-shots/hood.png: from the front, the side and behind, with
    // the gas mask on, and aiming.
    public static void HoodsFromCommandLine()
    {
        SetUpKit();
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.DefaultGameObjects, UnityEditor.SceneManagement.NewSceneMode.Single);
        var log = new System.Text.StringBuilder();
        var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        const int size = 420;
        var target = new RenderTexture(size, size, 24);
        var sheet = new Texture2D(size * 5, size * 2, TextureFormat.RGB24, false);
        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.targetTexture = target;
        camera.fieldOfView = 24f;
        camera.nearClipPlane = 0.05f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.62f, 0.68f, 0.72f);

        for (int row = 0; row < 2; row++)
        {
            Team team = row == 0 ? Team.AlliedPowers : Team.CentralPowers;

            for (int shot = 0; shot < 5; shot++)
            {
                Soldier man = Soldier.Spawn(row == 0 ? AlliedSoldier : CentralSoldier, controller, avatar, log);
                Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
                SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(PlayerClass.Scout, 4, true), man.driver);

                if (shot == 3)
                {
                    SoldierKit.FitMask(man.root, helmet, team, man.root, () => true);
                    man.root.GetComponent<WornMask>().mask.SetActive(true);
                }

                man.driver.SetPrimary(visuals.GetWorld(WeaponId.ScopedBoltAction, team));
                man.Pose(Vector2.zero, shot == 4, 0f, 0f, null, 0f, HeldStance.Rifle);

                foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>())
                {
                    skin.forceMatrixRecalculationPerRender = true;
                }

                Transform head = man.animator.GetBoneTransform(HumanBodyBones.Head);
                float turn = new[] { 20f, 90f, 200f, 35f, -60f }[shot];
                camera.transform.position = head.position + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 0.08f, shot == 4 ? 2.6f : 1.7f);
                camera.transform.LookAt(head.position + Vector3.up * 0.02f);
                camera.Render();
                camera.Render();
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, size, size), shot * size, (1 - row) * size);
                Object.DestroyImmediate(man.root);
            }
        }

        sheet.Apply();
        System.IO.Directory.CreateDirectory("Builds/soldier-shots");
        System.IO.File.WriteAllBytes("Builds/soldier-shots/hood.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
    }
}
