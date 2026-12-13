using UnityEngine;

public sealed class GunslingerVisual : MonoBehaviour
{
    private const int Columns = 24;
    private const int Rows = 36;
    private const int TorsoBone = 1;
    private const int HeadBone = 2;
    private const int ArmBone = 3;

    [SerializeField] private Transform _weaponSocket;
    [SerializeField] private SpriteRenderer _body;

    private Transform[] _bones;
    private SkinnedMeshRenderer _skinnedBody;
    private Mesh _rigMesh;
    private Vector3 _socketRestPosition;
    private Vector3 _socketInArmSpace;

    public Transform WeaponSocket => _weaponSocket;

    public void SetShoulderPose(bool active, Vector2 look)
    {
        if (_skinnedBody == null)
        {
            if (!active)
            {
                return;
            }

            BuildAimRig();
        }

        _body.enabled = !active;
        _skinnedBody.enabled = active;
        if (!active)
        {
            _weaponSocket.localPosition = _socketRestPosition;
            return;
        }

        _bones[TorsoBone].localRotation = Quaternion.Euler(look.y * 0.28f, look.x * 0.44f, -look.x * 0.15f);
        _bones[HeadBone].localRotation = Quaternion.Euler(look.y * 0.35f, look.x * 0.32f, 0f);
        _bones[ArmBone].localRotation = Quaternion.Euler(0f, look.x * 0.27f, -look.y * 0.75f);
        _weaponSocket.position = _bones[ArmBone].TransformPoint(_socketInArmSpace);
    }

    private void BuildAimRig()
    {
        if (_body == null)
        {
            _body = GetComponentInChildren<SpriteRenderer>();
        }

        Transform hips = CreateBone("Hips", transform, new Vector2(0.55f, 0.55f));
        Transform torso = CreateBone("Torso", hips, new Vector2(0.57f, 0.59f));
        Transform head = CreateBone("Head", torso, new Vector2(0.55f, 0.82f));
        Transform arm = CreateBone("Aiming arm", torso, new Vector2(0.65f, 0.74f));
        _bones = new[] { hips, torso, head, arm };
        _socketRestPosition = _weaponSocket.localPosition;
        _socketInArmSpace = arm.InverseTransformPoint(_weaponSocket.position);

        _skinnedBody = _body.gameObject.AddComponent<SkinnedMeshRenderer>();
        _skinnedBody.sharedMaterial = _body.sharedMaterial;
        _skinnedBody.sortingLayerID = _body.sortingLayerID;
        _skinnedBody.sortingOrder = _body.sortingOrder;
        _skinnedBody.updateWhenOffscreen = true;
        _skinnedBody.bones = _bones;
        _skinnedBody.rootBone = hips;
        _rigMesh = BuildRigMesh(_body.sprite);
        _skinnedBody.sharedMesh = _rigMesh;
        _skinnedBody.localBounds = _rigMesh.bounds;
        var properties = new MaterialPropertyBlock();
        properties.SetTexture("_MainTex", _body.sprite.texture);
        properties.SetColor("_Color", _body.color);
        _skinnedBody.SetPropertyBlock(properties);
    }

    private Transform CreateBone(string label, Transform parent, Vector2 spritePosition)
    {
        Transform bone = new GameObject(label).transform;
        bone.SetParent(parent, false);
        bone.position = _body.transform.TransformPoint(SpritePosition(_body.sprite, spritePosition));
        return bone;
    }

    private Mesh BuildRigMesh(Sprite sprite)
    {
        int vertexCount = (Columns + 1) * (Rows + 1);
        var vertices = new Vector3[vertexCount];
        var uv = new Vector2[vertexCount];
        var weights = new BoneWeight[vertexCount];
        var colors = new Color32[vertexCount];
        var triangles = new int[Columns * Rows * 6];
        Rect textureRect = sprite.rect;
        Vector2 textureSize = new Vector2(sprite.texture.width, sprite.texture.height);
        for (int row = 0; row <= Rows; row++)
        {
            for (int column = 0; column <= Columns; column++)
            {
                int index = row * (Columns + 1) + column;
                Vector2 point = new Vector2((float)column / Columns, (float)row / Rows);
                vertices[index] = SpritePosition(sprite, point);
                uv[index] = (textureRect.min + Vector2.Scale(point, textureRect.size)) / textureSize;
                weights[index] = GetBoneWeight(point);
                colors[index] = new Color32(255, 255, 255, 255);

                if (column < Columns && row < Rows)
                {
                    int above = index + Columns + 1;
                    int triangle = (row * Columns + column) * 6;
                    triangles[triangle] = index;
                    triangles[triangle + 1] = above;
                    triangles[triangle + 2] = index + 1;
                    triangles[triangle + 3] = index + 1;
                    triangles[triangle + 4] = above;
                    triangles[triangle + 5] = above + 1;
                }
            }
        }

        var bindPoses = new Matrix4x4[_bones.Length];
        for (int i = 0; i < _bones.Length; i++)
        {
            bindPoses[i] = _bones[i].worldToLocalMatrix * _body.transform.localToWorldMatrix;
        }

        var mesh = new Mesh { name = "Gunslinger aim rig" };
        mesh.vertices = vertices;
        mesh.uv = uv;
        mesh.colors32 = colors;
        mesh.triangles = triangles;
        mesh.bindposes = bindPoses;
        mesh.boneWeights = weights;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 SpritePosition(Sprite sprite, Vector2 point)
    {
        return (Vector2.Scale(point, sprite.rect.size) - sprite.pivot) / sprite.pixelsPerUnit;
    }

    private static BoneWeight GetBoneWeight(Vector2 point)
    {
        // Blend across the belt, collar and shoulder to keep the painted silhouette continuous.
        if (point.x > 0.70f && point.y > 0.69f)
        {
            float armWeight = Mathf.InverseLerp(0.70f, 0.81f, point.x);
            armWeight *= Mathf.InverseLerp(0.69f, 0.73f, point.y);
            return BlendBones(TorsoBone, ArmBone, armWeight);
        }

        if (point.y > 0.79f)
        {
            float headWeight = Mathf.InverseLerp(0.79f, 0.85f, point.y);
            headWeight *= 1f - Mathf.InverseLerp(0.65f, 0.70f, point.x);
            return BlendBones(TorsoBone, HeadBone, headWeight);
        }

        return BlendBones(0, TorsoBone, Mathf.InverseLerp(0.51f, 0.61f, point.y));
    }

    private static BoneWeight BlendBones(int first, int second, float blend)
    {
        if (blend > 0.5f)
        {
            return new BoneWeight { boneIndex0 = second, boneIndex1 = first, weight0 = blend, weight1 = 1f - blend };
        }

        return new BoneWeight { boneIndex0 = first, boneIndex1 = second, weight0 = 1f - blend, weight1 = blend };
    }

    private void OnDestroy()
    {
        if (_rigMesh != null)
        {
            Destroy(_rigMesh);
        }
    }
}
