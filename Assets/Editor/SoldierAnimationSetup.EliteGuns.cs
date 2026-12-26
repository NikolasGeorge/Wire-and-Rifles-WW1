using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The guns of four elites, a pair of each kind, the same for both sides in all but looks. Most are
// Battlefield 1's (the user's wish), so real ones of the time: Howell, Automatico and Hellriegel,
// Huot and MG 15 n.A., Mars and the Steyr that goes on firing; how they look is in EliteShapes.cs.
// The Germans' Assault has the StG 44 (his choice), the packs' own shape in the same finish as the
// rest; the normal Assault's stays the packs'. Each takes the place of a gun of the
// packs: hands and trigger stay where they are on that one, what else is new is told in Hybrids.
// Batch EliteGunsFromCommandLine makes all of them anew, over the old ones, and renders
// elite-guns.png; no other gun is touched.
public static partial class SoldierAnimationSetup
{
    private sealed class Hybrid
    {
        public WeaponId id, from;
        public string[] without = new string[0];             // parts it loses: how their names end
        public Color wood;                                   // what the wood on it becomes
        public System.Action<Facets> add;
        public Vector3? muzzle, load;                        // null: as it was
        public string graft;                                 // another gun put in the place of all of it
        public Vector3 graftFrom, graftTo;                   // this point of that one comes there (the trigger)
        public float graftScale = 1f;
        public System.Func<string, Vector3, bool> cutAway;   // triangles that go, by their lowest corner
        public float? front;                                 // and all of it in front of here, cut off clean
        public Vector3? frontGrip;                           // a grip for the left hand, held like the right one's
        public System.Action<WeaponVisuals.WeaponModel> aim; // its own sights
        public WeaponVisuals.MovingPart[] moving;
        public WeaponId? loadedLike;                         // whose reload it has; null: as it was
        public string mag;                                   // the packs' magazine, if it keeps it
        public float edge = 0.003f;                          // a face of steel no wider than this is a rubbed edge
        public System.Func<string, Vector3, Color> steel;    // what steel a face is, by its part and middle; null: by its picture
        public (Vector3 grip, float rises)? handle;          // on top of it: carried low, the left hand from above; its front end so many degrees higher
        public Vector3 reach;                                // the left hand so much further
        public Vector3? wrist, fore;                         // where its own stock is held, right and left
        public System.Action<Facets> bayonet;                // one of its own
        public float magazineIn, magazineLeans;              // so much of it comes out of the grip, leaning so far
        // What everybody's guns, grenades and tools need besides (PackGuns.cs).
        public string name, folder = "Elites";
        public System.Func<string, Color, Vector3, Color> paint; // what a face becomes, by its part, its colour on the packs' picture and its middle
        public string[] leave = new string[0];               // parts that keep their own paint (glass)
        public float round;                                  // faces that meet in a cosine above this are shaded round; 0: as they were
        public bool stands;                                  // made along y: its grain runs up it
        public bool afar;                                    // the packs' own plainer copy serves for afar
        public string Name => name ?? id.ToString();
        public string Path => EquipmentFolder + "/" + folder + "/" + Name + ".prefab";
        public string BayonetPath => EquipmentFolder + "/Elites/" + id + "_Bayonet.prefab";
    }

    private static WeaponVisuals.MovingPart Pulled(string trigger) => new WeaponVisuals.MovingPart { name = trigger, move = WeaponVisuals.PartMove.Trigger, back = 0.007f };
    private static WeaponVisuals.MovingPart Back(string part, float back) => new WeaponVisuals.MovingPart { name = part, move = WeaponVisuals.PartMove.Slide, back = back };

    // Held by the wrist of its stock like the MP 18; only that one's trigger is left.
    private static Hybrid Stocked(WeaponId id, System.Action<Facets> add) => new Hybrid
    {
        id = id, from = WeaponId.Mp18, add = add, without = new[] { "_Magazine_01_LOD0", "_Slider_01_LOD0" }, cutAway = (part, at) => part.EndsWith("MP_18_01_LOD0"),
        moving = new[] { Pulled("Wep_Smg_MP_18_Trigger_01"), Back(id + "_Bolt", 0.05f) }
    };

    // Held like the M1911, whose trigger it has.
    private static Hybrid Pistol(WeaponId id, System.Action<Facets> add, float back, float leans) => new Hybrid
    {
        magazineIn = PistolMagazineIn, magazineLeans = leans,
        id = id, from = WeaponId.M1911, add = add, without = new[] { "_Magazine_01_LOD0", "_Hammer_01_LOD0", "_Slider_01_LOD0" }, cutAway = (part, at) => part.EndsWith("M1911_01_LOD0"),
        moving = new[] { Pulled("Wep_Pistol_M1911_Trigger_01"), Back(id + "_Slide", back) }
    };

