using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

// Keeps hand edits when the Western Front map is rebuilt.
//
// Every build writes a fingerprint of each generated piece to
// MapBuilderBaseline.txt next to this script (commit it with the scene). A
// piece is one object the builder made, or one prefab it placed together
// with everything inside it. On the next build:
//   - a piece whose fingerprint in the scene no longer matches the file was
//     edited by hand. If the builder makes that piece exactly as last time,
//     the edit is copied onto the new one: position, rotation, scale, on/off
//     and materials, of the piece and everything inside it. If the builder
//     now makes it differently, the builder wins and the report says so.
//     A piece whose ground alone went up or down (same spot, same size) counts
//     as made the same: the edit is kept and moved up or down with the ground
//     (so are objects added by hand).
//   - pieces deleted by hand stay deleted, and objects added under the map
//     (or moved to another group in it) are carried into the new one.
//   - the team spawn areas and the objective zones, which the builder
//     places every run, keep a hand-set position the same way.
// Component changes (added, removed or retuned components) are not carried
// over; the report lists the pieces that had them. With no baseline file
// yet, the new build serves as one: right as long as MapBuilder has not
// changed since the scene was last built.
internal static class MapHandEdits
{
    public const string PreviousName = "Map (previous build)";
    private const string RootName = "Map (generated)";
    private const string BaselinePath = "Assets/Editor/MapBuilderBaseline.txt";
    private const string Header = "# MapBuilder baseline: piece, state hash, component hash, hash without height and tilt. Written by every map build; do not edit.";
    private const int ListLimit = 40;

    private sealed class Piece
    {
        public string Id;
        public string ParentId;
        public GameObject Go;
        public string State;
        public string Parts;
        public string Plan;     // the state but for how high it stands and how it leans

        // As the baseline has it, or only on higher or lower ground.
        public bool Same((string state, string parts, string plan) was)
        {
            return Parts == was.parts && (State == was.state || Plan == was.plan);
        }
    }

    // The ground as it was before this build shaped it.
    private static Terrain ground;
    private static float[,] groundBefore;
    private static Vector3 groundOrigin, groundSize;

    private static void RememberGround()
    {
        ground = Object.FindAnyObjectByType<Terrain>();
        groundBefore = null;

        if (ground != null)
        {
            TerrainData data = ground.terrainData;
            groundBefore = data.GetHeights(0, 0, data.heightmapResolution, data.heightmapResolution);
            groundOrigin = ground.transform.position;
            groundSize = data.size;
        }
    }

    // How far this build has raised the ground there, metres.
    private static float Raised(Vector3 at)
    {
        if (groundBefore == null)
        {
            return 0f;
        }

        int last = groundBefore.GetLength(0) - 1;
        float x = Mathf.Clamp((at.x - groundOrigin.x) / groundSize.x, 0f, 0.9999f) * last, z = Mathf.Clamp((at.z - groundOrigin.z) / groundSize.z, 0f, 0.9999f) * last;
        int i = (int)x, k = (int)z;
        float before = Mathf.Lerp(Mathf.Lerp(groundBefore[k, i], groundBefore[k, i + 1], x - i),
            Mathf.Lerp(groundBefore[k + 1, i], groundBefore[k + 1, i + 1], x - i), z - k) * groundSize.y + groundOrigin.y;
        float raised = ground.SampleHeight(at) + ground.transform.position.y - before;
        return Mathf.Abs(raised) < 0.02f ? 0f : raised;
    }

    // With the ground under it, unless it goes by the piece it is part of.
    private static string FollowGround(Transform piece, string parentId)
    {
        float raised = parentId.IndexOf('/', Mathf.Min(1, parentId.Length)) < 0 ? Raised(piece.position) : 0f;

        if (raised == 0f)
        {
            return "";
        }

        piece.position += Vector3.up * raised;
        Record(piece);
        return " (" + raised.ToString("+0.00;-0.00") + " m with the ground)";
    }

