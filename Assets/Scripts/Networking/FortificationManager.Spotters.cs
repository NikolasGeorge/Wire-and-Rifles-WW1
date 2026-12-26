using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

// Spotters for the trench mortar (the user: "Shooting on Spotted markers will give 50% more accuracy.
// So 2 makes it pin point"): whoever looks through field glasses or the trench periscope marks a spot,
// which his side sees in the world and its mortars on their maps (MortarSpotter). It stays where it was put. A bomb laid on it lands half as far from it
// as it would have, one that two of them have marked right on it. Whatever threw it off, wind and all:
// so a crew that had corrected already is only helped. The mark goes with the man who made it.
// Numbers in MortarRules.
public partial class FortificationManager
{
    public struct SpotMark
    {
        public int client;
        public Team team;
        public Vector3 at;
        public float till;
    }

    // ---- Server ----

    private readonly List<SpotMark> serverMarks = new List<SpotMark>();
    private readonly Dictionary<int, float> serverMarkedAt = new Dictionary<int, float>();
    private float nextMarkCheck;

    [ServerRpc(RequireOwnership = false)]
    public void RequestSpotMark(Vector3 at, NetworkConnection sender = null)
    {
        PlayerNetworkSetup spotter = sender != null && sender.FirstObject != null ? sender.FirstObject.GetComponent<PlayerNetworkSetup>() : null;

        if (spotter == null || !spotter.IsAliveNow() || !MaySpot(spotter) || !ServerValidation.IsFinite(at)
            || (serverMarkedAt.TryGetValue(sender.ClientId, out float last) && Time.time - last < 0.8f)
            || !Sees(spotter.transform.position, at))
        {
            return;
        }

        serverMarkedAt[sender.ClientId] = Time.time;
        serverMarks.RemoveAll(m => m.client == sender.ClientId);
        serverMarks.Add(new SpotMark { client = sender.ClientId, team = spotter.AssignedTeam, at = at, till = Time.time + MortarRules.SpotSeconds });
        ServerTellMark(spotter.AssignedTeam, sender.ClientId, at, MortarRules.SpotSeconds);
    }

    // Every Officer and every Scout: they have something to look through.
    public static bool MaySpot(PlayerNetworkSetup man) => man.Carries(EquipmentType.Binoculars) || man.Carries(EquipmentType.Periscope);

    // Standing, crouched or with the periscope up; not to the metre, he may have moved since.
    private static bool Sees(Vector3 feet, Vector3 at)
    {
        foreach (float high in new[] { 1.6f, 1f, 2.35f })
        {
            Vector3 eye = feet + Vector3.up * high, way = at - eye;
            float far = way.magnitude;

            if (far < MortarRules.SpotFar && (!FirstSolid(eye, way / Mathf.Max(0.01f, far), far, out RaycastHit hit) || hit.distance > far - 3f))
            {
                return true;
            }
        }

        return false;
    }

    private void ServerTellMark(Team team, int client, Vector3 at, float seconds)
    {
        foreach (NetworkConnection mate in ServerManager.Clients.Values)
        {
            if (mate != null && mate.IsActive && mate.FirstObject != null && mate.FirstObject.TryGetComponent(out PlayerNetworkSetup man) && man.AssignedTeam == team)
            {
                TargetSpotMark(mate, client, team, at, seconds);
            }
        }
    }

    // Gone with its time, and with him.
    private void ServerTickMarks()
    {
        if (serverMarks.Count == 0 || Time.time < nextMarkCheck)
        {
            return;
        }

        nextMarkCheck = Time.time + 0.5f;

        for (int i = serverMarks.Count - 1; i >= 0; i--)
        {
            SpotMark mark = serverMarks[i];
            PlayerNetworkSetup his = FindPlayerByClientId(mark.client);

            if (Time.time > mark.till || his == null || !his.IsAliveNow() || his.AssignedTeam != mark.team)
            {
                serverMarks.RemoveAt(i);
                ServerTellMark(mark.team, mark.client, mark.at, 0f);
            }
        }
    }

