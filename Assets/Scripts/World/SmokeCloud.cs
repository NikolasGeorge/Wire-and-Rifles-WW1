using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// What a smoke grenade or shell looks like: low-poly puffs (Shaders/SmokePuff)
// that billow up where it lies and pour on along the ground to wherever its
// SmokeField goes: down into trenches and holes, round walls. The same on every
// screen. Prefabs/Effects/SmokeGrenadeCloud and SmokeShellCloud, made by Tools >
// Wire and Warfare > Set Up Shelling.
public class SmokeCloud : MonoBehaviour
{
    public ParticleSystem puffs;

    [Tooltip("Small ones bubbling off the outside. None = it stands still.")]
    public ParticleSystem loose;
    public float looseEvery = 0.085f;

    [Tooltip("The Officer's smoke shell, not the grenade.")]
    public bool fromShell;

    [Tooltip("Seconds after which the first and the last puff are gone.")]
    public Vector2 gone = new Vector2(11f, 13.2f);

    // Slowing down over the first tenth of its life, then creeping on: metres
    // for every metre a second it starts with and second it lives. The curve is
    // the prefab's (ShellingSetup.Creep).
    public const float MovesFor = 0.1f;
    public const float CreepShare = 0.008f;
    private const float WayPerSecond = 0.0558f;

    private struct Puff
    {
        public float At;
        public Vector3 From, To;
        public float Size;
        public float Life;
        public float Shade;
        public Vector3 Turn;
        public bool Outside;
    }

    private readonly List<Puff> plan = new List<Puff>();
    private float start;
    private float nextLoose = 0.7f;
    private int next;
    private System.Random random;
    private IEnumerator planning;

    public SmokeSize Size => fromShell ? SmokeRules.Shell : SmokeRules.Grenade;
    public int Puffs => plan.Count;

    private void Start()
    {
        Plan();
    }

    // The set-up tool's preview calls it itself.
    public void Plan()
    {
        if (random != null)
        {
            return;
        }

        SmokeField field = SmokeField.Add(transform.position, Size);
        random = new System.Random(field.Seed);
        start = field.Start;
        planning = Planning(field);
        KeepPlanning();
    }

    // A few milliseconds of it among walls: a little every frame.
    private bool KeepPlanning()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();

        while (planning != null)
        {
            if (!planning.MoveNext())
            {
                planning = null;
            }
            else if (Application.isPlaying && watch.Elapsed.TotalMilliseconds > 1.5)
            {
                return false;
            }
        }

