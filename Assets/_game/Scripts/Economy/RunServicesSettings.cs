using UnityEngine;

namespace GameEconomy
{
    [CreateAssetMenu(menuName = "Prototype/Run services")]
    public sealed class RunServicesSettings : ScriptableObject
    {
        public const string ResourcePath = "Economy/RunServices";
        public GameObject ShardServicePrefab;
        public CoinDropSettings CoinDrops;
        public AmmoDropTable AmmoDrops;
        public ShopSettings Shop;
        [Min(0)] public float PostCombatDelay = 0.6f;
    }
}
