using UnityEngine;

// The part of the HUD that hangs on the player: names over his mates' heads, his health. One
// for him alone: with an OnGUI on every player, 140 were called a frame in a match of 64.
public class OwnerHud : MonoBehaviour
{
    private PlayerNetworkHealth health;
    private PlayerNetworkSetup setup;

    public static void For(PlayerNetworkHealth owner)
    {
        if (!owner.TryGetComponent(out OwnerHud hud)) hud = owner.gameObject.AddComponent<OwnerHud>();
        hud.health = owner;
        hud.useGUILayout = false;       // fixed rects only
    }

    private void OnGUI()
    {
        if (health == null || health.NetworkObject == null || !health.IsOwner)
        {
            return;
        }

        foreach (PlayerNetworkSetup player in PlayerNetworkSetup.OnThisScreen)
        {
            if (player != null) player.DrawTeammateNameTag();
        }

        if (setup == null) setup = GetComponent<PlayerNetworkSetup>();
        if (setup != null) setup.DrawEliteView();
        health.DrawHud();
        if (setup != null) setup.DrawElitePrompt();
    }
}
