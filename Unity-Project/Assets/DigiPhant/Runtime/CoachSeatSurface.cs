using System.IO;
using UnityEngine;

namespace DigiPhant
{
    // Signed distances in millimetres, sampled from the second coach's meshes in the
    // left cushion's rigid coordinate frame. The field includes the hollow inside of the lap bars.
    internal sealed class CoachSeatSurface
    {
        readonly byte[] samples;
        readonly int nx, ny, nz;
        readonly Vector3 origin;
        readonly float inverseStep;
        Matrix4x4 toSeat;
        Quaternion toWorld;

        internal CoachSeatSurface(TextAsset asset)
        {
            samples = asset.bytes;
            using var reader = new BinaryReader(new MemoryStream(samples));
            nx = reader.ReadInt32(); ny = reader.ReadInt32(); nz = reader.ReadInt32();
            origin = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
            inverseStep = 1f / reader.ReadSingle();
        }

        internal void Follow(Transform anchor)
        {
            toWorld = anchor.rotation;
            toSeat = Matrix4x4.TRS(anchor.position, toWorld, Vector3.one).inverse;
        }

        float At(int index) => unchecked((sbyte)samples[28 + index]) * .001f;

        float Top(int x, int y)
        {
            int k = 28 + nx * ny * nz + 2 * (x * ny + y);
            return (short)(samples[k] | samples[k + 1] << 8) * .001f;
        }

        internal void SupportHem(ref Vector3 world, float allowance)
        {
            Vector3 local = toSeat.MultiplyPoint3x4(world);
            Vector3 q = (local - origin) * inverseStep;
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y);
            if (x < 0 || x >= nx - 1 || y < 0 || y >= ny - 1) return;
            float v = q.y - y;
            float height = Mathf.Lerp(Mathf.Lerp(Top(x,y), Top(x,y+1), v),
                Mathf.Lerp(Top(x+1,y), Top(x+1,y+1), v), q.x - x);
            float lift = height + allowance - local.z;
            if (lift > 0f) world += toWorld * Vector3.forward * lift;
        }

        internal float Distance(Vector3 world, out Vector3 normal)
        {
            Vector3 q = (toSeat.MultiplyPoint3x4(world) - origin) * inverseStep;
            int x = Mathf.FloorToInt(q.x), y = Mathf.FloorToInt(q.y), z = Mathf.FloorToInt(q.z);
            normal = Vector3.zero;
            if (x < 0 || x >= nx - 1 || y < 0 || y >= ny - 1 || z < 0 || z >= nz - 1) return .07f;
            int stride = ny * nz, i = (x * ny + y) * nz + z;
            float u = q.x - x, v = q.y - y, w = q.z - z;
            float a = At(i), b = At(i+1), c = At(i+nz), d = At(i+nz+1);
            float e = At(i+stride), f = At(i+stride+1), g = At(i+stride+nz), h = At(i+stride+nz+1);
            float ab = Mathf.Lerp(a,b,w), cd = Mathf.Lerp(c,d,w), ef = Mathf.Lerp(e,f,w), gh = Mathf.Lerp(g,h,w);
            float left = Mathf.Lerp(ab,cd,v), right = Mathf.Lerp(ef,gh,v);
            float distance = Mathf.Lerp(left,right,u);
            if (distance < .06f)
                normal = toWorld * new Vector3(right-left, Mathf.Lerp(cd-ab,gh-ef,u),
                    Mathf.Lerp(Mathf.Lerp(b-a,d-c,v),Mathf.Lerp(f-e,h-g,v),u)).normalized;
            return distance;
        }
    }
}
