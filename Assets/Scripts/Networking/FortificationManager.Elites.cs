using FishNet.Object.Synchronizing;
using UnityEngine;

// Which of the map's elite crates are there now (EliteRules has the times). Counted from
// the moment the round goes live; in the warm-up they lie there at once.
public partial class FortificationManager
{
    private readonly SyncVar<byte> syncElites = new SyncVar<byte>(); // a bit for each crate's number
    private readonly float[] serverEliteTakenAt = new float[8];
    private float serverEliteClock = -1f; // under 0 = no crates now
    private RoundPhase serverElitePhase = RoundPhase.PreRound;

    public bool EliteThere(int number) => (syncElites.Value & (1 << number)) != 0;

    private void ServerTickElites()
    {
        RoundPhase phase = TeamTicketManager.Instance != null ? TeamTicketManager.Instance.CurrentPhase : RoundPhase.Live;
        bool open = phase == RoundPhase.Live || phase == RoundPhase.Warmup;

        if (serverEliteClock < 0f && open || phase != serverElitePhase)
        {
            serverElitePhase = phase;
            serverEliteClock = !open ? -1f : phase == RoundPhase.Warmup ? EliteRules.FirstAfter : 0f;

            for (int i = 0; i < serverEliteTakenAt.Length; i++)
            {
                serverEliteTakenAt[i] = -1f;
            }
        }

        byte there = 0;

        if (open)
        {
            serverEliteClock += Time.deltaTime;

            foreach (EliteCrate crate in EliteCrate.All)
            {
                if (EliteRules.Wait(serverEliteClock, serverEliteTakenAt[crate.number]) <= 0f)
                {
                    there |= (byte)(1 << crate.number);
                }
            }
        }

        if (syncElites.Value != there)
        {
            syncElites.Value = there;
        }
    }

    public void ServerEliteTaken(int number)
    {
        serverEliteTakenAt[number] = serverEliteClock;
        syncElites.Value = (byte)(syncElites.Value & ~(1 << number));
    }
}
