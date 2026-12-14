using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcaseMaze
    {
        sealed class Searcher
        {
            internal CompanionStride stride;
            internal Transform head;
            internal Vector3 home, position, target, facing;
            internal float distance, pauseUntil, lift, refugeRadius, speakAt = -100f;
            internal bool met;
            internal readonly Queue<Vector3> trail = new();
            internal Vector3 lastTrailPoint, junction;
            internal float queuedDistance, followGap;
            internal System.Random random;
            internal string line;
        }

        readonly List<Searcher> searchers = new();
        GUIStyle speechStyle, markStyle;
        const float TalkDuration = 5.5f;

        void CreateSearchers()
        {
            var stops = new List<Vector2Int> {start, beacon};
            stops.AddRange(beacons);
            for (int i = 0; i < 2; i++)
            {
                int leg = Mathf.Min(stops.Count-2, Mathf.RoundToInt((stops.Count-2)*(i==0?.4f:.80f)));
                var legRoute = Route(rows,stops[leg],stops[leg+1]);
                legRoute.Insert(0,stops[leg]);
                float side = i==0 ? 1f : -1f;
                // Wait on the approach to a required light, within greeting range even
                // when the elephant arrives on the opposite side of the clearing.
                Vector3 stop = Cell(stops[leg+1]);
                Vector3 approach = (Cell(legRoute[Mathf.Max(0,legRoute.Count-2)]) - stop).normalized;
                Vector3 centre = Surface(stop + approach * 1.65f);
                Vector3 verge = Vector3.Cross(Vector3.up,approach).normalized * side;
                Vector3 home = centre;
                foreach (float offset in new[]{1.1f,-1.1f,.65f,-.65f,0f})
                {
                    var candidate = Surface(centre + verge * offset);
                    if (FitsScenery(candidate,SearcherRadius,2.35f)) { home=candidate; break; }
                }
                Vector3 junction=centre;
                var layby=Find(rows,i==0?'A':'B');
                if (layby.x>=0)
                {
                    List<Vector2Int> connection=null;
                    for (int k=1;k<stops.Count;k++)
                    {
                        foreach (var trailCell in Route(rows,stops[k-1],stops[k]))
                        {
                            var branch=Route(rows,trailCell,layby);
                            if (branch==null || branch.Count==0 || (connection!=null && branch.Count>=connection.Count)) continue;
                            connection=branch;
                            junction=Cell(trailCell);
                        }
                    }
                    // Wait one step inside the side pocket, visible from the required path.
                    if (connection!=null) home=Surface(Vector3.Lerp(junction,Cell(connection[0]),.92f));
                }
                var s = new Searcher {
                    stride = new CompanionStride(i == 0 ? "giraffe3" : "giraffe6", 1f, stage),
                    random = new System.Random(671 + 89*i), home = home, position = home, target = home, junction=junction,
                    refugeRadius = 1.05f, followGap = i==0 ? 3.2f : 5.8f,
                    facing = -approach, pauseUntil = i*.64f,
                    line = i == 0 ? "I keep ending up here! May I follow you?"
                                  : "There you are! Let's find our way out together."
                };
                var root = s.stride.Anchor;
                root.name = i == 0 ? "Lost giraffe in the spruce grove" : "Lost giraffe in the clearing";
                SceneKit.SetLayer(root.gameObject,30);
                foreach (var collider in root.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
                s.stride.Place(stage.TransformPoint(home), stage.TransformDirection(s.facing), 0, true);
                var bounds = host.Actual(root.gameObject);
                float scale = (i == 0 ? 2.29f : 2.16f) / Mathf.Max(.1f,bounds.size.y);
                s.lift = (root.position.y-bounds.min.y)*scale;
                root.localScale *= scale;
                PoseSearcher(s,true);
                foreach (var bone in root.GetComponentsInChildren<Transform>(true))
                    if (bone.name == "Head") { s.head = bone; break; }
                searchers.Add(s);
            }
        }

        void PoseSearcher(Searcher s, bool still = false)
        {
            s.stride.Place(stage.TransformPoint(s.position)+Vector3.up*s.lift,
                stage.TransformDirection(s.facing),s.distance,still);
            PlantFeet(s.stride.Anchor,s.position,.027f);
        }

        void PickSearchPoint(Searcher s)
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                float angle = (float)s.random.NextDouble()*Mathf.PI*2f;
                float radius = .58f * (.47f+.53f*(float)s.random.NextDouble());
                var point = Surface(s.home + new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius);
                float length = Vector3.Distance(point,s.position);
                if (length < .56f) continue;
                bool clear = true;
                int steps = Mathf.CeilToInt(length/.24f);
                for (int j=1; j<=steps; j++)
                    if (!FitsScenery(Vector3.Lerp(s.position,point,j/(float)steps),SearcherRadius,2.35f)) { clear=false; break; }
                if (clear) { s.target=point; return; }
            }
            s.pauseUntil=age+.7f;
        }

        void UpdateSearchers(float dt)
        {
            foreach (var s in searchers)
            {
                var toPlayer = group-s.position;
                toPlayer.y=0;
                if (!s.met && age>IntroTime && XZ(group-s.junction).sqrMagnitude < 1.75f*1.75f && toPlayer.sqrMagnitude < 4.5f*4.5f)
                {
                    s.met=true;
                    s.speakAt=age;
                    s.lastTrailPoint=group;
                    s.trail.Enqueue(s.junction);
                    s.trail.Enqueue(group);
                    s.queuedDistance=XZ(s.position-s.junction).magnitude+XZ(group-s.junction).magnitude;
                }
                if (s.met)
                {
                    FollowElephant(s,dt,toPlayer);
                    continue;
                }
                bool talking = age-s.speakAt < TalkDuration && toPlayer.sqrMagnitude < 6.5f*6.5f;
                Vector3 wish = s.target-s.position;
                wish.y = 0;
                // Leave a passing lane while the player walks or turns beside a giraffe.
                // Give way after the speech too, including when the player doubles back.
                bool yielding = toPlayer.sqrMagnitude < 2.05f*2.05f;
                if (yielding)
                {
                    var side = Quaternion.Euler(0,yaw,0)*Vector3.right;
                    if (Vector3.Dot(-toPlayer,side)<0) side=-side;
                    var away = (-toPlayer).normalized;
                    var direction = (side+away*.55f).normalized;
                    var next = Surface(s.position+direction*(2.4f*dt));
                    if (Vector2.Distance(XZ(next),XZ(s.home))<1.15f &&
                        FitsScenery(next,SearcherRadius,2.35f))
                    {
                        s.distance+=Vector3.Distance(next,s.position);
                        s.position=next;
                        s.target=next;
                    }
                }
                if (talking || yielding)
                {
                    if (toPlayer.sqrMagnitude > .01f)
                        s.facing = Vector3.RotateTowards(s.facing,toPlayer.normalized,dt*2.8f,0);
                }
                else if (age >= s.pauseUntil)
                {
                    if (wish.sqrMagnitude < .025f)
                    {
                        PickSearchPoint(s);
                        s.pauseUntil = age+.35f+(float)s.random.NextDouble()*.8f;
                    }
                    else
                    {
                        s.facing = Vector3.RotateTowards(s.facing,wish.normalized,dt*2.05f,0);
                        if (Vector3.Dot(s.facing,wish.normalized) > .83f)
                        {
                            var next = Surface(Vector3.MoveTowards(s.position,s.target,.66f*dt));
                            if (XZ(next-group).sqrMagnitude>ActorSeparation*ActorSeparation && FitsScenery(next,SearcherRadius,2.35f))
                            {
                                s.distance += Vector3.Distance(s.position,next);
                                s.position=next;
                            }
                            else s.target=s.position;
                        }
                    }
                }
                PoseSearcher(s);
            }
        }

        void FollowElephant(Searcher s, float dt, Vector3 toPlayer)
        {
            float travelled=Vector2.Distance(XZ(s.lastTrailPoint),XZ(group));
            if (travelled >= .23f)
            {
                s.trail.Enqueue(group);
                s.lastTrailPoint=group;
                s.queuedDistance+=travelled;
            }
            float budget=Mathf.Min(WalkSpeed*dt, Mathf.Max(0,s.queuedDistance-s.followGap));
            float advanced=0;
            while (budget>.001f && s.trail.Count>0)
            {
                Vector3 delta=s.trail.Peek()-s.position;
                delta.y=0;
                if (delta.magnitude < .015f) { s.trail.Dequeue(); continue; }
                var step=Mathf.Min(budget,delta.magnitude);
                var next=Surface(s.position + delta.normalized*step);
                if (!FitsScenery(next,SearcherRadius,2.35f))
                {
                    // Join the accessible part of the trail after a player rounds a tree.
                    if (s.trail.Count<=1) break;
                    s.trail.Dequeue();
                    s.queuedDistance=Mathf.Max(0,s.queuedDistance-delta.magnitude);
                    continue;
                }
                if (XZ(next-group).sqrMagnitude<ActorSeparation*ActorSeparation &&
                    XZ(next-group).sqrMagnitude<XZ(s.position-group).sqrMagnitude) break;
                s.position=next;
                s.facing=Vector3.RotateTowards(s.facing,delta.normalized,dt*4,0);
                s.distance+=step;
                advanced+=step;
                s.queuedDistance-=step;
                budget-=step;
            }
            if (advanced<.001f && toPlayer.sqrMagnitude>.05f)
                s.facing=Vector3.RotateTowards(s.facing,toPlayer.normalized,dt*2,0);
            PoseSearcher(s,advanced<.001f);
        }

        // Keep even a moving wisp out of each giraffe's roaming area. Outside these
        // two clearings the light follows the authored route, including the station approach.
        void SendLightAlong(IEnumerable<Vector3> waypoints)
        {
            var points=new List<Vector3> {fireGround};
            foreach (var next in waypoints)
            {
                var previous=points[points.Count-1];
                int samples=Mathf.Max(1,Mathf.CeilToInt(Vector3.Distance(previous,next)/.48f));
                for (int k=1;k<=samples;k++) points.Add(Vector3.Lerp(previous,next,k/(float)samples));
            }
            foreach (var s in searchers)
            {
                float radius=s.refugeRadius;
                var home=XZ(s.home);
                var diverted=new List<Vector3>(points.Count);
                for (int k=0;k<points.Count;k++)
                {
                    var point=points[k];
                    if (k==0 || k==points.Count-1 || Vector2.Distance(XZ(point),home)>=radius)
                    {
                        diverted.Add(point);
                        continue;
                    }
                    var entry=diverted[diverted.Count-1];
                    while (k<points.Count-1 && Vector2.Distance(XZ(points[k]),home)<radius) k++;
                    var exit=points[k];
                    Vector2 incoming=XZ(entry)-home, outgoing=XZ(exit)-home;
                    float fromAngle=Mathf.Atan2(incoming.y,incoming.x)*Mathf.Rad2Deg;
                    float arc=Mathf.DeltaAngle(fromAngle,Mathf.Atan2(outgoing.y,outgoing.x)*Mathf.Rad2Deg);
                    int steps=Mathf.Max(1,Mathf.CeilToInt(Mathf.Abs(arc)/10f));
                    for(int j=0;j<=steps;j++)
                    {
                        float u=j/(float)steps, angle=(fromAngle+arc*u)*Mathf.Deg2Rad;
                        diverted.Add(Surface(new Vector3(home.x+radius*Mathf.Cos(angle),Mathf.Lerp(entry.y,exit.y,u),
                            home.y+radius*Mathf.Sin(angle))));
                    }
                    diverted.Add(exit);
                }
                points=diverted;
            }
            for(int k=1;k<points.Count;k++) flight.Enqueue(points[k]);
        }

        static void SoftRect(Rect rect, Color color, float radius)
        {
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,color,0,radius);
        }

        void DrawSearchers()
        {
            speechStyle ??= new GUIStyle(GUI.skin.label) { alignment=TextAnchor.MiddleCenter, fontSize=17, wordWrap=true };
            markStyle ??= new GUIStyle(speechStyle) { fontStyle=FontStyle.Bold, fontSize=23 };
            foreach (var s in searchers)
            {
                float range = Vector2.Distance(XZ(s.position),XZ(group));
                if (range > 6.3f || (s.met && age-s.speakAt>=TalkDuration)) continue;
                var head = s.head ? s.head.position+Vector3.up*.52f : stage.TransformPoint(s.position+Vector3.up*2.45f);
                var view = host.cam.WorldToViewportPoint(head);
                if (view.z<=0 || view.x<.01f || view.x>.99f || view.y<.15f || view.y>1.18f) continue;
                float elapsed = age-s.speakAt;
                bool talking = elapsed<TalkDuration;
                float alpha = Mathf.SmoothStep(0,1,Mathf.InverseLerp(6.3f,4.4f,range));
                float x = view.x*W, y = Mathf.Clamp((1f-view.y)*H,79,H-145);
                Color ink = new Color(0,0,0,alpha);
                Color paper = new Color(.99f,.94f,.80f,alpha*.98f);
                float width = talking ? 285f : 36f;
                float height = talking ? Mathf.Max(58f,speechStyle.CalcHeight(new GUIContent(s.line),width-39)+12) : 36f;
                var box = new Rect(Mathf.Clamp(x-width*.5f,9,W-width-9),y-height,width,height);
                var matrix = GUI.matrix;
                float tailX = Mathf.Clamp(x,box.xMin+13,box.xMax-13);
                GUI.matrix = matrix*Matrix4x4.TRS(new Vector3(tailX,box.yMax-3),Quaternion.Euler(0,0,45),Vector3.one);
                SoftRect(new Rect(-6,-6,12,12),paper,2);
                GUI.matrix=matrix;
                SoftRect(box,ink,talking?13:18);
                SoftRect(new Rect(box.x+2,box.y+2,box.width-4,box.height-4),paper,talking?11:16);
                if (talking)
                {
                    markStyle.normal.textColor=new Color(.63f,.27f,.13f,alpha);
                    GUI.Label(new Rect(box.x+7,box.y,25,height),elapsed<1.3f?"!":"?",markStyle);
                    speechStyle.normal.textColor=ink;
                    GUI.Label(new Rect(box.x+32,box.y+1,width-39,height-2),s.line,speechStyle);
                }
                else
                {
                    markStyle.normal.textColor=ink;
                    GUI.Label(box,"?",markStyle);
                }
            }
        }
    }
}
}
