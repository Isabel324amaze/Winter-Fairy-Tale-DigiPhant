using RoyalRiderModeling;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcasePuzzle
    {
        // Positions are in the board's frame. The three fire friends have separate lanes along its bottom and right edges.
        static readonly string[] PartyIds = { "giraffe6", "giraffe3", "coal", "giant", "ghost" };
        static readonly Vector2[] PartyPlaces = {
            new(-3.72f, -3.22f), new(-1.46f, -3.22f),
            new(.52f, -3.33f), new(4.58f, -1.48f), new(4.61f, .67f)
        };
        readonly CompanionStride[] partyWalkers = new CompanionStride[PartyIds.Length];
        readonly float[] travel = new float[PartyIds.Length];
        Transform partyRoot, partyElephant;
        EndingSequence.ElephantRig partyRig;

        void BuildParty()
        {
            partyRoot = HallGroup("Puzzle audience", stage, Vector3.zero);
            var ending = Object.FindAnyObjectByType<EndingSequence>(FindObjectsInactive.Include);
            if (ending && ending.standingElephantPrefab)
            {
                partyElephant = Object.Instantiate(ending.standingElephantPrefab, partyRoot).transform;
                partyElephant.name = "Phanny at the puzzle";
                partyElephant.localScale = Vector3.one * ending.elephantScale;
                partyRig = new EndingSequence.ElephantRig(partyElephant);
                partyElephant.localPosition = new Vector3(-2.59f, partyRig.FootOffset * ending.elephantScale, -3.50f);
                partyElephant.localRotation = Quaternion.Euler(0, 16, 0);
                CastleContactShadow.Attach(partyElephant, partyElephant, stage.position.y, .52f);
            }
            for (int i = 0; i < partyWalkers.Length; i++)
            {
                var walker = partyWalkers[i] = new CompanionStride(PartyIds[i], i < 2 ? .84f : .70f, partyRoot);
                CastleContactShadow.Attach(walker.Anchor, walker.Anchor, stage.position.y, i < 2 ? .45f : .39f);
            }
            MoveParty(0);
        }

        void MoveParty(float dt)
        {
            if (!partyRoot) return;
            partyRig?.Apply(age, 0, 0, 0, 0, Mathf.Min(.045f, dt));
            for (int i = 0; i < partyWalkers.Length; i++)
            {
                var walker = partyWalkers[i];
                Vector2 home = PartyPlaces[i];
                float phase = age * (.73f + .09f * i) + 2.1f * i;
                Vector3 foot = new Vector3(home.x, 0, home.y);
                Vector3 facing = new Vector3(-.35f, 0, 1);
                if (i >= 2)
                {
                    Vector3 lane = i >= 3 ? Vector3.forward : Vector3.right;
                    foot += lane * (.77f * Mathf.Sin(phase));
                    facing = lane * Mathf.Cos(phase) + (i >= 3 ? Vector3.left : Vector3.forward) * .26f;
                    travel[i] += .77f * (.73f + .09f * i) * Mathf.Abs(Mathf.Cos(phase)) * dt;
                }
                walker.Place(stage.TransformPoint(foot), stage.TransformDirection(facing), travel[i], i < 2);
                if (i < 2) walker.Anchor.Rotate(0, 3f * Mathf.Sin(phase), 0);
            }
        }
    }
}
}
