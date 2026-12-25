using System.Collections.Generic;
using UnityEngine;

// The Flame Trooper's cloak and hood take on, patch by patch, the look of what is BEHIND him
// as each player sees him, while he keeps still (OctopusRules; the user's idea, after an
// octopus's skin). A few times a second a small picture is taken from the player's own eyes of
// what he hides, without him, and Shaders/OctopusCloth lays it on the cloth. Put on him by
// SoldierKit.DressElite. Look only, nothing sent.
[DefaultExecutionOrder(160)]
public class OctopusCloak : MonoBehaviour
{
    private const float LooksEvery = 0.2f, Around = 1.3f, InFront = 0.25f, Closest = 0.9f;
    private const int Size = 96;

    private static readonly int BlendId = Shader.PropertyToID("_Blend"), TurnId = Shader.PropertyToID("_Turn"), NewId = Shader.PropertyToID("_Behind"),
        OldId = Shader.PropertyToID("_Before"), NewFromId = Shader.PropertyToID("_BehindFrom"), OldFromId = Shader.PropertyToID("_BeforeFrom");

    private static readonly List<Renderer> parts = new List<Renderer>(), hidden = new List<Renderer>();
    private static Camera lens;
    private static int lookedIn = -1; // one of them a frame

    private readonly List<Renderer> cloth = new List<Renderer>();
    private readonly RenderTexture[] behind = new RenderTexture[2];
    private readonly Matrix4x4[] from = new Matrix4x4[2];
    private MaterialPropertyBlock block;
    private PlayerNetworkSetup player;
    private SoldierAnimationDriver driver;
    private Animator man;
    private Transform hips;
    private Vector3 before;
    private float speed, blend, shown, nextLook, turn = 1f;
    private int latest;
    private bool looked;

    public static void PutOn(Animator animator, SoldierAnimationDriver driver, IEnumerable<Transform> pieces, Material look)
    {
        OctopusCloak cloak = animator.gameObject.AddComponent<OctopusCloak>();
        cloak.man = animator;
        cloak.driver = driver;
        cloak.player = animator.GetComponentInParent<PlayerNetworkSetup>(true); // none: a stand-in on film
        cloak.hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        cloak.before = cloak.hips.position;
        var paints = new Dictionary<Material, Material>();
        float usual = 0f;

        foreach (Transform piece in pieces)
        foreach (Renderer part in piece.GetComponentsInChildren<Renderer>(true))
        {
            Material[] with = part.sharedMaterials;
            if (usual <= 0f) usual = ShadeOf(MostOf(part, with));

            for (int i = 0; i < with.Length; i++)
            {
                if (with[i] == null) continue;

                if (!paints.TryGetValue(with[i], out Material paint))
                {
                    paints[with[i]] = paint = new Material(look) { name = with[i].name };
                    paint.SetColor("_BaseColor", with[i].GetColor("_BaseColor"));
                    paint.SetFloat("_Shade", Mathf.Clamp(ShadeOf(with[i]) / Mathf.Max(usual, 0.01f), 0.25f, 1.3f));
                }

                with[i] = paint;
            }

            part.sharedMaterials = with;
            cloak.cloth.Add(part);
        }
    }

    private static float ShadeOf(Material paint) => paint != null ? paint.GetColor("_BaseColor").linear.grayscale : 0f;

    // The cloth itself: what most of it is made of.
    private static Material MostOf(Renderer part, Material[] with)
    {
        Mesh mesh = part is SkinnedMeshRenderer skin ? skin.sharedMesh : part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
        int most = 0;
        for (int i = 1; mesh != null && i < with.Length && i < mesh.subMeshCount; i++) if (mesh.GetIndexCount(i) > mesh.GetIndexCount(most)) most = i;
        return with[most];
    }

    private void OnDestroy()
    {
        foreach (RenderTexture picture in behind)
        {
            if (picture != null)
            {
                picture.Release();
                Destroy(picture);
            }
        }
    }

