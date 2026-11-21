using System.Collections.Generic;
using UnityEngine;

namespace GameEconomy
{
    public static class CoinMergePlanner
    {
        // Bounded subset sum, at most 50 columns. Each input may be used once.
        // A descending update prevents a coin from appearing twice in one path.
        public static bool TrySelect(IReadOnlyList<CoinVisual> coins, out List<CoinVisual> selected, out int value)
        {
            var eligible = new List<CoinVisual>();
            foreach (CoinVisual coin in coins)
            {
                if (coin != null && coin.Value > 0 && coin.Value < CoinDenominations.Maximum)
                {
                    eligible.Add(coin);
                }
            }
            selected = null;
            value = 0;
            if (eligible.Count < 2)
            {
                return false;
            }
            Vector3 origin = eligible[0].transform.position;
            eligible.Sort((first, second) =>
            {
                float firstDistance = (first.transform.position - origin).sqrMagnitude;
                float secondDistance = (second.transform.position - origin).sqrMagnitude;
                int comparison = firstDistance.CompareTo(secondDistance);
                return comparison != 0 ? comparison : first.GetInstanceID().CompareTo(second.GetInstanceID());
            });
            var paths = new List<CoinVisual>[CoinDenominations.Maximum + 1];
            paths[0] = new List<CoinVisual>();
            foreach (CoinVisual coin in eligible)
            {
                for (int sum = CoinDenominations.Maximum; sum >= coin.Value; sum--)
                {
                    List<CoinVisual> previous = paths[sum - coin.Value];
                    if (previous == null)
                    {
                        continue;
                    }
                    // Prefer more source coins over a single existing denomination,
                    // otherwise an existing 20 could hide the valid 10+10 recipe.
                    int count = previous.Count + 1;
                    if (paths[sum] == null || paths[sum].Count < count)
                    {
                        paths[sum] = new List<CoinVisual>(previous) { coin };
                    }
                }
                if (paths[CoinDenominations.Maximum] != null && paths[CoinDenominations.Maximum].Count >= 2)
                {
                    break;
                }
            }
            foreach (int denomination in CoinDenominations.Descending)
            {
                if (paths[denomination] != null && paths[denomination].Count >= 2)
                {
                    selected = paths[denomination];
                    value = denomination;
                    return true;
                }
            }
            return false;
        }
    }
}