    // The marks a bomb is on that was laid for one place and would land at the other: their middle, and whose they are.
    private bool ServerMarkedFor(Team team, Vector3 laid, Vector3 lands, out Vector3 middle, out List<int> spotters, out float share)
    {
        middle = default;
        share = 0f;
        spotters = null;
        int nearest = -1;
        float best = MortarRules.SpotFades;

        for (int i = 0; i < serverMarks.Count; i++)
        {
            float off = Mathf.Min(HorizontalDistance(serverMarks[i].at, laid), HorizontalDistance(serverMarks[i].at, lands));

            if (serverMarks[i].team == team && off <= best)
            {
                best = off;
                nearest = i;
            }
        }

        if (nearest < 0)
        {
            return false;
        }

        spotters = new List<int>();

        foreach (SpotMark mark in serverMarks)
        {
            if (mark.team == team && HorizontalDistance(mark.at, serverMarks[nearest].at) <= MortarRules.SpotTogether)
            {
                spotters.Add(mark.client);
                middle += mark.at;
            }
        }

        middle /= spotters.Count;
        share = MortarRules.SpotShare(spotters.Count, Mathf.Min(HorizontalDistance(middle, laid), HorizontalDistance(middle, lands)));
        if (share > 0f) return true;
        spotters = null;
        return false;
    }

    // Lays it anew till it comes down where it is wanted, wind and walls and all. right, ahead: as the mortar was set down.
    public static void ServerLayOn(Vector3 wanted, Vector3 muzzle, float down, Vector2 wind, Vector3 lands, ref float right, ref float ahead)
    {
        float aside = right, on = ahead, best = HorizontalDistance(lands, wanted);
        Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, down, 0f));

        for (int i = 0; i < 4 && best > 0.3f; i++)
        {
            Vector3 off = back * (wanted - lands);
            aside += off.x;
            on += off.z;
            float metres = Mathf.Min(MortarRules.MaxRange, new Vector2(aside, on).magnitude);

            if (!MortarGun.Trace(muzzle, down + Mathf.Atan2(aside, on) * Mathf.Rad2Deg, metres, out lands, out _, wind))
            {
                return;
            }

            float now = HorizontalDistance(lands, wanted);

            if (now < best)
            {
                best = now;
                right = aside;
                ahead = on;
            }
        }
    }

    // While a bomb that they had marked for goes off: whom it brings down is to their credit too.
    private List<int> serverBlastSpotters;

    public void ServerTellSpotters(string victim)
    {
        if (serverBlastSpotters == null)
        {
            return;
        }

        foreach (int client in serverBlastSpotters)
        {
            if (FindPlayerByClientId(client) is PlayerNetworkSetup spotter && spotter != null)
            {
                spotter.ServerTellSpotted(victim);
            }
        }
    }

    // ---- Clients ----

    private readonly List<SpotMark> marks = new List<SpotMark>();

    [TargetRpc]
    private void TargetSpotMark(NetworkConnection connection, int client, Team team, Vector3 at, float seconds)
    {
        marks.RemoveAll(m => m.client == client || Time.time > m.till);

        if (seconds > 0f)
        {
            marks.Add(new SpotMark { client = client, team = team, at = at, till = Time.time + seconds });
            if (MortarCrew.Busy) MortarCrew.Local.Marked();
        }
    }

    // What his side has marked, those on one spot together: where, by how many, and for how much longer.
    public void Marked(Team team, List<(Vector3 at, int spotters, float left)> into)
    {
        into.Clear();
        marks.RemoveAll(m => Time.time > m.till);

        for (int i = 0; i < marks.Count; i++)
        {
            if (marks[i].team != team || marks.FindIndex(m => m.team == team && HorizontalDistance(m.at, marks[i].at) <= MortarRules.SpotTogether) < i)
            {
                continue;
            }

            Vector3 sum = Vector3.zero;
            int count = 0;
            float left = 0f;

            foreach (SpotMark mark in marks)
            {
                if (mark.team == team && HorizontalDistance(mark.at, marks[i].at) <= MortarRules.SpotTogether)
                {
                    sum += mark.at;
                    count++;
                    left = Mathf.Max(left, mark.till - Time.time);
                }
            }

            into.Add((sum / count, count, left));
        }
    }
}
