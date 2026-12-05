using System.Collections;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class EnemyHitDecals : MonoBehaviour
{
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
    [SerializeField, Min(0.1f)] private float _lifetime = 2f;
    [SerializeField, Min(1)] private int _maximumDecals = 4;

    private SpriteRenderer[] _marks;
    private int _nextMark;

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

        SpriteRenderer mark = CreateMark();
        Sprite maskedPose = null;
        float startTime = Time.time;
        while (mark != null && _body != null && _body.sprite != null)
        {
            float remaining = 1f - (Time.time - startTime) / _lifetime;
            if (remaining <= 0f)
            {
                break;
            }

            Bounds bounds = _body.sprite.bounds;
            float x = Mathf.Lerp(bounds.min.x, bounds.max.x, anchor.x);
            float y = Mathf.Lerp(bounds.min.y, bounds.max.y, anchor.y);
            mark.transform.localPosition = new Vector3(_body.flipX ? -x : x, _body.flipY ? -y : y, 0f);
            mark.flipX = _body.flipX;
            mark.flipY = _body.flipY;
            float width = Mathf.Min(bounds.size.x, bounds.size.y) * _size;
            float scale = width / Mathf.Max(_decal.bounds.size.x, _decal.bounds.size.y);
            mark.transform.localScale = Vector3.one * scale;
            if (maskedPose != _body.sprite)
            {
                maskedPose = _body.sprite;
                SetSilhouette(mark, maskedPose, new Vector2(x, y), scale);
            }
            mark.sortingLayerID = _body.sortingLayerID;
            mark.sortingOrder = _body.sortingOrder + 1;
            mark.enabled = _body.enabled;
            mark.color = new Color(1f, 1f, 1f, Mathf.Clamp01(remaining * 3f) * _body.color.a);
            yield return null;
        }

        if (mark != null)
        {
            Destroy(mark.gameObject);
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
        if (_marks == null)
        {
            return;
        }

        for (int index = 0; index < _marks.Length; index++)
        {
            SpriteRenderer mark = _marks[index];
            if (mark != null)
            {
                mark.enabled = false;
                Destroy(mark.gameObject);
            }
            _marks[index] = null;
        }
    }

    private SpriteRenderer CreateMark()
    {
        if (_marks == null)
        {
            _marks = new SpriteRenderer[Mathf.Max(1, _maximumDecals)];
        }

        if (_marks[_nextMark] != null)
        {
            Destroy(_marks[_nextMark].gameObject);
        }

        var markObject = new GameObject("Hit decal", typeof(SpriteRenderer));
        markObject.transform.SetParent(_body.transform, false);
        var mark = markObject.GetComponent<SpriteRenderer>();
        mark.sprite = _decal;
        if (_decalMaterial == null)
        {
            _decalMaterial = new Material(Resources.Load<Shader>("EnemyHitDecal"));
            _decalMaterial.hideFlags = HideFlags.HideAndDontSave;
        }
        mark.sharedMaterial = _decalMaterial;
        _marks[_nextMark] = mark;
        _nextMark = (_nextMark + 1) % _marks.Length;
        return mark;
    }
}
