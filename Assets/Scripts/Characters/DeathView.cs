using System.Collections.Generic;
using UnityEngine;

// The player's own death as he sees it: his soldier, hidden from him till then,
// is shown to him, and his view goes with its head (DeathEye) until the screen
// is black. The head with what is on it is drawn too small to see, or it would
// fill the view; the photograph for the newspaper gets it back (WithHead).
// Added to the owner's player when he dies (PlayerNetworkHealth), never on
// headless games. Runs after everything that poses soldiers and moves cameras,
// and before the photographs (KillPhotos).
[DefaultExecutionOrder(1050)]
public class DeathView : MonoBehaviour
{
    private const float HeadScale = 0.01f;

    private static DeathView current;

    private PlayerNetworkSetup setup;
    private Transform view;
    private DeathEye eye;
    private Transform head;
    private Vector3 headScale;
    private bool headHidden;
    private readonly List<Renderer> viewModel = new List<Renderer>();
    private readonly List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();

    // His own dead soldier is being shown to its player.
    public static bool Of(PlayerNetworkSetup man) => current != null && man != null && current.setup == man;

    // His body is there already, in the pose he died in, and falls next.
    public static void Begin(PlayerNetworkSetup man, SoldierAnimationDriver driver)
    {
        if (current != null || man == null || man.cameraRoot == null || man.remoteBody == null || driver == null
            || driver.animator == null || !driver.animator.isHuman)
        {
            return;
        }

        // The photograph may have had him hidden from everyone but itself.
        foreach (Renderer part in man.remoteBody.GetComponentsInChildren<Renderer>(true))
        {
            part.forceRenderingOff = false;
        }

        if (man.TryGetComponent(out PlayerController walker)) walker.CameraLift = 0f;
        current = man.gameObject.AddComponent<DeathView>();
        current.setup = man;
        current.view = man.cameraRoot.transform;
        current.head = driver.animator.GetBoneTransform(HumanBodyBones.Head);
        current.headScale = current.head.localScale;
        man.remoteBody.GetComponentsInChildren(true, current.skins);
        current.eye = new DeathEye(driver.animator, current.view.position, current.view.rotation, Physics.DefaultRaycastLayers);
        current.HideHead(true);
    }

    public static void End()
    {
        if (current == null)
        {
            return;
        }

        DeathView ended = current;
        current = null;
        ended.HideHead(false);
        ended.HideViewModel(false);
        Destroy(ended);
    }

    private void OnDestroy()
    {
        if (current == this)
        {
            current = null;
            HideHead(false);
        }
    }

    private void LateUpdate()
    {
        if (current != this || view == null || eye == null)
        {
            return;
        }

        HideViewModel(true);

        if (headHidden && head != null)
        {
            head.localScale = headScale * HeadScale; // whatever an animation says
        }

        eye.Step(Mathf.Min(Time.deltaTime, 0.05f));
        view.SetPositionAndRotation(eye.Position, eye.Rotation);
    }

    // For one picture of him by another camera.
    public static void WithHead(bool shown)
    {
        if (current != null)
        {
            current.HideHead(!shown);
        }
    }

    // Scaled to nothing with all that hangs on it. The solid shape of a ragdoll
    // hangs on it too and keeps its size (SoldierRagdoll).
    private void HideHead(bool hide)
    {
        if (head == null || hide == headHidden)
        {
            return;
        }

        headHidden = hide;
        float by = hide ? 1f / HeadScale : HeadScale;

        foreach (Transform part in head)
        {
            if (part.name == SoldierRagdoll.ShapeName)
            {
                part.localScale *= by;
                part.localPosition *= by;
            }
        }

        head.localScale = hide ? headScale * HeadScale : headScale;

        foreach (SkinnedMeshRenderer skin in skins)
        {
            if (skin != null)
            {
                skin.forceMatrixRecalculationPerRender = hide || current == this;
            }
        }
    }

    // His arms and gun as he saw them alive (as SpawnSwoop does).
    private void HideViewModel(bool hide)
    {
        if (view == null)
        {
            return;
        }

        view.GetComponentsInChildren(true, viewModel);

        foreach (Renderer part in viewModel)
        {
            part.forceRenderingOff = hide;
        }

        viewModel.Clear();
    }
}