    private void LateUpdate()
    {
        float time = Time.deltaTime;

        if (player == null || hips == null || time <= 0f)
        {
            return;
        }

        Vector3 way = hips.position - before;
        before = hips.position;
        way.y = 0f;
        speed = Mathf.Lerp(speed, Mathf.Min(way.magnitude / time, 12f), 1f - Mathf.Exp(-8f * time));
        Camera viewer = PlayerNetworkSetup.LocalPlayerCamera;
        bool eyes = viewer != null && viewer.isActiveAndEnabled, whole = man != null && man.enabled && (driver == null || !driver.Fallen);
        blend = OctopusRules.Step(blend, OctopusRules.Goal(speed, driver != null ? Time.time - driver.LastShotAt : 99f, whole && eyes), time);

        if ((blend <= 0f && shown <= 0f) || !Seen())
        {
            looked &= blend > 0f;
            return;
        }

        if (blend > 0f && eyes && Time.time >= nextLook && lookedIn != Time.frameCount)
        {
            nextLook = Time.time + LooksEvery;
            LookBehind(viewer.transform.position);
        }

        turn = Mathf.Min(1f, turn + time / LooksEvery);
        Show(looked ? blend : 0f);
        looked &= blend > 0f;
    }

    private bool Seen()
    {
        foreach (Renderer part in cloth) if (part != null && part.isVisible) return true;
        return false;
    }

    // For pictures: so much of it, at once, seen from there.
    public void ShowAtOnce(float much, Vector3 eye)
    {
        LookBehind(eye);
        turn = 1f;
        Show(much);
    }

    private void Show(float much)
    {
        block ??= new MaterialPropertyBlock();
        block.SetFloat(BlendId, much);

        if (looked)
        {
            block.SetFloat(TurnId, turn);
            block.SetTexture(NewId, behind[latest]);
            block.SetTexture(OldId, behind[1 - latest] != null ? behind[1 - latest] : behind[latest]);
            block.SetMatrix(NewFromId, from[latest]);
            block.SetMatrix(OldFromId, from[1 - latest]);
        }

        foreach (Renderer part in cloth) if (part != null) part.SetPropertyBlock(block);
        shown = much;
    }

    // What he hides from that eye: a narrow view past him, without him and what is before him.
    private void LookBehind(Vector3 eye)
    {
        Vector3 middle = hips.position + Vector3.up * 0.1f, way = middle - eye;
        float far = way.magnitude;

        if (far < Closest)
        {
            return;
        }

        using FrameCosts.Taken cost = FrameCosts.Of("cloak");
        lookedIn = Time.frameCount;
        if (lens == null) lens = KillPhotos.MakeLens("Cloak Camera");
        latest = 1 - latest;
        if (behind[latest] == null) behind[latest] = new RenderTexture(Size, Size, 16, RenderTextureFormat.DefaultHDR) { name = "Behind the cloak", useMipMap = true, autoGenerateMips = false, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };

        lens.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(way));
        lens.targetTexture = behind[latest];
        lens.aspect = 1f;
        lens.fieldOfView = Mathf.Clamp(2f * Mathf.Atan(Around / far) * Mathf.Rad2Deg, 0.5f, 110f);
        lens.nearClipPlane = Mathf.Max(0.05f, far - InFront);
        from[latest] = lens.projectionMatrix * lens.worldToCameraMatrix;

        transform.root.GetComponentsInChildren(true, parts);

        foreach (Renderer part in parts)
        {
            if (!part.forceRenderingOff)
            {
                part.forceRenderingOff = true;
                hidden.Add(part);
            }
        }

        SoldierAnimationDriver.PoseFor(lens);
        lens.Render();
        foreach (Renderer part in hidden) part.forceRenderingOff = false;
        hidden.Clear();
        lens.targetTexture = null;
        behind[latest].GenerateMips();

        // The first look has nothing older to come from.
        turn = looked ? 0f : 1f;
        looked = true;
    }
}
