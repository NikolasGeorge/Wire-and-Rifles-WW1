using System;
using System.Collections.Generic;

// How gas and smoke spread: from where a shell or grenade lets them out, over
// the ground, quicker down than up, along trenches and into holes, round walls,
// in at doors and windows and over what is lower than itself, never through
// anything solid. On a square grid, the easiest way first, until it has come as
// far as it can or has run out. The server and every
// client work out the same cloud from the same ground, so that what is seen is
// what counts. Pure for unit tests; CloudGround is the real ground.

public interface ICloudGround
{
    // How high a cloud can stand there, up to `tall`: less under a roof. solid:
    // there is more about than open ground.
    float Headroom(float x, float y, float z, float tall, out bool solid);

    // From a spot to the one next to it, for a cloud `tall` metres high there:
    // the floor it comes to. In a doorway not to the middle of the next cell but
    // to the side of it that can be got to. False = no way.
    bool Way(float x, float y, float z, float tall, bool solid, ref float toX, ref float toZ, out float floor);

    // How far a spot lies below the ground round it, in metres (0 = open ground).
    float Hollow(float x, float y, float z);

    // Nothing solid between two spots.
    bool Open(float ax, float ay, float az, float bx, float by, float bz);
}

public sealed class FlowStyle
{
    public float Cell = 1.5f;

    // On open level ground it is a dome this wide (radius) and this high.
    public float Reach;
    public float Tall;

    // Where it has run further, down in the low places, it is no lower than this.
    public float Least;

    // Seconds until it is that wide; then metres a second along the low ground.
    public float GrowSeconds;
    public float SeepSpeed;

    // How much there is, against such a dome: what runs off into a trench is
    // missing outside. 0 = more than enough.
    public float Amount;

    // Along a trench it gets up to so many times further than over open ground,
    // and once more; along a shallow one half of that.
    public float LowPull = 2.2f;

    // Metres it goes down at one go: fire does not pour off a bridge.
    public float Drop = float.MaxValue;
}

public struct FlowCell
{
    public float X, Z;   // its middle, or beside it
    public float Floor;  // the height of what it lies on
    public float Tall;   // metres of it above that
    public float Low;    // ICloudGround.Hollow
    public float Run;    // metres it has come
    public float Share;  // 0 at the source, 1 as far as it gets
    public float At;     // seconds it arrives
    public int From;     // the cell it came from, or -1
    public int Other;    // one at another height in the same place (in a bunker, and on it), or -1
    public bool Solid;   // walls, a roof or the like close by
}

public sealed class CloudFlow
{
    private const float LowDepth = 0.5f;
    private const float DownPull = 1.5f;
    private const float Climb = 10f;    // metres of way for every metre up, by its own height: a tall cloud rolls over a bank, a low one stays in its trench
    private const float Rough = 0.22f;  // no two sides of it alike
    private const float OverBrim = 0.7f;

    // Floors nearer to each other than this are the same one. And a man stands
    // in a cell whose floor is up to this much higher: at the foot of a bank.
    private const float SameFloor = 1.2f;
    private const float Under = 2f;

    public readonly FlowStyle Style;
    public readonly List<FlowCell> Cells = new List<FlowCell>();
    public bool Done { get; private set; }

    private struct Open
    {
        public float Cost;
        public int X, Z;
        public float AtX, AtZ;
        public float Floor;
        public float Low;
        public float Run;
        public float Start;
        public int From;
    }

    private readonly ICloudGround ground;
    private readonly int seed;
    private readonly Dictionary<long, int> index = new Dictionary<long, int>();
    private readonly Dictionary<long, (float floor, float low)> hollows = new Dictionary<long, (float, float)>();
    private readonly List<Open> heap = new List<Open>();
    private float left;
    private float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;

    public CloudFlow(ICloudGround ground, FlowStyle style, int seed)
    {
        this.ground = ground;
        this.seed = seed;
        Style = style;
    }

    // It comes out here, `at` seconds from the start.
    public void Let(float x, float y, float z, float at)
    {
        left += Style.Amount * 2f / 3f * (float)Math.PI * Style.Reach * Style.Reach * Style.Tall;
        Push(new Open { X = Grid(x), Z = Grid(z), AtX = x, AtZ = z, Floor = y, Low = ground.Hollow(x, y, z), Start = at, From = -1 });
        Done = false;
    }

    public void Finish()
    {
        while (!Done)
        {
            Step(1000);
        }
    }

    // So many cells more: a long trench line is spread over several frames.
    public void Step(int cells)
    {
        while (cells-- > 0)
        {
            if (heap.Count == 0 || Style.Amount > 0f && left <= 0f)
            {
                heap.Clear();
                Done = true;
                return;
            }

            Open next = Pop();

            if (!Has(next.X, next.Z, next.Floor))
            {
                Settle(next);
            }
        }
    }

