using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameEconomy
{
    // Presentation-only ownership of reserved inputs. No wallet operations happen here.
    internal sealed class CoinMergeSystem
    {
        private sealed class Merge
        {
            public List<CoinVisual> Inputs;
            public Vector3[] Origins;
            public Vector3 Center;
            public Vector3 Ground;
            public int Value;
            public float Age;
            public CoinVisual Result;
        }

        private readonly List<CoinVisual> _floor;
        private readonly CoinDropSettings _settings;
        private readonly Func<int, Vector3, CoinVisual> _create;
        private readonly List<Merge> _active = new List<Merge>();
        public bool IsMerging => _active.Count > 0;
        public int PendingCount
        {
            get
            {
                int count = 0;
                foreach (Merge merge in _active)
                {
                    count += merge.Result != null ? 1 : merge.Inputs.Count;
                }
                return count;
            }
        }
        public long PendingValue
        {
            get
            {
                long value = 0;
                foreach (Merge merge in _active)
                {
                    value += merge.Value;
                }
                return value;
            }
        }

        public CoinMergeSystem(List<CoinVisual> floor, CoinDropSettings settings, Func<int, Vector3, CoinVisual> create)
        {
            _floor = floor;
            _settings = settings;
            _create = create;
        }

        public void Advance(float deltaTime)
        {
            if (deltaTime <= 0)
            {
                return;
            }
            for (int index = _active.Count - 1; index >= 0; index--)
            {
                if (AdvanceMerge(_active[index], deltaTime))
                {
                    _active.RemoveAt(index);
                }
            }
            // Reserve disjoint groups in the same frame. Large piles merge in parallel,
            // rather than delaying the end-of-wave collection once for every group.
            while (_settings.EnableMerging && _floor.Count > _settings.MergeThreshold
                && CoinMergePlanner.TrySelect(_floor, out List<CoinVisual> inputs, out int value))
            {
                Begin(inputs, value);
            }
        }

        private void Begin(List<CoinVisual> inputs, int value)
        {
            var merge = new Merge { Inputs = inputs, Origins = new Vector3[inputs.Count], Value = value };
            for (int index = 0; index < inputs.Count; index++)
            {
                CoinVisual coin = inputs[index];
                _floor.Remove(coin);
                coin.InFlight = true;
                coin.SpinMultiplier = 2;
                merge.Origins[index] = coin.transform.position;
                float weight = coin.Value / (float)value;
                merge.Center += coin.transform.position * weight;
                merge.Ground += coin.GroundPosition * weight;
            }
            _active.Add(merge);
        }

        private bool AdvanceMerge(Merge merge, float deltaTime)
        {
            merge.Age += deltaTime;
            float moveTime = Mathf.Max(0.01f, _settings.MergeMoveTime);
            float absorbTime = Mathf.Max(0.01f, _settings.MergeAbsorbTime);
            float growTime = Mathf.Max(0.01f, _settings.MergeGrowTime);
            float combineTime = moveTime + absorbTime;
            if (merge.Age < combineTime)
            {
                float progress;
                float scale;
                if (merge.Age < moveTime)
                {
                    float move = Mathf.SmoothStep(0, 1, merge.Age / moveTime);
                    progress = move * 0.85f;
                    scale = Mathf.Lerp(1, 1.12f, move);
                }
                else
                {
                    float absorb = (merge.Age - moveTime) / absorbTime;
                    progress = Mathf.Lerp(0.85f, 1, absorb * absorb);
                    scale = Mathf.Lerp(1.12f, 0, absorb * absorb);
                }
                for (int index = 0; index < merge.Inputs.Count; index++)
                {
                    CoinVisual coin = merge.Inputs[index];
                    if (coin != null)
                    {
                        coin.transform.position = Vector3.Lerp(merge.Origins[index], merge.Center, progress);
                        coin.SetPresentationScale(scale);
                    }
                }
                return false;
            }
            if (merge.Result == null)
            {
                foreach (CoinVisual coin in merge.Inputs)
                {
                    if (coin != null)
                    {
                        GameplayPool.Release(coin.gameObject);
                    }
                }
                // The inputs can be rented by another merge while this result is still growing.
                merge.Inputs.Clear();
                merge.Result = _create(merge.Value, merge.Ground);
                merge.Result.InFlight = true;
                merge.Result.transform.position = merge.Center;
                merge.Result.SetPresentationScale(0);
            }
            float growth = Mathf.Clamp01((merge.Age - combineTime) / growTime);
            // EaseOutBack: a small overshoot makes the replacement feel like one solid coin.
            float shifted = growth - 1;
            float pop = 1 + 2.70158f * shifted * shifted * shifted + 1.70158f * shifted * shifted;
            merge.Result.SetPresentationScale(Mathf.Max(0, pop));
            if (growth < 1)
            {
                return false;
            }
            merge.Result.InFlight = false;
            merge.Result.SpinMultiplier = 1;
            merge.Result.SetPresentationScale(1);
            _floor.Add(merge.Result);
            return true;
        }

        public void Cancel()
        {
            foreach (Merge merge in _active)
            {
                foreach (CoinVisual coin in merge.Inputs)
                {
                    if (coin != null)
                    {
                        GameplayPool.Release(coin.gameObject);
                    }
                }
                if (merge.Result != null)
                {
                    GameplayPool.Release(merge.Result.gameObject);
                }
            }
            _active.Clear();
        }
    }
}
