using System.Collections.Generic;
using UnityEngine;

// Flank defences: flanking is checked, not shut. A bunker at each end of both
// front lines (manned by the garrison like every team-side bunker), and much
// more wire: the two front belts carried on past the trench ends to the map
// edge, a third belt across the flanks, and fields of staggered belt
// segments across no man's land, dense on both flanks and sparse towards the
// middle. The lane to the village stays open, and every belt has gaps, so
// the flanks are a maze to work through rather than a wall.
//
// Planned after everything else with its own random sequence (seed 1915),
// so the map's own pieces (and the hand edits kept on them) do not move.
public static partial class MapBuilder
{
    private static System.Random flankRng;
    private static int flankWireCount;

    private static float FlankRand(float min, float max) => min + (float)flankRng.NextDouble() * (max - min);

    // No man's land rows of wire, from the village edge to just short of the belts.
    private const float FlankRowFirstZ = 54f;
    private const float FlankRowStep = 11f;
    private const float FlankRowLastZ = 121f;

    // Dense on the flanks (outside these x), sparse between them and the lane.
    private const float FlankWestEdgeX = 18f;
    private const float FlankEastEdgeX = 80f;
    private const float OpenMiddleMinX = 27f;   // never wired: the way to the village
    private const float OpenMiddleMaxX = 65f;

    private static void PlanFlanks()
    {
        flankRng = new System.Random(1915);
        flankWireCount = 0;
        var notes = new List<string>();

        // First the front line on past both trench ends and out of the
        // battlefield (MapBuilder.FarCountry), so the bunkers below keep
        // clear of it.
        PlanFrontExtension();

        foreach (int side in new[] { 1, -1 })
        {
            // West: behind the west end of the line (past it there are only
            // a few metres to the edge). East: before the farm road, so that its
            // trench need not cross it (MapBuilder.CoveredWays).
            notes.Add(PlanFlankBunker(side, new Vector2(TrenchWestX + 8f, FrontZ + 16f), "west"));
            notes.Add(PlanFlankBunker(side, new Vector2(TrenchEastX - 3f, FrontZ + 16f), "east"));
        }

        foreach (int side in new[] { 1, -1 })
        {
            PlanFlankWire(side);
        }

        report.AppendLine("Flank bunkers: " + string.Join("; ", notes) + ". Flank wire: " + flankWireCount + " more pieces");
    }

    // preferred: the door as if for the Allied side (z positive). The first
    // spot near it with room for the bunker is taken.
    private static string PlanFlankBunker(int side, Vector2 preferred, string label)
    {
        float roomIn = 1.35f * BunkerScale;
        float[] dxs = { 0f, -3f, 3f, -6f, 6f, -9f, 9f };

        for (float dz = 0f; dz <= 15f; dz += 1.5f)
        {
            foreach (float dx in dxs)
            {
                Vector2 door = new Vector2(preferred.x + dx, (preferred.y + dz) * side);
                Vector2 room = door - new Vector2(0f, roomIn * side);

                if (!BunkerRoomFree(room))
                {
                    continue;
                }

                PlanBunker(door, side, "Flank Bunkers");
                return (side > 0 ? "Allied " : "Central ") + label + " door (" + door.x.ToString("0") + ", " + door.y.ToString("0") + ")";
            }
        }

        return (side > 0 ? "Allied " : "Central ") + label + ": NO ROOM near (" + preferred.x.ToString("0") + ", " + (preferred.y * side).ToString("0") + ")";
    }

    private static bool BunkerRoomFree(Vector2 room)
    {
        const float half = 5.5f;   // 1.5x bunker: 7 m wide, door to back wall about 4.5 m

        if (EdgeDistance(room) > -10f || !IsFree(room, half) || NearTrench(room, half) || RoadDistance(room) < half + 2f
            || LaneDistance(room) < half + 2f)
        {
            return false;
        }

        foreach (Crater crater in craters)
        {
            if (Vector2.Distance(room, crater.center) < crater.radius + half)
            {
                return false;
            }
        }

        return true;
    }