        return true;
    }

    private IEnumerator Planning(SmokeField field)
    {
        float reach = Size.Radius, apart = reach * 0.205f;
        List<FlowCell> cells = field.Flow.Cells;
        var spots = new List<(float order, Vector3 at, int cell, float outer)>();

        for (int i = 0; i < cells.Count; i++)
        {
            FlowCell cell = cells[i];
            bool seeping = cell.Run > reach || cell.Low > 0.4f && cell.Run > reach * 0.6f;

            if (!seeping && cell.Run > reach * 0.88f)
            {
                continue; // the ones inside of it are wide enough
            }

            float top = Mathf.Max(0.4f, seeping ? cell.Tall * 0.5f : cell.Tall - reach * 0.17f);
            float y = Mathf.Min(reach * 0.13f, top);

            // Under a roof: all of the room, from its floor up.
            if (cell.Solid && cell.Tall < reach * 0.5f)
            {
                top = Mathf.Max(top, cell.Tall - 0.6f);
                y = Mathf.Min(0.6f, top);
            }

            for (; y <= top + 0.01f; y += apart * 0.7f)
            {
                float outer = seeping ? 1f : Mathf.Max(cell.Run / (reach * 0.88f), y / Mathf.Max(0.1f, top));
                float shake = field.Flow.Style.Cell * (cell.Solid ? 0f : 0.4f);
                var at = new Vector3(cell.X + Roll(-shake, shake), cell.Floor + y, cell.Z + Roll(-shake, shake));

                // The outside first; a few inside, for whoever stands in it.
                if (outer > 0.72f || Roll(0f, 1f) < 0.3f)
                {
                    spots.Add((Roll(0f, 1f) - (outer > 0.72f ? 1f : 0f), at, i, outer));
                }
            }
        }

        spots.Sort((a, b) => a.order.CompareTo(b.order));

        foreach ((float _, Vector3 at, int cell, float outer) in spots)
        {
            yield return null;
            bool free = true;
            FlowCell to = cells[cell];
            Vector3 where = at;
            float size = reach * Mathf.Lerp(0.6f, 0.36f, Mathf.InverseLerp(0.4f, 1f, outer)) * Roll(0.85f, 1.2f);
            size = Mathf.Min(size, to.Tall * (to.Solid ? 0.9f : 1.5f));
            float near = apart;

            // Between walls smaller ones, and closer together.
            if (to.Solid)
            {
                float fits = CloudGround.Fit(ref where, size, to.Floor);
                near *= Mathf.Max(0.3f, Mathf.Min(1f, fits / size));
                size = fits;
            }

            foreach (Puff other in plan)
            {
                if ((other.To - where).sqrMagnitude < near * near)
                {
                    free = false;
                    break;
                }
            }

            if (!free)
            {
                continue;
            }

            float life = Roll(gone.x, gone.y);
            bool far = to.Run > reach * 0.9f;
            Vector3 from = Back(cells, cell, far ? reach * 0.5f : reach * 2f, where, !far);
            float leaves = far ? Mathf.Max(0f, to.At - (life * MovesFor) * 0.5f) : Roll(0f, 0.25f);
            life = Mathf.Max(1f, life - leaves);
            plan.Add(new Puff
            {
                At = leaves, From = from, To = where, Size = size, Life = life, Outside = outer > 0.72f,
                Shade = Mathf.Lerp(Roll(0.88f, 0.96f), Roll(0.94f, 1f), Mathf.Clamp01((where.y - to.Floor) / (reach * 0.4f))),
                Turn = new Vector3(Roll(0f, 360f), Roll(0f, 360f), Roll(0f, 360f))
            });
        }

        plan.Sort((a, b) => a.At.CompareTo(b.At));
    }

    // The way it came, so many metres back, or as far as it can come from in a
    // straight line. low: from the canister on the ground.
    public static Vector3 Back(List<FlowCell> cells, int cell, float metres, Vector3 to, bool low = false)
    {
        float run = cells[cell].Run;
        bool solid = cells[cell].Solid;
        Vector3 from = to;

        while (cells[cell].From >= 0 && run - cells[cell].Run < metres)
        {
            cell = cells[cell].From;
            solid |= cells[cell].Solid;
            var next = new Vector3(cells[cell].X, cells[cell].Floor + Mathf.Min(low ? 0.4f : 1f, cells[cell].Tall * 0.4f), cells[cell].Z);

            if (solid && !CloudGround.Clear(next, to))
            {
                break;
            }

            from = next;
        }

        return from;
    }

    // So fast at first that it ends up there.
    public static Vector3 Speed(Vector3 from, Vector3 to, float life) => (to - from) / (life * WayPerSecond);

    private void Update()
    {
        StepTo(Time.time - start);
    }

    public void StepTo(float since)
    {
        if (!KeepPlanning())
        {
            return;
        }

        while (next < plan.Count && plan[next].At <= since)
        {
            Puff puff = plan[next++];
            byte shade = (byte)(255f * puff.Shade);
            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = puff.From,
                velocity = Speed(puff.From, puff.To, puff.Life),
                startLifetime = puff.Life,
                startSize = puff.Size,
                startColor = new Color32(shade, shade, shade, 255),
                rotation3D = puff.Turn
            }, 1);
        }

        while (loose != null && plan.Count > 0 && nextLoose <= since && since < Size.Seconds - 2.5f)
        {
            nextLoose += looseEvery;
            Puff near = plan[random.Next(next == 0 ? plan.Count : next)];

            if (near.Outside)
            {
                loose.Emit(new ParticleSystem.EmitParams { position = near.To + new Vector3(Roll(-0.3f, 0.3f), Roll(0.1f, 0.4f), Roll(-0.3f, 0.3f)) * near.Size, applyShapeToPosition = false }, 1);
            }
        }
    }

    private float Roll(float min, float max) => min + (float)random.NextDouble() * (max - min);
}
