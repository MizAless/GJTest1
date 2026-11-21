using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class BoneLeaperAuthoring
{
    private const string Art = "Assets/_game/Art/Enemies/BoneLeaper/";
    private const string PrefabPath = "Assets/_game/Prefabs/Enemies/BoneLeaper.prefab";
    private const string TelegraphPath = "Assets/_game/Prefabs/Enemies/BoneLeaperTelegraph.prefab";
    private const string SettingsPath = "Assets/_game/Resources/Enemies/BoneLeaperSettings.asset";
    private const string SpawnTablePath = "Assets/_game/Resources/Enemies/EnemySpawnTable.asset";

    [MenuItem("Tools/Prototype/Enemies/Build bone leaper assets")]
    public static void Build()
    {
        BoneLeaperSettings settings = AssetDatabase.LoadAssetAtPath<BoneLeaperSettings>(SettingsPath);
        if (settings == null)
        {
            settings = ScriptableObject.CreateInstance<BoneLeaperSettings>();
            settings.Idle = ImportSprite("Reference", 3.2f);
            settings.RunA = ImportSprite("RunA", 3.2f);
            settings.RunB = ImportSprite("RunB", 3.2f);
            settings.Prepare = ImportSprite("Prepare", 2.65f);
            settings.Fallen = ImportSprite("Fallen", 1.2f);
            settings.Rising = ImportSprite("Rising", 2.5f);
            settings.Jump = ImportSprite("Jump", 3.0f);
            settings.Land = ImportSprite("Land", 2.6f);
            settings.Attack = ImportSprite("Attack", 3.35f);
            AssetDatabase.CreateAsset(settings, SettingsPath);
        }
        ParticleSystem telegraph = BuildTelegraph();
        EnsureRoarSigns();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_game/Prefabs/Enemy.prefab");
            GameObject root = Object.Instantiate(source);
            root.name = "Bone leaper";
            root.GetComponent<SpriteRenderer>().sprite = settings.Idle;
            root.GetComponent<SpriteRenderer>().enabled = false;
            Transform body = new GameObject("Airborne body").transform;
            body.SetParent(root.transform, false);
            SpriteRenderer visual = body.gameObject.AddComponent<SpriteRenderer>();
            visual.sprite = settings.Idle;
            BoxCollider hitbox = body.gameObject.AddComponent<BoxCollider>();
            hitbox.isTrigger = true;
            hitbox.center = settings.Idle.bounds.center;
            hitbox.size = new Vector3(settings.Idle.bounds.size.x * 0.7f, settings.Idle.bounds.size.y * 0.8f, 0.8f);
            GameObject effectRoot = (GameObject)PrefabUtility.InstantiatePrefab(telegraph.gameObject, root.transform);
            ParticleSystem effect = effectRoot.GetComponent<ParticleSystem>();
            BoneLeaper actor = root.AddComponent<BoneLeaper>();
            SerializedObject serialized = new SerializedObject(actor);
            Assign(serialized, "_settings", settings);
            Assign(serialized, "_body", body);
            Assign(serialized, "_visual", visual);
            Assign(serialized, "_hitbox", hitbox);
            Assign(serialized, "_telegraph", effect);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
        }
        RegisterSpawnRule(prefab);
        AssetDatabase.SaveAssets();
        Debug.Log("BONE_LEAPER_ASSETS_BUILT");
    }

    private static void RegisterSpawnRule(GameObject prefab)
    {
        EnemySpawnTable table = AssetDatabase.LoadAssetAtPath<EnemySpawnTable>(SpawnTablePath);
        if (table == null)
        {
            table = ScriptableObject.CreateInstance<EnemySpawnTable>();
            AssetDatabase.CreateAsset(table, SpawnTablePath);
        }
        if (table.Rules.Any(rule => rule.Prefab == prefab))
        {
            return;
        }
        List<EnemySpawnRule> rules = new List<EnemySpawnRule>(table.Rules);
        rules.Add(new EnemySpawnRule { Prefab = prefab, FirstWave = 1, FirstGroup = 2, GroupInterval = 2, MemberIndex = 2, Health = 30 });
        table.Rules = rules.ToArray();
        EditorUtility.SetDirty(table);
    }

    private static void EnsureRoarSigns()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(TelegraphPath);
        if (root.transform.Find("Left roar sign") == null)
        {
            Sprite sprite = ImportSprite("RoarMark", 1.5f);
            AddRoarSign(root.transform, sprite, "Left roar sign", -1.05f);
            AddRoarSign(root.transform, sprite, "Right roar sign", 1.05f);
            PrefabUtility.SaveAsPrefabAsset(root, TelegraphPath);
        }
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static void AddRoarSign(Transform parent, Sprite sprite, string name, float offset)
    {
        GameObject root = new GameObject(name, typeof(SpriteRenderer));
        root.transform.SetParent(parent, false);
        root.transform.localPosition = new Vector3(offset, 0.2f, 0);
        root.transform.localScale = Vector3.one * 0.7f;
        SpriteRenderer renderer = root.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.flipX = offset < 0;
    }

    [MenuItem("Tools/Prototype/Enemies/Repair bone leaper default sprite imports")]
    public static void RepairDefaultImports()
    {
        Build();
        BoneLeaperSettings settings = AssetDatabase.LoadAssetAtPath<BoneLeaperSettings>(SettingsPath);
        settings.Idle = ImportSprite("Reference", 3.2f);
        settings.RunA = ImportSprite("RunA", 3.2f);
        settings.RunB = ImportSprite("RunB", 3.2f);
        settings.Prepare = ImportSprite("Prepare", 2.65f);
        settings.Fallen = ImportSprite("Fallen", 1.2f);
        settings.Rising = ImportSprite("Rising", 2.5f);
        settings.Jump = ImportSprite("Jump", 3.0f);
        settings.Land = ImportSprite("Land", 2.6f);
        settings.Attack = ImportSprite("Attack", 3.35f);
        ImportSprite("RoarMark", 1.5f);
        EditorUtility.SetDirty(settings);
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        root.GetComponent<SpriteRenderer>().sprite = settings.Idle;
        SpriteRenderer visual = root.transform.Find("Airborne body").GetComponent<SpriteRenderer>();
        visual.sprite = settings.Idle;
        BoxCollider hitbox = visual.GetComponent<BoxCollider>();
        hitbox.center = settings.Idle.bounds.center;
        hitbox.size = new Vector3(settings.Idle.bounds.size.x * 0.7f, settings.Idle.bounds.size.y * 0.8f, 0.8f);
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        AssetDatabase.SaveAssets();
    }

    private static ParticleSystem BuildTelegraph()
    {
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(TelegraphPath);
        if (existing != null)
        {
            return existing.GetComponent<ParticleSystem>();
        }
        Sprite mark = ImportSprite("RoarMark", 1.5f);
        Material material = new Material(Shader.Find("Sprites/Default"));
        material.name = "Bone leaper roar marks";
        material.mainTexture = mark.texture;
        AssetDatabase.CreateAsset(material, Art + "RoarMarks.mat");
        GameObject root = new GameObject("Bone leaper roar marks", typeof(ParticleSystem));
        ParticleSystem particles = root.GetComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 0.4f;
        main.startLifetime = 0.3f;
        main.startSpeed = 0.25f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
        main.maxParticles = 8;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 8;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0, 2) });
        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(2.4f, 0.4f, 0.01f);
        ParticleSystem.ColorOverLifetimeModule colors = particles.colorOverLifetime;
        colors.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
            new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(1, 0.7f), new GradientAlphaKey(0, 1) });
        colors.color = gradient;
        ParticleSystemRenderer renderer = root.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, TelegraphPath);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<ParticleSystem>();
    }

    private static Sprite ImportSprite(string name, float height)
    {
        string path = Art + name + ".png";
        Sprite existing = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        TextureImporter currentImporter = (TextureImporter)AssetImporter.GetAtPath(path);
        if (existing != null && currentImporter != null && currentImporter.spriteImportMode == SpriteImportMode.Multiple)
        {
            return existing;
        }
        AssetDatabase.ImportAsset(path);
        Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        texture.LoadImage(File.ReadAllBytes(path));
        Color32[] pixels = texture.GetPixels32();
        int left = texture.width;
        int right = 0;
        int bottom = texture.height;
        int top = 0;
        for (int y = 0; y < texture.height; y++)
        {
            for (int x = 0; x < texture.width; x++)
            {
                if (pixels[y * texture.width + x].a < 32)
                {
                    continue;
                }
                left = Mathf.Min(left, x);
                right = Mathf.Max(right, x);
                bottom = Mathf.Min(bottom, y);
                top = Mathf.Max(top, y);
            }
        }
        Object.DestroyImmediate(texture);
        Rect rect = new Rect(left, bottom, right - left + 1, top - bottom + 1);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = rect.height / height;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.alphaIsTransparency = true;
        importer.spritesheet = new[] { new SpriteMetaData
        {
            name = name, rect = rect, alignment = (int)SpriteAlignment.BottomCenter, pivot = new Vector2(0.5f, 0)
        } };
        importer.SaveAndReimport();
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().Single();
    }

    private static void Assign(SerializedObject serialized, string name, Object value)
    {
        serialized.FindProperty(name).objectReferenceValue = value;
    }
}
