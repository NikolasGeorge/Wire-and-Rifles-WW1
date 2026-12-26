using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

// Who helps at which trench mortar (MortarHelper): one mate each, for as long as he and the gunner are at it.
// With him it is loaded and turned faster (MortarRules.LoadTime, TurnSpeed).
public partial class FortificationManager
{
    // ---- Server ----

    private readonly Dictionary<int, int> serverHelpers = new Dictionary<int, int>(); // mortar -> client
    private readonly List<int> helpersGone = new List<int>();
    private float nextHelperCheck;

    [ServerRpc(RequireOwnership = false)]
    public void RequestHelpMortar(int structureId, bool helps, NetworkConnection sender = null)
    {
        if (sender == null)
        {
            return;
        }

        bool there = serverHelpers.TryGetValue(structureId, out int who);

        if (!helps)
        {
            if (there && who == sender.ClientId) ServerSetHelper(structureId, -1);
        }
        else if (!there && !serverHelpers.ContainsValue(sender.ClientId) && ServerHelps(structureId, sender.ClientId))
        {
            ServerSetHelper(structureId, sender.ClientId);
        }
    }

    private bool ServerHelps(int structureId, int clientId)
    {
        StructureRecord record = FindRecord(structureId);
        return record != null && record.type == FortificationType.Mortar && record.placerClientId != clientId
            && ServerAtMortar(record, clientId) && ServerAtMortar(record, record.placerClientId);
    }

    private bool ServerAtMortar(StructureRecord record, int clientId) => FindPlayerByClientId(clientId) is PlayerNetworkSetup man && man != null
        && man.IsAliveNow() && man.AssignedTeam == record.team && Vector3.Distance(man.transform.position, Settled(record)) < MortarReach + 0.4f;

    private void ServerSetHelper(int structureId, int clientId)
    {
        if (clientId < 0) serverHelpers.Remove(structureId);
        else serverHelpers[structureId] = clientId;

        ObserversMortarHelper(structureId, clientId);

        // The refill that runs goes on at the new pace; what he has by now he keeps. Not after one that was lost.
        if (FindRecord(structureId) is StructureRecord record && ServerStock(record.placerClientId) is MortarStock stock && stock.refill < MortarRules.LostSeconds)
        {
            stock.bombs = stock.Now;
            stock.refill = MortarRules.RefillTime(clientId >= 0);
            if (FindPlayerByClientId(record.placerClientId) is PlayerNetworkSetup gunner && gunner != null) ServerTellStock(gunner.Owner);
        }
    }

    // Walked off, brought down, or it is gone.
    private void ServerTickHelpers()
    {
        if (serverHelpers.Count == 0 || Time.time < nextHelperCheck)
        {
            return;
        }

        nextHelperCheck = Time.time + 0.3f;
        helpersGone.Clear();

        foreach (KeyValuePair<int, int> pair in serverHelpers)
        {
            if (!ServerHelps(pair.Key, pair.Value)) helpersGone.Add(pair.Key);
        }

        foreach (int id in helpersGone) ServerSetHelper(id, -1);
    }

    // ---- Clients ----

    [ObserversRpc]
    private void ObserversMortarHelper(int structureId, int clientId)
    {
        if (MortarOf(structureId) is MortarGun gun && gun != null)
        {
            gun.Helper = clientId;
        }
    }
}