    // Made when asked for: the colours, in another file, may not be there yet at the start.
    private static Hybrid[] Hybrids
    {
        get
        {
            // The Lee-Enfield itself, its trigger where the StG's is and as large as in everybody's
            // hands. Its wood ends behind the rear sight.
            var howell = new Hybrid
            {
                id = WeaponId.Howell, from = WeaponId.Stg44, without = new[] { "_Stock", "_Mag", "_Barrel", "_Receiver", "_Bolt", "_Sight" }, wood = Walnut, add = HowellParts,
                graft = Ww1 + "Weapons/Wep_Rifle_LeeEnfield_01.prefab", graftFrom = new Vector3(0f, -0.045f, -0.211f), graftTo = new Vector3(0f, -0.017f, 0.02f), graftScale = 1.198f, front = 0.445f,
                cutAway = (part, at) => part.Contains("Shutter") ? at.x > 0.0145f : part.EndsWith("_01_LOD0") && !part.Contains("Trigger") && at.z < 0.175f && (at.y < -0.004f && at.z > 0.0545f || at.y < -0.051f && at.z > 0.03f || at.x > 0.0262f && at.z > 0.06f),
                bayonet = f => ThinBayonet(f, true, 0.0255f),
                load = new Vector3(0f, -0.212f, 0.175f), muzzle = new Vector3(0f, 0.056f, 0.95f), frontGrip = new Vector3(0f, -0.046f, 0.268f),
                aim = gun => AimAlong(gun, new Vector3(0f, 0.0965f, 0.8845f), new Vector3(0f, 0.0965f, 0.33f), 0.09f),
                moving = new[] { Pulled("Wep_Rifle_LeeEnfield_Trigger_01"), Back("Wep_Rifle_LeeEnfield_Shutter_01", 0.045f), Back("Howell_Cam", 0.045f) }
            };

            // All of it as it was: only the paint is new, and small parts on it.
            var sturm = new Hybrid { id = WeaponId.Sturmgewehr, from = WeaponId.Stg44, wood = WalnutDark, add = SturmgewehrParts, mag = "WWII_AR_A_Mag", edge = 0.0017f, steel = SturmgewehrSteel, bayonet = f => ThinBayonet(f, false, 0.0205f) };

            Hybrid automatico = Stocked(WeaponId.Automatico, AutomaticoParts);
            (automatico.muzzle, automatico.load, automatico.loadedLike, automatico.reach) = (new Vector3(0f, 0.03f, 0.416f), new Vector3(-0.01f, 0.18f, 0.097f), WeaponId.Lmg, new Vector3(0f, 0.012f, 0.07f));
            automatico.aim = gun => AimAlong(gun, new Vector3(-0.034f, 0.069f, 0.384f), new Vector3(-0.034f, 0.069f, -0.03f), 0f);

            Hybrid hellriegel = Stocked(WeaponId.Hellriegel, HellriegelParts);
            (hellriegel.muzzle, hellriegel.load, hellriegel.loadedLike, hellriegel.reach) = (new Vector3(0f, 0.03f, 0.427f), new Vector3(0f, -0.105f, 0.0495f), WeaponId.Mp40, new Vector3(0f, 0.036f, 0.034f));
            hellriegel.aim = gun => AimAlong(gun, new Vector3(0f, 0.0705f, 0.382f), new Vector3(0f, 0.0705f, -0.078f), 0.06f);

            Hybrid huot = Stocked(WeaponId.Huot, HuotParts);
            (huot.muzzle, huot.load, huot.loadedLike, huot.reach) = (new Vector3(0f, 0.03f, 0.777f), new Vector3(0f, -0.11f, 0.0145f), WeaponId.Mp40, new Vector3(0f, 0.0165f, 0.1f));
            huot.handle = (HuotHandle, HandleRises);

            // Held like the MG 42.
            WeaponVisuals.MovingPart Leg(string part, int side) => new WeaponVisuals.MovingPart { name = part, move = WeaponVisuals.PartMove.Leg, degrees = 85f, splay = side * 25f, pivot = new Vector3(side * 0.0165f, 0.031f, 0.641f) };
            var mg15 = new Hybrid
            {
                id = WeaponId.Mg15, from = WeaponId.Mg42, add = Mg15Parts, cutAway = (part, at) => !part.Contains("Trigger"), load = new Vector3(-0.155f, -0.001f, 0.1f), muzzle = new Vector3(0f, 0.0694f, 0.918f), reach = new Vector3(0f, 0.012f, 0f),
                handle = (Mg15Handle, HandleRises),
                moving = new[] { Pulled("WWII_LMG_A_Trigger"), Back("Mg15_Bolt", 0.05f), Leg("Mg15_LegLeft", -1), Leg("Mg15_LegRight", 1) }
            };

            Hybrid mars = Pistol(WeaponId.Mars, MarsParts, 0.028f, 16.7f);
            (mars.muzzle, mars.load) = (new Vector3(0f, 0.087f, 0.2045f + SilencerLong), new Vector3(0f, -0.172f, -0.0425f));
            mars.aim = gun => AimAlong(gun, new Vector3(0f, 0.1045f, 0.216f), new Vector3(0f, 0.1045f, -0.0265f), 0f);

            Hybrid steyr = Pistol(WeaponId.SteyrAuto, SteyrAutoParts, 0.036f, 11.5f);
            (steyr.muzzle, steyr.load) = (new Vector3(0f, 0.0625f, 0.1658f + SilencerLong), new Vector3(0f, -0.167f, -0.0235f));
            steyr.aim = gun => AimAlong(gun, new Vector3(0f, 0.0855f, 0.149f), new Vector3(0f, 0.0855f, -0.0165f), 0f);

            return new[] { howell, sturm, automatico, hellriegel, huot, mg15, mars, steyr };
        }
    }

    // ---- Put together ----

    // From the rear sight over the front one, both where they are on the model; and so much nearer.
    private static void AimAlong(WeaponVisuals.WeaponModel gun, Vector3 front, Vector3 rear, float nearer)
    {
        gun.aimEuler = new Vector3(Mathf.Atan2(front.y - rear.y, front.z - rear.z) * Mathf.Rad2Deg, 0f, 0f);
        Vector3 there = Quaternion.Euler(gun.aimEuler) * (gun.modelOffset + front * gun.modelScale);
        gun.aimPosition = new Vector3(-there.x, -there.y, gun.aimPosition.z + nearer);
    }

    // The packs paint with one small picture: what a triangle's spot on it looks like.
    // Wood in the WW1 pack's is hardly brown.
    private static bool IsWood(Color c) => c.r > c.b * 1.12f && c.r > c.g * 1.025f;

