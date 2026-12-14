using System;
using System.Reflection;
using System.Threading;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using UnityEngine;

// Counts the bytes the server sends and receives, for the [Stats] log line.
// Fish-Net's own traffic statistics can only be switched on in the Inspector,
// so this plugs in as the transport's intermediate layer, which sees every
// packet bundle and passes it through unchanged. Counts the game's payload:
// UDP/IP and Tugboat headers come on top (roughly 30-40 bytes a packet).
public class TrafficCounter : IntermediateLayer
{
    private long serverBytesOut;
    private long serverBytesIn;

    // Bytes since the last call, then starts counting again from zero.
    public long TakeServerBytesOut()
    {
        return Interlocked.Exchange(ref serverBytesOut, 0);
    }

    public long TakeServerBytesIn()
    {
        return Interlocked.Exchange(ref serverBytesIn, 0);
    }

    public override ArraySegment<byte> HandleIncoming(ArraySegment<byte> src, bool fromServer)
    {
        if (!fromServer)
        {
            Interlocked.Add(ref serverBytesIn, src.Count);
        }

        return src;
    }

    public override ArraySegment<byte> HandleOutgoing(ArraySegment<byte> src, bool toServer)
    {
        if (!toServer)
        {
            Interlocked.Add(ref serverBytesOut, src.Count);
        }

        return src;
    }

    // Null when the transport already has a layer (encryption, say), which
    // must not be replaced, or when this Fish-Net version stores it elsewhere.
    public static TrafficCounter Install(NetworkManager manager)
    {
        TransportManager transport = manager != null ? manager.TransportManager : null;

        if (transport == null || transport.HasIntermediateLayer)
        {
            return null;
        }

        FieldInfo field = typeof(TransportManager).GetField("_intermediateLayer", BindingFlags.Instance | BindingFlags.NonPublic);

        if (field == null || field.FieldType != typeof(IntermediateLayer))
        {
            return null;
        }

        TrafficCounter counter = manager.gameObject.AddComponent<TrafficCounter>();
        counter.InitializeOnce(transport);
        field.SetValue(transport, counter);
        return counter;
    }
}
