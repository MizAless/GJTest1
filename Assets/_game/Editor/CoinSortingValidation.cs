using System;
using System.IO;
using System.Linq;
using GameEconomy;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class CoinSortingValidation
{
    private static bool _optionsEnabled;
    private static EnterPlayModeOptions _options;
    private static double _started;
    private static int _exitCode;
    private static string _artifacts;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        _optionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        _options = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        _started = EditorApplication.timeSinceStartup;
        _artifacts = ".utmp/Artifacts/coin-sorting-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup - _started < 90, "Coin sorting check timed out.");
            EditorApplication.QueuePlayerLoopUpdate();
            if (EditorApplication.isPaused)
            {
                EditorApplication.isPaused = false;
            }
            if (!Application.isPlaying || RunDirector.Instance == null || RunUI.Instance == null
                || Time.time < 0.15f)
            {
                return;
            }
            RunDirector.Instance.StopAllCoroutines();
            foreach (Enemy enemy in G.Enemies)
            {
                enemy.enabled = false;
            }
            Time.timeScale = 0;
            SpriteRenderer left = GameObject.Find("Near crates and stones").GetComponent<SpriteRenderer>();
            SpriteRenderer right = GameObject.Find("Near barrel and fence").GetComponent<SpriteRenderer>();
            float scale = AssetDatabase.LoadAssetAtPath<StaticShooterArt>(StaticShooterAuthoring.ArtAsset).RightForegroundScale;
            Require(Mathf.Approximately(scale, 0.65f)
                && Mathf.Approximately(right.transform.localScale.y / left.transform.localScale.y, scale),
                "Right foreground scale did not load, or left framing changed size.");
            Require(Mathf.Abs(right.transform.position.y) < 0.001f, "Resized barrel lost its ground anchor.");
            right.transform.localScale /= scale;
            CaptureScene("foreground-before");
            right.transform.localScale *= scale;
            CaptureScene("foreground-after");
            ValidateOcclusion();
            Debug.Log("COIN_SORTING_VALIDATION_PASSED: rendered front/behind/flying coin occlusion and 65% right foreground scale with unchanged left framing.");
            Finish(0);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void ValidateOcclusion()
    {
        var root = new GameObject("Coin sorting render fixture");
        var cameraRoot = new GameObject("Coin sorting camera", typeof(Camera));
        Camera camera = cameraRoot.GetComponent<Camera>();
        camera.enabled = false;
        camera.transform.position = new Vector3(0, 0.55f, -10);
        camera.orthographic = true;
        camera.orthographicSize = 1;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.cullingMask = 1 << 29;
        camera.farClipPlane = 100;
        var texture = new RenderTexture(128, 128, 24);
        camera.targetTexture = texture;
        CoinDropSettings settings = Object.Instantiate(Resources.Load<CoinDropSettings>(CoinDropSettings.ResourcePath));
        settings.CoinDiameter = 1;
        var coinRoot = new GameObject("Sorting coin", typeof(CoinVisual));
        coinRoot.transform.SetParent(root.transform);
        CoinVisual coin = coinRoot.GetComponent<CoinVisual>();
        coin.Initialize(1, new Vector3(0, 0, 10), settings, 0);
        coin.InFlight = true;
        foreach (Transform child in coin.GetComponentsInChildren<Transform>())
        {
            child.gameObject.layer = 29;
        }
        var rockRoot = new GameObject("Opaque prop silhouette", typeof(SpriteRenderer));
        rockRoot.transform.SetParent(root.transform);
        rockRoot.layer = 29;
        var pixels = new Texture2D(1, 1);
        pixels.SetPixel(0, 0, Color.green);
        pixels.Apply();
        Sprite sprite = Sprite.Create(pixels, new Rect(0, 0, 1, 1), Vector2.one * 0.5f, 1);
        SpriteRenderer prop = rockRoot.GetComponent<SpriteRenderer>();
        prop.sprite = sprite;
        var group = rockRoot.AddComponent<UnityEngine.Rendering.SortingGroup>();
        group.sortingOrder = 69;
        prop.sortingOrder = 69; // Western props at z=11 use 80-round(z).
        prop.transform.position = new Vector3(0, 0.55f, 11);
        prop.transform.localScale = Vector3.one * 1.6f;
        try
        {
            Color front = RenderCoinAt(coin, camera, texture, 10);
            Require(front.r > 0.7f, "A prop behind the coin is still drawn over it.");
            SaveFixture(texture, "coin-in-front");
            Color behind = RenderCoinAt(coin, camera, texture, 12);
            Require(behind.g > 0.7f && behind.r < 0.2f, "Coin incorrectly draws above a nearer prop.");
            SaveFixture(texture, "coin-behind");
            Color sameDepth = RenderCoinAt(coin, camera, texture, 11.1f);
            Require(sameDepth.g > 0.7f && sameDepth.r < 0.2f, "Grouped sprite did not hide the coin in the same sorting bucket.");
            Color flying = RenderCoinAt(coin, camera, texture, 8);
            Require(flying.r > 0.7f, "Flying coin did not update its sorting order.");
        }
        finally
        {
            camera.targetTexture = null;
            texture.Release();
            Object.Destroy(texture);
            Object.Destroy(settings);
            Object.Destroy(sprite);
            Object.Destroy(pixels);
            Object.Destroy(root);
            Object.Destroy(cameraRoot);
        }
    }

    private static Color RenderCoinAt(CoinVisual coin, Camera camera, RenderTexture target, float depth)
    {
        coin.transform.position = new Vector3(0, 0.55f, depth);
        coin.SendMessage("LateUpdate");
        MeshRenderer disc = coin.GetComponentInChildren<MeshRenderer>();
        disc.transform.rotation = Quaternion.identity;
        camera.Render();
        RenderTexture.active = target;
        var sample = new Texture2D(1, 1, TextureFormat.RGB24, false);
        sample.ReadPixels(new Rect(64, 64, 1, 1), 0, 0);
        sample.Apply();
        Color result = sample.GetPixel(0, 0);
        RenderTexture.active = null;
        Object.Destroy(sample);
        return result;
    }

    private static void CaptureScene(string name)
    {
        Camera camera = Camera.main;
        Canvas canvas = GameObject.Find("Run interface").GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        canvas.sortingOrder = 32760;
        var texture = new RenderTexture(1280, 720, 24);
        camera.targetTexture = texture;
        Canvas.ForceUpdateCanvases();
        camera.Render();
        SaveFixture(texture, name);
        camera.targetTexture = null;
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        texture.Release();
        Object.Destroy(texture);
    }

    private static void SaveFixture(RenderTexture target, string name)
    {
        RenderTexture.active = target;
        var capture = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
        capture.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
        capture.Apply();
        Directory.CreateDirectory(_artifacts);
        File.WriteAllBytes(_artifacts + "/" + name + ".png", capture.EncodeToPNG());
        RenderTexture.active = null;
        Object.Destroy(capture);
    }

    private static void Require(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Finish(int code)
    {
        _exitCode = code;
        EditorApplication.update -= Tick;
        EditorApplication.playModeStateChanged += ExitAfterPlay;
        EditorApplication.isPlaying = false;
    }

    private static void ExitAfterPlay(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode)
        {
            return;
        }
        EditorApplication.playModeStateChanged -= ExitAfterPlay;
        EditorSettings.enterPlayModeOptionsEnabled = _optionsEnabled;
        EditorSettings.enterPlayModeOptions = _options;
        EditorApplication.delayCall += () => EditorApplication.Exit(_exitCode);
    }
}
