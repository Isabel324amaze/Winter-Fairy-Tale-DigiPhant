using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    internal bool IsForestWalk => worldView && challenge is ShowcaseMaze;

    sealed partial class ShowcaseMaze
    {
        Material snowSurface, vergeSurface;
        float WorldTrailHalfWidth => banks != null ? 1.14f : cell * .40f;

        float ForestEdge(Vector3 p)
        {
            float edge = Mathf.Min(rows[0].Length*cell*.5f-Mathf.Abs(p.x),rows.Length*cell*.5f-Mathf.Abs(p.z));
            return Mathf.SmoothStep(0f,1f,Mathf.Clamp01(edge / 2.8f));
        }

        float SnowRelief(Vector3 p)
        {
            float broad = Mathf.PerlinNoise(p.x*.22f+11f,p.z*.15f+17f);
            float ripple = Mathf.PerlinNoise(p.x*.53f+24f,p.z*.37f+7f);
            return ForestEdge(p)*(.35f*broad*broad+.13f*ripple);
        }

        void BuildPackedSnow()
        {
            var shader = Resources.Load<Shader>("BossBattle/PackedTrail");
            if (!shader) return;
            const int subdivisions = 8;
            int width = rows[0].Length * subdivisions + 1;
            int depth = rows.Length * subdivisions + 1;
            var vertices = new Vector3[width * depth];
            var colours = new Color32[vertices.Length];
            var indices = new List<int>();
            float spacing = cell / subdivisions;
            const float vergeEnd = 4.5f;
            var distances = new float[vertices.Length];
            System.Array.Fill(distances, vergeEnd*vergeEnd);
            // Rasterize each local edge only where the snow ribbon can be visible.
            // Adding another clearing then costs its own patch of snow, not a full-map scan.
            foreach (var segment in trail)
            {
                Vector2 end = segment.a + segment.span;
                Vector2 lo = (Vector2.Min(segment.a,end) - Vector2.one*vergeEnd)/spacing;
                Vector2 hi = (Vector2.Max(segment.a,end) + Vector2.one*vergeEnd)/spacing;
                float ox = (width-1)*.5f, oz = (depth-1)*.5f;
                for (int j=Mathf.Max(0,Mathf.CeilToInt(lo.y+oz)); j<=Mathf.Min(depth-1,Mathf.FloorToInt(hi.y+oz)); j++)
                    for(int i=Mathf.Max(0,Mathf.CeilToInt(lo.x+ox)); i<=Mathf.Min(width-1,Mathf.FloorToInt(hi.x+ox)); i++)
                    {
                        var delta = new Vector2((i-ox)*spacing,(j-oz)*spacing)-segment.a;
                        float t = Mathf.Clamp01(Vector2.Dot(delta,segment.span)*segment.inverseLength);
                        int index = j*width+i;
                        distances[index]=Mathf.Min(distances[index],(delta-t*segment.span).sqrMagnitude);
                    }
            }
            for (int z = 0; z < depth; z++)
                for (int x = 0; x < width; x++)
                {
                    int i = z * width + x;
                    var pos = new Vector3(x - (width - 1) * .5f, 0, z - (depth - 1) * .5f) * (cell / subdivisions);
                    pos.y = WorldGround(pos) + .012f;
                    vertices[i] = pos;
                    float grain = Mathf.PerlinNoise(pos.x * 1.3f + 72f, pos.z * 1.3f + 38f);
                    float dist = Mathf.Sqrt(distances[i]) + (grain - .5f) * .24f;
                    float coverage = 1 - Mathf.SmoothStep(0, 1,
                        Mathf.InverseLerp(WorldTrailHalfWidth * .71f, WorldTrailHalfWidth + .30f, dist));
                    float drift = Mathf.PerlinNoise(pos.x*.36f+8.4f,pos.z*.23f+51f);
                    Color verge = Color.Lerp(new Color(.26f,.32f,.37f),new Color(.58f,.65f,.73f),drift);
                    Color packed = Color.Lerp(new Color(.58f,.65f,.70f),new Color(.76f,.80f,.85f),grain);
                    Color tint = Color.Lerp(verge,packed,coverage);
                    float edge = ForestEdge(pos);
                    float vergeAlpha = 1f-Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(3.25f,vergeEnd,Mathf.Sqrt(distances[i])));
                    tint.a = vergeAlpha * (edge + (1f-edge)*coverage*.56f);
                    colours[i] = tint;
                    if (x == 0 || z == 0 || (colours[i].a | colours[i-1].a |
                        colours[i-width].a | colours[i-width-1].a) == 0) continue;
                    int a = i - width - 1;
                    indices.Add(a); indices.Add(i - 1); indices.Add(i);
                    indices.Add(a); indices.Add(i); indices.Add(i - width);
                }
            var mesh = host.Own(new Mesh { name = "Packed snow at forest junctions" });
            mesh.vertices = vertices;
            mesh.colors32 = colours;
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            var surface = new GameObject("Forest snow path", typeof(MeshFilter), typeof(MeshRenderer));
            surface.transform.SetParent(stage, false);
            surface.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = surface.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = snowSurface = host.Own(new Material(shader));
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            BuildForestFloorDetails(renderer.sharedMaterial);

        }
    }
}
}
