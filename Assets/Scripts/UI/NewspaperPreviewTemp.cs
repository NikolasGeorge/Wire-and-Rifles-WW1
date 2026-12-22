using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEngine;

public class NewspaperPreviewTemp : MonoBehaviour
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (System.Environment.GetCommandLineArgs().Contains("-newspreview"))
            DontDestroyOnLoad(new GameObject("preview").AddComponent<NewspaperPreviewTemp>().gameObject);
    }

    public static bool Aim;
    private float since = -1f, still;

    private void Update()
    {
        if (System.Environment.GetCommandLineArgs().Contains("-blasts") && !System.Environment.GetCommandLineArgs().Contains("-server"))
        {
            var own = FindObjectsByType<PlayerNetworkSetup>(FindObjectsSortMode.None).FirstOrDefault(p => p.NetworkObject != null && p.IsOwner);
            Vector3 q = own != null ? own.transform.position : Vector3.zero;
            still = q.x > 38f && q.x < 54f && q.z > 53f && q.z < 82f ? still + Time.deltaTime : 0f;
            var bot = FindAnyObjectByType<BotClient>(); if (bot != null) bot.enabled = still < 0.4f;
            if (own != null) own.GetComponent<PlayerController>().enabled = still < 0.4f;
        }
        if (Application.isBatchMode) return;
        bool there = FindObjectsByType<PlayerNetworkSetup>(FindObjectsSortMode.None).Count(p => p.transform.position.x > 30f && p.transform.position.x < 62f && p.transform.position.z > 50f && p.transform.position.z < 112f) >= 2;
        if (!there) since = -1f; else if (since < 0f) since = Time.time;
        Aim = there && Time.time - since > 2.4f;
    }

    private static object Call(object on, string name, params object[] with) => on.GetType().GetMethod(name, Any).Invoke(on, with);
    private static T Get<T>(object from, string name) => (T)from.GetType().GetField(name, Any).GetValue(from);

    private static void Put(PlayerNetworkSetup who, float x, float z)
    {
        Vector3 to = new Vector3(x, 0f, z);
        to.y = Terrain.activeTerrain.SampleHeight(to) + Terrain.activeTerrain.transform.position.y + 0.1f;
        PlayerController controller = who.GetComponent<PlayerController>();
        typeof(PlayerController).GetField("serverLastValidPosition", Any).SetValue(controller, to);
        Call(controller, "TargetCorrectPosition", who.Owner, to);
    }

    private static void Health(PlayerNetworkSetup man, float to)
    {
        var health = man.GetComponent<PlayerNetworkHealth>();
        health.ServerResetHealthToMax();
        if (to > 0f) { health.ServerCancelSpawnProtection(); health.ServerTakeDamage(health.maxHealth - to); }
    }

    private IEnumerator Server()
    {
        while (TeamTicketManager.Instance == null) yield return null;
        TeamTicketManager manager = TeamTicketManager.Instance;
        manager.preRoundSeconds = 3f; manager.restartDelay = 12f; manager.roundsToWinMatch = 5;
        bool blasts = System.Environment.GetCommandLineArgs().Contains("-blasts");

        for (int round = 0; round < 3; round++)
        {
            while (TeamTicketManager.Phase != RoundPhase.Live) yield return null;
            PlayerNetworkSetup[] all; PlayerNetworkSetup viewer = null, killer = null, victim = null, other = null; Vector3 k, v, o; float far;

            while (true)
            {
                yield return new WaitForSeconds(0.3f);
                all = FindObjectsByType<PlayerNetworkSetup>(FindObjectsSortMode.None).Where(p => !string.IsNullOrEmpty(p.PlayerName)).ToArray();
                viewer = all.FirstOrDefault(p => p.PlayerName == "Viewer");
                if (viewer == null) continue;
                var enemies = all.Where(p => p.AssignedTeam != viewer.AssignedTeam).ToArray();
                if (enemies.Length == 0) continue;
                if (round == 0) { killer = viewer; victim = enemies[0]; }
                else if (round == 1) { killer = enemies[0]; victim = viewer; }
                else { killer = all.FirstOrDefault(p => p != viewer && p.AssignedTeam == viewer.AssignedTeam); victim = enemies[0]; if (killer == null) killer = viewer; }
                other = all.FirstOrDefault(p => p != killer && p != victim);
                if (!blasts && round != 1)
                {
                    var sniper = all.FirstOrDefault(p => p.AssignedWeapon == WeaponId.ScopedBoltAction);
                    if (sniper != null) { killer = sniper; victim = all.First(p => p.AssignedTeam != sniper.AssignedTeam); other = all.FirstOrDefault(p => p != killer && p != victim); }
                }
                if (other != null) break;
            }

            yield return new WaitForSeconds(1f);
            far = blasts ? 15f : round == 0 ? 26f : round == 1 ? 14f : 30f;
            k = new Vector3(45f, 2f, 60f); v = new Vector3(46f, 2f, 60f + far); o = new Vector3(49f, 2f, 60f + far * 0.8f);

            for (int i = 0; i < 30; i++)
            {
                bool a = Vector3.Distance(killer.transform.position, k) < 9f, b = Vector3.Distance(victim.transform.position, v) < 9f, c = Vector3.Distance(other.transform.position, o) < 9f;
                if (i > 2 && a && b && c) break;
                if (!a) Put(killer, k.x, k.z); if (!b) Put(victim, v.x, v.z); if (!c) Put(other, o.x, o.z);
                yield return new WaitForSeconds(0.25f);
            }

            Debug.Log("[Preview] round " + round + " " + killer.PlayerName + " " + killer.AssignedTeam + " " + killer.AssignedClass + " " + killer.AssignedWeapon + " against " + victim.PlayerName);
            var health = victim.GetComponent<PlayerNetworkHealth>();
            float start = Time.time, limit = start + 4.2f; bool sent = false, weak = false; float bursts = float.MaxValue;

            while (health != null && health.State == PlayerLifeState.Alive && Time.time < start + 14f)
            {
                foreach (var p in all) if (p != null && p != victim) p.GetComponent<PlayerNetworkHealth>().ServerResetHealthToMax();
                if (Time.time < bursts - 0.12f || !blasts) Health(victim, 0f); else if (!weak) { weak = true; Health(victim, 1f); }

                if (!blasts && Time.time > limit)
                {
                    health.ServerCancelSpawnProtection();
                    health.ServerTakeDamage(900f, killer.transform.position, killer, "Test");
                }
                else if (blasts && !sent && Time.time > start + 1.5f)
                {
                    sent = true;
                    bursts = Time.time + 2.4f;
                    if (round == 0)
                    {
                        Vector3 from = killer.transform.position + Vector3.up * 1.5f, to = victim.transform.position - from; to.y = 0f;
                        GrenadeType type = GrenadeType.Frag; Vector3 speed = to.normalized * Mathf.Clamp(to.magnitude * 0.85f, 4f, 16f) + Vector3.up * 8f;
                        Vector3 best = speed; float off = 1e9f;
                        for (float s = 3f; s < 18f; s += 0.25f)
                        {
                            Vector3 p = from, w = to.normalized * s + Vector3.up * 7f; bool rest = false;
                            for (float q = 0f; q < 2.4f; q += 0.0167f) if (!rest) rest = GrenadeArc.Step(ref p, ref w, 0.0167f);
                            float d = Vector3.Distance(p, victim.transform.position); if (d < off) { off = d; best = to.normalized * s + Vector3.up * 7f; }
                        }
                        speed = best; Debug.Log("[Preview] grenade lands " + off.ToString("0.0") + " m off");
                        Call(killer, "ObserversPlayThrow");
                        FortificationManager.Instance.ObserversWorldGrenadeVisual(from, speed, type, 2.4f);
                        FortificationManager.Instance.RunPersistentEffect((IEnumerator)Call(killer, "ServerGrenadeFuse", from, speed, type, killer.AssignedTeam, 2.4f));
                    }
                    else
                    {
                        StrikeType type = round == 1 ? StrikeType.Howitzer : StrikeType.Mortar; int seed = 1;
                        while (seed < 5000 && !StrikeRules.Plan(type, seed).Take(8).Any(s => s.Time > 0f == (round == 1) && s.X * s.X + s.Z * s.Z < 60f)) seed++;
                        bursts = Time.time + 3.5f + (round == 1 ? StrikeRules.Plan(type, seed).First(s => s.Time > 0f && s.X * s.X + s.Z * s.Z < 60f).Time : 0f);
                        Call(FortificationManager.Instance, "ObserversStrike", type, victim.transform.position, killer.AssignedTeam, seed, 3.5f);
                        FortificationManager.Instance.RunPersistentEffect((IEnumerator)Call(FortificationManager.Instance, "ServerStrike", type, victim.transform.position, killer.AssignedTeam, killer.OwnerId, seed, 3.5f));
                    }
                }
                yield return null;
            }

            Debug.Log("[Preview] victim " + (health != null ? health.State.ToString() : "gone") + " after " + (Time.time - start).ToString("0.0"));
            yield return null;
            Call(manager, "EndRound", killer.AssignedTeam == Team.CentralPowers ? MatchState.CentralWin : MatchState.AlliedWin, RoundEndReason.Tickets);
            while (TeamTicketManager.Phase == RoundPhase.Live) yield return null;
        }
    }

    private static void Save(Texture texture, string path)
    {
        var small = RenderTexture.GetTemporary(416, 232, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(texture, small);
        RenderTexture.active = small;
        var read = new Texture2D(416, 232, TextureFormat.RGB24, false);
        read.ReadPixels(new Rect(0, 0, 416, 232), 0, 0); read.Apply();
        RenderTexture.active = null; RenderTexture.ReleaseTemporary(small);
        System.IO.File.WriteAllBytes(path, read.EncodeToJPG(90)); Destroy(read);
    }

    private IEnumerator Start()
    {
        Application.runInBackground = true;
        if (System.Environment.GetCommandLineArgs().Contains("-server")) { yield return Server(); yield break; }
        if (Application.isBatchMode) yield break;
        string[] args = System.Environment.GetCommandLineArgs(); string dir = System.IO.Path.GetDirectoryName(Application.dataPath) + "/" + args[System.Array.IndexOf(args, "-set") + 1] + "-";

        for (int round = 0; round < 3; round++)
        {
            while (!Newspaper.IsUp) yield return null;
            Newspaper page = FindAnyObjectByType<Newspaper>();
            float up = Time.unscaledTime, worst = 0f; int shot = 0, frames = 0; bool half = false, end = false; float next = 0f; string info = "no film";
            KillFilm.Cost = KillFilm.MakeCost = 0; KillFilm.Made = 0;
            int lastFrames = 0;

            while (Newspaper.IsUp)
            {
                float age = Time.unscaledTime - up;
                if (age > 0.1f) worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                KillFilm film = Get<KillFilm>(page, "film");
                if (film != null && film.Frames > lastFrames) { lastFrames = film.Frames; frames = film.Frames; info = film.Info; }
                if (film != null && film.Frames > 0 && Time.unscaledTime >= next && shot < 20) { next = Time.unscaledTime + 0.2f; Save(film.Picture, dir + "film-" + round + "-" + (shot++).ToString("00") + ".jpg"); }
                if (!half && age > 2.6f) { half = true; ScreenCapture.CaptureScreenshot(dir + "page-" + round + "-a.png"); }
                if (!end && age > 7.5f) { end = true; ScreenCapture.CaptureScreenshot(dir + "page-" + round + "-b.png"); }
                yield return null;
            }

            AudioSource music = Get<AudioSource>(page, "music");
            Debug.Log("[Preview] film " + round + ": " + info + " | frames " + frames + ", " + (KillFilm.Cost / Mathf.Max(1, frames)).ToString("0.0") + " ms each, made " + KillFilm.Made + " in "
                + KillFilm.MakeCost.ToString("0") + " ms, worst frame " + (worst * 1000f).ToString("0") + " ms, page up " + (Time.unscaledTime - up).ToString("0.0") + " s, music " + (music.clip != null ? music.clip.name : "none")
                + " " + music.volume + ", stand-ins left " + GameObject.FindObjectsByType<KillFilm>(FindObjectsSortMode.None).Length);
        }

        Application.Quit();
    }
}
