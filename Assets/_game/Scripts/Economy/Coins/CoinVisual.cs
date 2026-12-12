using System.Collections.Generic;
using UnityEngine;

namespace GameEconomy
{
    // Native geometry: an edged gold disc, not a physics object or combat target.
    public sealed class CoinVisual : MonoBehaviour
    {
        private const int CoinSortingOrigin = 79;
        private const float SizeGrowthPerValueDoubling = 0.15f;
        private const float MaximumSizeGrowth = 0.85f;
        private static Mesh _mesh;
        private static Material _material;
        private Transform _disc;
        private MeshRenderer _renderer;
        private SpriteRenderer _shadow;
        private Vector3 _ground;
        private float _phase;
        private float _height;
        private float _angle;
        private float _presentationScale = 1;
        private Vector3 _baseDiscScale;
        private Vector3 _baseShadowScale;
        public float SpinMultiplier { get; set; } = 1;
        public Vector3 GroundPosition => _ground;
        public int Value { get; private set; }
        public bool InFlight { get; set; }

        internal static CoinVisual Create(Transform storage)
        {
            var root = new GameObject("Coin", typeof(CoinVisual));
            root.transform.SetParent(storage, false);
            var coin = root.GetComponent<CoinVisual>();
            return coin;
        }

        private void EnsureVisual()
        {
            if (_disc != null)
            {
                return;
            }
            EnsureGeometry();
            var disc = new GameObject("Gold coin", typeof(MeshFilter), typeof(MeshRenderer));
            _disc = disc.transform;
            _disc.SetParent(transform, false);
            disc.GetComponent<MeshFilter>().sharedMesh = _mesh;
            _renderer = disc.GetComponent<MeshRenderer>();
            _renderer.sharedMaterial = _material;
            _shadow = SoftGroundShadow.Create(transform, Vector3.zero, new Vector2(0.65f, 0.45f), 5);
            _shadow.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }

        public void Initialize(int value, Vector3 ground, CoinDropSettings settings, float phase)
        {
            EnsureVisual();
            Value = value;
            _ground = ground;
            _height = settings.HoverHeight;
            _phase = phase;
            _angle = phase * Mathf.Rad2Deg;
            SpinMultiplier = 1f;
            InFlight = false;
            _presentationScale = 1f;
            // Logarithmic growth keeps high denominations readable without giant coins.
            float valueDoublings = Mathf.Log(Mathf.Max(1, value), 2);
            float sizeGrowth = Mathf.Min(valueDoublings * SizeGrowthPerValueDoubling, MaximumSizeGrowth);
            float sizeMultiplier = 1 + sizeGrowth;
            _disc.localScale = Vector3.one * settings.CoinDiameter * sizeMultiplier;
            _shadow.transform.localScale = new Vector3(0.65f * sizeMultiplier, 0.45f * sizeMultiplier, 1f);
            _baseDiscScale = _disc.localScale;
            _baseShadowScale = _shadow.transform.localScale;
            UpdatePose();
        }

        private void LateUpdate()
        {
            _angle += 145 * SpinMultiplier * Time.deltaTime;
            UpdatePose();
        }

        public void SetPresentationScale(float scale)
        {
            _presentationScale = Mathf.Max(0, scale);
            _disc.localScale = _baseDiscScale * _presentationScale;
            _shadow.transform.localScale = _baseShadowScale * _presentationScale;
            UpdatePose();
        }

        public void RefreshPose()
        {
            UpdatePose();
        }

        private void UpdatePose()
        {
            if (_disc == null)
            {
                return;
            }
            if (!InFlight)
            {
                transform.position = _ground + Vector3.up * (_height + Mathf.Sin(Time.time * 3 + _phase) * 0.07f);
            }
            // Props and enemies use 80 minus rounded Z. Give their silhouettes priority at the same depth.
            // Use the current position so the coin also sorts correctly while flying home.
            _renderer.sortingOrder = CoinSortingOrigin - Mathf.RoundToInt(transform.position.z);
            _disc.rotation = Quaternion.Euler(0, _angle, 0);
            _shadow.transform.position = new Vector3(transform.position.x, _ground.y + 0.015f, transform.position.z);
            float altitude = transform.position.y - _ground.y;
            Color color = Color.white;
            color.a = Mathf.Clamp01(1 - altitude / 4) * Mathf.Clamp01(_presentationScale);
            _shadow.color = color;
        }

        private static void EnsureGeometry()
        {
            if (_mesh != null)
            {
                return;
            }
            var vertices = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            const int segments = 16;
            Vector3 depth = Vector3.forward * 0.055f;
            for (int index = 0; index < segments; index++)
            {
                float angle = index * Mathf.PI * 2 / segments;
                float nextAngle = (index + 1) * Mathf.PI * 2 / segments;
                Vector3 edge = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * 0.5f;
                Vector3 next = new Vector3(Mathf.Cos(nextAngle), Mathf.Sin(nextAngle), 0) * 0.5f;

                // Red vertex channel distinguishes the rim from the two faces.
                AddTriangle(vertices, colors, triangles, depth, edge + depth, next + depth, Color.black);
                AddTriangle(vertices, colors, triangles, -depth, next - depth, edge - depth, Color.black);
                AddTriangle(vertices, colors, triangles, edge + depth, edge - depth, next + depth, Color.white);
                AddTriangle(vertices, colors, triangles, edge - depth, next - depth, next + depth, Color.white);
            }
            _mesh = new Mesh { name = "Faceted gold coin" };
            _mesh.SetVertices(vertices);
            var faceCoordinates = new List<Vector2>(vertices.Count);
            foreach (Vector3 vertex in vertices)
            {
                faceCoordinates.Add(new Vector2(vertex.x, vertex.y));
            }
            _mesh.SetUVs(0, faceCoordinates);
            _mesh.SetColors(colors);
            _mesh.SetTriangles(triangles, 0);
            _mesh.RecalculateBounds();
            _material = Resources.Load<Material>("Economy/PixelCoin");
        }

        private static void AddTriangle(List<Vector3> vertices, List<Color> colors, List<int> triangles,
            Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            int start = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            for (int index = 0; index < 3; index++)
            {
                colors.Add(color);
                triangles.Add(start + index);
            }
        }
    }
}
