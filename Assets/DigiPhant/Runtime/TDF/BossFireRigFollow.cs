using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    // TDF: the team's boss fire rig (fire-coloured point light with FireFlicker, glowing floor pool, rising embers) sits
    // next to BossForm instead of inside it, so the game code that measures BossForm (station walk, water shop camera,
    // fight staging) never sees the large floor pool. This keeps the rig on only while the big form is showing, and
    // lets the pool breathe a little. Added to the game scene by Tools > TDF > Add Boss Fire Rigs.
    public sealed class BossFireRigFollow : MonoBehaviour
    {
        public BossActor boss;
        public Transform pool;
        Vector3 poolScale;
        bool cached;

        void LateUpdate()
        {
            if (!boss || !boss.bossForm) return;
            transform.SetPositionAndRotation(boss.bossForm.position, boss.bossForm.rotation);   // follows a walking boss
            bool on = boss.bossForm.gameObject.activeInHierarchy && !boss.IsDefeated;
            for (int i = 0; i < transform.childCount; i++)
            {
                var c = transform.GetChild(i).gameObject;
                if (c.activeSelf != on) c.SetActive(on);
            }
            if (!on || !pool) return;
            if (!cached) { poolScale = pool.localScale; cached = true; }
            float b = 1 + .07f * Mathf.Sin(Time.time * 5f) * Mathf.PerlinNoise(Time.time * .6f, 3.1f);
            pool.localScale = new Vector3(poolScale.x * b, poolScale.y * b, poolScale.z);
        }
    }
}
