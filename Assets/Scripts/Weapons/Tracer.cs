using System.Collections.Generic;
using UnityEngine;

// Bullets in the air, for every gun in the game: the player's own, other players' and the
// garrison's (TracerRules). One object with a handful of lines used over and over.
public class Tracer : MonoBehaviour
{
    private const int Most = 96;
    private static readonly Color Core = new Color(1f, 0.9f, 0.62f, 1f), Halo = new Color(1f, 0.5f, 0.12f, 0.4f);

    private class Flight
    {
        public LineRenderer line, halo;
        public Vector3 start, way;
        public float distance, speed, at, begins;
        public bool flying;
    }

    private static Tracer instance;
    private static Material material;
    private readonly List<Flight> flights = new List<Flight>();
    private int next;

    // travelTime: the bullet's own, so that the streak is there as it strikes.
    public static void Show(Vector3 from, Vector3 to, float travelTime, bool own = false)
    {
        float distance = Vector3.Distance(from, to);

        if (FrontAmbience.Headless || distance < 1f)
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("Tracers") { layer = KillPhotos.NotInPhotos }.AddComponent<Tracer>();
        }

        Flight flight = instance.Free();
        flight.start = from;
        flight.way = (to - from) / distance;
        flight.distance = distance;
        flight.speed = distance / Mathf.Max(0.01f, travelTime);
        flight.at = Time.time;
        flight.begins = own ? TracerRules.OwnFrom : 0f;
        flight.flying = true;
        Paint(flight.line, Core);
        Paint(flight.halo, Halo);
        instance.Draw(flight);
    }

    // Nothing at the tail, all of it at the head.
    private static void Paint(LineRenderer line, Color head)
    {
        line.endColor = head;
        head.a = 0f;
        line.startColor = head;
    }

    private LineRenderer Line(string name, int order)
    {
        LineRenderer line = new GameObject(name) { layer = KillPhotos.NotInPhotos }.AddComponent<LineRenderer>();
        line.transform.SetParent(transform, false);
        line.positionCount = 2;
        line.numCapVertices = 2;
        line.sortingOrder = order;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.sharedMaterial = material != null ? material : material = new Material(Shader.Find("Sprites/Default"));
        return line;
    }

    private Flight Free()
    {
        foreach (Flight flight in flights)
        {
            if (!flight.flying)
            {
                return flight;
            }
        }

        if (flights.Count >= Most)
        {
            next = (next + 1) % flights.Count;
            return flights[next];
        }

        var made = new Flight { halo = Line("Glow", 0), line = Line("Tracer", 1) };
        flights.Add(made);
        return made;
    }

    private void LateUpdate()
    {
        foreach (Flight flight in flights)
        {
            if (flight.flying)
            {
                Draw(flight);
            }
        }
    }

    private void Draw(Flight flight)
    {
        flight.flying = TracerRules.Span(flight.distance, flight.speed, Time.time - flight.at, TracerRules.Length, flight.begins, out float from, out float to);
        flight.line.enabled = flight.flying;
        flight.halo.enabled = flight.flying;

        if (!flight.flying)
        {
            return;
        }

        Vector3 tail = flight.start + flight.way * from, head = flight.start + flight.way * to;
        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;
        Vector3 seenFrom = eyes != null ? eyes.transform.position : head;
        float fieldOfView = eyes != null ? eyes.fieldOfView : TracerRules.UsualFieldOfView;
        float thin = TracerRules.Width(Vector3.Distance(seenFrom, tail), fieldOfView) * 0.4f;
        float thick = TracerRules.Width(Vector3.Distance(seenFrom, head), fieldOfView);
        Lay(flight.line, tail, head, thin, thick);
        Lay(flight.halo, tail, head, thin * TracerRules.Glow, thick * TracerRules.Glow);
    }

    private static void Lay(LineRenderer line, Vector3 tail, Vector3 head, float thin, float thick)
    {
        line.SetPosition(0, tail);
        line.SetPosition(1, head);
        line.startWidth = thin;
        line.endWidth = thick;
    }
}
