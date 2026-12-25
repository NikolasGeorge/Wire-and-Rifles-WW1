using System.Collections.Generic;
using UnityEngine;

// Where an elite's kit lies (EliteRules). A plain object of the map; whether the crate is
// there now is the server's word (FortificationManager.Elites). For another map: put it on
// an empty with the crate as `body` under it, every one with its own number from 0 to 7.
public class EliteCrate : MonoBehaviour
{
    public static readonly List<EliteCrate> All = new List<EliteCrate>();

    public int number;
    public GameObject body;

    private void OnEnable() => All.Add(this);
    private void OnDisable() => All.Remove(this);

    public bool There => FortificationManager.Instance != null && FortificationManager.Instance.EliteThere(number);

    private void Update()
    {
        bool there = There;

        if (body != null && body.activeSelf != there)
        {
            body.SetActive(there);
        }
    }

    // The number of the one he can take from here, or -1. slack: metres more, for the server.
    public static int At(Vector3 feet, bool alive, EliteKind has, float slack = 0f)
    {
        foreach (EliteCrate crate in All)
        {
            if (crate.There && EliteRules.CanTake(alive, has, Mathf.Max(0f, Vector3.Distance(feet, crate.transform.position) - slack), 0f))
            {
                return crate.number;
            }
        }

        return -1;
    }
}
