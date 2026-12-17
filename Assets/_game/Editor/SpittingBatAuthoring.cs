using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class SpittingBatAuthoring
{
    private const string Art = "Assets/_game/Art/Enemies/SpittingBat/";
    private const string PrefabPath = "Assets/_game/Prefabs/Enemies/SpittingBat.prefab";
    private const string SettingsPath = "Assets/_game/Resources/Enemies/SpittingBatSettings.asset";
    private const string SpawnTablePath = "Assets/_game/Resources/Enemies/EnemySpawnTable.asset";

    [MenuItem("Tools/Prototype/Enemies/Build spitting bat assets")]
    public static void Build()
    {
        SpittingBatSettings settings = AssetDatabase.LoadAssetAtPath<SpittingBatSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<SpittingBatSettings>();
            settings.Reference = LoadSprite("Reference");
            settings.FlapUp = LoadSprite("FlapUp");
            settings.FlapDown = LoadSprite("FlapDown");
            settings.Windup = LoadSprite("Windup");
            settings.Spit = LoadSprite("Spit");
            settings.Slime = LoadSprite("Slime");
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            prefab = BuildPrefab(settings);
        }
        RegisterSpawnRule(prefab);
        AssetDatabase.SaveAssets();
        Debug.Log("SPITTING_BAT_ASSETS_BUILT");
    }

    private static Sprite LoadSprite(string name)
    {
        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(Art + name + ".png");
        if (sprite == null)
        {
            throw new System.InvalidOperationException("Missing spitting bat sprite: " + name);
        }
        return sprite;
    }

    private static GameObject BuildPrefab(SpittingBatSettings settings)
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_game/Prefabs/Enemy.prefab");
        GameObject root = Object.Instantiate(source);
        try
        {
            root.name = "Spitting bat";
            var enemy = new SerializedObject(root.GetComponent<Enemy>());
            enemy.FindProperty("_maxHealth").floatValue = 15f;
            enemy.ApplyModifiedPropertiesWithoutUndo();
            SpriteRenderer tint = root.GetComponent<SpriteRenderer>();
            tint.enabled = false;

            SpriteRenderer body = AddSprite(root.transform, "Airborne body", settings.Reference);
            body.transform.localPosition = Vector3.up * settings.FlightHeight;
            BoxCollider hitbox = body.gameObject.AddComponent<BoxCollider>();
            hitbox.isTrigger = true;
            hitbox.size = new Vector3(0.8f, 0.62f, 0.45f);

            SpriteRenderer slime = AddSprite(root.transform, "Slime projectile", settings.Slime);
            slime.enabled = false;

            SerializedObject actor = new SerializedObject(root.AddComponent<SpittingBat>());
            actor.FindProperty("_settings").objectReferenceValue = settings;
            actor.FindProperty("_body").objectReferenceValue = body.transform;
            actor.FindProperty("_visual").objectReferenceValue = body;
            actor.FindProperty("_slime").objectReferenceValue = slime;
            actor.ApplyModifiedPropertiesWithoutUndo();
            return PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static SpriteRenderer AddSprite(Transform parent, string name, Sprite sprite)
    {
        SpriteRenderer renderer = new GameObject(name, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        renderer.transform.SetParent(parent, false);
        renderer.sprite = sprite;
        return renderer;
    }

    private static void RegisterSpawnRule(GameObject prefab)
    {
        EnemySpawnTable table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
        if (table.Rules.Any(rule => rule.Prefab == prefab))
        {
            return;
        }

        List<EnemySpawnRule> rules = new List<EnemySpawnRule>(table.Rules)
        {
            new EnemySpawnRule
            {
                Prefab = prefab,
                FirstWave = 2,
                FirstGroup = 1,
                GroupInterval = 2,
                MemberIndex = 2,
                Health = 30
            }
        };
        table.Rules = rules.ToArray();
        EditorUtility.SetDirty(table);
    }
}
