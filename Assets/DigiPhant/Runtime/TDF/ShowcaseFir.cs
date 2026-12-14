using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
    // Shared, three-dimensional tree meshes for the forest. Snow is part of the bough surface.
    internal sealed class ShowcaseFir
    {
        readonly List<Vector3> vertices = new();
        readonly List<Color32> colours = new();
        readonly List<Vector2> uvs = new();
        readonly List<int>[] triangles = { new(), new(), new() };
        System.Random random;

        float Range(float low, float high) => Mathf.Lerp(low, high, (float)random.NextDouble());

        internal Mesh Build(int seed, bool understory = false, bool birch = false)
        {
            random = new System.Random(seed);
            if (birch) BuildBirch(understory);
            else BuildSpruce(understory);
            var mesh = new Mesh { name = birch ? "Silver birch" : "Snow mantle spruce", subMeshCount = 3 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            for (int i = 0; i < triangles.Length; i++) mesh.SetTriangles(triangles[i], i);
            mesh.RecalculateNormals();
            return mesh;
        }

        void BuildSpruce(bool small)
        {
            float height = Range(4.6f, 5.5f), sweep = Range(-.32f, .32f);
            // Snow gathers under the lowest branches. Keep the rooted stem in place
            // and grow the young spruce's branch whorls above the winter snow line.
            float clearStem = small ? Range(.39f, .45f) : .22f;
            if (small) height += .70f;
            Vector3 Stem(float h) => new(sweep*h*h, height*h, .12f*Mathf.Sin(h*3.8f));
            StemTube(Stem(0), Stem(.35f), Stem(1), .15f, .008f, 0);
            int tiers = small ? 6 : 8;
            float phase = Range(0f, 6f);
            for (int i = 0; i < tiers; i++)
            {
                float level = Mathf.Lerp(clearStem, .94f, i/(float)(tiers-1));
                float span = Mathf.Lerp(1.25f, .22f, i/(float)(tiers-1));
                int arms = (small ? 5 : 7) - (i == tiers-1 ? 2 : 0);
                phase += Range(.46f, .96f);
                for (int j = 0; j < arms; j++)
                {
                    float angle = phase + j*2f*Mathf.PI/arms + Range(-.17f, .17f);
                    var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    var sideways = Vector3.Cross(Vector3.up, radial);
                    float length = span*Range(.85f, 1.13f);
                    var root = Stem(level) + Vector3.up*Range(-.07f, .09f);
                    var end = root + radial*length - Vector3.up*(length*(small ? Range(.23f,.43f) : Range(.42f,.65f)));
                    var bend = (root+end)*.5f - Vector3.up*(length*.20f) + sideways*Range(-.10f,.10f);
                    if (length > .58f && !small)
                        StemTube(root, bend, end, length*.030f, .005f, 0);
                    Bough(root, bend, end, length*Range(.34f,.45f), length*.31f, small);
                    if (i < tiers-2)
                    {
                        for (int side=-1; side<=1; side+=2)
                        {
                            var basePoint = Bezier(root,bend,end,Range(.36f,.55f));
                            var tip = end + sideways*(length*.32f*side) - radial*(length*.16f) - Vector3.up*.09f;
                            Bough(basePoint, (basePoint+tip)*.5f-Vector3.up*.10f, tip, length*.21f, length*.15f, true);
                        }
                    }
                }
            }
            var crown = Stem(.93f);
            Bough(crown-Vector3.up*.20f, crown+Vector3.up*.18f, Stem(1)+new Vector3(.045f,.20f,0),
                .15f, .13f, false);
        }

        // WFT: a tall misty-forest spruce in metres (14.5-20 m) for the scene generator's in-world maze: the same boughs
        // and needle sprays, a bare trunk up to ~30 % of the height, longer tiers; lod = a light version for distance.
        internal Mesh BuildTall(int seed, bool lod)
        {
            random = new System.Random(seed);
            float height = Range(14.5f, 20f), sweep = Range(-.45f, .45f);
            Vector3 Stem(float h) => new(sweep*h*h, height*h, .22f*Mathf.Sin(h*3.8f));
            SpruceTrunk(height, sweep, seed, lod);
            int tiers = lod ? 6 : 11;
            float phase = Range(0f, 6f);
            for (int i = 0; i < tiers; i++)
            {
                float level = Mathf.Lerp(.30f, .95f, i/(float)(tiers-1));
                float span = Mathf.Lerp(2.25f, .38f, i/(float)(tiers-1));
                int arms = (lod ? 5 : 7) - (i == tiers-1 ? 2 : 0);
                phase += Range(.46f, .96f);
                for (int j = 0; j < arms; j++)
                {
                    float angle = phase + j*2f*Mathf.PI/arms + Range(-.17f, .17f);
                    var radial = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                    var sideways = Vector3.Cross(Vector3.up, radial);
                    float length = span*Range(.85f, 1.13f);
                    var root = Stem(level) + Vector3.up*Range(-.12f, .14f);
                    var end = root + radial*length - Vector3.up*(length*Range(.36f,.55f));
                    var bend = (root+end)*.5f - Vector3.up*(length*.18f) + sideways*Range(-.16f,.16f);
                    if (!lod && i < 4) StemTube(root, bend, end, length*.030f, .006f, 0);
                    Bough(root, bend, end, length*Range(.34f,.45f), length*.31f, lod);
                    if (!lod && i < tiers-2)
                        for (int side=-1; side<=1; side+=2)
                        {
                            var basePoint = Bezier(root,bend,end,Range(.36f,.55f));
                            var tip = end + sideways*(length*.32f*side) - radial*(length*.16f) - Vector3.up*.16f;
                            Bough(basePoint, (basePoint+tip)*.5f-Vector3.up*.16f, tip, length*.21f, length*.15f, true);
                        }
                }
            }
            var crown = Stem(.94f);
            Bough(crown-Vector3.up*.5f, crown+Vector3.up*.4f, Stem(1)+new Vector3(.08f,.5f,0), .32f, .26f, false);
            var mesh = new Mesh { name = lod ? "Tall misty spruce LOD1" : "Tall misty spruce", subMeshCount = 3 };
            mesh.SetVertices(vertices);
            mesh.SetColors(colours);
            mesh.SetUVs(0, uvs);
            for (int k = 0; k < triangles.Length; k++) mesh.SetTriangles(triangles[k], k);
            mesh.RecalculateNormals();
            return mesh;
        }

        // Exposed root flares compress into a narrower bole above the snow.
        // Both LODs use the same centreline and branch scars.
        void SpruceTrunk(float height, float sweep, int seed, bool lod)
        {
            float phase = seed * .73f;
            float radius = .29f + .07f * (.5f + .5f * Mathf.Sin(phase));
            Vector3 Centre(float h)
            {
                float t = Mathf.Clamp01(h / height);
                return new Vector3(sweep*t*t + .15f*Mathf.Sin(t*5f+phase)*Mathf.Sin(t*Mathf.PI),
                    h, .22f*Mathf.Sin(t*3.8f) + .12f*Mathf.Sin(t*6f+phase)*Mathf.Sin(t*Mathf.PI));
            }
            int sides = lod ? 12 : 24;
            float[] levels = { -.18f, .10f, .38f, .85f, 1.6f, 3f, height*.32f, height*.55f, height*.76f, height };
            int first = vertices.Count;
            for (int i = 0; i < levels.Length; i++)
            {
                float h = levels[i], t = Mathf.Clamp01(h / height);
                for (int j = 0; j < sides; j++)
                {
                    float a = j * 2f*Mathf.PI / sides, twist = .18f*Mathf.Sin(h*.37f+phase);
                    var radial = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    float ridge = Mathf.Pow(.5f+.5f*Mathf.Cos(5f*a+phase+twist),3f);
                    float radiusHere = Mathf.Lerp(radius,.016f,t) *
                        (1f + .08f*Mathf.Sin(3f*a+phase) + .065f*Mathf.Sin(7f*a+twist));
                    radiusHere += (.13f+.46f*ridge)*Mathf.Exp(-2.35f*Mathf.Max(0,h));
                    Vertex(Centre(h)+radial*radiusHere, .79f+.18f*ridge, new Vector2(a,h+3f));
                    if (i == 0) continue;
                    int b = first+(i-1)*sides, k=(j+1)%sides;
                    Quad(0,b+j,b+sides+j,b+sides+k,b+k);
                }
            }
            for (int i = 0; i < 5; i++)
            {
                float a = phase+2.4f*i, h=1.5f+i*.88f+.34f*Mathf.Sin(a);
                var dir = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var p = Centre(h)+dir*(radius*.72f);
                float length=.24f+.24f*(.5f+.5f*Mathf.Sin(phase+i));
                StemTube(p,p+dir*length*.64f+Vector3.up*.06f,p+dir*length+Vector3.up*(.08f+.1f*Mathf.Cos(a)),.105f,.028f,0);
            }
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, float t) =>
            Vector3.Lerp(Vector3.Lerp(a,b,t), Vector3.Lerp(b,c,t), t);

        // Each spray follows its own bent spine. Its folded surfaces catch moonlight
        // at different angles while the alpha silhouette describes individual needles.
        void Bough(Vector3 a, Vector3 b, Vector3 c, float width, float depth, bool simple)
        {
            int sections = simple ? 4 : 6;
            const int columns = 5;
            int first = vertices.Count;
            Vector3 along = (c - a).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, along);
            if (right.sqrMagnitude < .008f) right = Vector3.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(along, right).normalized;
            float twist = Range(-.34f, .34f);
            float baseTint = Range(.77f, 1f);
            for (int ring = 0; ring <= sections; ring++)
            {
                float t = ring / (float)sections;
                Vector3 centre = Bezier(a, b, c, t);
                for (int column = 0; column < columns; column++)
                {
                    float v = column / (float)(columns - 1);
                    float side = 2f * v - 1f;
                    float sag = side * side * (.48f + .52f * Mathf.Sin(t * Mathf.PI));
                    Vector3 p = centre + right * (side * width) + up * (depth * (twist * side - sag));
                    Vertex(p, baseTint * Mathf.Lerp(.83f, 1f, t), new Vector2(t, v));
                    if (ring == 0 || column == 0) continue;
                    int i = first + ring * columns + column;
                    Quad(1, i - columns - 1, i - 1, i, i - columns);
                }
            }
        }

        void BuildBirch(bool small)
        {
            var crown = new Vector3(Range(-.5f,.5f), Range(4.5f,5.4f), Range(-.28f,.28f));
            var elbow = new Vector3(-crown.x*.45f, crown.y*.44f, .12f);
            float radius = small ? .115f : .16f;
            StemTube(Vector3.zero,elbow,crown,radius,.012f,2);
            for (int i=0;i<19;i++)
            {
                float t=Range(.04f,.78f);
                Vector3 centre=Bezier(Vector3.zero,elbow,crown,t);
                float r=Mathf.Lerp(radius,.012f,t);
                float start=Range(0,6f), span=Range(.65f,2.05f);
                int first=vertices.Count;
                for(int j=0;j<5;j++)
                {
                    float k=j*.25f, angle=start+k*span;
                    var dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var p=centre+dir*(r*1.07f+.005f);
                    float h=.005f+.017f*Mathf.Sin(Mathf.PI*k);
                    Vertex(p-Vector3.up*h,.71f); Vertex(p+Vector3.up*h,.77f);
                    if(j>0) Quad(0,first+j*2-2,first+j*2-1,first+j*2+1,first+j*2);
                }
            }
            int count = small ? 8 : 12;
            for(int i=0;i<count;i++)
            {
                float t=.29f+.58f*i/count;
                float angle=i*2.40f+Range(-.3f,.3f);
                var outward=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                var side=Vector3.Cross(Vector3.up,outward);
                var a=Bezier(Vector3.zero,elbow,crown,t);
                float reach=(1.6f-.85f*t)*Range(.75f,1.2f);
                var b=a+outward*reach*.40f+Vector3.up*.50f;
                var c=a+outward*reach+Vector3.up*Range(.84f,1.54f);
                StemTube(a,b,c,.058f*(1f-t*.65f),.008f,2);
                for(int j=0;j<3;j++)
                {
                    var twig=Bezier(a,b,c,.33f+j*.20f);
                    var tip=twig+outward*.24f+side*(j%2==0?.22f:-.26f)+Vector3.up*Range(.41f,.83f);
                    StemTube(twig,(twig+tip)*.5f-outward*.07f,tip,.021f,.003f,0);
                }
            }
        }

        void StemTube(Vector3 a, Vector3 b, Vector3 c, float baseRadius, float topRadius, int mat)
        {
            const int rings=6, sides=8;
            int first=vertices.Count;
            Vector3 side=Vector3.Cross((c-a).normalized,Vector3.forward).normalized;
            for(int i=0;i<=rings;i++)
            {
                float t=i/(float)rings;
                var centre=Bezier(a,b,c,t);
                var axis=Vector3.Lerp(b-a,c-b,t).normalized;
                var other=Vector3.Cross(axis,side).normalized;
                float r=Mathf.Lerp(baseRadius,topRadius,t);
                for(int j=0;j<sides;j++)
                {
                    float angle=j*2*Mathf.PI/sides;
                    Vertex(centre+r*(side*Mathf.Cos(angle)+other*Mathf.Sin(angle)),.80f+.18f*t);
                    if(i==0) continue;
                    int lower=first+(i-1)*sides, k=(j+1)%sides;
                    Quad(mat,lower+j,lower+k,lower+k+sides,lower+j+sides);
                }
            }
        }

        void Vertex(Vector3 p, float shade, Vector2 uv = default)
        {
            vertices.Add(p);
            uvs.Add(uv);
            colours.Add(new Color(shade,shade,shade,1f));
        }

        void Quad(int mat,int a,int b,int c,int d)
        {
            var face=triangles[mat];
            face.Add(a); face.Add(b); face.Add(c);
            face.Add(a); face.Add(c); face.Add(d);
        }
    }
}
