using System;
using System.Collections.Generic;

namespace GameEconomy
{
    public static class CoinDenominations
    {
        public const int Maximum = 50;
        private static readonly int[] Values = { 50, 20, 10, 5, 2, 1 };
        public static IReadOnlyList<int> Descending { get; } = Array.AsReadOnly(Values);

        public static IEnumerable<int> Split(int value)
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }
            foreach (int denomination in Values)
            {
                while (value >= denomination)
                {
                    yield return denomination;
                    value -= denomination;
                }
            }
        }
    }
}
