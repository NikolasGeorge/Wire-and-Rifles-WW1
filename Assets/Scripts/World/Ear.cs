using UnityEngine;

// Where the player hears from: the one AudioListener that is on, which sits on
// the camera in use (his own, the deploy map's, else the scene's).
public static class Ear
{
    private static AudioListener listener;
    private static float nextLookup;

    public static bool TryGet(out Vector3 position)
    {
        if ((listener == null || !listener.isActiveAndEnabled) && Time.unscaledTime >= nextLookup)
        {
            nextLookup = Time.unscaledTime + 0.25f;
            listener = null;

            foreach (AudioListener candidate in Object.FindObjectsByType<AudioListener>())
            {
                if (candidate.isActiveAndEnabled)
                {
                    listener = candidate;
                    break;
                }
            }
        }

        Camera main = listener == null ? Camera.main : null;
        position = listener != null ? listener.transform.position : main != null ? main.transform.position : Vector3.zero;
        return listener != null || main != null;
    }
}
