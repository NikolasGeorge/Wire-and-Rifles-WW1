using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Tools > Wire and Warfare > Set Up Gun Sounds and Impacts: fills
// Resources/WeaponSounds (a shot per gun, from MaGuns) and
// Resources/ImpactEffects (a bullet strike per surface, from War FX). What is
// already there is left as tuned; delete an entry to have it made again.
// Batch: CombatEffectsSetup.RunFromCommandLine, which also renders
// Builds/effect-shots/impacts.png.
public static class CombatEffectsSetup
{
    private const string SoundsPath = "Assets/Resources/WeaponSounds.asset";
    private const string ImpactsPath = "Assets/Resources/ImpactEffects.asset";
    private const string Guns = "Assets/MaGuns/";
    private const string Strikes = "Assets/JMO Assets/WarFX/_Effects/Bullet Impacts/";

    // The shot every gun used before: the loudness the others are matched to.
    private const string ReferenceShot = "ShotGun Shot Close";

    // One shot for every gun, as it was: the user tried a different one each
    // (picked by measured length and tone; the pack has no rifle or machine
    // gun) and went back. Better recordings can go in WeaponSounds per gun.
    private static readonly (WeaponId weapon, string[] shots, float loudness, float pitch, float spread)[] Shots =
    {
        (WeaponId.BoltAction, new[] { ReferenceShot }, 1f, 1f, 0f),
        (WeaponId.ScopedBoltAction, new[] { ReferenceShot }, 1f, 1f, 0f),
        (WeaponId.SemiAutoRifle, new[] { ReferenceShot }, 1f, 1f, 0f),
        (WeaponId.Shotgun, new[] { ReferenceShot }, 1f, 1f, 0f),
        (WeaponId.Lmg, new[] { ReferenceShot }, 1f, 1f, 0f),
        (WeaponId.Mg08, new[] { ReferenceShot }, 1f, 1f, 0f),
        (WeaponId.Mg42, new[] { ReferenceShot }, 1f, 1f, 0f),
        (WeaponId.Pistol, new[] { ReferenceShot }, 1f, 1f, 0f)
    };

    // The same gun recorded from far off, for other people's shots past 60 m; the shorter ones,
    // so that a machine gun's echoes do not pile up.
    private static readonly string[] FarShots = { "ShotGun Shot Far_1", "ShotGun Shot Far_2", "ShotGun Shot Far_3" };

    // What is heard of a bolt, a pump and a reload, picked by measured length and clicks. Loudness
    // is against the bolt's recording; the moment that counts is the loudest one in each.
    private const string ReferencePart = "Escuadra-25-Astra Load_2";

    private static readonly (GunSound sound, float loudness, string[] clips)[] Parts =
    {
        (GunSound.BoltOpen, 0.8f, new[] { "Glock380 Loading_1" }),
        (GunSound.ClipIn, 0.8f, new[] { "Glock380 Loading_5" }),
        (GunSound.BoltShut, 1f, new[] { "Gun Loading_3" }), // was all there was of a reload
        (GunSound.MagazineOut, 0.7f, new[] { "Smith&Wesson Loading_5" }),
        (GunSound.MagazineIn, 1f, new[] { "Smith&Wesson Loading_1" }),
        (GunSound.BreechShut, 1f, new[] { "Gun Loading_3" }),
        (GunSound.Round, 0.7f, new[] { "ShotGun BulletsOn_1", "ShotGun BulletsOn_2", "ShotGun BulletsOn_4", "ShotGun BulletsOn_6" }),
        (GunSound.Pump, 1.1f, new[] { "ShotGun Load_3" })
    };

