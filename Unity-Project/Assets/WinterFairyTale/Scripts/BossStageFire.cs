using UnityEngine;
using UnityEngine.Rendering;

namespace WinterFairyTale
{
    internal sealed class BossStageFire : MonoBehaviour
    {
        BossActor actor;
        ParticleSystem[] vents;
        bool emitting;
        float width,height;
        internal Bounds StageBounds => new Bounds(transform.position+Vector3.up*height*.5f,new Vector3(width,height,width*.68f));

        internal static BossStageFire Build(BossActor boss)
        {
            bool hearth=boss.bossId=="coal";
            if (!hearth && boss.bossId!="candle") return null;
            var root=new GameObject("Rising smoke");
            root.transform.SetParent(boss.transform,false);
            var plume=root.AddComponent<BossStageFire>();
            plume.actor=boss;plume.width=hearth?2.3f:10.6f;plume.height=hearth?2.85f:6f;
            plume.vents=new ParticleSystem[hearth?2:5];
            var material=Resources.Load<Material>("StageSmoke");
            for (int i=0;i<plume.vents.Length;i++)
            {
                float u=i/(float)(plume.vents.Length-1);
                bool wick=!hearth && i==2;
                var vent=new GameObject("Thermal plume "+(i+1));vent.transform.SetParent(root.transform,false);
                vent.transform.localPosition=new Vector3((u-.5f)*plume.width*.72f,hearth?.36f:wick?plume.height*.86f:.3f,wick?-.60f:-plume.width*(.12f+.06f*Mathf.Sin(u*7)));
                vent.transform.localRotation=Quaternion.Euler(-90,0,0);
                var ps=vent.AddComponent<ParticleSystem>();ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                ps.useAutoRandomSeed=false;ps.randomSeed=(uint)(41+i*37);
                var m=ps.main;m.loop=true;m.prewarm=true;m.startLifetime=hearth?new(1.5f,2.2f):new(2.7f,4.3f);
                m.startSpeed=hearth?new(.58f,.84f):new(.62f,1.1f);
                m.startRotation=new ParticleSystem.MinMaxCurve(0,Mathf.PI*2);m.startSize=hearth?new(.47f,.82f):new(1.1f,1.75f);
                m.startColor=new ParticleSystem.MinMaxGradient(new Color(1,1,.23f,.62f),new Color(1,1,.91f,.78f));
                m.simulationSpace=ParticleSystemSimulationSpace.World;m.maxParticles=64;
                var e=ps.emission;e.rateOverTime=hearth?10:7;
                var shape=ps.shape;shape.shapeType=ParticleSystemShapeType.Cone;shape.radius=hearth?.11f:.45f;shape.angle=11;
                var vel=ps.velocityOverLifetime;vel.enabled=true;vel.space=ParticleSystemSimulationSpace.World;vel.x=.13f;vel.y=.18f;vel.z=.06f;
                var size=ps.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,.48f,1,2.25f));
                var alpha=ps.colorOverLifetime;alpha.enabled=true;var gradient=new Gradient();gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(1,.14f),new GradientAlphaKey(.56f,.6f),new GradientAlphaKey(0,1)});alpha.color=gradient;
                var noise=ps.noise;noise.enabled=true;noise.strength=hearth?.14f:.3f;noise.frequency=.48f;noise.scrollSpeed=.17f;noise.damping=true;
                var renderer=ps.GetComponent<ParticleSystemRenderer>();renderer.sharedMaterial=material;renderer.shadowCastingMode=ShadowCastingMode.Off;renderer.sortMode=ParticleSystemSortMode.Distance;
                ps.Play();plume.vents[i]=ps;
            }
            plume.emitting=true;return plume;
        }
        void Update()
        {
            if(emitting==!actor.IsDefeated)return;
            emitting=!actor.IsDefeated;
            foreach(var ps in vents) if(emitting)ps.Play();else ps.Stop(true,ParticleSystemStopBehavior.StopEmitting);
        }
    }
}
