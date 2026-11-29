using System.IO;
using UnityEditor;
using System.Linq;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StaticShooterAuthoring
{
    public const string ArtFolder = "Assets/_game/Art/StaticShooter";
    public const string ArtAsset = ArtFolder + "/StaticShooterArt.asset";

    [MenuItem("Tools/Prototype/Build static shooter scene")]
    public static void Build()
    {
        string[] names = { "Backdrop", "Ground", "SideRuins", "Foreground", "Hero", "Revolver", "Enemy" };
        foreach (string name in names)
        {
            string path = ArtFolder + "/" + name + ".png";
            AssetDatabase.ImportAsset(path);
            TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 2048;
            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = name == "Enemy" ? new Vector2(0.5f, 0.035f) : new Vector2(0.5f, 0.5f);
            if (name == "Revolver")
            {
                settings.spritePivot = new Vector2(0.23f, 0.30f);
            }
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
        }
        StaticShooterArt art = AssetDatabase.LoadAssetAtPath<StaticShooterArt>(ArtAsset);
        if (art == null)
        {
            art = ScriptableObject.CreateInstance<StaticShooterArt>();
            AssetDatabase.CreateAsset(art, ArtAsset);
        }
        SerializedObject serializedArt = new SerializedObject(art);
        foreach (string name in names)
        {
            string path = ArtFolder + "/" + name + ".png";
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
            if (sprite == null)
            {
                throw new System.InvalidOperationException("Sprite import did not produce an asset: " + path);
            }
            serializedArt.FindProperty(name).objectReferenceValue = sprite;
        }
        serializedArt.ApplyModifiedPropertiesWithoutUndo();
        Sprite enemy = art.Enemy;
        TextureImporter enemyImporter = (TextureImporter)AssetImporter.GetAtPath(ArtFolder + "/Enemy.png");
        enemyImporter.spritePixelsPerUnit = enemy.texture.height / 3.2f;
        enemyImporter.SaveAndReimport();
        BuildGroundMaterial(art);
        CombatReadabilityAuthoring.Build();
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        StaticShooterStage stage = Object.FindAnyObjectByType<StaticShooterStage>();
        if (stage == null)
        {
            stage = new GameObject("Static western stage").AddComponent<StaticShooterStage>();
        }
        SerializedObject serializedStage = new SerializedObject(stage);
        serializedStage.FindProperty("_art").objectReferenceValue = art;
        serializedStage.ApplyModifiedPropertiesWithoutUndo();
        BakeScenery(stage);
        EditorSceneManager.SaveScene(stage.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("STATIC_SHOOTER_ASSETS_BUILT");
    }

    [MenuItem("Tools/Prototype/Bake editable western scenery")]
    public static void BakeEditableScenery()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        const string gamePath = "Assets/_game/Scenes/Game.unity";
        var scene = EditorSceneManager.OpenScene(gamePath);
        StaticShooterStage stage = Object.FindAnyObjectByType<StaticShooterStage>();
        BakeScenery(stage);
        EditorSceneManager.SaveScene(scene);

        // Reopen from disk: scene art must not depend on any temporary sprites.
        EditorSceneManager.OpenScene(gamePath);
        Transform root = Object.FindAnyObjectByType<StaticShooterStage>().transform.Find("Western scenery");
        SpriteRenderer[] renderers = root.GetComponentsInChildren<SpriteRenderer>();
        if (renderers.Length < 54 || renderers.Any(renderer => renderer.sprite == null))
        {
            throw new System.InvalidOperationException("Saved scenery is missing sprites.");
        }
        Debug.Log("EDITABLE_WESTERN_SCENERY_BAKED");
    }

    [MenuItem("Tools/Prototype/Bake western prop shadows")]
    public static void BakeWesternPropShadows()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        var scene = EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        Transform scenery = Object.FindAnyObjectByType<StaticShooterStage>().transform.Find("Western scenery");
        int count = 0;
        foreach (WesternBillboard billboard in scenery.GetComponentsInChildren<WesternBillboard>())
        {
            billboard.EnsureGroundShadow();
            if (billboard.transform.Find("Shadow") != null)
            {
                count++;
            }
        }

        if (count == 0 || !EditorSceneManager.SaveScene(scene))
        {
            throw new System.InvalidOperationException("Western prop shadows could not be saved.");
        }
        Debug.Log("WESTERN_PROP_SHADOWS_BAKED: " + count);
    }

    private static void BakeScenery(StaticShooterStage stage)
    {
        SerializedObject serializedStage = new SerializedObject(stage);
        SerializedProperty groundProperty = serializedStage.FindProperty("_bakedGround");
        if (groundProperty.objectReferenceValue != null)
        {
            // Keep all transforms and prefab overrides made in the scene.
            return;
        }

        StaticShooterStage.ConfigureCamera(Camera.main);
        StaticShooterStage.DisableLegacyRenderers();
        foreach (GameObject root in stage.gameObject.scene.GetRootGameObjects())
        {
            if (root.GetComponent<Canvas>() != null)
            {
                root.SetActive(false);
            }
        }
        Transform scenery = new GameObject("Western scenery").transform;
        scenery.SetParent(stage.transform, false);
        Transform ground = stage.CreateDefaultScenery(scenery, (prefab, parent) =>
            (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent));
        foreach (WesternBillboard billboard in scenery.GetComponentsInChildren<WesternBillboard>())
        {
            billboard.EnsureGroundShadow();
        }
        SaveGeneratedScenerySprites(scenery);
        groundProperty.objectReferenceValue = ground;
        serializedStage.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SaveGeneratedScenerySprites(Transform scenery)
    {
        Sprite[] generatedSprites = scenery.GetComponentsInChildren<SpriteRenderer>()
            .Select(renderer => renderer.sprite)
            .Where(sprite => sprite != null && !EditorUtility.IsPersistent(sprite))
            .Distinct()
            .ToArray();
        if (generatedSprites.Length == 0)
        {
            return;
        }

        Texture2D[] generatedTextures = generatedSprites.Select(sprite => sprite.texture)
            .Where(texture => !EditorUtility.IsPersistent(texture)).Distinct().ToArray();
        string path = AssetDatabase.GenerateUniqueAssetPath(ArtFolder + "/SceneScenerySprites.asset");
        if (generatedTextures.Length == 0)
        {
            AssetDatabase.CreateAsset(generatedSprites[0], path);
        }
        else
        {
            AssetDatabase.CreateAsset(generatedTextures[0], path);
            foreach (Texture2D texture in generatedTextures.Skip(1))
            {
                AssetDatabase.AddObjectToAsset(texture, path);
            }
        }
        foreach (Sprite sprite in generatedSprites.Where(sprite => !EditorUtility.IsPersistent(sprite)))
        {
            AssetDatabase.AddObjectToAsset(sprite, path);
        }
        AssetDatabase.SaveAssets();
    }

    private static void BuildGroundMaterial(StaticShooterArt art)
    {
        string texturePath = ArtFolder + "/GroundTile.png";
        AssetDatabase.ImportAsset(texturePath, ImportAssetOptions.ForceSynchronousImport);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
        importer.textureType = TextureImporterType.Default;
        importer.textureShape = TextureImporterShape.Texture2D;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.filterMode = FilterMode.Bilinear;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        string path = ArtFolder + "/Ground.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Unlit/Texture"));
            AssetDatabase.CreateAsset(material, path);
        }
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        material.mainTextureScale = new Vector2(15, 15);
        art.GroundMaterial = material;
        EditorUtility.SetDirty(material);
        EditorUtility.SetDirty(art);
    }
}
