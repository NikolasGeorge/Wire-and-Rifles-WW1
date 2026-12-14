// The team-size rule shared by the server (ClassSpawnManager decides) and the
// team picker (ClassSelectHud greys out a full team). No Unity dependency,
// so the test project compiles this file directly.
public static class TeamBalanceRules
{
    // Counts are the two teams' sizes NOT counting the player choosing.
    // maxImbalance below zero turns balancing off.
    public static bool CanJoin(int teamCountWithoutMe, int otherCountWithoutMe, int maxImbalance)
    {
        if (maxImbalance < 0)
        {
            return true;
        }

        return teamCountWithoutMe + 1 - otherCountWithoutMe <= maxImbalance;
    }
}