    private bool Has(int x, int z, float floor)
    {
        for (int i = index.TryGetValue(Key(x, z), out int first) ? first : -1; i >= 0; i = Cells[i].Other)
        {
            if (Math.Abs(Cells[i].Floor - floor) < SameFloor)
            {
                return true;
            }
        }

        return false;
    }

    private void Settle(Open open)
    {
        float x = open.AtX, z = open.AtZ;
        float low = open.Low;
        float out01 = Math.Min(1f, open.Run / Style.Reach);
        float tall = Math.Max(Style.Tall * (float)Math.Sqrt(1f - out01 * out01), Math.Max(Style.Least, low > 0.3f ? low + OverBrim : 0f));
        tall = ground.Headroom(x, open.Floor, z, tall, out bool solid);
        long key = Key(open.X, open.Z);

        var cell = new FlowCell
        {
            X = x, Z = z, Floor = open.Floor, Tall = tall, Low = low, Run = open.Run, Share = Math.Min(1f, open.Cost / Style.Reach),
            At = open.Start + Arrives(open.Run), From = open.From, Other = index.TryGetValue(key, out int first) ? first : -1, Solid = solid
        };

        int me = Cells.Count;
        index[key] = me;
        Cells.Add(cell);
        left -= tall * Style.Cell * Style.Cell;
        minX = Math.Min(minX, x);
        maxX = Math.Max(maxX, x);
        minZ = Math.Min(minZ, z);
        maxZ = Math.Max(maxZ, z);

        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                int nx = open.X + dx, nz = open.Z + dz;

                if (dx == 0 && dz == 0 || Has(nx, nz, open.Floor))
                {
                    continue;
                }

                float toX = (nx + 0.5f) * Style.Cell, toZ = (nz + 0.5f) * Style.Cell;

                float metres = Style.Cell * (dx != 0 && dz != 0 ? 1.41421f : 1f);

                // Even along the lowest trench it could not get there: not worth looking.
                if (open.Cost + metres * 0.2f > Style.Reach
                    || !ground.Way(x, open.Floor, z, tall, solid, ref toX, ref toZ, out float floor) || Has(nx, nz, floor))
                {
                    continue;
                }

                float rise = floor - open.Floor;

                if (-rise > Style.Drop)
                {
                    continue;
                }

                float hollow = HollowAt(nx, nz, toX, floor, toZ);
                float cost = metres * (1f + Rough * (Chance(nx, nz) * 2f - 1f)) / (1f + Style.LowPull * (1f - (float)Math.Exp(-hollow / LowDepth)));
                cost = rise > 0f ? cost + rise * Climb / tall : cost / (1f - DownPull * rise / metres);
                cost += open.Cost;

                if (cost <= Style.Reach)
                {
                    Push(new Open { Cost = cost, X = nx, Z = nz, AtX = toX, AtZ = toZ, Floor = floor, Low = hollow, Run = open.Run + metres, Start = open.Start, From = me });
                }
            }
        }
    }

    // Asked from every side: looked up once.
    private float HollowAt(int gridX, int gridZ, float x, float floor, float z)
    {
        long key = Key(gridX, gridZ);

        if (hollows.TryGetValue(key, out (float floor, float low) known) && Math.Abs(known.floor - floor) < 0.3f)
        {
            return known.low;
        }

        float low = Math.Max(0f, ground.Hollow(x, floor, z));
        hollows[key] = (floor, low);
        return low;
    }

    // Seconds after it was let out that it has come so far: fast, slower, and
    // then at the pace it creeps along at.
    private float Arrives(float run)
    {
        float share = Math.Min(1f, run / Style.Reach);
        float eased = 0.5f - (float)Math.Sin(Math.Asin(1.0 - 2.0 * share) / 3.0); // SmokeRules.RadiusAt backwards
        return Style.GrowSeconds * eased + Math.Max(0f, run - Style.Reach) / Style.SeepSpeed;
    }

    // What lies there, for someone with his feet at that height: not what is on
    // the roof over him.
    public bool TryFind(float x, float y, float z, out FlowCell cell)
    {
        cell = default;
        bool found = false;

        for (int i = index.TryGetValue(Key(Grid(x), Grid(z)), out int first) ? first : -1; i >= 0; i = Cells[i].Other)
        {
            if (Cells[i].Floor <= y + Under && (!found || Cells[i].Floor > cell.Floor))
            {
                cell = Cells[i];
                found = true;
            }
        }

        return found;
    }

    // The same for a man, of whom there is more than one spot: in a corner that no
    // cell has its middle in he has what lies beside him. Never what lies on the
    // other side of a wall.
    public bool TryReach(float x, float y, float z, out FlowCell cell)
    {
        if (TryFind(x, y, z, out cell) && (!cell.Solid && y < cell.Floor + 1f || Beside(cell, x, y, z)))
        {
            return true;
        }

        FlowCell nearest = default;
        float best = Style.Cell * 1.75f * (Style.Cell * 1.75f);
        bool found = false;

        for (int n = 0; n < 25; n++)
        {
            for (int i = index.TryGetValue(Key(Grid(x) + n % 5 - 2, Grid(z) + n / 5 - 2), out int first) ? first : -1; i >= 0; i = Cells[i].Other)
            {
                FlowCell other = Cells[i];
                float apart = (other.X - x) * (other.X - x) + (other.Z - z) * (other.Z - z);

                if (other.Solid && apart < best && Math.Abs(other.Floor - y) < SameFloor && Beside(other, x, y, z))
                {
                    best = apart;
                    nearest = other;
                    found = true;
                }
            }
        }

        cell = nearest;
        return found;
    }

    private bool Beside(FlowCell cell, float x, float y, float z)
    {
        float up = Math.Min(1f, cell.Tall * 0.6f), height = Math.Max(cell.Floor, y) + up;

        // Up to him first: not through the bridge he stands on.
        return (y < cell.Floor + 0.5f || ground.Open(cell.X, cell.Floor + up, cell.Z, cell.X, height, cell.Z))
            && ground.Open(cell.X, height, cell.Z, x, height, z);
    }

    // Whether any of it is so near to there, `since` seconds from the start.
    public bool Near(float x, float z, float metres, float since)
    {
        if (Cells.Count == 0 || x < minX - metres || x > maxX + metres || z < minZ - metres || z > maxZ + metres)
        {
            return false;
        }

        int reach = (int)Math.Ceiling(metres / Style.Cell);

        for (int dx = -reach; dx <= reach; dx += 2)
        {
            for (int dz = -reach; dz <= reach; dz += 2)
            {
                if (dx * dx + dz * dz > reach * reach)
                {
                    continue;
                }

                for (int i = index.TryGetValue(Key(Grid(x) + dx, Grid(z) + dz), out int first) ? first : -1; i >= 0; i = Cells[i].Other)
                {
                    if (since >= Cells[i].At)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    // Whether the line from a to b goes through it, `since` seconds from the start.
    public bool Crosses(float ax, float ay, float az, float bx, float by, float bz, float since)
    {
        float half = Style.Cell * 0.5f;
        float from = 0f, to = 1f;

        if (Cells.Count == 0 || !Clip(ax, bx - ax, minX - half, maxX + half, ref from, ref to) || !Clip(az, bz - az, minZ - half, maxZ + half, ref from, ref to))
        {
            return false;
        }

        float dx = bx - ax, dy = by - ay, dz = bz - az;
        float length = (float)Math.Sqrt(dx * dx + dz * dz) * (to - from);
        int steps = Math.Max(1, (int)Math.Ceiling(length / (Style.Cell * 0.6f)));

        for (int i = 0; i <= steps; i++)
        {
            float t = from + (to - from) * i / steps;
            float y = ay + dy * t;

            for (int c = index.TryGetValue(Key(Grid(ax + dx * t), Grid(az + dz * t)), out int first) ? first : -1; c >= 0; c = Cells[c].Other)
            {
                if (since >= Cells[c].At && y >= Cells[c].Floor - 0.5f && y <= Cells[c].Floor + Cells[c].Tall)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool Clip(float start, float way, float min, float max, ref float from, ref float to)
    {
        if (Math.Abs(way) < 1e-6f)
        {
            return start >= min && start <= max;
        }

        float a = (min - start) / way, b = (max - start) / way;
        from = Math.Max(from, Math.Min(a, b));
        to = Math.Min(to, Math.Max(a, b));
        return from <= to;
    }

    private int Grid(float metres) => (int)Math.Floor(metres / Style.Cell);

    private static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;

    // 0 to 1, always the same for a cell of a cloud.
    private float Chance(int x, int z)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + z * 668265263 + seed * 1274126177);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h ^ (h >> 16)) & 0xffff) / 65535f;
        }
    }

    // ---- The next easiest way (a heap) ----

    private void Push(Open open)
    {
        heap.Add(open);
        int i = heap.Count - 1;

        while (i > 0 && heap[(i - 1) / 2].Cost > heap[i].Cost)
        {
            (heap[i], heap[(i - 1) / 2]) = (heap[(i - 1) / 2], heap[i]);
            i = (i - 1) / 2;
        }
    }

    private Open Pop()
    {
        Open top = heap[0];
        int last = heap.Count - 1;
        heap[0] = heap[last];
        heap.RemoveAt(last);

        for (int i = 0; ;)
        {
            int least = i, a = 2 * i + 1, b = a + 1;
            if (a < last && heap[a].Cost < heap[least].Cost) least = a;
            if (b < last && heap[b].Cost < heap[least].Cost) least = b;
            if (least == i) return top;
            (heap[i], heap[least]) = (heap[least], heap[i]);
            i = least;
        }
    }
}
