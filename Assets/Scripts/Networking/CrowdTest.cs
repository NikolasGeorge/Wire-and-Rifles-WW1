#if DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using FishNet;
using UnityEngine;
using Random = UnityEngine.Random;

// For load tests, in a development build only: a server started with -crowd 64 fills the match
// up to 64 with soldiers nobody plays. To everyone else they are players like any other (body,
// hitboxes, position and pose sent, shot at by the garrison, dead and back again); they walk
// between the objectives and do not shoot. One PC cannot run 64 copies of the game.
public class CrowdTest : MonoBehaviour
{
    private class Man
    {
        public PlayerNetworkSetup setup;
        public PlayerNetworkHealth health;
        public Team team;
        public Vector3 goal;
        public float speed, nextPose, backAt;
    }

    private readonly List<Man> men = new List<Man>();
    private ObjectiveCaptureZone[] zones;
    private int wanted;
    private float nextTold;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        string[] args = Environment.GetCommandLineArgs();
        int at = Array.IndexOf(args, "-crowd");
        if (at < 0 || at + 1 >= args.Length || !int.TryParse(args[at + 1], out int wanted)) return;
        var host = new GameObject("CrowdTest");
        DontDestroyOnLoad(host);
        host.AddComponent<CrowdTest>().wanted = Mathf.Clamp(wanted, 0, 128);
    }

    private void Update()
    {
        var manager = InstanceFinder.ServerManager;
        TeamTicketManager round = TeamTicketManager.Instance;
        ClassSpawnManager spawner = FindSpawner();
        if (manager == null || !manager.Started || spawner == null || round == null || round.NetworkObject == null || round.CurrentPhase != RoundPhase.Live) return;
        zones ??= FindObjectsByType<ObjectiveCaptureZone>();
        int standIns = Mathf.Max(0, wanted - manager.Clients.Count);
        while (men.Count < standIns) men.Add(new Man { team = men.Count % 2 == 0 ? Team.AlliedPowers : Team.CentralPowers, backAt = Time.time + men.Count * 0.1f });
        int up = 0;

        for (int i = 0; i < men.Count; i++)
        {
            Man man = men[i];

            if (man.setup == null)
            {
                if (man.backAt == 0f) man.backAt = Time.time + 5f;
                if (i >= standIns || Time.time < man.backAt) continue;
                float side = man.team == Team.AlliedPowers ? 1f : -1f;
                if (!ClassSpawnManager.TryFindGround(new Vector3(Random.Range(15f, 75f), 3f, side * Random.Range(40f, 130f)), out Vector3 ground)) continue;
                man.setup = spawner.ServerStandIn(man.team, (PlayerClass)(i % 6), ground);
                man.health = man.setup.GetComponent<PlayerNetworkHealth>();
                man.speed = Random.Range(3f, 6f);
                man.goal = ground;
                man.backAt = 0f;
                continue;
            }

            if (man.health.State != PlayerLifeState.Alive) continue;
            up++;
            Vector3 here = man.setup.transform.position, way = man.goal - here;
            way.y = 0f;

            if (way.magnitude < 1.5f)
            {
                Vector3 zone = zones[Random.Range(0, zones.Length)].transform.position;
                man.goal = zone + new Vector3(Random.Range(-20f, 20f), 0f, Random.Range(-25f, 25f));
                continue;
            }

            Vector3 next = here + way.normalized * (man.speed * Time.deltaTime);
            Terrain land = Terrain.activeTerrain;
            next.y = land.SampleHeight(next) + land.transform.position.y + 0.08f;
            man.setup.transform.SetPositionAndRotation(next, Quaternion.RotateTowards(man.setup.transform.rotation, Quaternion.LookRotation(way), 240f * Time.deltaTime));

            if (Time.time >= man.nextPose)
            {
                man.nextPose = Time.time + Random.Range(0.4f, 1.5f);
                man.setup.ServerStandInPose((ushort)(Random.value < 0.3f ? SoldierPoseRules.AimBit : 0));
            }
        }

        if (Time.time < nextTold) return;
        nextTold = Time.time + 15f;
        Debug.Log("[Crowd] " + manager.Clients.Count + " connected, " + up + " stand-ins on their feet of " + standIns);
    }

    private ClassSpawnManager found;
    private ClassSpawnManager FindSpawner() => found != null ? found : found = FindAnyObjectByType<ClassSpawnManager>();
}
#endif
