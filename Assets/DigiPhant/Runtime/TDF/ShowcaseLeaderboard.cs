using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    /// <summary>Current application session, one result per completed ride and one ranking entry per team.</summary>
    public static class ShowcaseLeaderboard
    {
        public const int PointsPerCategory = 500;
        public const float ReferenceSeconds = 240f;
        const int BossCount = 4;

        [Serializable]
        public sealed class RunResult
        {
            public int version = 1;
            public string runId, finishedUtc;
            public string teamName;
            public float[] bossSeconds;
            public int diamonds, possibleDiamonds, diamondPoints, timePoints;
            public int Score => diamondPoints + timePoints;
            public string Grade => Score >= 800 ? "S" : Score >= 650 ? "A" : Score >= 500 ? "B" : Score >= 350 ? "C" : Score >= 200 ? "D" : "E";
            public float TotalBossSeconds => bossSeconds.Sum();
        }

        public sealed class Entry
        {
            public RunResult Run { get; }
            public int Attempts { get; }
            public int Rank { get; }
            public string TeamName => Run.teamName;

            internal Entry(RunResult bestRun, int attempts, int rank)
            {
                Run = bestRun;
                Attempts = attempts;
                Rank = rank;
            }
        }

        // The future name form subscribes here and calls SubmitTeamName before the opening film.
        public static event Action TeamNameRequested;
        public static event Action<RunResult> ResultsReady;
        public static bool AwaitingTeamName => startOpening != null;
        public static RunResult LastResult { get; private set; }

        static Action startOpening;
        static RunResult playing;
        static readonly HashSet<CollectibleDiamond> pickups = new();
        static readonly List<RunResult> sessionRuns = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            CancelSession();
            TeamNameRequested = null;
            ResultsReady = null;
            LastResult = null;
            sessionRuns.Clear();
        }

        internal static void CancelSession()
        {
            DiamondCollection.OnCollected -= OnPickup;
            playing = null;
            startOpening = null;
            pickups.Clear();
        }

        internal static void RegisterTeam(Action onReady)
        {
            CancelSession();
            LastResult = null;
            startOpening = onReady ?? throw new ArgumentNullException(nameof(onReady));
            if (TeamNameRequested != null) TeamNameRequested();
            else SubmitTeamName("Guest Team " + Guid.NewGuid().ToString("N").Substring(0, 8));
        }

        public static bool SubmitTeamName(string name)
        {
            if (!AwaitingTeamName || string.IsNullOrWhiteSpace(name)) return false;
            playing = new RunResult {
                runId = Guid.NewGuid().ToString("N"),
                teamName = name.Trim(),
                bossSeconds = new float[BossCount]
            };
            DiamondCollection.OnCollected += OnPickup;
            var resume = startOpening;
            startOpening = null;
            resume();
            return true;
        }

        static void OnPickup(CollectibleDiamond diamond)
        {
            if (diamond && playing != null) pickups.Add(diamond);
        }

        internal static void BossCleared(int order, float seconds)
        {
            if (playing == null || order < 1 || order > BossCount || seconds <= 0 ||
                float.IsNaN(seconds) || float.IsInfinity(seconds)) return;
            if (playing.bossSeconds[order - 1] == 0f) playing.bossSeconds[order - 1] = seconds;
        }

        static void ScoreParts(int diamonds, int possible, float seconds, out int diamondPoints, out int timePoints)
        {
            float fraction = possible > 0 ? Mathf.Clamp01(diamonds / (float)possible) : 0f;
            diamondPoints = Mathf.RoundToInt(PointsPerCategory * fraction);
            timePoints = Mathf.RoundToInt(PointsPerCategory * ReferenceSeconds / (ReferenceSeconds + seconds));
        }

        public static int ClearanceScore(int routeTotal)
        {
            if (playing == null) return LastResult?.Score ?? 0;
            if (playing.bossSeconds.Any(t => t <= 0)) return 0;
            ScoreParts(pickups.Count, Mathf.Max(routeTotal, pickups.Count), playing.TotalBossSeconds, out int diamonds, out int time);
            return diamonds + time;
        }

        internal static void Finish(int availableOnRoute)
        {
            if (playing == null || playing.bossSeconds.Any(t => t <= 0)) return;
            var result = playing;
            result.finishedUtc = DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture);
            result.diamonds = pickups.Count;
            result.possibleDiamonds = Math.Max(result.diamonds, availableOnRoute);
            ScoreParts(result.diamonds, result.possibleDiamonds, result.TotalBossSeconds, out result.diamondPoints, out result.timePoints);
            CancelSession();
            sessionRuns.Add(result);
            LastResult = result;
            ResultsReady?.Invoke(result);
        }

        /// <summary>All completed rides for a team, newest first. The display spelling is retained on each run.</summary>
        public static IReadOnlyList<RunResult> GetTeamHistory(string teamName)
        {
            if (string.IsNullOrWhiteSpace(teamName)) return Array.Empty<RunResult>();
            string key = teamName.Trim();
            return sessionRuns.Where(r => string.Equals(r.teamName, key, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(r => r.finishedUtc, StringComparer.Ordinal)
                .ThenBy(r => r.runId, StringComparer.Ordinal).ToList();
        }

        /// <summary>One row per team, ranked by its personal best. Teams with equal scores share a rank.</summary>
        public static IReadOnlyList<Entry> GetLeaderboard()
        {
            var ordered = sessionRuns.OrderByDescending(r => r.Score)
                .ThenBy(r => r.finishedUtc, StringComparer.Ordinal).ThenBy(r => r.runId, StringComparer.Ordinal);
            var entries = new List<Entry>();
            int rank = 0, previous = -1;
            foreach (var team in ordered.GroupBy(r => r.teamName, StringComparer.OrdinalIgnoreCase))
            {
                var best = team.First();
                if (best.Score != previous) { rank++; previous = best.Score; }
                entries.Add(new Entry(best, team.Count(), rank));
            }
            return entries;
        }
    }
}
