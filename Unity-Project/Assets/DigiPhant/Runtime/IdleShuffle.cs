using System;

namespace DigiPhant
{
    // A bag is exhausted before it is shuffled again, including when its seed is edited.
    internal sealed class IdleShuffle
    {
        readonly int[] order;
        System.Random random;
        int activeSeed, next, previous = -1;

        public IdleShuffle(int count)
        {
            if (count < 2) throw new ArgumentOutOfRangeException(nameof(count));
            order = new int[count];
            next = count;
        }

        public int Next(int seed)
        {
            if (next == order.Length)
            {
                if (random == null || seed != activeSeed)
                {
                    activeSeed = seed;
                    random = new System.Random(seed == 0 ? Guid.NewGuid().GetHashCode() : seed);
                }
                for (int i = 0; i < order.Length; i++) order[i] = i;
                for (int i = order.Length - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    (order[i], order[j]) = (order[j], order[i]);
                }
                if (order[0] == previous)
                {
                    int j = random.Next(1, order.Length);
                    (order[0], order[j]) = (order[j], order[0]);
                }
                next = 0;
            }
            previous = order[next++];
            return previous;
        }
    }
}
