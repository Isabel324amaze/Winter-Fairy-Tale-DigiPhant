using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        // The approach uses actual metres on the baked track, including its two reverse bends.
        public static void DressGiantPineApproach()
        {
            var scene = EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene);
            var track = UnityEngine.Object.FindAnyObjectByType<CoasterTrack>();
            var canopy = GameObject.Find("SnowForestRide_Canopy").transform;
            var mazeTrees = GameObject.Find("L2_MazeTrees").transform;
            var terrain = GameObject.Find("Ground_SnowTerrain").GetComponent<MeshCollider>();
            var fog = UnityEngine.Object.FindAnyObjectByType<MistZoneFog>();
            var templates = mazeTrees.Cast<Transform>().Where(t => t.name.StartsWith("L2_TallSpruce_")).Take(5).ToArray();
            var station = track.sections.First(s => s.label == "Station_MistDrop");
            var deck = GameObject.Find("Coaster_Station_MistDrop").GetComponentInChildren<Renderer>().bounds;
            var guide = new List<Vector3>();
            var trees = GameObject.Find("Zone2_SnowForest").transform;
            var sourceGroups = new[] { mazeTrees, trees.Find("Trees"), trees.Find("Undergrowth"), GameObject.Find("SnowRidge_Trees").transform };
            var lampSpots = new List<Vector2>();

            Vector2 XZ(Vector3 p) => new Vector2(p.x,p.z);
            Vector3 Ground(Vector2 p)
            {
                if (!terrain.Raycast(new Ray(new Vector3(p.x,200f,p.y), Vector3.down), out var hit, 320f))
                    throw new InvalidOperationException("No snow terrain at " + p);
                return hit.point - Vector3.up * .14f;
            }
            // Runtime track lamps alternate sides. Reserve both placements so future stop/spacing edits are safe.
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
                if (mf.sharedMesh && mf.sharedMesh.name == "Lamppost") lampSpots.Add(XZ(mf.transform.position));
            for (float s=60f; s<=station.end+19f; s+=19f)
            {
                track.Evaluate(s, out var p, out var frame);
                Vector2 right = XZ(frame * Vector3.right).normalized;
                lampSpots.Add(XZ(p)+right*5.2f);
                lampSpots.Add(XZ(p)-right*5.2f);
            }
            for (int i=0; i<10; i++)
            {
                float angle=(i+.5f)*Mathf.PI*.2f;
                lampSpots.Add(XZ(station.stagePosition)+7.2f*new Vector2(Mathf.Cos(angle),Mathf.Sin(angle)));
            }

            var foliageBounds = new Dictionary<Mesh,float>();
            float CrownRadius(Transform tree)
            {
                var mf=tree.GetComponentInChildren<MeshFilter>();
                if (!mf || !mf.sharedMesh) return 0;
                var mesh=mf.sharedMesh;
                if (!foliageBounds.TryGetValue(mesh,out float radius))
                {
                    Vector3 far=mesh.bounds.extents;
                    radius=mesh.isReadable ? mesh.vertices.Max(p=>XZ(p).magnitude) : new Vector2(far.x,far.z).magnitude+XZ(mesh.bounds.center).magnitude;
                    foliageBounds[mesh]=radius;
                }
                return radius*Mathf.Max(Mathf.Abs(mf.transform.lossyScale.x),Mathf.Abs(mf.transform.lossyScale.z));
            }
            float LampGap(Vector2 p,float r) => lampSpots.Min(l=>Vector2.Distance(p,l))-r;
            var rail=track.points.Select(XZ).ToList();
            bool InSet(Vector2 p,float r)
            {
                var floor=new Vector3(p.x,deck.center.y,p.y);
                return Vector3.Distance(floor,deck.ClosestPoint(floor)) < r+1f ||
                       Vector2.Distance(XZ(station.stagePosition),p)<r+8.8f;
            }

            for (int i=canopy.childCount-1; i>=0; i--)
                UnityEngine.Object.DestroyImmediate(canopy.GetChild(i).gameObject);
            var neighbours=new List<Vector2>();
            int cleared=0;
            foreach (Transform group in sourceGroups)
            {
                if (!group) continue;
                foreach (Transform t in group)
                {
                    if (!t.gameObject.activeSelf) continue;
                    Vector2 p=XZ(t.position);
                    if (p.x<10 || p.x>111 || p.y < -110 || p.y > -25) continue;
                    float r=CrownRadius(t);
                    if (LampGap(p,r)<1.25f)
                    {
                        // Keep the poles and their independent glow/bulbs exactly aligned.
                        t.gameObject.SetActive(false);
                        PrefabUtility.RecordPrefabInstancePropertyModifications(t.gameObject);
                        cleared++;
                    }
                    else neighbours.Add(p);
                }
            }

            var random=new System.Random(1739);
            float Range(float min,float max) => Mathf.Lerp(min,max,(float)random.NextDouble());
            int giants=0;
            float tallest=0, minLamp=float.MaxValue;
            // Three irregular depths: snow-lined verge, tall inner canopy, giant silhouettes on the skyline.
            for (int row=0; row<3; row++)
                for (int side=-1; side<=1; side+=2)
                    for (float s=49f+Range(0,5); s<station.end+4f; s+=Range(5.6f,8.9f)+row*.6f)
                    {
                        float depth=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(48,147,s));
                        var model=templates[random.Next(templates.Length)];
                        float targetHeight=Mathf.Lerp(9.5f,52f+9*row,depth)*Range(.86f,1.14f);
                        var mesh=model.GetComponentInChildren<MeshFilter>().sharedMesh;
                        float scaleY=targetHeight/mesh.bounds.size.y;
                        float scaleX=Mathf.Lerp(.81f,3.8f+.26f*row,depth)*Range(.87f,1.12f);
                        float r=CrownRadius(model)/model.lossyScale.x*scaleX;
                        float distance=5.5f+row*7f+Range(0,2.5f);
                        track.Evaluate(s,out var centre,out var frame);
                        var right=XZ(frame*Vector3.right).normalized;
                        Vector2 p=default;
                        bool found=false;
                        // Only the upper branches of a mature spruce can overhang the train.
                        float railRadius=mesh.GetSubMesh(1).bounds.min.y*scaleY>9f ? Mathf.Max(2.1f,scaleX*.55f) : r;
                        for (int attempt=0;attempt<8;attempt++)
                        {
                            p=XZ(centre)+right*side*(distance+attempt*1.4f);
                            if (DistPath(rail,p,false)<railRadius+3.25f || LampGap(p,r)<1.25f || InSet(p,r)) continue;
                            // The walk to the maze and its playable paths start north of the station.
                            if (p.x>62f && p.y>-37.5f) continue;
                            if (neighbours.Any(q=>Vector2.Distance(q,p)<Mathf.Lerp(2.1f,4.2f,depth))) continue;
                            found=true;
                            break;
                        }
                        if (!found) continue;
                        var spruce=UnityEngine.Object.Instantiate(model.gameObject,canopy).transform;
                        spruce.name="OldGrowthSpruce_"+giants++;
                        spruce.SetPositionAndRotation(Ground(p),Quaternion.Euler(0,Range(0,360),0));
                        spruce.localScale=new Vector3(scaleX,scaleY,scaleX);
                        neighbours.Add(p);
                        tallest=Mathf.Max(tallest,targetHeight);
                        minLamp=Mathf.Min(minLamp,LampGap(p,r));
                    }
            // Carry the old-growth skyline through the station into the playable forest. Keeping the original
            // trunk positions and preserving trail width lets the elephant use the same openings and catch the flame.
            int forestGiants=0;
            foreach (Transform t in mazeTrees)
            {
                if (!t.gameObject.activeSelf || !t.name.StartsWith("L2_TallSpruce_")) continue;
                Vector2 p=XZ(t.position);
                if (p.x<58 || p.x>130 || p.y< -64 || p.y> -4) continue;
                int seed=int.Parse(t.name.Substring("L2_TallSpruce_".Length));
                float variation=MHash(seed*37+11);
                if (variation<.26f) continue;
                var mesh=t.GetComponentInChildren<MeshFilter>().sharedMesh;
                float depth=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(53,80,p.x));
                float width=Mathf.Lerp(1.05f,1.86f,variation);
                float r=CrownRadius(t)/t.localScale.x*width;
                if (LampGap(p,r)<1.25f || DistPath(rail,p,false)<r+3.3f || InSet(p,r)) continue;
                float height=Mathf.Lerp(24f,46f+19f*variation,depth);
                if (InMazeArea(p,MazeCell*.9f)) width=Mathf.Min(width,t.localScale.x);
                t.localScale=new Vector3(width,height/mesh.bounds.size.y,width);
                forestGiants++;
            }
            if (giants<40 || tallest<48 || minLamp<1.24f) throw new InvalidOperationException("Incomplete giant forest layout: "+giants+" trees, tallest "+tallest+", gap "+minLamp);

            var bank=GameObject.Find("L2_MistBank_0");
            // This mist is emissive. Tint the existing ground banks, so they do not glow white under the new canopy.
            foreach (var ps in bank.transform.parent.GetComponentsInChildren<ParticleSystem>())
            {
                var mistMain=ps.main;
                mistMain.startColor=new ParticleSystem.MinMaxGradient(new Color(.33f,.42f,.53f,.64f),new Color(.46f,.53f,.65f,.78f));
            }
            for (int i=0; i<17; i++)
            {
                float s=74+i*4.6f;
                track.Evaluate(s,out var p,out var frame);
                var q=XZ(p)+XZ(frame*Vector3.right).normalized*(i%2==0?-1:1)*Range(5f,10f);
                var bankCopy=UnityEngine.Object.Instantiate(bank,canopy);
                bankCopy.name="PineMist_"+i;
                bankCopy.transform.position=Ground(q)+Vector3.up*Range(1.2f,3.0f);
                var particles=bankCopy.GetComponent<ParticleSystem>();
                particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=particles.main;
                main.startSize=new ParticleSystem.MinMaxCurve(5f,10.5f);
                var emission=particles.emission;
                emission.rateOverTime=Mathf.Lerp(.09f,.48f,i/16f);
            }
            for (float s=46; s<station.end+8; s+=4)
            {
                track.Evaluate(s,out var p,out _);
                guide.Add(new Vector3(p.x,Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(48,148,s)),p.z));
            }
            fog.canopyPath=guide.ToArray();
            EditorUtility.SetDirty(fog);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("Forest scene could not be saved.");
            Debug.Log($"GIANT PINES: {giants} approach trees, {forestGiants} deeper forest giants, tallest {tallest:F1} m, {cleared} existing trees cleared from lamps, minimum new crown to lamp centre {minLamp:F2} m.");
        }
    }
}
