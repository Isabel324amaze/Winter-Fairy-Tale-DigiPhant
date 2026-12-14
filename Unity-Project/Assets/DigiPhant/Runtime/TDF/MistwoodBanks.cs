using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
    // The authored snow cells define the forest paths. Only marked closures get a visible spruce.
    public sealed class MistwoodBanks
    {
        public struct GateTree
        {
            public Vector2 centre;
            public float radius;
            public int seed;
        }

        readonly string[] rows;
        readonly float cell;
        readonly Vector2 middle;
        readonly List<GateTree> trees = new();
        public IReadOnlyList<GateTree> Trees => trees;

        public MistwoodBanks(string[] rows, float cellSize)
        {
            this.rows = rows;
            cell = cellSize;
            middle = new Vector2(rows[0].Length - 1, rows.Length - 1) * .5f;
            for (int z = 0; z < rows.Length; z++)
            for (int x = 0; x < rows[z].Length; x++)
            {
                if ("LCR".IndexOf(rows[z][x]) < 0) continue;
                var grid = new Vector2Int(x, z);
                // Stand towards the mouth of the closed path, with room on the through route.
                Vector2 verge = Vector2.zero;
                foreach (var step in new[] { Vector2Int.left, Vector2Int.down, Vector2Int.right, Vector2Int.up })
                {
                    if (!Open(x + step.x, z + step.y)) continue;
                    verge = step;
                    break;
                }
                trees.Add(new GateTree {
                    centre = ((Vector2)grid - middle) * cell + verge * (.19f * cell),
                    radius = .58f, seed = x * 151 + z * 71
                });
            }
        }

        bool Open(int x, int z) => z >= 0 && z < rows.Length && x >= 0 && x < rows[z].Length &&
            "#LCR".IndexOf(rows[z][x]) < 0;

        public bool Allows(Vector2 point, float bodyRadius)
        {
            var index = point / cell + middle;
            int x = Mathf.RoundToInt(index.x), z = Mathf.RoundToInt(index.y);
            if (!Open(x, z)) return false;

            // Use a small snow verge at corners. An elephant cannot slip diagonally between closed cells.
            float verge = bodyRadius * .16f;
            for (int j = z - 1; j <= z + 1; j++)
            for (int i = x - 1; i <= x + 1; i++)
            {
                if (Open(i, j)) continue;
                float dx = Mathf.Max(0, (Mathf.Abs(index.x - i) - .5f) * cell);
                float dz = Mathf.Max(0, (Mathf.Abs(index.y - j) - .5f) * cell);
                if (dx * dx + dz * dz < verge * verge) return false;
            }
            foreach (var tree in trees)
            {
                float gap = bodyRadius + tree.radius;
                if ((point - tree.centre).sqrMagnitude < gap * gap) return false;
            }
            return true;
        }
    }
}