    private static void SetUpParts(WeaponSounds sounds, float reference, StringBuilder log)
    {
        AudioClip[] far = FarShots.Select(name => AssetDatabase.LoadAssetAtPath<AudioClip>(Guns + name + ".wav")).Where(clip => clip != null).ToArray();
        float farLoudness = FarShots.Average(name => Loudness(Guns + name + ".wav"));

        foreach (WeaponSounds.Gun gun in sounds.guns)
        {
            if (gun.fireFar == null || gun.fireFar.Length == 0)
            {
                gun.fireFar = far;
                gun.farVolume = gun.volume * reference / farLoudness;
            }
        }

        log.AppendFormat("  far shots: {0}, volume x{1:0.00}\n", far.Length, reference / farLoudness);
        var parts = new List<WeaponSounds.Part>(sounds.parts.Where(part => part != null && part.clip != null));
        float partReference = Loudness(Guns + ReferencePart + ".wav");

        foreach (var kind in Parts)
        {
            if (parts.Any(part => part.sound == kind.sound))
            {
                log.Append("  ").Append(kind.sound).Append(": kept\n");
                continue;
            }

            foreach (string name in kind.clips)
            {
                string path = Guns + name + ".wav";
                var part = new WeaponSounds.Part
                {
                    sound = kind.sound,
                    clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path),
                    beat = Beat(path),
                    volume = kind.loudness * partReference / Mathf.Max(0.001f, Loudness(path))
                };
                parts.Add(part);
                log.AppendFormat("  {0}: {1}, click at {2:0.00} s, volume x{3:0.00}\n", kind.sound, part.clip != null ? name : "NOT FOUND: " + name, part.beat, part.volume);
            }
        }

