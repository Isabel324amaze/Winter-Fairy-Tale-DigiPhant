using System;
using System.Collections.Generic;
using System.Reflection;
using DigiPhant;
using UnityEngine;
using WinterFairyTale;

namespace RoyalRiderModeling
{
    [DisallowMultipleComponent]
    public sealed class CastleGiftShop : MonoBehaviour
    {
        const int ShelfCount = 6;
        public bool VisitFinished => visited && !IsOpen && !IsPresenting;
        const float InputGrace = .30f, HoldSeconds = 1f, DispenseSeconds = 1.55f;
        const float ArmUp = .27f, ArmsDown = .10f, Lean = .18f;
        static readonly FieldInfo BodyChannels = typeof(DigiPhantController)
            .GetField("values", BindingFlags.Instance | BindingFlags.NonPublic);

        [Serializable]
        public sealed class Gift
        {
            public string id;
            [Min(1)] public int price;
            public Gift(string id, int price) { this.id = id; this.price = price; }
        }

        public readonly struct Purchase
        {
            public readonly int Shelf, Player, Price;
            public readonly string GiftId;
            internal Purchase(int shelf, int player, Gift gift)
            {
                Shelf = shelf;
                Player = player;
                Price = gift.price;
                GiftId = gift.id;
            }
        }

        [SerializeField] Transform pickupPoint;
        [SerializeField, Min(.1f)] float approachRadius = 2.1f;
        [SerializeField, Min(5f)] float idleTimeout = 35f;
        [SerializeField, Min(1f)] float presentationTimeout = 30f;
        [SerializeField] Gift[] shelves =
        {
            new Gift("gift-1", 30), new Gift("gift-2", 70), new Gift("gift-3", 110),
            new Gift("gift-4", 150), new Gift("gift-5", 190), new Gift("gift-6", 230)
        };

        public event Action Opened;
        public event Action<Purchase> Dispensed;
        public event Action Closed;
        public event Action<IReadOnlyList<Purchase>, Action> PresentationRequested;

        public bool IsOpen { get; private set; }
        public bool IsPresenting { get; private set; }
        public int Balance => DiamondCollection.Available;
        public bool ReadyToLeave => purchases.Count > 0 || !Array.Exists(shelves, gift => gift.price <= Balance);
        public int CandidateShelf => IsOpen && Time.realtimeSinceStartup - lastSample <= InputGrace ? candidate : 0;
        public float HoldProgress => CandidateShelf != 0 ? holdProgress : 0f;
        public float DispenseProgress => dispensingUntil > 0
            ? Mathf.Clamp01(1f - (dispensingUntil - Time.realtimeSinceStartup) / DispenseSeconds) : 0f;
        public IReadOnlyList<Gift> Shelves => shelves;
        public IReadOnlyList<Purchase> Purchases => purchases.AsReadOnly();
        public Transform Recipient { get; private set; }
        public Transform Giver(int player) => player == 2 ? rightGiraffe : player == 3 ? leftGiraffe : null;

        readonly List<Purchase> purchases = new();
        readonly PlayerGestureConfirmation[] confirmations = new PlayerGestureConfirmation[3];
        readonly bool[] armed = new bool[3];
        Transform rightGiraffe, leftGiraffe;
        DigiPhantController controls;
        float[,] body;
        bool visited, presented;
        float lastSample = float.NegativeInfinity, idleUntil, dispensingUntil, presentUntil;
        float holdProgress;
        int lastFrame = -1, candidate, presentationTicket;

        internal void WatchApproach(Transform right, Transform left, Transform elephant)
        {
            if (!isActiveAndEnabled || visited || Opened == null) return;
            if (!pickupPoint) pickupPoint = GameObject.Find("L5_Mark_PickupGift")?.transform;
            if (!pickupPoint || (!Near(right) || !Near(left) || !Near(elephant))) return;
            if (!CatalogValid())
            {
                visited = true;
                Debug.LogWarning("Castle gift shop needs six unique gift IDs and six different positive prices.", this);
                return;
            }
            rightGiraffe = right;
            leftGiraffe = left;
            Recipient = elephant;
            controls = FindAnyObjectByType<DigiPhantController>();
            body = controls ? BodyChannels?.GetValue(controls) as float[,] : null;
            visited = IsOpen = true;
            idleUntil = Time.realtimeSinceStartup + idleTimeout;
            Opened.Invoke();
        }

        bool Near(Transform actor)
        {
            if (!actor || !actor.gameObject.activeInHierarchy) return false;
            Vector3 offset = actor.position - pickupPoint.position;
            return Mathf.Abs(offset.y) <= 1.2f &&
                new Vector2(offset.x, offset.z).sqrMagnitude <= approachRadius * approachRadius;
        }

        bool CatalogValid()
        {
            if (shelves?.Length != ShelfCount) return false;
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var prices = new HashSet<int>();
            foreach (var gift in shelves)
                if (gift == null || string.IsNullOrWhiteSpace(gift.id) || gift.price <= 0 ||
                    !ids.Add(gift.id) || !prices.Add(gift.price)) return false;
            return true;
        }

        public bool CanAfford(int shelf) => shelf >= 1 && shelf <= ShelfCount && Balance >= shelves[shelf - 1].price;

