using GameEconomy;
using GameEconomy.Shards;
using UnityEditor;
using UnityEngine;

public static class ShardAssetsAuthoring
{
    private const string Art = "Assets/_game/Art/Shards/";
    private const string Prefabs = "Assets/_game/Prefabs/Shards/";
    private const string Settings = "Assets/_game/Resources/Economy/Shards/";

    [MenuItem("Tools/Prototype/Shards/Build missing assets")]
    public static void Build()
    {
        ShardMotionSettings motion = AssetDatabase.LoadAssetAtPath<ShardMotionSettings>(Settings + "ShardMotion.asset");
        if (motion == null)
        {
            motion = ScriptableObject.CreateInstance<ShardMotionSettings>();
            AssetDatabase.CreateAsset(motion, Settings + "ShardMotion.asset");
        }
        ShardDropSettings drops = AssetDatabase.LoadAssetAtPath<ShardDropSettings>(Settings + "ShardDrops.asset");
        if (drops == null)
        {
            drops = ScriptableObject.CreateInstance<ShardDropSettings>();
            drops.Motion = motion;
            drops.Kinds = new[]
            {
                new ShardAppearance { Kind = ShardKind.Chaos, Prefab = BuildPickup(ShardKind.Chaos) },
                new ShardAppearance { Kind = ShardKind.Ice, Prefab = BuildPickup(ShardKind.Ice) },
                new ShardAppearance { Kind = ShardKind.Lava, Prefab = BuildPickup(ShardKind.Lava) }
            };
            AssetDatabase.CreateAsset(drops, Settings + "ShardDrops.asset");
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "ShardDropService.prefab") == null)
        {
            GameObject root = new GameObject("Shard drop service");
            ShardDropService service = root.AddComponent<ShardDropService>();
            SerializedObject serialized = new SerializedObject(service);
            serialized.FindProperty("_settings").objectReferenceValue = drops;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, Prefabs + "ShardDropService.prefab");
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("SHARD_ASSETS_BUILT");
    }

    private static ShardPickup BuildPickup(ShardKind kind)
    {
        string path = Prefabs + kind + "Shard.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            return existing.GetComponent<ShardPickup>();
        }
        GameObject root = new GameObject(kind + " shard");
        ShardPickup pickup = root.AddComponent<ShardPickup>();
        Transform body = new GameObject("Crystal and quality marks").transform;
        body.SetParent(root.transform, false);
        SpriteRenderer crystal = body.gameObject.AddComponent<SpriteRenderer>();
        crystal.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + kind + "Shard.png");
        Sprite qualityMark = AssetDatabase.LoadAssetAtPath<Sprite>(Art + "QualityMark.png");
        float markHeight = crystal.sprite.bounds.extents.y + 0.15f;
        GameObject[] marks = new GameObject[3];
        for (int index = 0; index < marks.Length; index++)
        {
            var mark = new GameObject("Quality notch " + (index + 1), typeof(SpriteRenderer));
            mark.transform.SetParent(body, false);
            mark.transform.localPosition = new Vector3(index * 0.18f - 0.18f, markHeight, 0);
            mark.GetComponent<SpriteRenderer>().sprite = qualityMark;
            marks[index] = mark;
        }
        GameObject shadow = new GameObject("Soft XZ shadow", typeof(SpriteRenderer));
        shadow.transform.SetParent(root.transform, false);
        shadow.transform.localRotation = Quaternion.Euler(90, 0, 0);
        SpriteRenderer renderer = shadow.GetComponent<SpriteRenderer>();
        renderer.sprite = ShadowSprite();
        renderer.color = new Color(0.08f, 0.035f, 0.025f, 0.7f);
        renderer.sortingOrder = 1;
        SerializedObject serialized = new SerializedObject(pickup);
        serialized.FindProperty("_body").objectReferenceValue = body;
        serialized.FindProperty("_shadow").objectReferenceValue = shadow.transform;
        SerializedProperty list = serialized.FindProperty("_qualityMarks");
        list.arraySize = marks.Length;
        for (int index = 0; index < marks.Length; index++)
        {
            list.GetArrayElementAtIndex(index).objectReferenceValue = marks[index];
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<ShardPickup>();
    }

    private static Sprite ShadowSprite()
    {
        string path = Art + "SoftShadow.asset";
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite != null)
        {
            return sprite;
        }
        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Shard soft shadow";
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f) / size, Vector2.one * 0.5f) * 2;
                texture.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Clamp01(1 - distance), 2)));
            }
        }
        texture.Apply();
        AssetDatabase.CreateAsset(texture, Art + "ShadowTexture.asset");
        sprite = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f, size);
        AssetDatabase.CreateAsset(sprite, path);
        return sprite;
    }
}
