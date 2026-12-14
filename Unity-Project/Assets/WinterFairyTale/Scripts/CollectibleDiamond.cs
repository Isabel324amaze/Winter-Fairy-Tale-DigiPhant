// Winter Fairy Tale - collectible diamonds beside the roller coaster (reward items).
// Placed by the editor generator (WFT_Builder_Coaster › BuildCoasterDiamonds). In play mode every diamond
// spins (around its own axis, crown kept toward the riders) and bobs; only the "Gem" child moves, the root keeps
// the static trigger. A diamond is collected either
//   - by track position (recommended, no physics): the train controller calls
//     DiamondCollection.CollectAlongTrack(sFrom, sTo) every frame with the arc length it moved along CoasterTrack
//     (each diamond knows its trackS), or
//   - by trigger: put a DiamondCollector + a car-sized collider + a kinematic Rigidbody on the train; the gem's
//     trigger sphere is sized by the generator to reach a 1.5 m wide car body.
// DiamondCollection keeps the count / score and raises OnCollected for the UI.
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WinterFairyTale
{
    public class CollectibleDiamond : MonoBehaviour
    {
        [Tooltip("Score for this diamond (small = 1, big reward diamond = 10)")] public int value = 1;
        [Tooltip("Arc length along CoasterTrack (m) where the train passes this diamond")] public float trackS;
        [Tooltip("The animated gem mesh (child); the root holds the trigger collider")] public Transform visual;
        [Tooltip("Where its star flares / glow sit, relative to the gem (toward the riders)")] public Vector3 fxOffset;
        public float spinSpeed = 70f;
        public float bobHeight = 0.12f;
        public float bobSpeed = 1.6f;
        [NonSerialized] public bool collected;
        [NonSerialized] public bool mouthPickupOnly;

        Vector3 basePos, baseScale;
        Quaternion baseRot;
        float phase;
        internal float DisplayScale { get; private set; } = 1f;

        /// <summary>World position for this gem's sparkle and glow (follows the bobbing gem).</summary>
        public Vector3 FxPosition { get { return (visual != null ? visual.position : transform.position) + fxOffset; } }

        Transform V { get { return visual != null ? visual : transform; } }

        bool cached;

        void Awake() { Cache(); DiamondCollection.Register(this); }

        void Cache()
        {
            if (cached) return;
            cached = true;
            basePos = V.localPosition;
            baseRot = V.localRotation;
            baseScale = V.localScale;
            phase = Mathf.Repeat(trackS * 0.37f, Mathf.PI * 2f);
        }

        void OnDestroy() { DiamondCollection.Unregister(this); }

        void Update()
        {
            if (collected) return;
            float t = Time.time;
            V.localRotation = baseRot * Quaternion.AngleAxis(t * spinSpeed + phase * Mathf.Rad2Deg, Vector3.up); // own axis
            V.localPosition = basePos + Vector3.up * (Mathf.Sin(t * bobSpeed + phase) * bobHeight);
        }

        internal void SetDisplayScale(float multiplier)
        {
            Cache();
            DisplayScale = multiplier;
            if (!collected) V.localScale = baseScale * multiplier;
        }

        void OnTriggerEnter(Collider other)
        {
            if (!mouthPickupOnly && other.GetComponentInParent<DiamondCollector>() != null) Collect();
        }

        /// <summary>Collect this diamond: counts it, plays a quick pop (grow, spin, rise, vanish) and hides it.</summary>
        public void Collect()
        {
            if (collected) return;
            collected = true;
            DiamondCollection.NotifyCollected(this);
            if (Application.isPlaying && isActiveAndEnabled) StartCoroutine(Pop());
            else gameObject.SetActive(false);
        }

        IEnumerator Pop()
        {
            const float dur = 0.35f;
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                float k = t / dur;
                V.localScale = baseScale * DisplayScale * (1f + 0.8f * k) * (1f - k * k);
                V.localRotation = V.localRotation * Quaternion.AngleAxis(900f * Time.deltaTime, Vector3.up);
                V.localPosition += Vector3.up * (2.5f * Time.deltaTime);
                yield return null;
            }
            gameObject.SetActive(false);
        }

        /// <summary>Bring the diamond back (new ride).</summary>
        public void ResetDiamond()
        {
            Cache();
            gameObject.SetActive(true);
            StopAllCoroutines();
            collected = false;
            V.localPosition = basePos;
            V.localRotation = baseRot;
            DisplayScale = 1f;
            V.localScale = baseScale;
        }
    }

    /// <summary>Global diamond count / score for the current ride.</summary>
    public static class DiamondCollection
    {
        static readonly List<CollectibleDiamond> all = new List<CollectibleDiamond>();
        public static int Collected { get; private set; }
        public static int Score { get; private set; }
        static readonly int[] waterBuckets = new int[4];
        static readonly List<(int litres, int capacity)> remainingBuckets = new();
        internal static IReadOnlyList<(int litres, int capacity)> RemainingBuckets => remainingBuckets;
        enum WalletPhase { Collecting, Shopping, Closed }
        static WalletPhase walletPhase;
        static int priceBasis;
        internal static bool CanContinueShopping => walletPhase == WalletPhase.Shopping;
        public static int StoredLitres { get; private set; }
        internal static int ShelfPrice(int shelf)
        {
            // Integer tiers stay distinct even when only the basic bucket is affordable.
            if (priceBasis < 4) return (priceBasis == 0 ? 0 : 1) + shelf;
            return 1 + shelf + (priceBasis - 4) * (6 + shelf * 2) / 12;
        }
        internal static int BucketLitres(int shelf) => 50 + shelf * 10;
        internal static bool UseWater(int litres)
        {
            if (litres < 0 || StoredLitres < litres) return false;
            StoredLitres -= litres;
            for(int i=0;litres>0 && i<remainingBuckets.Count;i++){
                var bucket = remainingBuckets[i];
                int take = Mathf.Min(litres,bucket.litres);
                remainingBuckets[i] = (bucket.litres-take,bucket.capacity);
                litres-=take;
            }
            remainingBuckets.RemoveAll(bucket=>bucket.litres==0);
            return true;
        }
        public static int Available { get; private set; }

        internal static bool TrySpendGiftDiamonds(int price)
        {
            if (price <= 0 || Available < price) return false;
            Available -= price;
            return true;
        }
        public static int BucketsOf(int colour) => waterBuckets[colour];
        public static int WaterBuckets => waterBuckets[0] + waterBuckets[1] + waterBuckets[2] + waterBuckets[3];

#if UNITY_EDITOR
        internal static void FundShopPractice()
        {
            BeginCollectionLeg();
            Available = 60;
        }
#endif
        internal static void OpenStation(int stationBudget)
        {
            if (walletPhase != WalletPhase.Collecting) return;
            // Prices stay fixed across purchases on this visit.
            priceBasis = Mathf.Min(Available, Mathf.Max(4, stationBudget));
            walletPhase = WalletPhase.Shopping;
        }

        internal static bool TryBuyWater(int colour)
        {
            if (!CanContinueShopping || (uint)colour >= waterBuckets.Length) return false;
            int price = ShelfPrice(colour);
            if (Available < price) return false;
            Available -= price;
            StoredLitres += BucketLitres(colour);
            remainingBuckets.Add((BucketLitres(colour),BucketLitres(colour)));
            waterBuckets[colour]++;
            if (Available == 0 || Available < ShelfPrice(0)) CloseStation();
            return true;
        }

        internal static void CloseStation()
        {
            if (!CanContinueShopping) return;
            if(remainingBuckets.Count>0){
                int last = remainingBuckets.Count-1;
                var bucket = remainingBuckets[last];
                remainingBuckets[last] = (bucket.litres + Available/5,bucket.capacity + Available/5);
                StoredLitres += Available/5;
            }
            Available = 0;
            walletPhase = WalletPhase.Closed;
        }

        internal static void BeginCollectionLeg()
        {
            walletPhase = WalletPhase.Collecting;
            priceBasis = 0;
        }

        static void ClearWallet()
        {
            BeginCollectionLeg();
            countIndividualPickups = false;
            Available = 0;
            StoredLitres = 0;
            remainingBuckets.Clear();
            Array.Clear(waterBuckets, 0, waterBuckets.Length);
        }
        public static int Total { get { return all.Count; } }
        // Keep the route denominator even when earlier ride sections are removed before the finale.
        public static int RouteTotal { get; private set; }
        static bool countIndividualPickups;
        internal static void SetPlayableRouteTotal(int count)
        {
            RouteTotal = count;
            countIndividualPickups = true;
        }
        /// <summary>Every diamond in the scene (collected ones included; check .collected).</summary>
        public static IReadOnlyList<CollectibleDiamond> All { get { return all; } }
        public static int MaxScore { get { int s = 0; foreach (var d in all) s += d.value; return s; } }
        public static event Action<CollectibleDiamond> OnCollected;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ClearStatics() { all.Clear(); ClearWallet(); Collected = 0; Score = 0; RouteTotal = 0; OnCollected = null; }

        /// <summary>Forget the list and register every diamond in the open scenes again (editor tools; play mode
        /// registers the diamonds by itself).</summary>
        public static void Rescan()
        {
            all.Clear(); ClearWallet(); Collected = 0; Score = 0;
            foreach (var d in UnityEngine.Object.FindObjectsByType<CollectibleDiamond>()) { d.collected = false; all.Add(d); }
            RouteTotal = all.Count;
        }

        internal static void Register(CollectibleDiamond d)
        {
            if (all.Contains(d)) return;
            all.Add(d);
            RouteTotal = Mathf.Max(RouteTotal, all.Count);
        }
        internal static void Unregister(CollectibleDiamond d) { all.Remove(d); }

        internal static void NotifyCollected(CollectibleDiamond d)
        {
            Collected++;
            Score += d.value;
            if (walletPhase == WalletPhase.Collecting) Available += countIndividualPickups ? 1 : d.value;
            if (OnCollected != null) OnCollected(d);
        }

        /// <summary>Collect every diamond whose trackS lies between the two arc lengths (call once per frame from
        /// the train controller with the previous and current arc length).</summary>
        public static void CollectAlongTrack(float sFrom, float sTo)
        {
            float a = Mathf.Min(sFrom, sTo), b = Mathf.Max(sFrom, sTo);
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var d = all[i];
                if (d != null && !d.mouthPickupOnly && !d.collected && d.trackS >= a && d.trackS <= b) d.Collect();
            }
        }

        /// <summary>Show all diamonds again and zero the counters (start of a new ride).</summary>
        public static void ResetAll()
        {
            foreach (var d in all) if (d != null) d.ResetDiamond();
            RouteTotal = all.Count;
            ClearWallet();
            Collected = 0;
            Score = 0;
        }
    }
}
