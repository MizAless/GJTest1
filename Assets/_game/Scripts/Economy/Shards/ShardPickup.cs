using UnityEngine;

namespace GameEconomy.Shards
{
    public sealed class ShardPickup : MonoBehaviour
    {
        [SerializeField] private Transform _body;
        [SerializeField] private Transform _shadow;
        [SerializeField] private GameObject[] _qualityMarks;
        private ShardMotionSettings _motion;
        private Vector3 _ground;
        private float _shadowHeight;
        private Vector3 _shadowScale;
        private Vector3 _flightStart;
        private float _age;
        private float _phase;
        private float _side;
        private static int _nextSpawnId;
        private float _size;
        private Vector3 _bodyScale;
        private Quaternion _bodyRotation;
        private Transform _view;
        private float _swayPhase;

        private void Awake()
        {
            _bodyScale = _body.localScale;
            _shadowScale = _shadow.localScale;
            _bodyRotation = _body.localRotation;
        }
        public int SpawnId { get; private set; }
        public ShardId Shard { get; private set; }
        public bool Arrived { get; private set; }
        public Sprite Icon => _body.GetComponent<SpriteRenderer>().sprite;

        public void Initialize(ShardId shard, Vector3 ground, ShardMotionSettings motion, float shadowFloor)
        {
            SpawnId = ++_nextSpawnId;
            Arrived = false;
            _age = 0f;
            Camera camera = Camera.main;
            _view = camera != null ? camera.transform : null;
            _swayPhase = 0f;
            _body.localRotation = _bodyRotation;
            Shard = shard;
            _motion = motion;
            _ground = ground;
            _shadowHeight = shadowFloor + motion.GroundOffset;
            _phase = Random.value * Mathf.PI * 2;
            _side = Random.value < 0.5f ? -1 : 1;
            _size = 1f + (3 - (int)shard.Grade) * 0.2f;
            _body.localScale = _bodyScale * _size;
            int markCount = 4 - (int)shard.Grade;
            for (int index = 0; index < _qualityMarks.Length; index++)
            {
                _qualityMarks[index].SetActive(index < markCount);
            }
            transform.position = ground;
            _flightStart = ground + Vector3.up * motion.HoverHeight;
            _body.position = _flightStart;
            FaceCamera(0f);
            _shadow.localScale = _shadowScale * _size;
            MoveShadow(ground);
        }

        public void Advance(float delta, Vector3 target)
        {
            if (Arrived || delta <= 0)
            {
                return;
            }
            _age += delta;
            float flightAge = Mathf.Max(0, _age - _motion.HoverSeconds);
            float normalized = Mathf.Clamp01(flightAge / Mathf.Max(0.1f, _motion.FlightSeconds));
            Vector3 position;
            if (_age < _motion.HoverSeconds)
            {
                float bob = Mathf.Sin(_age * _motion.BobFrequency * Mathf.PI * 2 + _phase) * _motion.BobHeight;
                position = _ground + Vector3.up * (_motion.HoverHeight + bob);
                _flightStart = position;
            }
            else
            {
                // The squared clock starts gently and accelerates into the collection target.
                float progress = Mathf.Clamp01(_motion.FlightProgress.Evaluate(normalized * normalized));
                Vector3 offset = target - _flightStart;
                Vector3 side = Vector3.Cross(Vector3.up, offset).normalized * _side;
                Vector3 arc = Vector3.up * _motion.ArcHeight + side * _motion.ArcSide;
                position = Vector3.Lerp(_flightStart, target, progress) + arc * Mathf.Sin(progress * Mathf.PI);
            }
            _body.position = position;
            FaceCamera(delta);
            MoveShadow(position);
            Arrived = normalized >= 1;
        }

        private void MoveShadow(Vector3 position)
        {
            _shadow.position = new Vector3(position.x, _shadowHeight, position.z);
        }

        private void FaceCamera(float delta)
        {
            if (_view == null)
            {
                return;
            }

            // Roll in the image plane so the shard keeps its silhouette throughout flight.
            _swayPhase += _motion.SpinDegrees * Mathf.Deg2Rad * delta;
            float roll = Mathf.Sin(_swayPhase) * 12f;
            _body.rotation = _view.rotation * Quaternion.Euler(0, 0, roll);
        }
    }
}
