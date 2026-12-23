using System.Collections.Generic;
using UnityEngine;

// Marker object for a team's spawn region. Child transforms are the actual
// spawn points; with no children the area's own transform is used.
public class TeamSpawnArea : MonoBehaviour
{
    public Team team = Team.AlliedPowers;

    // The middle of the team's spawn points: the same every time, unlike
    // GetSpawnPoint, which picks one of them at random.
    public static bool TryGetCentre(Team team, out Vector3 centre)
    {
        centre = Vector3.zero;

        foreach (TeamSpawnArea area in FindObjectsByType<TeamSpawnArea>())
        {
            if (area.team != team)
            {
                continue;
            }

            int points = area.transform.childCount;

            if (points == 0)
            {
                centre = area.transform.position;
                return true;
            }

            foreach (Transform point in area.transform)
            {
                centre += point.position / points;
            }

            return true;
        }

        return false;
    }

    public static Transform GetSpawnPoint(Team team)
    {
        List<Transform> points = GetSpawnPoints(team);
        return points.Count > 0 ? points[Random.Range(0, points.Count)] : null;
    }

    public static List<Transform> GetSpawnPoints(Team team)
    {
        var points = new List<Transform>();

        foreach (TeamSpawnArea area in FindObjectsByType<TeamSpawnArea>())
        {
            if (area.team != team)
            {
                continue;
            }

            foreach (Transform point in area.transform)
            {
                points.Add(point);
            }

            if (points.Count == 0)
            {
                points.Add(area.transform);
            }

            break;
        }

        return points;
    }
}
