using System.Collections.Generic;
using UnityEngine;

// The water standing in old shell holes (its children, put there by MapBuilder.Puddles.cs):
// it runs off where somebody digs or a shell bursts, and is there again when the ground is.
// Only to look at: one walks through it. Put it on any group of flat sheets of water.
public class ShellHoleWater : MonoBehaviour
{
    private readonly List<Transform> gone = new List<Transform>();

    private void OnEnable()
    {
        TerrainDigManager.Dug += OnDug;
        TerrainDigManager.GroundReset += OnReset;
    }

    private void OnDisable()
    {
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= OnReset;
    }

    private void OnDug(Vector3 point, float radius)
    {
        foreach (Transform sheet in transform)
        {
            if (!sheet.gameObject.activeSelf)
            {
                continue;
            }

            Vector3 off = sheet.position - point;
            off.y = 0f;
            // Told of with a metre more round it than it is wide.
            float reach = Mathf.Max(0f, radius - 0.8f) + sheet.localScale.x * 0.8f;

            if (off.sqrMagnitude < reach * reach)
            {
                sheet.gameObject.SetActive(false);
                gone.Add(sheet);
            }
        }
    }

    private void OnReset()
    {
        foreach (Transform sheet in gone)
        {
            if (sheet != null)
            {
                sheet.gameObject.SetActive(true);
            }
        }

        gone.Clear();
    }
}