    private static void PlanFlankWire(int side)
    {
        Team team = side > 0 ? Team.AlliedPowers : Team.CentralPowers;

        // 1. The two front belts on past both ends of the trench, to the
        // edge: low wire close in (a gap now and then), runs of high wire
        // further out, as along the line itself.
        foreach (int dir in new[] { 1, -1 })
        {
            float start = dir > 0 ? TrenchEastX + 1.6f : TrenchWestX - 1.6f;
            // On to the out-of-bounds line; the far front's props carry on past it.
            float end = dir > 0 ? PlayArea.xMax + BoundsEdgeDistance + 12f : PlayArea.xMin - BoundsEdgeDistance - 12f;

            for (float x = start; (end - x) * dir > 0f; x += 3.2f * dir)
            {
                if (FlankRand(0f, 1f) < 0.12f)
                {
                    continue;
                }

                AddFlankWire(FortificationType.LowWire, team, new Vector2(x + FlankRand(-0.3f, 0.3f), WireZ1 * side + FlankRand(-0.4f, 0.4f)), FlankRand(-6f, 6f), BeltEdge);
            }

            for (float run = start + FlankRand(0f, 3f) * dir; (end - run) * dir > 0f; run += (9.6f + FlankRand(4f, 7f)) * dir)
            {
                for (int i = 0; i < 3; i++)
                {
                    AddFlankWire(FortificationType.HighWire, team, new Vector2(run + i * 3.2f * dir, WireZ2 * side + FlankRand(-0.3f, 0.3f)), FlankRand(-4f, 4f), BeltEdge);
                }
            }
        }

        // 2. A third belt in front of those, across the flanks only.
        float thirdZ = (WireZ1 - 6f) * side;

        for (float x = PlayArea.xMin; x < PlayArea.xMax; )
        {
            if (x > FlankWestEdgeX + 6f && x < FlankEastEdgeX - 12f)
            {
                x = FlankEastEdgeX - 12f;
                continue;
            }

            x = PlanBeltSegment(team, x, thirdZ + FlankRand(-0.8f, 0.8f), 4 + (int)FlankRand(0f, 3f), FortificationType.LowWire, FlankRand(3f, 5f));
        }

        // 3. No man's land: rows of staggered segments, dense on the
        // flanks, sparse between them and the open middle.
        int row = 0;

        for (float z = FlankRowFirstZ; z <= FlankRowLastZ; z += FlankRowStep, row++)
        {
            float x = PlayArea.xMin + (row % 2 == 0 ? 0f : 5f) + FlankRand(0f, 4f);

            while (x < PlayArea.xMax)
            {
                if (x >= OpenMiddleMinX && x <= OpenMiddleMaxX)
                {
                    x = OpenMiddleMaxX + FlankRand(1f, 6f);
                    continue;
                }

                bool flank = x < FlankWestEdgeX || x > FlankEastEdgeX;
                FortificationType type = FlankRand(0f, 1f) < 0.3f ? FortificationType.HighWire : FortificationType.LowWire;
                int pieces = flank ? 3 + (int)FlankRand(0f, 3f) : 2 + (int)FlankRand(0f, 2f);
                float gap = flank ? FlankRand(4f, 7.5f) : FlankRand(9f, 15f);
                x = PlanBeltSegment(team, x, (z + FlankRand(-1.5f, 1.5f)) * side, pieces, type, gap);
            }
        }
    }

    // A straight run of wire from x along a slight angle; returns where the
    // next one starts (after the gap).
    private static float PlanBeltSegment(Team team, float x, float z, int pieces, FortificationType type, float gap)
    {
        float angle = FlankRand(-12f, 12f);
        Vector2 along = new Vector2(Mathf.Cos(angle * Mathf.Deg2Rad), Mathf.Sin(angle * Mathf.Deg2Rad));
        Vector2 start = new Vector2(x, z);

        for (int i = 0; i < pieces; i++)
        {
            // The wire runs along its own x: yaw -angle lines it up.
            AddFlankWire(type, team, start + along * (i * 3.2f), -angle + FlankRand(-5f, 5f));
        }

        return x + along.x * pieces * 3.2f + gap;
    }

    // The front belts run to the out-of-bounds line; everything else stays
    // inside the map edge.
    private const float BeltEdge = BoundsEdgeDistance - 1f;
    private const float FieldEdge = -3f;

    private static void AddFlankWire(FortificationType type, Team team, Vector2 at, float yaw, float maxEdge = FieldEdge)
    {
        if (!FlankWireSpotFree(at, maxEdge))
        {
            return;
        }

        wirePlans.Add((type, team, at, Mathf.Repeat(yaw, 360f)));

        // Small, so the next piece of the run (3.2 m on) still fits, but the
        // trees and debris scattered later keep off it.
        occupied.Add(new Vector3(at.x, at.y, 0.6f));
        flankWireCount++;
    }

    private static bool FlankWireSpotFree(Vector2 p, float maxEdge)
    {
        if (EdgeDistance(p) > maxEdge || !IsFree(p, 1.6f) || NearTrench(p, 2f) || RoadDistance(p) < 3.5f || LaneDistance(p) < 4f
            || (p.x >= OpenMiddleMinX && p.x <= OpenMiddleMaxX && Mathf.Abs(p.y) < WireZ1 - 3f))
        {
            return false;
        }

        // Clear of the bunkers' doors and windows, and of anything planned
        // there (fences, trees, wrecks) that is not in the occupied list.
        foreach (Vector2 bunker in bunkerSpots)
        {
            if (Vector2.Distance(p, bunker) < 8f)
            {
                return false;
            }
        }

        foreach (var item in planned)
        {
            if ((item.at - p).sqrMagnitude < 2.2f * 2.2f)
            {
                return false;
            }
        }

        foreach (var item in tiltedPlans)
        {
            if ((item.at - p).sqrMagnitude < 1.5f * 1.5f)
            {
                return false;
            }
        }

        return true;
    }
}
