using UnityEngine;

namespace DigiPhant
{
    // Optional scene bindings. With no layout in the scene the challenge uses its current boss platform.
    public sealed class ShowcaseStageLayout : MonoBehaviour
    {
        [Range(2, 4)] public int stationNumber = 2;
        public Transform playOrigin;
        public Transform cameraPosition;
        public Transform cameraTarget;
        [Header("Forest")]
        [Tooltip("Rows from entry to exit. # wall, . walkable, S start, 1-9 successive light clearings, F final meeting, E exit, L log, C crates, R rocks.")]
        public string[] mazeRows;
        public float mazeCellSize = .90f;
        [Min(.45f)] public float mazeEyeHeight = .99f;
        public Transform[] guideWaypoints;
        // WFT: play in the real scene with the main camera (no separate stage camera, no full-screen picture). The maze
        // then stands in the world (built by the scene generator); the fields below describe that world to the game.
        [Header("WFT: in-world play")]
        public bool playInWorld;
        [UnityEngine.Serialization.FormerlySerializedAs("useDenseForestBanks")]
        [Tooltip("Follow the authored snow paths. Marked closures are blocked by individual spruce trunks.")]
        public bool treeBlockedRoutes;
        [Tooltip("World heights of the ground (terrain, steps, platform deck) on a groundRes x groundRes grid over the stage's local XZ square of half size groundHalf")]
        public float[] groundHeights;
        public int groundRes;
        public float groundHalf;
        [Tooltip("The forest's canopy materials (DigiPhant/ForestCanopy): the game moves their clearing with the walker")]
        public Material[] canopyMaterials;
        [Header("Mine")]
        [Tooltip("Optional legacy X/Z anchors for four loose deposits on the ore face. The fixed view retains three direct amethyst routes and one route behind removable pyrite.")]
        public Transform[] mineralPositions;
        // WFT: the mine (the ore hall) also uses playInWorld above, with the ride's own camera: the game's pieces go at
        // playOrigin, scaled by worldScale.
        [Tooltip("WFT: scale of the game's pieces at playOrigin when played in the real scene")] public float worldScale = 1f;
        [Header("Castle")]
        [Tooltip("Optional foyer shell at playOrigin. Floor at Y=0. Keep the floor puzzle and the doorway at local Z=4.65 clear.")]
        public GameObject cakeHallPrefab;
        [Tooltip("Optional chamber shell, with its origin at the threshold. Extend it into +Z. Cake centre is 6.8 metres beyond the door.")]
        public GameObject cakeRoomPrefab;
        public GameObject cakePrefab;
        public Texture2D cakePicture;
        public Transform candleStart;
        public Transform candleLanding;
        // WFT: in-world play (Winter Fairy Tale L4 puzzle room). The jigsaw is laid on the real room's floor at playOrigin and
        // played through the main game camera: no foyer / chamber shell, no cake, no private layer, no full-screen overlay.
        [Header("In-world (WFT)")]
        public bool inWorld;
        [Tooltip("WFT: field of view of the game camera while the puzzle is played (0 = the stage default)")]
        public float cameraFov;
        [Tooltip("WFT: where the camera eases to once the puzzle is solved (looking through the opening doors)")]
        public Transform outroPosition;
        public Transform outroTarget;
    }
}
