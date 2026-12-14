using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace WinterFairyTale.EditorTools
{
    public static partial class WFT_Builder
    {
        const string CoverMapPath = "Assets/WinterFairyTale/Generated_SnowRidge/Textures/ForestSkylight.png";
        static Vector2 ForestXZ(Vector3 p) => new Vector2(p.x,p.z);

        [MenuItem("Tools/Winter Fairy Tale/Refresh forest canopy and skylight")]
        public static void RefreshForestDaylight()
        {
            var scene = EditorSceneManager.OpenScene(WFT_StoryScene.TeamScene);
            var track = UnityEngine.Object.FindAnyObjectByType<CoasterTrack>();
            var woods = GameObject.Find("SnowForestRide_Canopy").transform;
            var parents = new[] { GameObject.Find("SnowRidge_Trees").transform,
                GameObject.Find("Zone2_SnowForest").transform.Find("Trees"),
                GameObject.Find("L2_MazeTrees").transform, woods };
            var terrain = GameObject.Find("Ground_SnowTerrain").GetComponent<MeshCollider>();
            var old = woods.Find("Interwoven crowns");
            if (old) UnityEngine.Object.DestroyImmediate(old.gameObject);
            var canopy = new GameObject("Interwoven crowns").transform;
            canopy.SetParent(woods,false);
            var station = track.sections.First(s=>s.label=="Station_MistDrop");
            var rail = track.points.Select(ForestXZ).ToList();
            var lampSites = new List<Vector2>();
            for (float s=60; s<station.end+19; s+=19)
            {
                track.Evaluate(s,out var p,out var frame);
                var right=ForestXZ(frame*Vector3.right).normalized;
                foreach (int side in new[]{-1,1}) lampSites.Add(ForestXZ(p)+side*right*5.2f);
            }
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>())
                if (mf.sharedMesh && mf.sharedMesh.name=="Lamppost") lampSites.Add(ForestXZ(mf.transform.position));
            for (int i=0;i<10;i++)
            {
                float a=(i+.5f)*Mathf.PI/5;
                lampSites.Add(ForestXZ(station.stagePosition)+7.2f*new Vector2(Mathf.Cos(a),Mathf.Sin(a)));
            }
            float Ground(Vector2 p)
            {
                if (terrain.Raycast(new Ray(new Vector3(p.x,160,p.y),Vector3.down),out var hit,260)) return hit.point.y;
                throw new InvalidOperationException("Missing ground in the approach at "+p);
            }
            int nativeCount=0;
            var trunkSites=new List<Vector2>();
            foreach (var parent in parents)
            {
                if (!parent) continue;
                foreach (Transform tree in parent)
                {
                    if (!tree.gameObject.activeSelf || tree==canopy || tree.GetComponent<ParticleSystem>()) continue;
                    var p=ForestXZ(tree.position);
                    trunkSites.Add(p);
                    if (parent!=parents[0] || !tree.name.Contains("fir", StringComparison.OrdinalIgnoreCase)) continue;
                    float s=track.NearestS(tree.position);
                    if (s<48 || s>149) continue;
                    track.Evaluate(s,out var onRail,out _);
                    if (Vector2.Distance(ForestXZ(onRail),p)>15) continue;
                    var m=tree.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
                    float depth=Mathf.SmoothStep(0,1,Mathf.InverseLerp(44,145,s));
                    float width=Mathf.Max(m.extents.x+Mathf.Abs(m.center.x),m.extents.z+Mathf.Abs(m.center.z))*1.32f;
                    float room=Mathf.Min(DistPath(rail,p,false)-3.35f,lampSites.Min(l=>Vector2.Distance(l,p))-1.3f);
                    if (room<=0) continue;
                    int seed=Mathf.RoundToInt(p.x*5+p.y*11);
                    float h=Mathf.Lerp(8.2f,23f,depth)*(.88f+.24f*MHash(Mathf.Abs(seed)));
                    float sx=Mathf.Min(room/width, h/m.size.y*(1f-.17f*depth));
                    if (sx<.55f) continue;
                    tree.localScale=new Vector3(sx,h/m.size.y,sx);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(tree);
                    nativeCount++;
                }
            }
            var models=parents[2].Cast<Transform>().Where(t=>t.gameObject.activeSelf &&
                t.name.StartsWith("L2_TallSpruce_")).Take(5).ToArray();
            if (models.Length<5) throw new InvalidOperationException("Missing mature spruce meshes");
            var random=new System.Random(831);
            float Rand(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());
            int added=0;
            for(int side=-1;side<=1;side+=2)
            {
                for(float s=49+Rand(0,4);s<148;s+=Rand(3.6f,5.4f))
                {
                    float maturity=Mathf.SmoothStep(0,1,Mathf.InverseLerp(47,145,s));
                    var model=models[random.Next(models.Length)];
                    float height=Mathf.Lerp(8.5f,49f,maturity)*Rand(.86f,1.12f);
                    var mesh=model.GetComponentInChildren<MeshFilter>().sharedMesh;
                    float sy=height/mesh.bounds.size.y;
                    float sx=Mathf.Lerp(.82f,5.7f,maturity)*Rand(.89f,1.13f);
                    float lowBough=mesh.GetSubMesh(1).bounds.min.y*sy;
                    track.Evaluate(s,out var centre,out var frame);
                    var right=ForestXZ(frame*Vector3.right).normalized*side;
                    var tangent=ForestXZ(frame*Vector3.forward).normalized;
                    float lean=Mathf.Lerp(.5f,8.5f,maturity)*Rand(.85f,1.1f);
                    float crown=(mesh.bounds.extents.x+Mathf.Abs(mesh.bounds.center.x))*sx*1.22f;
                    var p=ForestXZ(centre);
                    bool fits=false;
                    for(int k=0;k<18;k++)
                    {
                        p=ForestXZ(centre)+right*(5.8f+(k/3)*1.05f)+tangent*((k%3)-1)*1.35f;
                        float ground=Ground(p);
                        float railClear=lowBough>centre.y-ground+8.5f ? sx*.95f+1f : crown+1.2f;
                        float lampClear=lowBough>7f ? sx*.98f+1f : crown+1.15f;
                        if (DistPath(rail,p,false)<railClear+2.4f ||
                            lampSites.Any(l=>Vector2.Distance(l,p)<lampClear+1.3f) ||
                            trunkSites.Any(q=>Vector2.Distance(q,p)<Mathf.Lerp(1.65f,3.2f,maturity)) ||
                            Vector2.Distance(ForestXZ(station.stagePosition),p)<12f) continue;
                        fits=true;break;
                    }
                    if (!fits) continue;
                    var t=UnityEngine.Object.Instantiate(model.gameObject,canopy).transform;
                    t.name="Overhanging spruce "+added++;
                    var towardsRail=new Vector3(-right.x,0,-right.y);
                    t.SetPositionAndRotation(new Vector3(p.x,Ground(p)-.20f,p.y),
                        Quaternion.AngleAxis(lean,Vector3.Cross(Vector3.up,towardsRail))*Quaternion.Euler(0,Rand(0,360),0));
                    t.localScale=new Vector3(sx,sy,sx);
                    trunkSites.Add(p);
                }
            }
            var fog=UnityEngine.Object.FindAnyObjectByType<MistZoneFog>();
            var rootSets=parents.Where(t=>t).ToArray();
            BakeSkylight(rootSets, terrain, fog, track);
            EditorUtility.SetDirty(fog);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save forest daylight.");
            Debug.Log($"FOREST DAYLIGHT: {nativeCount} native snow firs graduated in height; {added} overlapping spruces added.");
        }

        // Probe real tree triangles on a temporary editor-only layer. Only the skylight sample map is saved.
        static void BakeSkylight(Transform[] groups,MeshCollider ground,MistZoneFog fog,CoasterTrack track)
        {
            const int width=85,height=83;
            const float x0=2,z0=-132,step=1.7f;
            const int probeLayer=31;
            if (UnityEngine.Object.FindObjectsByType<Collider>().Any(c=>c.gameObject.layer==probeLayer))
                throw new InvalidOperationException("The forest bake needs its temporary ground-probe layer.");
            var preview=new GameObject("Forest skylight bake"){hideFlags=HideFlags.DontSave};
            bool oldBackfaces=Physics.queriesHitBackfaces;
            var pixels=new Color32[width*height];
            try
            {
                Physics.queriesHitBackfaces=true;
                foreach(var group in groups)
                    foreach(Transform tree in group)
                    {
                        if (!tree.gameObject.activeInHierarchy) continue;
                        var meshes=tree.name=="Interwoven crowns" ? tree.Cast<Transform>().Select(t=>t.GetComponentInChildren<MeshFilter>())
                              : new[]{tree.GetComponentInChildren<MeshFilter>()}.AsEnumerable();
                        foreach(var mf in meshes)
                        {
                            if(!mf || !mf.sharedMesh) continue;
                            var p=mf.transform.position;
                            if(p.x<x0-35 || p.x>x0+width*step+35 || p.z<z0-35 || p.z>z0+step*height+35) continue;
                            var o=new GameObject("Canopy probe mesh");
                            o.layer=probeLayer;
                            o.transform.SetParent(preview.transform,false);
                            o.transform.SetPositionAndRotation(p,mf.transform.rotation);
                            o.transform.localScale=mf.transform.lossyScale;
                            o.AddComponent<MeshCollider>().sharedMesh=mf.sharedMesh;
                        }
                    }
                Physics.SyncTransforms();
                var space=preview.scene.GetPhysicsScene();
                var dirs=new Vector3[54];
                for(int k=0;k<dirs.Length;k++)
                {
                    // Cosine-weighted hemisphere for diffuse skylight at the forest floor.
                    float y=Mathf.Sqrt((k+.5f)/dirs.Length),r=Mathf.Sqrt(1-y*y),phi=k*2.39996323f;
                    dirs[k]=new Vector3(Mathf.Cos(phi)*r,y,Mathf.Sin(phi)*r);
                }
                var approach=new List<Vector3>();
                for(float s=32;s<179;s+=4)
                {
                    track.Evaluate(s,out var p,out _);
                    approach.Add(new Vector3(p.x,Mathf.SmoothStep(0,1,Mathf.InverseLerp(48,154,s)),p.z));
                }
                for(int z=0;z<height;z++) for(int x=0;x<width;x++)
                {
                    var p=new Vector3(x0+(x+.5f)*step,160,z0+(z+.5f)*step);
                    if(!ground.Raycast(new Ray(p,Vector3.down),out var floor,280)) continue;
                    p.y=floor.point.y+3.8f;
                    float covered=0,sumHeight=0;
                    foreach(var dir in dirs)
                        if(space.Raycast(p,dir,out var crown,82f,1<<probeLayer,QueryTriggerInteraction.Ignore))
                        {
                            covered++;
                            sumHeight+=crown.point.y;
                        }
                    float cover=covered/dirs.Length;
                    // Small patches of sky still transmit light through the frosted sprays.
                    float wsum=0,depth=0,dmin=float.PositiveInfinity;
                    foreach(var v in approach)
                    {
                        float d2=(v.x-p.x)*(v.x-p.x)+(v.z-p.z)*(v.z-p.z);
                        float w=Mathf.Exp(-d2/210f);
                        wsum+=w;depth+=w*v.y;dmin=Mathf.Min(dmin,d2);
                    }
                    depth=depth/Mathf.Max(.0001f,wsum)*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(12,32,Mathf.Sqrt(dmin))));
                    depth=Mathf.Max(depth,Mathf.SmoothStep(0,1,fog.Amount(p)));
                    pixels[z*width+x]=new Color(cover,Mathf.Clamp01(sumHeight/Mathf.Max(1,covered)/80f),depth,
                        Mathf.Clamp01((floor.point.y+12f)/64f));
                }
            }
            finally
            {
                Physics.queriesHitBackfaces=oldBackfaces;
                UnityEngine.Object.DestroyImmediate(preview);
            }
            var image=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
            image.SetPixels32(pixels);image.Apply();
            File.WriteAllBytes(CoverMapPath,image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
            AssetDatabase.ImportAsset(CoverMapPath);
            var importer=(TextureImporter)AssetImporter.GetAtPath(CoverMapPath);
            importer.sRGBTexture=false;importer.mipmapEnabled=false;importer.wrapMode=TextureWrapMode.Clamp;
            importer.filterMode=FilterMode.Bilinear;importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.isReadable=true;importer.SaveAndReimport();
            fog.skylightMap=AssetDatabase.LoadAssetAtPath<Texture2D>(CoverMapPath);
            fog.skylightRect=new Vector4(x0,z0,width*step,height*step);
            for(int s=50;s<=160;s+=10)
            {
                track.Evaluate(s,out var p,out _);
                float c=fog.skylightMap.GetPixelBilinear((p.x-x0)/(width*step),(p.z-z0)/(height*step)).r;
                Debug.Log($"Crown cover at {s} m: {c:P0}");
            }
        }
    }
}
