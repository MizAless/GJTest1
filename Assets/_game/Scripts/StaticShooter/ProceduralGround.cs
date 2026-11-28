using UnityEngine;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider))]
public sealed class ProceduralGround : MonoBehaviour
{
    [SerializeField] private Vector2 _terrainSize = new Vector2(120f, 120f);
    [SerializeField] private Vector2Int _resolution = new Vector2Int(48, 48);
    [SerializeField, Range(0f, 0.2f)] private float _heightAmplitude = 0.035f;
    [SerializeField, Min(1f)] private float _noiseScale = 18f;
    [SerializeField] private int _seed = 42;
    [SerializeField] private bool _generateNoise = true;

    private Mesh _mesh;
    private bool _needsGeneration;

    private void OnEnable()
    {
        Generate();
    }

    private void OnValidate()
    {
        // Unity may validate off the main thread. Mesh and collider updates are deferred.
        _needsGeneration = true;
    }

    private void Update()
    {
        if (_needsGeneration)
        {
            Generate();
        }
    }

    [ContextMenu("Generate Mesh")]
    public void Generate()
    {
        _needsGeneration = false;
        int columns = Mathf.Clamp(_resolution.x, 1, 128);
        int rows = Mathf.Clamp(_resolution.y, 1, 128);
        int stride = columns + 1;
        float width = Mathf.Max(0.01f, _terrainSize.x);
        float depth = Mathf.Max(0.01f, _terrainSize.y);
        float noiseScale = Mathf.Max(1f, _noiseScale);
        float amplitude = Mathf.Clamp(_heightAmplitude, 0f, 0.2f);
        var random = new System.Random(_seed);
        float offsetX = 32f + (float)random.NextDouble() * 256f;
        float offsetZ = 32f + (float)random.NextDouble() * 256f;

        var vertices = new Vector3[stride * (rows + 1)];
        var uv = new Vector2[vertices.Length];
        var triangles = new int[columns * rows * 6];
        int triangleIndex = 0;
        for (int row = 0; row <= rows; row++)
        {
            float v = (float)row / rows;
            float z = (v - 0.5f) * depth;
            for (int column = 0; column <= columns; column++)
            {
                float u = (float)column / columns;
                float x = (u - 0.5f) * width;
                float height = 0f;
                if (_generateNoise && amplitude > 0f)
                {
                    float noiseX = offsetX + x / noiseScale;
                    float noiseZ = offsetZ + z / noiseScale;
                    float broad = Mathf.PerlinNoise(noiseX, noiseZ);
                    float detail = Mathf.PerlinNoise(noiseX * 2f, noiseZ * 2f);
                    float noise = Mathf.Clamp01(broad * 0.85f + detail * 0.15f);
                    height = (noise * 2f - 1f) * amplitude;
                }

                int vertex = row * stride + column;
                vertices[vertex] = new Vector3(x, height, z);
                uv[vertex] = new Vector2(1f - u, 1f - v);
                if (column < columns && row < rows)
                {
                    triangles[triangleIndex++] = vertex;
                    triangles[triangleIndex++] = vertex + stride;
                    triangles[triangleIndex++] = vertex + 1;
                    triangles[triangleIndex++] = vertex + 1;
                    triangles[triangleIndex++] = vertex + stride;
                    triangles[triangleIndex++] = vertex + stride + 1;
                }
            }
        }

        MeshCollider groundCollider = GetComponent<MeshCollider>();
        groundCollider.sharedMesh = null;
        if (_mesh == null)
        {
            _mesh = new Mesh
            {
                name = "Procedural courtyard ground",
                hideFlags = HideFlags.DontSave
            };
        }

        _mesh.Clear();
        _mesh.vertices = vertices;
        _mesh.uv = uv;
        _mesh.triangles = triangles;
        _mesh.RecalculateNormals();
        _mesh.RecalculateTangents();
        _mesh.RecalculateBounds();
        GetComponent<MeshFilter>().sharedMesh = _mesh;
        groundCollider.sharedMesh = _mesh;
    }

    private void OnDisable()
    {
        if (_mesh == null)
        {
            return;
        }

        GetComponent<MeshCollider>().sharedMesh = null;
        GetComponent<MeshFilter>().sharedMesh = null;
        if (Application.IsPlaying(gameObject))
        {
            Destroy(_mesh);
        }
        else
        {
            DestroyImmediate(_mesh);
        }

        _mesh = null;
    }
}