    // Triangles that lie flat side by side are one face: how wide it is, which way it looks, where
    // its middle is. One splinter of a large face is no edge.
    private static (float width, float longest, Vector3 flat, Vector3 middle)[] FacesOf(Vector3[] place, int[] all)
    {
        int count = all.Length / 3;
        int[] one = Enumerable.Range(0, count).ToArray();
        int Of(int t) { while (one[t] != t) t = one[t] = one[one[t]]; return t; }
        var flat = new Vector3[count];
        for (int t = 0; t < count; t++) flat[t] = Vector3.Cross((place[all[t * 3 + 1]] - place[all[t * 3]]) * 1000f, (place[all[t * 3 + 2]] - place[all[t * 3]]) * 1000f);

        Vector3Int Spot(Vector3 p) => Vector3Int.RoundToInt(p * 50000f);
        var sides = new Dictionary<(Vector3Int, Vector3Int), List<int>>();
        IEnumerable<((Vector3Int, Vector3Int) side, float length)> SidesOf(int t)
        {
            for (int k = 0; k < 3; k++)
            {
                Vector3 p = place[all[t * 3 + k]], q = place[all[t * 3 + (k + 1) % 3]];
                Vector3Int a = Spot(p), b = Spot(q);
                bool turned = a.x != b.x ? a.x > b.x : a.y != b.y ? a.y > b.y : a.z > b.z;
                yield return (turned ? (b, a) : (a, b), Vector3.Distance(p, q));
            }
        }

        for (int t = 0; t < count; t++)
        foreach (var (side, _) in SidesOf(t))
        {
            if (!sides.TryGetValue(side, out List<int> there)) sides[side] = there = new List<int>();
            foreach (int other in there) if (Vector3.Dot(flat[t].normalized, flat[other].normalized) > 0.985f) one[Of(t)] = Of(other);
            there.Add(t);
        }

        var area = new float[count];
        var round = new float[count];
        var way = new Vector3[count];
        var size = new Bounds[count];
        var begun = new bool[count];

        for (int t = 0; t < count; t++)
        {
            int face = Of(t);
            area[face] += flat[t].magnitude * 0.5e-6f;
            way[face] += flat[t];
            foreach (var (side, length) in SidesOf(t)) if (!sides[side].Any(other => other != t && Of(other) == face)) round[face] += length;

            for (int k = 0; k < 3; k++)
            {
                if (!begun[face]) (size[face], begun[face]) = (new Bounds(place[all[t * 3 + k]], Vector3.zero), true);
                size[face].Encapsulate(place[all[t * 3 + k]]);
            }
        }

        return Enumerable.Range(0, count).Select(Of).Select(f => (round[f] > 0f ? 2f * area[f] / round[f] : 1f, size[f].size.magnitude, way[f], size[f].center)).ToArray();
    }

    // What is left of a face where this is not above nothing.
    private static List<(Vector3 at, Vector3 outward, Vector3 place)> CutOff(List<(Vector3 at, Vector3 outward, Vector3 place)> corners, System.Func<Vector3, float> over)
    {
        if (corners.All(p => over(p.place) <= 0f)) return corners;
        var left = new List<(Vector3 at, Vector3 outward, Vector3 place)>();

        for (int k = 0; k < corners.Count; k++)
        {
            var p = corners[k];
            var q = corners[(k + 1) % corners.Count];
            float here = over(p.place), next = over(q.place);
            if (here <= 0f) left.Add(p);
            if (here <= 0f == next <= 0f) continue;
            float t = here / (here - next);
            left.Add((Vector3.Lerp(p.at, q.at, t), Vector3.Lerp(p.outward, q.outward, t).normalized, Vector3.Lerp(p.place, q.place, t)));
        }

        return left;
    }

