using UnityEngine;

namespace DigiPhant
{
    public sealed partial class RideWaterShop
    {
        bool directEncounters;

        internal bool UseMineBoardingCamera =>
            directEncounters && Current?.boss.bossId == "ghost" &&
            (phase == Phase.Encounter || phase == Phase.Victory ||
                (phase == Phase.Departing && ride.RailDistance < Current.bossS + .85f));

        internal void BindShowcase(DigiPhantLocomotion locomotion)
        {
            ride = locomotion;
            directEncounters = true;
            foreach (var boss in ride.bossStations.bosses)
            {
                if (!boss || boss.order < 2 || boss.order > 4) continue;
                // Keep the mine stop independent of Wispy's position beside the track.
                if (boss.bossId == "ghost") WispyMinePassage.At(boss);
                // Use rail marks for these two berths. At Mistwood the story stop is on the brake
                // track, about one metre before the red buffer.
                float stop = boss.bossId switch
                {
                    "giant" => boss.stationEnd + 4.8f,
                    "ghost" => boss.stationEnd + 5.6f,
                    _ => StationProjection(boss.transform.position, boss)
                };
                boss.vendingEncounterStop = stop;
                boss.waterRequired = 0;
                stops.Add(new Station { boss = boss, shopS = stop, bossS = stop });
            }
            stops.Sort((a, b) => a.bossS.CompareTo(b.bossS));
            panel = new WaterShopPanel();
            ResetStops(ride.RailDistance);
        }

        // The card and seating have already played. Release the train on the same frame.
        internal void FinishForestPickup()
        {
            if (!directEncounters || Current?.boss.bossId != "giant" ||
                (phase != Phase.Encounter && phase != Phase.Victory)) return;
            exitS = Mathf.Min(Current.bossS + 5f, ride.railTrack.SampledLength);
            if (index + 1 < stops.Count) exitS = Mathf.Min(exitS, stops[index + 1].shopS - .2f);
            phase = Phase.Departing;
            returnTime = 0f;
            returnLens = lens;
            returnRotation = rotation;
            framing = false;
        }

        internal bool TryBeginShowcaseEncounter(float from, float distance)
        {
            var station = Current;
            if (!directEncounters || phase != Phase.Riding || station == null ||
                from > station.bossS || distance < station.bossS - .012f || distance <= from)
                return false;

            return StartShowcaseAtStop(station.boss);
        }

        // A story cut can deliver the party on foot while the train stays at the platform.
        internal bool StartShowcaseAtStop(WinterFairyTale.BossActor boss)
        {
            var station = Current;
            if (!directEncounters || phase != Phase.Riding || station == null || station.boss != boss ||
                !boss || boss.IsDefeated || BossBattle.Active) return false;
            station.bossBounds = new Bounds(boss.transform.position + Vector3.up, Vector3.one);
            if (boss.bossForm)
                foreach (var renderer in boss.bossForm.GetComponentsInChildren<Renderer>())
                    if (renderer is MeshRenderer || renderer is SkinnedMeshRenderer) station.bossBounds.Encapsulate(renderer.bounds);
            encounterView = Vector3.zero;
            phase = Phase.Encounter;
            ride.ParkRhythmAtShop();
            BossBattle.Begin(this, boss);
            return true;
        }
    }
}
