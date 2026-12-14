using UnityEngine;

namespace DigiPhant
{
    internal struct PlayerGestureConfirmation
    {
        // TDF: players need not be in step (2 s to gather everyone), and a sign survives a few missed frames.
        internal const float Window = 2f;
        const float DropoutGrace = .30f;
        int gesture;
        float began, lastSeen;
        bool confirmed;

        /// <param name="grace">How long the sign may go unseen without restarting the hold.</param>
        internal void Observe(int value, float now, float hold, float grace = DropoutGrace)
        {
            if (value == 0) return;
            if (value != gesture || now - lastSeen > grace && !confirmed)
            {
                gesture = value;
                began = now;
                confirmed = false;
            }
            else if (now - lastSeen > Window)
            {
                began = now;
                confirmed = false;
            }
            lastSeen = now;
            if (now - began >= hold) confirmed = true;
        }

        internal int Confirmed(float now) => confirmed && now - lastSeen <= Window ? gesture : 0;
        internal int Recent(float now, float grace = DropoutGrace) => now - lastSeen <= grace ? gesture : 0;
        internal float Progress(float now, float hold, float grace = DropoutGrace) => Confirmed(now) != 0 ? 1 :
            Recent(now, grace) != 0 ? Mathf.Clamp01((lastSeen - began) / hold) : 0;
        /// <summary>The player is in view with no sign: once that has lasted past the usual flicker, the hold is over.</summary>
        internal void Lowered(float now)
        {
            if (gesture != 0 && now - lastSeen > DropoutGrace) this = default;
        }
    }

    /// <summary>TDF: a choice several players make together, such as a water shop shelf.</summary>
    internal static class GroupChoice
    {
        /// <summary>The choice to act on now, or 0. <paramref name="candidate"/> is the choice shown by the most players
        /// (0 when two choices tie), for display. It is acted on once <paramref name="needed"/> of the expected players
        /// have held it and still show it; a player unseen for up to <paramref name="grace"/> seconds still counts.</summary>
        internal static int Decide(PlayerGestureConfirmation[] players, int expected, int needed, float now, float grace, out int candidate)
        {
            var showing = new int[8];
            var held = new int[8];
            for (int player = 0; player < players.Length; player++)
            {
                int choice = players[player].Recent(now, grace);
                if (choice <= 0 || choice >= showing.Length) continue;
                showing[choice]++;
                if ((expected & (1 << player)) != 0 && players[player].Confirmed(now) == choice) held[choice]++;
            }
            candidate = 0;
            for (int choice = 1; choice < showing.Length; choice++)
                if (showing[choice] > 0 && (candidate == 0 || showing[choice] > showing[candidate])) candidate = choice;
            for (int choice = 1; choice < showing.Length && candidate != 0; choice++)
                if (choice != candidate && showing[choice] == showing[candidate]) candidate = 0;
            return candidate != 0 && needed > 0 && held[candidate] >= needed ? candidate : 0;
        }
    }
}