        sounds.parts = parts.OrderBy(part => part.sound).ToArray();
    }

    // Spent cases (length and base radius in m; neck = the mouth's share of
    // that radius, 1 = straight), and what they sound like landing. A quarter
    // over life size, or they are lost in the mud.
    private const float CaseScale = 1.25f;

    private static readonly (WeaponId weapon, string name, float length, float radius, float neck, bool shell, string[] lands)[] Brass =
    {
        (WeaponId.BoltAction, "Rifle", 0.057f, 0.006f, 0.68f, false, new[] { "Rifle Shell_1", "Rifle Shell_2", "Rifle Shell_3", "Rifle Shell_4", "Rifle Shell_5" }),
        (WeaponId.ScopedBoltAction, "Rifle", 0.057f, 0.006f, 0.68f, false, new[] { "Rifle Shell_1", "Rifle Shell_2", "Rifle Shell_3", "Rifle Shell_4", "Rifle Shell_5" }),
        (WeaponId.SemiAutoRifle, "Carbine", 0.034f, 0.0046f, 0.92f, false, new[] { "Gun Shell_1", "Gun Shell_2", "Gun Shell_3", "Gun Shell_4" }),
        (WeaponId.Shotgun, "Shell", 0.062f, 0.0102f, 1f, true, new[] { "ShotGun Shell_1", "ShotGun Shell_2", "ShotGun Shell_3", "ShotGun Shell_5" }),
        (WeaponId.Lmg, "Rifle", 0.057f, 0.006f, 0.68f, false, new[] { "Rifle Shell_5", "Rifle Shell_6", "Rifle Shell_7", "Rifle Shell_8", "Rifle Shell_9" }),
        (WeaponId.Mg08, "Rifle", 0.057f, 0.006f, 0.68f, false, new[] { "Rifle Shell_5", "Rifle Shell_6", "Rifle Shell_7", "Rifle Shell_8", "Rifle Shell_9" }),
        (WeaponId.Mg42, "Rifle", 0.057f, 0.006f, 0.68f, false, new[] { "Rifle Shell_5", "Rifle Shell_6", "Rifle Shell_7", "Rifle Shell_8", "Rifle Shell_9" }),
        (WeaponId.Pistol, "Pistol", 0.023f, 0.006f, 1f, false, new[] { "Small Gun Shell_1", "Small Gun Shell_2", "Small Gun Shell_3", "Small Gun Shell_4" })
    };
    private const string BrassFolder = "Assets/Prefabs/Brass";

    // How loud a case landing on something hard is against the rifle's shot.
    private const float BrassAgainstShot = 0.13f;

    private static void SetUpBrass(WeaponSounds sounds, float reference, StringBuilder log)
    {
        foreach (var brass in Brass)
        {
            WeaponSounds.Gun gun = sounds.Get(brass.weapon);

            if (gun == null || gun.brass != null)
            {
                continue;
            }

            string[] paths = brass.lands.Select(name => Guns + name + ".wav").Where(File.Exists).ToArray();
            gun.brass = BuildCase(brass.name, brass.length, brass.radius, brass.neck, brass.shell);
            gun.brassLands = paths.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(clip => clip != null).ToArray();
            float loudness = paths.Length > 0 ? paths.Average(Loudness) : 0f;
            gun.brassVolume = loudness > 0.001f ? BrassAgainstShot * reference / loudness : 1f;
            log.AppendFormat("  {0} case: {1}, {2} landing sound(s), volume x{3:0.00}\n", brass.weapon, brass.name, gun.brassLands.Length, gun.brassVolume);
        }
    }

    // Turned on a lathe, eight-sided like everything else here: rim, body,
    // shoulder, open neck. Along z, middle at the pivot, nothing solid. (The
    // WW1 pack's casing is a whole scattered pile in one mesh.)
    private static GameObject BuildCase(string name, float length, float radius, float neck, bool shell)
    {
        string path = BrassFolder + "/Case_" + name + ".prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);

        if (made != null)
        {
            return made;
        }

        if (!AssetDatabase.IsValidFolder(BrassFolder))
        {
            AssetDatabase.CreateFolder("Assets/Prefabs", "Brass");
        }

        length *= CaseScale;
        radius *= CaseScale;
        float mouth = radius * neck;

        // (z from the base, radius); a shell's head is brass, its tube paper.
        var head = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, radius * 1.12f), new Vector2(length * 0.035f, radius * 1.12f), new Vector2(length * 0.05f, radius * 0.92f), new Vector2(length * 0.07f, radius) };
        var body = new List<Vector2>();

        if (shell)
        {
            head.Add(new Vector2(length * 0.28f, radius));
            body.AddRange(new[] { new Vector2(length * 0.28f, radius * 0.96f), new Vector2(length, radius * 0.96f), new Vector2(length, radius * 0.8f), new Vector2(length * 0.8f, 0f) });
        }
        else
        {
            head.AddRange(new[] { new Vector2(length * (neck < 0.8f ? 0.76f : 0.9f), radius * 0.95f), new Vector2(length * (neck < 0.8f ? 0.84f : 0.95f), mouth), new Vector2(length, mouth), new Vector2(length, mouth * 0.8f), new Vector2(length * 0.85f, 0f) });
        }

        var root = new GameObject("Case_" + name);
        Turn(root, "Head", head, length, Flat("Brass", new Color(0.72f, 0.53f, 0.24f), 0.85f, 0.55f), BrassFolder + "/" + name + "_Head.asset");

        if (body.Count > 0)
        {
            Turn(root, "Tube", body, length, Flat("Shell Paper", new Color(0.45f, 0.1f, 0.08f), 0f, 0.15f), BrassFolder + "/" + name + "_Tube.asset");
        }

        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return made;
    }

    private static Material Flat(string name, Color colour, float metallic, float smoothness)
    {
        string path = BrassFolder + "/" + name + ".mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            AssetDatabase.CreateAsset(material, path);
        }

        return material;
    }

    private static void Turn(GameObject root, string name, List<Vector2> profile, float length, Material material, string path)
    {
        const int sides = 8;
        var points = new List<Vector3>();
        var faces = new List<int>();

        // Every face has its own corners: flat shading.
        for (int i = 0; i + 1 < profile.Count; i++)
        {
            for (int s = 0; s < sides; s++)
            {
                Vector3 At(Vector2 p, int side)
                {
                    float a = side * Mathf.PI * 2f / sides;
                    return new Vector3(Mathf.Cos(a) * p.y, Mathf.Sin(a) * p.y, p.x - length * 0.5f);
                }

                int first = points.Count;
                points.AddRange(new[] { At(profile[i], s), At(profile[i], s + 1), At(profile[i + 1], s + 1), At(profile[i + 1], s) });
                faces.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }
        }

        var mesh = new Mesh { name = name };
        mesh.SetVertices(points);
        mesh.SetTriangles(faces, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, path);

        var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(root.transform, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
    // The four cases side by side on a 20 cm board.
    private static void RenderBrass()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        GameObject board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        board.transform.localScale = new Vector3(0.2f, 0.01f, 0.12f);
        board.transform.position = Vector3.down * 0.012f;
        float x = -0.06f;

        foreach (string name in new[] { "Rifle", "Carbine", "Shell", "Pistol" })
        {
            Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BrassFolder + "/Case_" + name + ".prefab"), new Vector3(x, 0f, 0f), Quaternion.Euler(0f, 25f, 0f));
            x += 0.04f;
        }

        Camera camera = new GameObject("Camera").AddComponent<Camera>();
        camera.nearClipPlane = 0.01f;
        camera.transform.position = new Vector3(0f, 0.16f, -0.14f);
        camera.transform.LookAt(Vector3.zero);
        camera.fieldOfView = 50f;
        var target = new RenderTexture(900, 500, 24);
        camera.targetTexture = target;
        camera.Render();
        camera.Render();
        RenderTexture.active = target;
        var picture = new Texture2D(900, 500, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, 900, 500), 0, 0);
        picture.Apply();
        File.WriteAllBytes("Builds/effect-shots/brass.png", picture.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
    }

    // The pack's sand is bright yellow and its body hit is white stuffing.
    private static readonly (ImpactSurface surface, string prefab, bool recolour, Color colour)[] Impacts =
    {
        (ImpactSurface.Dirt, "WFX_BImpact Dirt", false, Color.white),
        (ImpactSurface.Wood, "WFX_BImpact Wood NoCollision", false, Color.white),
        (ImpactSurface.Stone, "WFX_BImpact Concrete NoCollision", false, Color.white),
        (ImpactSurface.Metal, "WFX_BImpact Metal", false, Color.white),
        (ImpactSurface.Sandbag, "WFX_BImpact Sand", true, new Color(0.62f, 0.52f, 0.38f)),
        (ImpactSurface.Flesh, "WFX_BImpact SoftBody", true, new Color(0.38f, 0.07f, 0.06f, 0.45f))
    };

    // Batch, without the pictures.
    public static void SoundsFromCommandLine() => Debug.Log(SetUp());

    [MenuItem("Tools/Wire and Warfare/Set Up Gun Sounds and Impacts", priority = 34)]
    public static void RunFromMenu() => Debug.Log(SetUp());

    public static void RunFromCommandLine()
    {
        Debug.Log(SetUp());
        RenderImpacts();
        RenderBrass();
    }

    private static string SetUp()
    {
        var log = new StringBuilder("[CombatEffects]\n");
        WeaponSounds sounds = LoadOrCreate<WeaponSounds>(SoundsPath);
        ImpactEffects impacts = LoadOrCreate<ImpactEffects>(ImpactsPath);
        float reference = Loudness(Guns + ReferenceShot + ".wav");
        var guns = new List<WeaponSounds.Gun>(sounds.guns);

        foreach (var shot in Shots)
        {
            if (sounds.Get(shot.weapon) != null)
            {
                log.Append("  ").Append(shot.weapon).Append(": kept\n");
                continue;
            }

            string[] paths = shot.shots.Select(name => Guns + name + ".wav").ToArray();
            AudioClip[] clips = paths.Select(AssetDatabase.LoadAssetAtPath<AudioClip>).Where(clip => clip != null).ToArray();

            if (clips.Length == 0)
            {
                log.Append("  ").Append(shot.weapon).Append(": NO CLIPS FOUND\n");
                continue;
            }

            float loudness = paths.Where(File.Exists).Average(Loudness);
            float volume = loudness > 0.001f ? shot.loudness * reference / loudness : shot.loudness;
            guns.RemoveAll(gun => gun == null || gun.weapon == shot.weapon);
            guns.Add(new WeaponSounds.Gun { weapon = shot.weapon, fire = clips, volume = volume, pitch = shot.pitch, pitchSpread = shot.spread });
            log.AppendFormat("  {0}: {1} clip(s), volume x{2:0.00}, pitch {3:0.00}\n", shot.weapon, clips.Length, volume, shot.pitch);
        }

        var effects = new List<ImpactEffects.Effect>(impacts.effects);

        foreach (var impact in Impacts)
        {
            if (impacts.Get(impact.surface) != null)
            {
                log.Append("  ").Append(impact.surface).Append(": kept\n");
                continue;
            }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Strikes + impact.prefab + ".prefab");
            effects.RemoveAll(effect => effect == null || effect.surface == impact.surface);
            effects.Add(new ImpactEffects.Effect { surface = impact.surface, prefab = prefab, recolour = impact.recolour, colour = impact.colour });
            log.Append("  ").Append(impact.surface).Append(": ").Append(prefab != null ? prefab.name : "PREFAB NOT FOUND").Append('\n');
        }

        sounds.guns = guns.OrderBy(gun => gun.weapon).ToArray();
        SetUpBrass(sounds, reference, log);
        SetUpParts(sounds, reference, log);
        impacts.effects = effects.OrderBy(effect => effect.surface).ToArray();
        EditorUtility.SetDirty(sounds);
        EditorUtility.SetDirty(impacts);
        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    private static T LoadOrCreate<T>(string path) where T : ScriptableObject
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);

        if (asset == null)
        {
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
        }

        return asset;
    }

    // The loudest 50 ms of a PCM WAV (RMS, 0..1), read from the file itself:
    // clips cannot be decoded in a batch run without sound.
    private static float Loudness(string path) => Loudest(path, 20, out _);

    // Where in it the loudest 10 ms are, in seconds.
    private static float Beat(string path)
    {
        Loudest(path, 100, out float at);
        return at;
    }

    // Over stretches of a second / perSecond.
    private static float Loudest(string path, int perSecond, out float loudestAt)
    {
        loudestAt = 0f;
        byte[] data = File.ReadAllBytes(path);
        int channels = 1, bits = 16, rate = 44100, at = 12;

        while (at + 8 <= data.Length)
        {
            string id = Encoding.ASCII.GetString(data, at, 4);
            int size = System.BitConverter.ToInt32(data, at + 4);

            if (id == "fmt ")
            {
                channels = System.BitConverter.ToInt16(data, at + 10);
                rate = System.BitConverter.ToInt32(data, at + 12);
                bits = System.BitConverter.ToInt16(data, at + 22);
            }
            else if (id == "data")
            {
                size = Mathf.Min(size, data.Length - at - 8);
                int bytes = bits / 8;
                int frames = size / (bytes * channels);
                int window = rate / perSecond;
                double sum = 0;
                float loudest = 0f;

                for (int i = 0; i < frames; i++)
                {
                    float sample = 0f;

                    for (int c = 0; c < channels; c++)
                    {
                        int o = at + 8 + (i * channels + c) * bytes;
                        sample += bits == 24 ? ((data[o] << 8 | data[o + 1] << 16 | data[o + 2] << 24) >> 8) / 8388608f
                            : System.BitConverter.ToInt16(data, o) / 32768f;
                    }

                    sample /= channels;
                    sum += sample * sample;

                    if ((i + 1) % window == 0)
                    {
                        float loud = Mathf.Sqrt((float)(sum / window));

                        if (loud > loudest)
                        {
                            loudest = loud;
                            loudestAt = (i + 1 - window) / (float)rate;
                        }

                        sum = 0;
                    }
                }

                return loudest;
            }

            at += 8 + size + (size & 1);
        }

        return 0f;
    }

    // One column per surface: the strike at three moments, on a real piece.
    private static void RenderImpacts()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        ImpactEffects library = AssetDatabase.LoadAssetAtPath<ImpactEffects>(ImpactsPath);
        float[] times = { 0.04f, 0.15f, 0.4f };
        const int size = 320;
        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.localScale = new Vector3(8f, 8f, 0.1f);
        wall.transform.position = new Vector3(0f, 0f, 0.05f);
        var holder = new GameObject("Camera");
        Camera camera = holder.AddComponent<Camera>();
        camera.transform.position = new Vector3(1.5f, 0.7f, -2.4f);
        camera.transform.LookAt(new Vector3(0f, 0f, -0.3f));
        camera.fieldOfView = 50f;
        var target = new RenderTexture(size, size, 24);
        camera.targetTexture = target;
        var sheet = new Texture2D(size * library.effects.Length, size * times.Length, TextureFormat.RGB24, false);

        for (int column = 0; column < library.effects.Length; column++)
        {
            for (int row = 0; row < times.Length; row++)
            {
                GameObject impact = Object.Instantiate(library.effects[column].prefab, Vector3.back * 0.01f, Quaternion.LookRotation(Vector3.back));
                ImpactEffects.Paint(impact, library.effects[column]);

                foreach (ParticleSystem particles in impact.GetComponentsInChildren<ParticleSystem>())
                {
                    particles.Simulate(times[row], false, true);
                }

                camera.Render();
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, size, size), column * size, (times.Length - 1 - row) * size);
                Object.DestroyImmediate(impact);
            }
        }

        sheet.Apply();
        Directory.CreateDirectory("Builds/effect-shots");
        File.WriteAllBytes("Builds/effect-shots/impacts.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
    }
}
