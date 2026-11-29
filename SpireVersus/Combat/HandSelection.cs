using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace SpireVersus.Combat
{
    public static class HandSelection
    {
        public const int Finish = 5;
        public const int FinishBit = 1 << Finish;

        public static async Task<int[]> Select(int mask, int minimum, int maximum, bool cancelable,
            Func<int,Task<int>> request)
        {
            if ((mask & ~31) != 0 || minimum < 0 || maximum < minimum)
                throw new ArgumentOutOfRangeException();
            var picked = new List<int>();
            while (mask != 0 && picked.Count < maximum)
            {
                bool canFinish = picked.Count >= minimum || (cancelable && picked.Count == 0);
                int allowed = mask | (canFinish ? FinishBit : 0);
                int slot = await request(allowed);
                if ((uint)slot > Finish || (allowed & (1 << slot)) == 0)
                    throw new InvalidOperationException("Invalid hand choice.");
                if (slot == Finish) break;
                picked.Add(slot);
                mask &= ~(1 << slot);
            }
            return picked.ToArray();
        }
    }
}
