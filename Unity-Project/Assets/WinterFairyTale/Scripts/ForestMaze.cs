// Winter Fairy Tale - level 2 (forest): the walkable maze's layout for the game's gesture walking (built by
// WFT_Builder_Levels). A grid of square cells; each cell stores which sides are open (bit 1 north +Z, 2 east +X,
// 4 south -Z, 8 west -X). The party walks from cell centre to cell centre: "raise the right hand" = turn right at
// the next junction, etc. Neighbor(cell, facing, turn) answers where a turn leads (or -1 for a tree wall).
//   int c = maze.CellAt(worldPos);  Vector3 p = maze.CellCenter(c);  int next = maze.Neighbor(c, ForestMaze.North, +1);
// Junction lanterns, hide spots, the clearing (meet point) and the exit are StageMarks of level 2.
using UnityEngine;

namespace WinterFairyTale
{
    public class ForestMaze : MonoBehaviour
    {
        public const int North = 0, East = 1, South = 2, West = 3;
        static readonly int[] dx = { 0, 1, 0, -1 }, dz = { 1, 0, -1, 0 };

        [Tooltip("World XZ of the grid's south-west corner")] public Vector2 origin;
        public float cellSize = 8f;
        public int width = 7, depth = 7;
        [Tooltip("Open sides per cell (index = x + z * width): 1 N, 2 E, 4 S, 8 W")] public int[] open;
        public int entranceCell, exitCell;
        [Tooltip("Facing (0 N, 1 E, 2 S, 3 W) when the party steps in")] public int entranceFacing = East;
        public int campfireCell;
        public int[] hideCells;
        public int[] clearingCells;

        public int Index(int x, int z) { return x + z * width; }
        public int X(int cell) { return cell % width; }
        public int Z(int cell) { return cell / width; }

        public Vector3 CellCenter(int cell)
        {
            float x = origin.x + (X(cell) + 0.5f) * cellSize, z = origin.y + (Z(cell) + 0.5f) * cellSize;
            float y = transform.position.y;
            RaycastHit hit;
            if (Physics.Raycast(new Vector3(x, y + 60f, z), Vector3.down, out hit, 200f)) y = hit.point.y;
            return new Vector3(x, y, z);
        }

        public int CellAt(Vector3 world)
        {
            int x = Mathf.FloorToInt((world.x - origin.x) / cellSize), z = Mathf.FloorToInt((world.z - origin.y) / cellSize);
            if (x < 0 || z < 0 || x >= width || z >= depth) return -1;
            return Index(x, z);
        }

        public bool IsOpen(int cell, int dir) { return cell >= 0 && open != null && (open[cell] & (1 << dir)) != 0; }

        /// <summary>The cell reached by turning (-1 left, 0 straight, +1 right, 2 back) from a facing; -1 = wall.</summary>
        public int Neighbor(int cell, int facing, int turn)
        {
            int dir = ((facing + turn) % 4 + 4) % 4;
            if (!IsOpen(cell, dir)) return -1;
            int x = X(cell) + dx[dir], z = Z(cell) + dz[dir];
            if (x < 0 || z < 0 || x >= width || z >= depth) return -1;
            return Index(x, z);
        }

        /// <summary>Number of open sides (3 or 4 = a junction where the game asks for a gesture).</summary>
        public int Exits(int cell)
        {
            int n = 0;
            for (int d = 0; d < 4; d++) if (IsOpen(cell, d)) n++;
            return n;
        }

        void OnDrawGizmos()
        {
            if (open == null || open.Length != width * depth) return;
            float y = transform.position.y + 0.3f;
            for (int c = 0; c < open.Length; c++)
            {
                Vector3 p = new Vector3(origin.x + (X(c) + 0.5f) * cellSize, y, origin.y + (Z(c) + 0.5f) * cellSize);
                Gizmos.color = c == entranceCell ? Color.green : c == exitCell ? Color.red : c == campfireCell ? new Color(1f, 0.6f, 0.2f) : new Color(1f, 1f, 1f, 0.5f);
                Gizmos.DrawWireCube(p, new Vector3(1f, 0.1f, 1f));
                for (int d = 0; d < 4; d++) if (IsOpen(c, d)) Gizmos.DrawLine(p, p + new Vector3(dx[d], 0f, dz[d]) * cellSize * 0.5f);
            }
        }
    }
}