    // The packs' own parts in the same paint as the new ones, cut where they end: what is brown on
    // their picture becomes wood, bright steel stays bright, narrow faces are rubbed edges.
    private static int Repaint(MeshFilter part, Transform root, Hybrid how, Dictionary<Texture, Texture2D> pictures, List<Mesh> made)
    {
        Mesh was = part.sharedMesh;
        Renderer renderer = part.GetComponent<Renderer>();
        Material paint = renderer.sharedMaterial;
        Texture picture = paint.HasProperty("_BaseMap") ? paint.GetTexture("_BaseMap") : paint.mainTexture;
        if (picture != null && !pictures.ContainsKey(picture)) pictures[picture] = Readable(picture);
        Color tint = paint.HasProperty("_BaseColor") ? paint.GetColor("_BaseColor") : Color.white;
        Vector3[] was3 = was.vertices, normals = was.normals;
        Vector2[] was2 = was.uv;
        int[] all = was.triangles;
        var at = new List<Vector3>();
        var outward = new List<Vector3>();
        var uv = new List<Vector2>();
        int wooden = 0;
        Vector3[] places = was3.Select(p => root.InverseTransformPoint(part.transform.TransformPoint(p))).ToArray();
        var faces = FacesOf(places, all);
        Quaternion lies = how.stands ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
        Color[] looks = Enumerable.Range(0, all.Length / 3).Select(t =>
        {
            Vector2 spot = (was2[all[t * 3]] + was2[all[t * 3 + 1]] + was2[all[t * 3 + 2]]) / 3f;
            return picture == null ? tint : pictures[picture].GetPixelBilinear(spot.x, spot.y) * tint;
        }).ToArray();
        if (how.round > 0f) normals = Eased(places, all, faces.Select(f => f.flat).ToArray(), looks.Select((c, t) => how.paint != null && IsGrain(how.paint(part.name, c, faces[t].middle))).ToArray(), how.round, v => part.transform.InverseTransformDirection(root.TransformDirection(v)).normalized);
        var known = new Dictionary<(Vector3, Vector3, Vector2), int>();
        var corner3 = new List<int>();

        for (int i = 0; i < all.Length; i += 3)
        {
            var corners = new List<(Vector3 at, Vector3 outward, Vector3 place)>();
            for (int k = 0; k < 3; k++) corners.Add((was3[all[i + k]], normals[how.round > 0f ? i + k : all[i + k]], places[all[i + k]]));
            if (how.cutAway != null && how.cutAway(part.name, corners.OrderBy(p => p.place.y).First().place)) continue;
            Color seen = looks[i / 3];
            var (width, longest, flat, middle) = faces[i / 3];
            Color? own = how.paint?.Invoke(part.name, seen, middle);
            bool wood = own != null ? IsGrain(own.Value) : how.wood != default && IsWood(seen);
            bool narrow = longest > 0.01f && width < (wood ? Mathf.Min(0.0022f, how.edge) : how.edge);
            Color colour = own != null ? own.Value : wood ? how.wood : how.steel != null ? how.steel(part.name, middle) : seen.grayscale > 0.36f ? Worn : seen.grayscale > 0.2f ? Iron : Steel;
            if (narrow) colour = Facets.Rubbing(colour);

            if (how.front is float end) corners = CutOff(corners, p => p.z - end);
            if (corners.Count < 3) continue;

            // Cut where the paint is folded.
            flat = lies * flat;
            for (int k = 0; k < corners.Count; k++) corners[k] = (corners[k].at, corners[k].outward, lies * corners[k].place);
            float[] folds = corners.Select(p => Facets.Folds(p.place, flat)).ToArray();

            for (int fold = Mathf.FloorToInt(folds.Min()); fold < folds.Max(); fold++)
            {
                int from = fold;
                var piece = CutOff(CutOff(corners, p => from - Facets.Folds(p, flat)), p => Facets.Folds(p, flat) - from - 1);

                for (int k = 2; k < piece.Count; k++)
                foreach (int n in new[] { 0, k - 1, k })
                {
                    Vector2 spot = Facets.OnPaint(colour, piece[n].place, flat);
                    var one = (piece[n].at, piece[n].outward, spot);

                    if (!known.TryGetValue(one, out int index))
                    {
                        known[one] = index = at.Count;
                        at.Add(piece[n].at);
                        outward.Add(piece[n].outward);
                        uv.Add(spot);
                    }

                    corner3.Add(index);
                }
            }

            if (wood) wooden++;
        }

        if (at.Count == 0) { Object.DestroyImmediate(renderer); Object.DestroyImmediate(part); return 0; }
        // A new one: the packs' may not be read, nor may copies of them.
        var mesh = new Mesh { name = part.name, indexFormat = at.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
        mesh.SetVertices(at);
        mesh.SetNormals(outward);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(corner3, 0);
        mesh.RecalculateBounds();
        renderer.sharedMaterials = new[] { Facets.GunPaint() };
        part.sharedMesh = mesh;
        made.Add(mesh);
        return wooden;
    }

    private static GameObject Assemble(Hybrid how, GameObject like, Dictionary<Texture, Texture2D> pictures, StringBuilder log)
    {
        // The new parts, with a plain copy of them for afar.
        var parts = new Facets { fine = true };
        how.add(parts);
        GameObject added = SaveForAfar(how.Name, EquipmentFolder + "/" + how.folder + "/" + how.Name + "_Parts.prefab", parts, Matrix4x4.identity);

        GameObject root = Object.Instantiate(like, Vector3.zero, Quaternion.identity);
        root.name = how.Name;
        root.transform.localScale = Vector3.one;
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(group);
        foreach (Collider solid in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(solid);
        foreach (Transform part in root.GetComponentsInChildren<Transform>(true).Where(t => t != root.transform).ToArray())
        {
            if (part != null && ((part.name.Contains("_LOD") && !part.name.EndsWith("_LOD0") && !(how.afar && part.name.EndsWith("_LOD2"))) || how.without.Any(end => part.name.EndsWith(end)))) Object.DestroyImmediate(part.gameObject);
        }

        if (how.graft != null)
        {
            GameObject other = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(how.graft), root.transform);
            other.name = "Graft";
            other.transform.localScale = Vector3.one * how.graftScale;
            other.transform.SetLocalPositionAndRotation(how.graftTo - how.graftFrom * how.graftScale, Quaternion.identity);
            foreach (LODGroup group in other.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(group);
            foreach (Collider solid in other.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(solid);
            foreach (Transform part in other.GetComponentsInChildren<Transform>(true)) if (part != null && part.name.Contains("_LOD") && !part.name.EndsWith("_LOD0")) Object.DestroyImmediate(part.gameObject);
        }

        var made = new List<Mesh>();
        int changed = 0, kept = 0;
        foreach (MeshFilter part in root.GetComponentsInChildren<MeshFilter>(true).Where(p => p.sharedMesh != null && !how.leave.Any(end => p.name.EndsWith(end)))) { changed += Repaint(part, root.transform, how, pictures, made); if (part != null) kept += part.sharedMesh.triangles.Length / 3; }

        // Written over the old ones, or what refers to them loses them.
        string meshes = EquipmentFolder + "/" + how.folder + "/" + how.Name + "_Base.asset";
        List<Mesh> known = AssetDatabase.LoadAllAssetsAtPath(meshes).OfType<Mesh>().ToList();

        // The first one is the file's main one, which goes by the file's name.
        Mesh Old(Mesh mesh) => known.Find(m => m.name == mesh.name) ?? (mesh == made[0] ? known.Find(AssetDatabase.IsMainAsset) : null);
        Mesh[] used = made.Select(Old).ToArray();
        foreach (Mesh left in known.Where(m => !used.Contains(m) && !AssetDatabase.IsMainAsset(m))) Object.DestroyImmediate(left, true);

        for (int n = 0; n < made.Count; n++)
        {
            Mesh mesh = made[n], old = used[n];

            if (old == null)
            {
                if (AssetDatabase.LoadMainAssetAtPath(meshes) == null) AssetDatabase.CreateAsset(mesh, meshes); else AssetDatabase.AddObjectToAsset(mesh, meshes);
                continue;
            }

            old.Clear();
            old.indexFormat = mesh.indexFormat;
            old.vertices = mesh.vertices;
            old.normals = mesh.normals;
            old.tangents = mesh.tangents;
            old.uv = mesh.uv;
            old.subMeshCount = mesh.subMeshCount;
            for (int i = 0; i < mesh.subMeshCount; i++) old.SetTriangles(mesh.GetTriangles(i), i);
            old.RecalculateBounds();
            EditorUtility.SetDirty(old);
            foreach (MeshFilter user in root.GetComponentsInChildren<MeshFilter>(true)) if (user.sharedMesh == mesh) user.sharedMesh = old;
        }

        var own = (GameObject)PrefabUtility.InstantiatePrefab(added, root.transform);
        PrefabUtility.UnpackPrefabInstance(own, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        own.name = how.Name + "_Parts";
        own.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);

        // The old parts are there near and far: what measures a gun goes by the near ones.
        LODGroup nearAndFar = own.GetComponentInChildren<LODGroup>();
        Renderer[] always = root.GetComponentsInChildren<Renderer>().Where(r => !r.transform.IsChildOf(own.transform)).ToArray();
        bool plainer = always.Any(r => r.name.EndsWith("_LOD2"));
        nearAndFar.SetLODs(nearAndFar.GetLODs().Select((l, far) => new LOD(l.screenRelativeTransitionHeight, l.renderers.Concat(always.Where(r => !plainer || !r.name.EndsWith(far == 0 ? "_LOD2" : "_LOD0"))).ToArray())).ToArray());

        // What sits on something that moves goes with it.
        foreach (Transform one in own.GetComponentsInChildren<Transform>(true).Where(t => t.name.Contains("_on ")).ToArray())
        {
            string part = one.name.Substring(one.name.IndexOf("_on ") + 4);
            Transform there = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => !t.IsChildOf(own.transform) && t.name.Replace("_LOD0", "").EndsWith(part));
            if (there != null) one.SetParent(there, true); else log.AppendFormat("  {0}: nothing called {1}\n", how.Name, part);
        }

        AssetDatabase.SaveAssets();
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, how.Path);
        Object.DestroyImmediate(root);
        log.AppendFormat("  {0}: {1} triangles of {2}'s ({3} of them wood) and {4} new ones\n", how.Name, kept, how.from, changed, parts.Triangles);
        return saved;
    }

    // Hands and moving parts as on the gun it is made from, but for what has changed.
    private static void Hands(WeaponVisuals.HandGrips g, Hybrid how, WeaponVisuals.HandGrips loaded, float scale)
    {
        if (loaded != null) (g.load, g.loadOffset, g.loadEuler, g.loadPush, g.cantMove, g.cantTurn) = (true, loaded.loadOffset, loaded.loadEuler, loaded.loadPush, loaded.cantMove, loaded.cantTurn);

        g.magPart = how.mag ?? how.Name + "_Mag";
        g.magTurn = 0f;
        g.round = null;
        if (how.load != null) g.loadPoint = how.load.Value;
        g.leftGrip += how.reach;
        if (how.moving != null) g.moving = how.moving;
        g.bayonetModel = how.bayonet != null ? AssetDatabase.LoadAssetAtPath<GameObject>(how.BayonetPath) : null;

        // Long magazines come out as they stand in the grip, and all the way.
        g.loadTravel = how.magazineIn * scale;
        if (how.magazineIn > 0f)
        {
            Vector3 push = Quaternion.Euler(how.magazineLeans, 0f, 0f) * Vector3.up;
            g.loadPoint += g.loadPush.normalized * UsualTravel / scale - push * how.magazineIn;
            g.loadPush = push;
        }
    }

    private const float UsualTravel = 0.03f;

    // The left hand on its own grip as the right one is on the other: the same hold seen in a
    // mirror. left, right: how his hand bones lie as he stands with his arms out.
    private static void HoldFront(WeaponVisuals.HandGrips g, Vector3 grip, Quaternion left, Quaternion right)
    {
        Quaternion held = Quaternion.Euler(g.rightEuler) * Quaternion.Inverse(right);
        g.leftHand = true;
        g.leftGrip = grip;
        g.leftOffset = Vector3.Scale(g.rightOffset, new Vector3(-1f, 1f, 1f));
        g.leftEuler = (new Quaternion(held.x, -held.y, -held.z, held.w) * left).eulerAngles;
    }

    // The left hand from above on a handle: palm down, fingers over it to the right, thumb towards him (the user, after a
    // picture of Battlefield 1's: his arm lies above the gun).
    private static void HoldAbove(WeaponVisuals.HandGrips g, Vector3 grip, float rises)
    {
        Vector3 along = Quaternion.Euler(-rises, 0f, 0f) * Vector3.forward, fingers = Vector3.ProjectOnPlane(new Vector3(1f, -0.2f, 0f), along).normalized;
        Quaternion hand = GunParts.LeftHandTurn(fingers, Vector3.Cross(fingers, along));
        (g.leftHand, g.fromAbove, g.leftGrip, g.leftOffset, g.leftEuler) = (true, true, grip, hand * -GunParts.LeftHold, hand.eulerAngles);
    }

    // In his own view: the fist on the handle low on the right, the same for both guns, clear of the crosshair (the user,
    // after a picture of Team Fortress 2's Heavy); aiming he only pulls it in a little. It comes up to be loaded.
    private static readonly Vector3 Loaded = new Vector3(0.02f, -0.085f, 0.015f), FistFromEye = new Vector3(0.17f, -0.27f, 0.5f), PulledIn = new Vector3(-0.01f, 0f, -0.02f);

    private static void CarryLow(WeaponVisuals.WeaponModel own)
    {
        Transform holder = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>().weaponHolder;
        Vector3 was = own.modelOffset;
        own.modelOffset = FistFromEye - holder.localPosition - own.grips.leftGrip * own.modelScale;
        own.grips.cantMove += was - own.modelOffset;
        (own.aimPosition, own.aimEuler) = (holder.localPosition + PulledIn, holder.localEulerAngles);
    }

    public static void EliteGunsFromCommandLine()
    {
        var log = new StringBuilder("[Elite guns]\n");
        Facets.PaintGuns();
        EliteGunPictures(MakeHybrids(Hybrids, log), Hybrids.Select(h => h.id).ToArray(), "elite-guns");
        Debug.Log(log.ToString());
        Finished();
    }

    // These, over the old ones, and into the place of the old ones; no other gun is touched.
    private static WeaponVisuals MakeHybrids(Hybrid[] all, StringBuilder log)
    {
        EnsureFolder(EquipmentFolder + "/Elites");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath), before = Object.Instantiate(visuals);
        WeaponSounds sounds = AssetDatabase.LoadAssetAtPath<WeaponSounds>("Assets/Resources/WeaponSounds.asset");
        GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AlliedSoldier));
        float boneScale = man.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith("RightHand")).lossyScale.x;
        Transform[] hands = new[] { "LeftHand", "RightHand" }.Select(hand => man.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith(hand))).ToArray();
        Quaternion leftRest = Quaternion.Inverse(man.transform.rotation) * hands[0].rotation, rightRest = Quaternion.Inverse(man.transform.rotation) * hands[1].rotation;
        log.AppendFormat("  his hands at {0} and {1}\n", hands[0].position.ToString("F3"), hands[1].position.ToString("F3"));
        Object.DestroyImmediate(man);
        var pictures = new Dictionary<Texture, Texture2D>();
        WeaponId[] theirs = all.Select(h => h.id).ToArray();
        bool Gone(WeaponId gun) => theirs.Contains(gun) || !System.Enum.IsDefined(typeof(WeaponId), gun);
        sounds.guns = sounds.guns.Where(g => !Gone(g.weapon)).ToArray();
        List<WeaponVisuals.WeaponModel> models = visuals.models.Where(e => !Gone(e.weapon)).ToList();
        List<WeaponVisuals.WorldWeapon> world = visuals.worldWeapons.Where(e => !Gone(e.weapon)).ToList();

        foreach (Hybrid how in all)
        {
            // Every one its own copy: they are changed.
            WeaponVisuals copy = Object.Instantiate(before);
            WeaponVisuals.WeaponModel own = copy.models.First(e => e.weapon == how.from);
            GameObject model = Assemble(how, AsBought(own.model), pictures, log);

            if (how.bayonet != null)
            {
                var blade = new Facets { fine = true };
                how.bayonet(blade);
                SaveForAfar(how.Name + "_Bayonet", how.BayonetPath, blade, Matrix4x4.Scale(Vector3.one * BladeBy));
            }

            own.weapon = how.id;
            own.model = model;
            if (how.muzzle != null) own.muzzle = how.muzzle.Value;
            how.aim?.Invoke(own);
            Hands(own.grips, how, how.loadedLike is WeaponId like ? before.Get(like).grips : null, own.modelScale);
            if (how.frontGrip is Vector3 front) HoldFront(own.grips, front, leftRest, rightRest);
            if (how.wrist is Vector3 wrist)
            {
                // The gun moves, not the hand; what it aims by is reckoned from where it was.
                Vector3 moved = (own.grips.rightGrip - wrist) * own.modelScale;
                own.modelOffset += moved;
                own.aimPosition -= Quaternion.Euler(own.aimEuler) * moved;
                own.grips.rightGrip = wrist;
            }
            if (how.fore is Vector3 fore) own.grips.leftGrip = fore;

            if (how.handle is (Vector3, float) top)
            {
                HoldAbove(own.grips, top.Item1, top.Item2);
                own.modelOffset += Loaded;
                CarryLow(own);
            }

            FitBayonet(own.grips, how.id, Measure(model, own), own.modelScale, log);
            models.Add(own);

            foreach (WeaponVisuals.WorldWeapon seen in copy.worldWeapons.Where(e => e.weapon == how.from))
            {
                seen.weapon = how.id;
                seen.model = model;
                seen.leftHandPosition += how.reach;
                Hands(seen.grips, how, how.loadedLike is WeaponId other ? before.GetWorld(other, seen.team).grips : null, seen.gripScale * boneScale);

                if (how.wrist is Vector3 stock)
                {
                    seen.gripPosition += Quaternion.Euler(seen.gripEuler) * (seen.grips.rightGrip - stock) * seen.gripScale;
                    seen.grips.rightGrip = stock;
                }

                if (how.fore is Vector3 wood)
                {
                    seen.grips.leftGrip = wood;
                    seen.leftHandPosition = wood + seen.grips.leftOffset / (seen.gripScale * boneScale);
                }

                if (how.frontGrip is Vector3 at)
                {
                    HoldFront(seen.grips, at, leftRest, rightRest);
                    seen.leftHandPosition = at + seen.grips.leftOffset / (seen.gripScale * boneScale);
                    seen.leftHandEuler = seen.grips.leftEuler;
                }

                if (how.handle is (Vector3, float) carried)
                {
                    HoldAbove(seen.grips, carried.Item1, carried.Item2);
                    seen.leftHandPosition = carried.Item1 + seen.grips.leftOffset / (seen.gripScale * boneScale);
                    seen.leftHandEuler = seen.grips.leftEuler;
                    log.AppendFormat("  {0}: scale {1:0.000} in the hand, {2:0.000} in his own view\n", how.Name, seen.gripScale * boneScale, own.modelScale);
                }

                FitBayonet(seen.grips, how.id, Measure(model, own), seen.gripScale * boneScale, log);
                world.Add(seen);
            }

            WeaponSounds.Gun sound = Object.Instantiate(sounds).Get(how.from);
            sound.weapon = how.id;
            sounds.guns = sounds.guns.Append(sound).ToArray();
        }

        visuals.models = models.ToArray();
        visuals.worldWeapons = world.ToArray();
        EditorUtility.SetDirty(visuals);
        EditorUtility.SetDirty(sounds);
        AssetDatabase.SaveAssets();
        return visuals;
    }

    // Only their place in his own view anew, and pictures: the Sentries' two carried low (low-hold.png: at ease, aimed, up, down, crouched, walking, at a run,
    // loading; from the front and from his right), in his own view (huot-hip.png, -aim.png ..., reload-fp.png).
    public static void LowHoldFromCommandLine()
    {
        var log = new StringBuilder("[Low hold]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        foreach (WeaponVisuals.WeaponModel own in visuals.models.Where(e => e.grips != null && e.grips.fromAbove)) CarryLow(own);
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
        (string name, bool aim, Vector2 move, float crouch, float pitch, bool runs, HeldAction act, float at)[] poses =
        {
            ("ease", false, Vector2.zero, 0f, 0f, false, HeldAction.None, 0f), ("aimed", true, Vector2.zero, 0f, 0f, false, HeldAction.None, 0f), ("up", true, Vector2.zero, 0f, -28f, false, HeldAction.None, 0f),
            ("down", true, Vector2.zero, 0f, 28f, false, HeldAction.None, 0f), ("crouched", true, Vector2.zero, 1f, 0f, false, HeldAction.None, 0f), ("walking", true, new Vector2(0f, 2f), 0f, 0f, false, HeldAction.None, 0f),
            ("run", false, new Vector2(0f, 5.5f), 0f, 0f, true, HeldAction.None, 0f), ("reload", false, Vector2.zero, 0f, 0f, false, HeldAction.Reload, 0.32f), ("reload in", false, Vector2.zero, 0f, 0f, false, HeldAction.Reload, 0.56f)
        };
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach ((WeaponId gun, Team team) in new[] { (WeaponId.Huot, Team.AlliedPowers), (WeaponId.Mg15, Team.CentralPowers) })
        foreach (bool front in new[] { true, false })
        foreach (var how in poses)
        {
            WeaponVisuals.WorldWeapon world = visuals.GetWorld(gun, team);
            Soldier man = ShoulderMan(visuals, world, world.shoulder, controller, avatar);
            man.runs = how.runs;
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 stands = new Vector3(shots.Count * 30f, 0f, shots.Count * 45f);
            shots.Add((() =>
            {
                man.root.transform.position = Vector3.zero;
                man.Pose(how.move, how.aim, how.crouch, how.pitch, null, 0f, WeaponVisuals.HeldStance.Rifle, 1, how.act, how.at);
                if (front && man.driver.LeftHandTarget(out Vector3 on))
                {
                    Transform hand = man.animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    log.AppendFormat("  {0} {1}: left hand {2:0.0} cm off, wrist bent {3:0}\n", gun, how.name, Vector3.Distance(hand.position, on) * 100f, WristBend(man.animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), hand));
                }
                man.root.transform.position = stands;
            }, () => front ? (stands + new Vector3(-0.95f, 1.45f, 2.3f), stands + new Vector3(0f, 1.05f, 0.15f)) : (stands + new Vector3(2.4f, 1.4f, 0.7f), stands + new Vector3(0f, 1.05f, 0.15f))));
        }

        // His hands close by, the left from four sides, the right from behind and above (low-hold-close.png).
        var close = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach ((WeaponId gun, Team team) in new[] { (WeaponId.Huot, Team.AlliedPowers), (WeaponId.Mg15, Team.CentralPowers) })
        foreach (Vector3 from in new[] { new Vector3(-0.75f, 0.35f, 0.95f), new Vector3(0.95f, 0.4f, 0.75f), new Vector3(0.1f, 1.05f, 0.35f), new Vector3(-1.1f, 0.25f, 0.1f), new Vector3(0.75f, 0.45f, -1.25f), new Vector3(0.35f, 1.2f, -0.6f) })
        {
            WeaponVisuals.WorldWeapon world = visuals.GetWorld(gun, team);
            Soldier man = ShoulderMan(visuals, world, world.shoulder, controller, avatar);
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 stands = new Vector3(-40f - close.Count * 30f, 0f, close.Count * 45f), hand = stands + new Vector3(0.05f, 1.15f, 0.25f);
            close.Add((() => { man.root.transform.position = Vector3.zero; man.Pose(Vector2.zero, true, 0f, 0f, null, 0f, WeaponVisuals.HeldStance.Rifle, 1); man.root.transform.position = stands; }, () => (hand + from, hand)));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "low-hold", poses.Length, shots.ToArray());
        log.Clear();
        Sheet("Builds/soldier-shots", "low-hold", poses.Length, shots.ToArray());
        Sheet("Builds/soldier-shots", "low-hold-close", 6, close.ToArray());
        Sheet("Builds/soldier-shots", "low-hold-close", 6, close.ToArray());
        ReloadPreviews(visuals, AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>(), log, false, WeaponId.Huot, WeaponId.Mg15);
        Debug.Log(log.ToString());
        Finished();
    }

    // Only pictures: the elites' guns as a bunker's men hold them, the Sentry's at the shoulder (WeaponVisuals.AtTheShoulder),
    // with a sill 1.35 m high before them (window-hold.png: at ease, aimed; from the front left, from the right).
    public static void WindowHoldFromCommandLine()
    {
        var log = new StringBuilder("[Window hold]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach ((WeaponId gun, Team team) in new[] { (WeaponId.Huot, Team.AlliedPowers), (WeaponId.Mg15, Team.CentralPowers), (WeaponId.Howell, Team.AlliedPowers), (WeaponId.Sturmgewehr, Team.CentralPowers) })
        foreach (bool aim in new[] { false, true })
        foreach (bool front in new[] { true, false })
        {
            WeaponVisuals.WorldWeapon world = visuals.AtTheShoulder(visuals.GetWorld(gun, team));
            Soldier man = ShoulderMan(visuals, world, world.shoulder, controller, avatar);
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 stands = new Vector3(shots.Count * 30f, 0f, shots.Count * 45f);
            GameObject sill = GameObject.CreatePrimitive(PrimitiveType.Cube);
            sill.transform.position = stands + new Vector3(0f, 1.32f, 0.62f);
            sill.transform.localScale = new Vector3(0.9f, 0.06f, 0.12f);
            shots.Add((() =>
            {
                man.root.transform.position = Vector3.zero;
                man.Pose(Vector2.zero, aim, 0f, 0f, null, 0f, WeaponVisuals.HeldStance.Rifle, 1);
                if (front && man.driver.LeftHandTarget(out Vector3 on))
                {
                    Transform hand = man.animator.GetBoneTransform(HumanBodyBones.LeftHand);
                    log.AppendFormat("  {0} {1}: left hand {2:0.0} cm off, wrist bent {3:0}, gun at {4:0.00} m\n", gun, aim ? "aimed" : "ease", Vector3.Distance(hand.position, on) * 100f, WristBend(man.animator.GetBoneTransform(HumanBodyBones.LeftLowerArm), hand), man.driver.HeldInstance(1).transform.TransformPoint(world.grips.leftGrip).y);
                }
                man.root.transform.position = stands;
            }, () => front ? (stands + new Vector3(-1.25f, 1.6f, 1.7f), stands + new Vector3(0f, 1.3f, 0.25f)) : (stands + new Vector3(1.9f, 1.5f, 0.45f), stands + new Vector3(0f, 1.3f, 0.25f))));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "window-hold", 4, shots.ToArray());
        log.Clear();
        Sheet("Builds/soldier-shots", "window-hold", 4, shots.ToArray());
        Debug.Log(log.ToString());
        Finished();
    }

    // Only pictures: a bunker's men loading, ordinary ones and elites, each with his own gun, at three moments of it
    // (window-reload.png).
    public static void WindowReloadFromCommandLine()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        var controller = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ControllerPath);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach ((WeaponId gun, Team team) in new[] { (WeaponId.BoltAction, Team.AlliedPowers), (WeaponId.BoltAction, Team.CentralPowers), (WeaponId.Lmg, Team.AlliedPowers), (WeaponId.Mg08, Team.CentralPowers),
            (WeaponId.Howell, Team.AlliedPowers), (WeaponId.Sturmgewehr, Team.CentralPowers), (WeaponId.Huot, Team.AlliedPowers), (WeaponId.Mg15, Team.CentralPowers) })
        foreach (float moment in new[] { 0.2f, 0.45f, 0.76f })
        {
            WeaponVisuals.WorldWeapon world = visuals.AtTheShoulder(visuals.GetWorld(gun, team));
            Soldier man = ShoulderMan(visuals, world, world.shoulder, controller, avatar);
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 stands = new Vector3(shots.Count * 30f, 0f, shots.Count * 45f);
            shots.Add((() =>
            {
                man.root.transform.position = Vector3.zero;
                man.Pose(Vector2.zero, false, 0f, 8f, null, 0f, WeaponVisuals.HeldStance.Rifle, 1, HeldAction.Reload, moment, 1, gun == WeaponId.BoltAction);
                man.root.transform.position = stands;
            }, () => (stands + new Vector3(-1.1f, 1.6f, 1.6f), stands + new Vector3(0f, 1.25f, 0.2f))));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "window-reload", 6, shots.ToArray());
        Sheet("Builds/soldier-shots", "window-reload", 6, shots.ToArray());
        Finished();
    }

    // Only pictures: the eight in first person and being loaded (<gun>-hip.png, -aim.png,
    // reload-fp.png, reload-world.png).
    public static void EliteGunsHeldFromCommandLine()
    {
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        var log = new StringBuilder("[Elite guns held]\n");
        WeaponId[] theirs = Hybrids.Select(h => h.id).ToArray();
        ReloadPreviews(visuals, AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>(), log, false, theirs);
        HoldPreviews(visuals, theirs);
        Debug.Log(log.ToString());
        Finished();
    }

    // Each from the left (their drums and boxes hang there), a little from above: the Allies'
    // on the left of the sheet, the Germans' on the right.
    private static void EliteGunPictures(WeaponVisuals visuals, WeaponId[] all, string name)
    {
        const int wide = 1400, high = 640;
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(35f, 125f, 0f);
        var lens = new GameObject("Lens").AddComponent<Camera>();
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = sheetBack;
        lens.fieldOfView = 18f;
        lens.nearClipPlane = 0.05f;
        var target = new RenderTexture(wide, high, 24) { antiAliasing = 8 };
        lens.targetTexture = target;
        int columns = Mathf.Min(2, all.Length), rows = (all.Length + 1) / 2;
        var sheet = new Texture2D(wide * columns, high * rows, TextureFormat.RGB24, false);
        Directory.CreateDirectory("Builds/soldier-shots");

        // elite-guns.png from the left, elite-guns-right.png from the right, elite-guns-far.png: what
        // stands for them past FarFrom metres.
        foreach ((string sheetName, int side, int level) in new[] { ("", -1, 0), ("-right", 1, 0), ("-far", -1, 1) })
        {
        for (int i = 0; i < all.Length; i++)
        {
            GameObject gun = Object.Instantiate(visuals.Get(all[i]).model);
            foreach (LODGroup levels in gun.GetComponentsInChildren<LODGroup>()) levels.ForceLOD(Mathf.Min(level, levels.lodCount - 1));
            Renderer[] parts = gun.GetComponentsInChildren<Renderer>().Where(r => !r.name.EndsWith("_Far")).ToArray();
            Bounds size = parts[0].bounds;
            foreach (Renderer r in parts) size.Encapsulate(r.bounds);
            float far = Mathf.Max(size.size.z * high / wide, size.size.y * 1.12f) * 0.56f / Mathf.Tan(9f * Mathf.Deg2Rad);
            foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(35f, side < 0 ? 125f : 235f, 0f);
            lens.transform.position = size.center + new Vector3(side, 0.2f, 0.22f).normalized * far;
            lens.transform.LookAt(size.center);
            // Twice: the first one of all is taken before every shader is ready.
            lens.Render();
            lens.Render();
            RenderTexture.active = target;
            sheet.ReadPixels(new Rect(0, 0, wide, high), i % columns * wide, (rows - 1 - i / columns) * high);
            Object.DestroyImmediate(gun);
        }

        sheet.Apply();
        File.WriteAllBytes("Builds/soldier-shots/" + name + sheetName + ".png", sheet.EncodeToPNG());
        }
    }
}
