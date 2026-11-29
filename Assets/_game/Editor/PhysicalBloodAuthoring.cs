using UnityEditor;
using UnityEngine;

public static class PhysicalBloodAuthoring
{
    private const string Folder = "Assets/_game/Prefabs/StaticShooter/";

    [MenuItem("Tools/Prototype/Update physical blood and muzzle flash")]
    public static void Build()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(Folder + "BloodSquares.mat");
        if (material == null)
        {
            material = new Material(Shader.Find("Game/Blood Squares"));
            AssetDatabase.CreateAsset(material, Folder + "BloodSquares.mat");
        }

        Mesh quad = AssetDatabase.LoadAssetAtPath<Mesh>(Folder + "BloodQuad.asset");
        if (quad == null)
        {
            quad = new Mesh { name = "Blood square" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0), new Vector3(0.5f, -0.5f, 0) };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quad.RecalculateNormals();
            quad.RecalculateBounds();
            AssetDatabase.CreateAsset(quad, Folder + "BloodQuad.asset");
        }

        ParticleSystem hit = CreateBlood("BloodHit3D", 18, 0.065f, 0.14f, 2, 3.8f, material, quad);
        ParticleSystem death = CreateBlood("BloodDeath3D", 42, 0.08f, 0.19f, 2.5f, 4.6f, material, quad);
        GameObject enemy = PrefabUtility.LoadPrefabContents("Assets/_game/Prefabs/Enemy.prefab");
        var serialized = new SerializedObject(enemy.GetComponent<Enemy>());
        serialized.FindProperty("_hitBlood3D").objectReferenceValue = hit;
        serialized.FindProperty("_deathBlood3D").objectReferenceValue = death;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        PrefabUtility.SaveAsPrefabAsset(enemy, "Assets/_game/Prefabs/Enemy.prefab");
        PrefabUtility.UnloadPrefabContents(enemy);
        ConfigureMuzzle();
        AssetDatabase.SaveAssets();
    }

    private static ParticleSystem CreateBlood(string name, int count, float minSize, float maxSize,
        float minSpeed, float maxSpeed, Material material, Mesh mesh)
    {
        var root = new GameObject(name, typeof(ParticleSystem));
        ParticleSystem particles = root.GetComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.1f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 5);
        main.startSpeed = new ParticleSystem.MinMaxCurve(minSpeed, maxSpeed);
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.008f, 0.012f), new Color(0.85f, 0.025f, 0.02f));
        main.gravityModifier = 1.15f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = count;
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);

        var emission = particles.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0, (short)count) });
        var shape = particles.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.075f;
        shape.radiusThickness = 1;
        var rotation = particles.rotationOverLifetime;
        rotation.enabled = true;
        rotation.separateAxes = true;
        rotation.x = new ParticleSystem.MinMaxCurve(-3, 3);
        rotation.y = new ParticleSystem.MinMaxCurve(-3, 3);
        rotation.z = new ParticleSystem.MinMaxCurve(-3, 3);
        var collision = particles.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.Planes;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        collision.dampen = 0.8f;
        collision.bounce = 0;
        collision.lifetimeLoss = 0;
        collision.radiusScale = 0.35f;
        var color = particles.colorOverLifetime;
        color.enabled = true;
        Gradient gradient = new Gradient();
        gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(new Color(0.6f, 0.5f, 0.5f), 1) },
            new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, 0.72f), new GradientAlphaKey(0, 1) });
        color.color = gradient;
        ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = mesh;
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sharedMaterial = material;
        renderer.sortingOrder = 0;
        root.AddComponent<PhysicalBlood>();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Folder + name + ".prefab");
        Object.DestroyImmediate(root);
        return prefab.GetComponent<ParticleSystem>();
    }

    [MenuItem("Tools/Prototype/Update revolver muzzle flash")]
    public static void ConfigureMuzzle()
    {
        string path = Folder + "Revolver.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            RevolverVisual weapon = root.GetComponent<RevolverVisual>();
            ApplyMuzzleFlash(weapon.Muzzle.GetComponentInChildren<ParticleSystem>());
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    internal static void ApplyMuzzleFlash(ParticleSystem flash)
    {
        Material material = flash.GetComponent<ParticleSystemRenderer>().sharedMaterial;
        flash.transform.localPosition = Vector3.forward * 0.045f;
        flash.transform.localRotation = Quaternion.identity;
        ConfigureFlashLayer(flash, material, 1, new Color(1f, 0.97f, 0.73f),
            new Vector2(0.40f, 0.52f), new Vector2(0.035f, 0.055f), new Vector2(0.2f, 1f),
            0f, 224, false, false);

        ConfigureFlashLayer(FindOrCreateLayer(flash.transform, "Amber bloom"), material, 2,
            new Color(1f, 0.48f, 0.09f, 0.65f), new Vector2(0.65f, 0.82f),
            new Vector2(0.045f, 0.07f), new Vector2(0.25f, 1.2f), 22f, 221, false, false);
        ConfigureFlashLayer(FindOrCreateLayer(flash.transform, "Flame tongues"), material, 5,
            new Color(1f, 0.71f, 0.24f), new Vector2(0.11f, 0.21f),
            new Vector2(0.04f, 0.075f), new Vector2(3f, 7f), 42f, 223, true, false);
        ConfigureFlashLayer(FindOrCreateLayer(flash.transform, "Hot sparks"), material, 10,
            new Color(1f, 0.76f, 0.28f), new Vector2(0.035f, 0.075f),
            new Vector2(0.07f, 0.13f), new Vector2(5f, 13f), 48f, 222, true, true);
    }

    private static ParticleSystem FindOrCreateLayer(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child != null)
        {
            return child.GetComponent<ParticleSystem>();
        }

        var layer = new GameObject(name);
        layer.transform.SetParent(parent, false);
        return layer.AddComponent<ParticleSystem>();
    }

    private static void ConfigureFlashLayer(ParticleSystem particles, Material material, short count, Color tint,
        Vector2 size, Vector2 lifetime, Vector2 speed, float spread, int sortingOrder, bool stretched, bool worldSpace)
    {
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.loop = false;
        main.playOnAwake = false;
        main.duration = 0.15f;
        main.startColor = tint;
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
        main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
        main.maxParticles = 32;
        main.simulationSpace = worldSpace ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;

        var emission = particles.emission;
        emission.enabled = true;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0, count) });
        var shape = particles.shape;
        shape.enabled = spread > 0f;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = spread;
        shape.radius = 0.015f;
        shape.position = Vector3.zero;

        var color = particles.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(1f, 0.58f, 0.2f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
        color.color = fade;

        var renderer = particles.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.sortingOrder = sortingOrder;
        renderer.renderMode = stretched ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
        renderer.lengthScale = 2.6f;
        renderer.velocityScale = 0.035f;
    }
}