    private struct Values
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public Vector3 Scale;
        public bool Active;
    }

    private static GameObject previous;
    private static List<Piece> oldPieces = new List<Piece>();
    private static Dictionary<string, Piece> oldPlaced = new Dictionary<string, Piece>();
    private static Dictionary<string, Dictionary<string, Values>> oldPlacedValues = new Dictionary<string, Dictionary<string, Values>>();

    // Before anything is built: fingerprints of the map as it is now.
    // Returns the map found (switched off or not).
    public static GameObject Begin()
    {
        RememberGround();
        GameObject generatedRoot = null;
        GameObject setAside = null;

        foreach (GameObject sceneRoot in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (sceneRoot.name == RootName && generatedRoot == null) generatedRoot = sceneRoot;
            if (sceneRoot.name == PreviousName && setAside == null) setAside = sceneRoot;
        }

        // A build that failed part way leaves the old map set aside next to
        // a half-built new one: start again from the old map.
        if (setAside != null)
        {
            if (generatedRoot != null)
            {
                Object.DestroyImmediate(generatedRoot);
            }

            setAside.name = RootName;
            setAside.SetActive(true);
            generatedRoot = setAside;
        }

        previous = generatedRoot;
        oldPieces = generatedRoot != null ? Collect(generatedRoot.transform) : new List<Piece>();
        oldPlaced = CollectPlaced();
        oldPlacedValues.Clear();

        foreach (KeyValuePair<string, Piece> pair in oldPlaced)
        {
            var values = new Dictionary<string, Values>();

            foreach ((string path, Transform t) in MembersOf(pair.Value.Go.transform, false))
            {
                values[path] = new Values
                {
                    Position = t.localPosition,
                    Rotation = t.localRotation,
                    Scale = t.localScale,
                    Active = t.gameObject.activeSelf
                };
            }

            oldPlacedValues[pair.Key] = values;
        }

        return generatedRoot;
    }

    // Where MapBuilder used to delete the old map: keep it, switched off and
    // out of the way, until its edits have been carried over.
    public static void SetAside()
    {
        if (previous != null)
        {
            previous.name = PreviousName;
            previous.SetActive(false);
        }
    }

    // After the new map is built: carry the hand edits over, write the new
    // baseline and delete the old map.
    public static void Finish(GameObject root, StringBuilder report)
    {
        List<Piece> fresh = Collect(root.transform);
        Dictionary<string, Piece> placed = CollectPlaced();
        var made = new Dictionary<string, (string state, string parts, string plan)>();

        foreach (Piece piece in fresh) made[piece.Id] = (piece.State, piece.Parts, piece.Plan);
        foreach (KeyValuePair<string, Piece> pair in placed) made[pair.Key] = (pair.Value.State, pair.Value.Parts, pair.Value.Plan);

        Dictionary<string, (string state, string parts, string plan)> baseline = Load();
        bool firstRun = baseline == null;

        if (firstRun)
        {
            baseline = made;
        }

        var freshById = new Dictionary<string, Piece>();
        foreach (Piece piece in fresh) freshById[piece.Id] = piece;
        Dictionary<string, Transform> newById = IndexAll(root.transform);
        var oldIds = new HashSet<string>();
        foreach (Piece piece in oldPieces) oldIds.Add(piece.Id);

        int builderChanged = 0;

        foreach (Piece piece in fresh)
        {
            if (baseline.TryGetValue(piece.Id, out var was) && (was.state != piece.State || was.parts != piece.Parts))
            {
                builderChanged++;
            }
        }

        var kept = new List<string>();
        var lookKept = new List<string>();
        var lost = new List<string>();
        var partsLost = new List<string>();
        var added = new List<Piece>();

        // Edited pieces: copy the edit onto the new piece when the builder
        // still makes it as before.
        foreach (Piece old in oldPieces)
        {
            if (!baseline.TryGetValue(old.Id, out var was))
            {
                added.Add(old);
                continue;
            }

            // Its prefab was made anew since: not an edit of the user's.
            if (PrefabUtility.IsPrefabAssetMissing(old.Go))
            {
                continue;
            }

            bool edited = old.State != was.state;
            bool partsEdited = old.Parts != was.parts;

            if (!edited && !partsEdited)
            {
                continue;
            }

            if (!freshById.TryGetValue(old.Id, out Piece now) || !now.Same(was))
            {
                // The builder moved or changed it: its place is the
                // builder's, but a material change or switching it off is
                // still kept.
                if (now != null && CopyLook(old.Go.transform, now.Go.transform))
                {
                    lookKept.Add(Short(old.Id));
                    continue;
                }

                lost.Add(Short(old.Id) + (now == null ? " (no longer built)" : " (the builder changed it too)"));
                continue;
            }

            if (edited)
            {
                CopyState(old.Go.transform, now.Go.transform);
                kept.Add(Short(old.Id) + FollowGround(now.Go.transform, old.ParentId));
            }

            if (partsEdited)
            {
                partsLost.Add(Short(old.Id));
            }
        }

        // Spawn areas and objective zones: the builder places them in the
        // scene each run; a hand-set position wins if the builder's own
        // placement has not changed.
        foreach (KeyValuePair<string, Piece> pair in oldPlaced)
        {
            if (!baseline.TryGetValue(pair.Key, out var was) || pair.Value.State == was.state)
            {
                continue;
            }

            if (!placed.TryGetValue(pair.Key, out Piece now) || now.State != was.state)
            {
                lost.Add(Short(pair.Key) + " (the builder moved it too)");
                continue;
            }

            Restore(now.Go.transform, oldPlacedValues[pair.Key]);
            kept.Add(Short(pair.Key));
        }

        // Objects added by hand (or moved to another group): into the new
        // map under the same parent, with everything inside them.
        var carried = new List<string>();
        var carriedObjects = new HashSet<GameObject>();

        foreach (Piece old in added)
        {
            if (InsideAny(old.Go.transform, carriedObjects))
            {
                continue;
            }

            Transform parent = old.ParentId.Length == 0 ? root.transform
                : newById.TryGetValue(old.ParentId, out Transform p) ? p : root.transform;
            int index = old.Go.transform.GetSiblingIndex();
            old.Go.transform.SetParent(parent, false);
            old.Go.transform.SetSiblingIndex(Mathf.Min(index, parent.childCount - 1));
            carriedObjects.Add(old.Go);
            string moved = FollowGround(old.Go.transform, old.ParentId);
            Vector3 at = old.Go.transform.position;
            carried.Add(Short(old.Id) + " at (" + at.x.ToString("0") + ", " + at.z.ToString("0") + ")" + moved
                + (parent == root.transform && old.ParentId.Length > 0 ? " (its group is gone: put at the top)" : ""));
        }

        // Pieces deleted by hand stay deleted.
        var removed = new List<string>();

        foreach (Piece now in fresh)
        {
            if (now.Go == null || oldIds.Contains(now.Id) || !baseline.TryGetValue(now.Id, out var was))
            {
                continue;
            }

            if (!now.Same(was))
            {
                lost.Add(Short(now.Id) + " (deleted by hand, but the builder changed it: built again)");
                continue;
            }

            Object.DestroyImmediate(now.Go);
            removed.Add(Short(now.Id));
        }

        if (previous != null)
        {
            Object.DestroyImmediate(previous);
            previous = null;
        }

        Save(made);

        report.AppendLine("Hand edits" + (firstRun ? " (no baseline yet: this build is the baseline)" : "") + ": "
            + kept.Count + " kept, " + carried.Count + " added objects carried over, " + removed.Count + " deleted pieces left out, "
            + lost.Count + " not kept; pieces the builder makes differently from last time: " + builderChanged
            + " of " + fresh.Count);
        ListItems("  kept", kept, report);
        ListItems("  look kept (the builder moved it)", lookKept, report);
        ListItems("  carried over", carried, report);
        ListItems("  left out", removed, report);
        ListItems("  NOT KEPT", lost, report);
        ListItems("  component changes not kept on", partsLost, report);
    }

    // ---------------------------------------------------------------- pieces

    private static List<Piece> Collect(Transform root)
    {
        var pieces = new List<Piece>();
        Walk(root, "", pieces);
        return pieces;
    }

    private static void Walk(Transform parent, string parentId, List<Piece> pieces)
    {
        var seen = new Dictionary<string, int>();

        foreach (Transform child in parent)
        {
            string id = parentId + "/" + Segment(child, seen);

            if (IsPieceRoot(child.gameObject))
            {
                var piece = new Piece { Id = id, ParentId = parentId, Go = child.gameObject };
                Fingerprint(piece, true);
                pieces.Add(piece);
            }

            Walk(child, id, pieces);
        }
    }

    private static Dictionary<string, Transform> IndexAll(Transform root)
    {
        var all = new Dictionary<string, Transform>();

        void Add(Transform parent, string parentId)
        {
            var seen = new Dictionary<string, int>();

            foreach (Transform child in parent)
            {
                string id = parentId + "/" + Segment(child, seen);
                all[id] = child;
                Add(child, id);
            }
        }

        Add(root, "");
        return all;
    }

    // Spawn areas and objective zones, wherever they are in the scene,
    // keyed by their path.
    private static Dictionary<string, Piece> CollectPlaced()
    {
        var placed = new Dictionary<string, Piece>();
        var objects = new List<GameObject>();

        foreach (TeamSpawnArea area in Object.FindObjectsByType<TeamSpawnArea>(FindObjectsInactive.Include))
        {
            objects.Add(area.gameObject);
        }

        foreach (ObjectiveCaptureZone zone in Object.FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include))
        {
            objects.Add(zone.gameObject);
        }

        foreach (GameObject go in objects)
        {
            if (go.transform.root.name == PreviousName || go.transform.root.name == RootName)
            {
                continue;
            }

            var piece = new Piece { Id = "scene:" + ScenePath(go.transform), ParentId = "", Go = go };
            Fingerprint(piece, false);
            placed[piece.Id] = piece;
        }

        return placed;
    }

    private static string ScenePath(Transform t)
    {
        var segments = new List<string>();

        for (Transform at = t; at != null; at = at.parent)
        {
            int n = 0;

            if (at.parent != null)
            {
                for (int i = 0; i < at.GetSiblingIndex(); i++)
                {
                    if (at.parent.GetChild(i).name == at.name) n++;
                }
            }
            else
            {
                foreach (GameObject root in at.gameObject.scene.GetRootGameObjects())
                {
                    if (root.transform == at) break;
                    if (root.name == at.name) n++;
                }
            }

            segments.Insert(0, n == 0 ? at.name : at.name + "#" + n);
        }

        return string.Join("/", segments);
    }

    // Name, plus a count when earlier siblings have the same name.
    private static string Segment(Transform t, Dictionary<string, int> seen)
    {
        seen.TryGetValue(t.name, out int n);
        seen[t.name] = n + 1;
        return n == 0 ? t.name : t.name + "#" + n;
    }

    // An object the builder made, or the root of a prefab it placed, or an
    // object added to a placed prefab.
    private static bool IsPieceRoot(GameObject go)
    {
        return !PrefabUtility.IsPartOfPrefabInstance(go) || PrefabUtility.IsOutermostPrefabInstanceRoot(go)
            || PrefabUtility.IsAddedGameObjectOverride(go);
    }

    // The piece itself and what belongs to it (relative paths), stopping at
    // pieces inside it when stopAtPieces.
    private static List<(string path, Transform t)> MembersOf(Transform pieceRoot, bool stopAtPieces)
    {
        var members = new List<(string, Transform)>();

        void Add(Transform t, string path)
        {
            members.Add((path, t));
            var seen = new Dictionary<string, int>();

            foreach (Transform child in t)
            {
                string segment = Segment(child, seen);

                if (child.name == NatureSetup.LastLeaves)
                {
                    continue;       // put on after the build (MapBuilder.Nature.cs)
                }

                if (!stopAtPieces || !IsPieceRoot(child.gameObject))
                {
                    Add(child, path + "/" + segment);
                }
            }
        }

        Add(pieceRoot, "");
        return members;
    }

    private static void Fingerprint(Piece piece, bool stopAtPieces)
    {
        var state = new StringBuilder();
        var parts = new StringBuilder();
        var plan = new StringBuilder();

        foreach ((string path, Transform t) in MembersOf(piece.Go.transform, stopAtPieces))
        {
            Vector3 p = t.localPosition;
            Quaternion r = t.localRotation;
            Vector3 s = t.localScale;

            // q and -q are the same rotation.
            if (r.w < 0f || (r.w == 0f && r.y < 0f))
            {
                r = new Quaternion(-r.x, -r.y, -r.z, -r.w);
            }

            state.Append(path).Append('|')
                .Append(Q(p.x, 1000f)).Append(',').Append(Q(p.y, 1000f)).Append(',').Append(Q(p.z, 1000f)).Append('|')
                .Append(Q(r.x, 10000f)).Append(',').Append(Q(r.y, 10000f)).Append(',').Append(Q(r.z, 10000f)).Append(',')
                .Append(Q(r.w, 10000f)).Append('|')
                .Append(Q(s.x, 10000f)).Append(',').Append(Q(s.y, 10000f)).Append(',').Append(Q(s.z, 10000f)).Append('|')
                .Append(t.gameObject.activeSelf ? '1' : '0');
            int looks = state.Length;

            plan.Append(path).Append('|').Append(Q(p.x, 1000f)).Append(',').Append(path.Length == 0 ? 0 : Q(p.y, 1000f)).Append(',').Append(Q(p.z, 1000f)).Append('|')
                .Append(Q(s.x, 10000f)).Append(',').Append(Q(s.y, 10000f)).Append(',').Append(Q(s.z, 10000f)).Append(t.gameObject.activeSelf ? '1' : '0');

            Renderer renderer = t.GetComponent<Renderer>();

            if (renderer != null)
            {
                foreach (Material m in renderer.sharedMaterials)
                {
                    state.Append('|').Append(MaterialKey(m));
                }
            }

            plan.Append(state.ToString(looks, state.Length - looks)).Append('\n');
            state.Append('\n');
            parts.Append(path).Append(':');

            foreach (Component c in t.GetComponents<Component>())
            {
                parts.Append(c == null ? "(missing script)" : c.GetType().Name).Append(',');
            }

            parts.Append('\n');
        }

        piece.State = Hash128.Compute(state.ToString()).ToString().Substring(0, 16);
        piece.Parts = Hash128.Compute(parts.ToString()).ToString().Substring(0, 16);
        piece.Plan = Hash128.Compute(plan.ToString()).ToString().Substring(0, 16);
    }

    private static long Q(float v, float scale)
    {
        return (long)System.Math.Round((double)v * scale);
    }

    private static string MaterialKey(Material m)
    {
        if (m == null)
        {
            return "-";
        }

        m = NatureSetup.AsBought(m);        // the same look as far as hand edits go
        return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out string guid, out long id) ? guid + ":" + id : "scene:" + m.name;
    }

    // ---------------------------------------------------------------- copying

    private static void CopyState(Transform from, Transform to)
    {
        var target = new Dictionary<string, Transform>();

        foreach ((string path, Transform t) in MembersOf(to, true))
        {
            target[path] = t;
        }

        foreach ((string path, Transform t) in MembersOf(from, true))
        {
            if (!target.TryGetValue(path, out Transform into))
            {
                continue;
            }

            into.localPosition = t.localPosition;
            into.localRotation = t.localRotation;
            into.localScale = t.localScale;
            Record(into);

            if (into.gameObject.activeSelf != t.gameObject.activeSelf)
            {
                into.gameObject.SetActive(t.gameObject.activeSelf);
                Record(into.gameObject);
            }

            Renderer source = t.GetComponent<Renderer>();
            Renderer renderer = into.GetComponent<Renderer>();

            if (source != null && renderer != null && !SameLook(source, renderer))
            {
                renderer.sharedMaterials = source.sharedMaterials;
                Record(renderer);
            }
        }
    }

    private static bool SameLook(Renderer one, Renderer other)
    {
        return one.sharedMaterials.Select(MaterialKey).SequenceEqual(other.sharedMaterials.Select(MaterialKey));
    }

    // Materials and on/off from a hand-edited piece onto the builder's new
    // one, member by member. True if anything differed.
    private static bool CopyLook(Transform from, Transform to)
    {
        var target = new Dictionary<string, Transform>();

        foreach ((string path, Transform t) in MembersOf(to, true))
        {
            target[path] = t;
        }

        bool changed = false;

        foreach ((string path, Transform t) in MembersOf(from, true))
        {
            if (!target.TryGetValue(path, out Transform into))
            {
                continue;
            }

            if (into.gameObject.activeSelf != t.gameObject.activeSelf)
            {
                into.gameObject.SetActive(t.gameObject.activeSelf);
                Record(into.gameObject);
                changed = true;
            }

            Renderer source = t.GetComponent<Renderer>();
            Renderer renderer = into.GetComponent<Renderer>();

            if (source == null || renderer == null)
            {
                continue;
            }

            if (!SameLook(source, renderer))
            {
                renderer.sharedMaterials = source.sharedMaterials;
                Record(renderer);
                changed = true;
            }
        }

        return changed;
    }

    private static void Restore(Transform to, Dictionary<string, Values> values)
    {
        foreach ((string path, Transform t) in MembersOf(to, false))
        {
            if (!values.TryGetValue(path, out Values v))
            {
                continue;
            }

            t.localPosition = v.Position;
            t.localRotation = v.Rotation;
            t.localScale = v.Scale;
            Record(t);
            EditorUtility.SetDirty(t);

            if (t.gameObject.activeSelf != v.Active)
            {
                t.gameObject.SetActive(v.Active);
                Record(t.gameObject);
            }
        }
    }

    private static void Record(Object o)
    {
        if (PrefabUtility.IsPartOfPrefabInstance(o))
        {
            PrefabUtility.RecordPrefabInstancePropertyModifications(o);
        }
    }

    private static bool InsideAny(Transform t, HashSet<GameObject> objects)
    {
        for (Transform at = t.parent; at != null; at = at.parent)
        {
            if (objects.Contains(at.gameObject)) return true;
        }

        return false;
    }

    // ---------------------------------------------------------------- file

    private static string FullPath => Path.Combine(Directory.GetParent(Application.dataPath).FullName, BaselinePath);

    private static Dictionary<string, (string state, string parts, string plan)> Load()
    {
        if (!File.Exists(FullPath))
        {
            return null;
        }

        var baseline = new Dictionary<string, (string, string, string)>();

        foreach (string line in File.ReadAllLines(FullPath))
        {
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] fields = line.Split('\t');

            if (fields.Length >= 3)
            {
                baseline[fields[0]] = (fields[1], fields[2], fields.Length > 3 ? fields[3] : "");
            }
        }

        return baseline;
    }

    private static void Save(Dictionary<string, (string state, string parts, string plan)> made)
    {
        var text = new StringBuilder(Header).Append('\n');
        var ids = new List<string>(made.Keys);
        ids.Sort(System.StringComparer.Ordinal);

        foreach (string id in ids)
        {
            text.Append(id.Replace('\t', ' ')).Append('\t').Append(made[id].state).Append('\t').Append(made[id].parts).Append('\t').Append(made[id].plan).Append('\n');
        }

        File.WriteAllText(FullPath, text.ToString());
        AssetDatabase.ImportAsset(BaselinePath);
    }

    // ---------------------------------------------------------------- report

    private static string Short(string id)
    {
        return id.StartsWith("/") ? id.Substring(1) : id;
    }

    private static void ListItems(string label, List<string> items, StringBuilder report)
    {
        if (items.Count == 0)
        {
            return;
        }

        report.AppendLine(label + ": " + string.Join("; ", items.GetRange(0, Mathf.Min(items.Count, ListLimit)))
            + (items.Count > ListLimit ? "; and " + (items.Count - ListLimit) + " more" : ""));
    }
}