        void LateUpdate()
        {
            float now = Time.realtimeSinceStartup;
            if (IsPresenting && now >= presentUntil) CompletePresentation(presentationTicket);
            if (!IsOpen) return;
            if (now < dispensingUntil) return;
            if (dispensingUntil > 0f)
            {
                dispensingUntil = 0f;
                if (Array.TrueForAll(shelves, gift => gift.price > Balance)) { CloseShop(); return; }
            }
            if (now >= idleUntil && ReadyToLeave) { CloseShop(); return; }
            if (!controls || body == null || controls.ReceivedFrames == lastFrame) return;
            lastFrame = controls.ReceivedFrames;
            int enabledRoles = controls.BoundGiraffes;
            Observe(ReadShelf(2, enabledRoles, now), ReadShelf(3, enabledRoles, now), now);
        }

        // Body features are already normalized to the shoulders by the webcam bridge. The gift
        // decoder lives here because the existing water-shop packet reserves only four shelf values.
        int ReadShelf(int player, int enabledRoles, float now)
        {
            if ((enabledRoles & (1 << (player - 1))) == 0 ||
                !controls.IsMovementVisible(player, Movement.LeftHandHeight, now) ||
                !controls.IsMovementVisible(player, Movement.RightHandHeight, now) ||
                !controls.IsMovementVisible(player, Movement.Lean, now))
                return -1;
            return ShelfFromPose(body[player - 1, (int)Movement.LeftHandHeight],
                body[player - 1, (int)Movement.RightHandHeight], body[player - 1, (int)Movement.Lean]);
        }

        internal static int ShelfFromPose(float left, float right, float lean)
        {
            if (left >= ArmUp && right >= ArmUp) return lean >= Lean ? 5 : lean <= -Lean ? 6 : 3;
            if (left >= ArmUp && right <= ArmsDown) return 1;
            if (right >= ArmUp && left <= ArmsDown) return 2;
            return left <= ArmsDown && right <= ArmsDown && lean <= -Lean ? 4 : 0;
        }

        // An unseen player (-1) can recover their short hold. A purchase needs a matching
        // gesture from the giver in the current sample, even when the other player was lost.
        internal void Observe(int p2, int p3, float now)
        {
            if (!IsOpen || now < dispensingUntil) return;
            ObservePlayer(1, p2, now);
            ObservePlayer(2, p3, now);
            lastSample = now;
            int chosen = GroupChoice.Decide(confirmations, 6, 1, now, InputGrace, out candidate);
            holdProgress = candidate == 0 ? 0 : Mathf.Max(
                Progress(1, now), Progress(2, now));
            if (chosen == 0 || !CanAfford(chosen)) return;

            int giver = p2 == chosen && armed[1] && confirmations[1].Confirmed(now) == chosen ? 2 :
                        p3 == chosen && armed[2] && confirmations[2].Confirmed(now) == chosen ? 3 : 0;
            if (giver == 0) return;
            Buy(chosen, giver, now);
        }

        public bool BuyFromDesktop(int shelf)
        {
            if (!pickupPoint || !rightGiraffe || !leftGiraffe) return false;
            float right = (rightGiraffe.position - pickupPoint.position).sqrMagnitude;
            float left = (leftGiraffe.position - pickupPoint.position).sqrMagnitude;
            return Buy(shelf, right <= left ? 2 : 3, Time.realtimeSinceStartup);
        }

        bool Buy(int chosen, int giver, float now)
        {
            if (!IsOpen || now < dispensingUntil || !CanAfford(chosen)) return false;
            var gift = shelves[chosen - 1];
            if (!DiamondCollection.TrySpendGiftDiamonds(gift.price)) return false;
            var purchase = new Purchase(chosen, giver, gift);
            purchases.Add(purchase);
            Array.Clear(confirmations, 0, confirmations.Length);
            Array.Clear(armed, 0, armed.Length);
            candidate = 0;
            dispensingUntil = now + DispenseSeconds;
            idleUntil = dispensingUntil + 5f;
            Dispensed?.Invoke(purchase);
            return true;
        }

        float Progress(int index, float now) =>
            confirmations[index].Recent(now, InputGrace) == candidate
            ? confirmations[index].Progress(now, HoldSeconds, InputGrace) : 0f;

        void ObservePlayer(int index, int shelf, float now)
        {
            if (shelf == 0)
            {
                armed[index] = true;
                confirmations[index].Lowered(now);
            }
            else if (armed[index] && shelf >= 1 && shelf <= ShelfCount)
                confirmations[index].Observe(shelf, now, HoldSeconds, InputGrace);
        }

        public void CloseShop()
        {
            if (!IsOpen || !ReadyToLeave) return;
            IsOpen = false;
            candidate = 0;
            dispensingUntil = 0;
            Closed?.Invoke();
            if (isActiveAndEnabled) PresentGifts();
        }

        internal void PresentGifts()
        {
            if (!isActiveAndEnabled || presented || purchases.Count == 0 || PresentationRequested == null) return;
            presented = IsPresenting = true;
            int ticket = ++presentationTicket;
            presentUntil = Time.realtimeSinceStartup + presentationTimeout;
            try
            {
                PresentationRequested.Invoke(purchases.ToArray(), () => CompletePresentation(ticket));
            }
            catch (Exception e)
            {
                Debug.LogException(e, this);
                CompletePresentation(ticket);
            }
        }

        void CompletePresentation(int ticket)
        {
            if (ticket == presentationTicket) IsPresenting = false;
        }

        void OnDisable()
        {
            CloseShop();
            IsPresenting = false;
            presentationTicket++;
        }
    }
}
