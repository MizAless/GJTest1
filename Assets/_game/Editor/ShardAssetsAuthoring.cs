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
        GameObject shadow = new GameObject("Ground silhouette", typeof(SpriteRenderer));
        shadow.transform.SetParent(root.transform, false);
        shadow.transform.localRotation = Quaternion.Euler(90, 0, 20);
        shadow.transform.localScale = new Vector3(1f, 0.6f, 1f);
        SpriteRenderer renderer = shadow.GetComponent<SpriteRenderer>();
        renderer.sprite = crystal.sprite;
        renderer.color = new Color(0f, 0f, 0f, 0.45f);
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
}
