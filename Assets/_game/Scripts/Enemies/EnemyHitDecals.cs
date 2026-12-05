using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

[DisallowMultipleComponent]
[DefaultExecutionOrder(100)]
public sealed class EnemyHitDecals : MonoBehaviour
{
    private sealed class Mark
    {
        public SpriteRenderer Renderer;
        public Vector2 Anchor;
        public Sprite MaskedPose;
    }

    private static readonly int DecalTexture = Shader.PropertyToID("_MainTex");
    private static readonly int BodyTexture = Shader.PropertyToID("_BodyTex");
    private static readonly int BodyRect = Shader.PropertyToID("_BodyRect");
    private static readonly int BodyMapping = Shader.PropertyToID("_BodyMapping");
    private static readonly int UseBoneRegion = Shader.PropertyToID("_UseBoneRegion");
    private static readonly int BoneRegion = Shader.PropertyToID("_BoneRegion");
    private static readonly int BoneDecal = Shader.PropertyToID("_BoneDecal");
    private static Material _decalMaterial;

    private MaterialPropertyBlock _maskProperties;

    [SerializeField] private SpriteRenderer _body;
    [SerializeField] private Sprite _decal;
    [SerializeField] private Sprite _boneRegionPose;
    [SerializeField] private Texture2D _boneRegion;
    [SerializeField] private Sprite _boneDecal;
    [SerializeField, Range(0.05f, 1f)] private float _size = 0.38f;
    private readonly List<Mark> _marks = new List<Mark>();
    private SortingGroup _bodyGroup;

    internal void SetBody(SpriteRenderer body)
    {
        _body = body;
    }

    public void Show(Vector3 point, float delay)
    {
        if (_body == null || _body.sprite == null || _decal == null || !isActiveAndEnabled)
        {
            return;
        }

        Vector3 localPoint = _body.transform.InverseTransformPoint(point);
        float x = _body.flipX ? -localPoint.x : localPoint.x;
        float y = _body.flipY ? -localPoint.y : localPoint.y;
        Bounds bounds = _body.sprite.bounds;
        Vector2 anchor = new Vector2(
            Mathf.InverseLerp(bounds.min.x, bounds.max.x, x),
            Mathf.InverseLerp(bounds.min.y, bounds.max.y, y));

        StartCoroutine(PlayMark(anchor, delay));
    }

    private IEnumerator PlayMark(Vector2 anchor, float delay)
    {
        if (delay > 0f)
        {
            yield return new WaitForSeconds(delay);
        }

        if (_body == null)
        {
            yield break;
        }

        if (_bodyGroup == null && _body.transform != transform)
        {
            _bodyGroup = _body.GetComponent<SortingGroup>();
            if (_bodyGroup == null)
            {
                _bodyGroup = _body.gameObject.AddComponent<SortingGroup>();
            }
        }

        SpriteRenderer renderer = GameplayPool.RentView(typeof(EnemyHitDecals), CreateMark, _body.transform);
        renderer.sprite = _decal;
        renderer.enabled = false;
        _marks.Add(new Mark { Renderer = renderer, Anchor = anchor });
    }

    private void LateUpdate()
    {
        if (_body == null || (_bodyGroup == null && _marks.Count == 0))
        {
            return;
        }

        if (_bodyGroup != null)
        {
            // Sort the moving body and all its marks as one object against other enemies.
            _bodyGroup.sortingLayerID = _body.sortingLayerID;
            _bodyGroup.sortingOrder = _body.sortingOrder;
        }

        for (int index = 0; index < _marks.Count; index++)
        {
            Mark entry = _marks[index];
            SpriteRenderer mark = entry.Renderer;
            mark.enabled = _body.enabled && _body.sprite != null;
            if (!mark.enabled)
            {
                continue;
            }

            Bounds bounds = _body.sprite.bounds;
            float x = Mathf.Lerp(bounds.min.x, bounds.max.x, entry.Anchor.x);
            float y = Mathf.Lerp(bounds.min.y, bounds.max.y, entry.Anchor.y);
            mark.transform.localPosition = new Vector3(_body.flipX ? -x : x, _body.flipY ? -y : y, 0f);
            mark.flipX = _body.flipX;
            mark.flipY = _body.flipY;
            float width = Mathf.Min(bounds.size.x, bounds.size.y) * _size;
            float scale = width / Mathf.Max(_decal.bounds.size.x, _decal.bounds.size.y);
            mark.transform.localScale = Vector3.one * scale;
            if (entry.MaskedPose != _body.sprite)
            {
                entry.MaskedPose = _body.sprite;
                SetSilhouette(mark, entry.MaskedPose, new Vector2(x, y), scale);
            }
            mark.sortingLayerID = _body.sortingLayerID;
            mark.sortingOrder = _body.sortingOrder + 1;
            if (_bodyGroup != null)
            {
                mark.sortingOrder += index;
            }
            mark.color = new Color(1f, 1f, 1f, _body.color.a);
        }
    }

    private void SetSilhouette(SpriteRenderer mark, Sprite pose, Vector2 center, float scale)
    {
        if (_maskProperties == null)
        {
            _maskProperties = new MaterialPropertyBlock();
        }

        Rect rect = pose.rect;
        Texture2D texture = pose.texture;
        float pixelsPerUnit = pose.pixelsPerUnit;
        Vector2 centerPixels = center * pixelsPerUnit + pose.pivot;
        _maskProperties.SetTexture(DecalTexture, _decal.texture);
        _maskProperties.SetTexture(BodyTexture, texture);
        _maskProperties.SetVector(BodyRect, new Vector4(
            rect.x / texture.width, rect.y / texture.height,
            rect.width / texture.width, rect.height / texture.height));
        _maskProperties.SetVector(BodyMapping, new Vector4(
            scale * pixelsPerUnit / rect.width, scale * pixelsPerUnit / rect.height,
            centerPixels.x / rect.width, centerPixels.y / rect.height));
        bool useBoneRegion = pose == _boneRegionPose && _boneRegion != null && _boneDecal != null;
        _maskProperties.SetFloat(UseBoneRegion, useBoneRegion ? 1f : 0f);
        if (useBoneRegion)
        {
            _maskProperties.SetTexture(BoneRegion, _boneRegion);
            _maskProperties.SetTexture(BoneDecal, _boneDecal.texture);
        }
        mark.SetPropertyBlock(_maskProperties);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        foreach (Mark entry in _marks)
        {
            SpriteRenderer mark = entry.Renderer;
            if (mark != null)
            {
                mark.enabled = false;
                GameplayPool.Release(mark.gameObject);
            }
        }
        _marks.Clear();
    }

    private static SpriteRenderer CreateMark(Transform storage)
    {
        var markObject = new GameObject("Hit decal", typeof(SpriteRenderer));
        markObject.transform.SetParent(storage, false);
        var mark = markObject.GetComponent<SpriteRenderer>();
        if (_decalMaterial == null)
        {
            _decalMaterial = new Material(Resources.Load<Shader>("EnemyHitDecal"));
            _decalMaterial.hideFlags = HideFlags.HideAndDontSave;
        }
        mark.sharedMaterial = _decalMaterial;
        return mark;
    }
}
