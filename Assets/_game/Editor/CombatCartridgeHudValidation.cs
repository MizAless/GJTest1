using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class CombatCartridgeHudValidation
{
    private static CombatCartridgeHud _hud;
    private static BulletContainer _drum;
    private static RectTransform _effects;
    private static float _elapsedSinceShot;
    private static int _step;
    private static double _deadline;
    private static bool _lastOptionsEnabled;
    private static EnterPlayModeOptions _lastOptions;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        _lastOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        _lastOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        _deadline = EditorApplication.timeSinceStartup + 120;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < _deadline, "Cartridge HUD timed out at step " + _step);
            if (EditorApplication.isPaused)
            {
                EditorApplication.isPaused = false;
            }

            EditorApplication.QueuePlayerLoopUpdate();
            RunDirector run = RunDirector.Instance;
            if (!Application.isPlaying || run == null || RunUI.Instance == null)
            {
                return;
            }

            switch (_step)
            {
                case 0:
                    ConfigureDrum(run);
                    break;
                case 1:
                    CheckHoverAndSpend();
                    break;
                case 2:
                    CheckSpentAndReload(run);
                    break;
                case 3:
                    CheckTransfer();
                    break;
                case 4:
                    CheckIntermission(run);
                    break;
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void ConfigureDrum(RunDirector run)
    {
        _hud = UnityEngine.Object.FindAnyObjectByType<CombatCartridgeHud>();
        Require(_hud != null, "Game scene has no cartridge HUD");
        _drum = run.Drum;
        _effects = (RectTransform)_hud.transform.Find("Trigger effects");
        for (int index = 0; index < _drum.MaxBullets; index++)
        {
            _drum.Cartridges[index] = AmmoItem.Ordinary();
            _drum.Sockets[index] = null;
        }

        _drum.Cartridges[0].Trigger = AmmoTrigger.ReloadTwo;
        _drum.Cartridges[0].Properties.Burst = 1;
        _drum.Cartridges[1].Trigger = AmmoTrigger.ReloadRepeat;
        _drum.Sockets[0] = new AmmoItem
        {
            Name = "Validation clip",
            Trigger = AmmoTrigger.ReloadPrevious,
            Properties = new AmmoProperties { Pierce = 1 }
        };
        _drum.Rebuild();
        Socket(0).GetComponent<UpgradeSlotHover>().OnPointerEnter(null);
        _step = 1;
    }

    private static void CheckHoverAndSpend()
    {
        Canvas canvas = _hud.GetComponentInParent<Canvas>();
        RectTransform root = (RectTransform)_hud.transform;
        float width = ((RectTransform)canvas.transform).rect.width;
        Require(Mathf.Abs(root.rect.width / width - 0.305f) < 0.01f, "HUD width is not 30% of the screen");
        Require(_hud.GetComponentsInChildren<UpgradeSlotHover>().Length == 6, "Expected six cartridges");
        Require(Icon(0).texture is RenderTexture && Icon(0).texture == Icon(2).texture,
            "The HUD must reuse the prefab-rendered icon per archetype");
        Require(_hud.GetComponent<StackedUpgradeTooltip>().HasModule, "HUD tooltip did not show both ammo and module");
        Require(IsLit(1) && IsLit(2) && IsLit(5) && !IsLit(3), "Hover targets differ from reload and socket triggers");
        Require(_effects.childCount == 0, "Equipment rebuild replayed reload effects");
        Capture("hover");
        Socket(0).GetComponent<UpgradeSlotHover>().OnPointerExit(null);
        Require(_drum.BeginShot(out int index) && index == 0, "Could not spend first cartridge");
        _elapsedSinceShot = Time.unscaledTime;
        _step = 2;
    }

    private static void CheckSpentAndReload(RunDirector run)
    {
        if (Time.unscaledTime - _elapsedSinceShot < 0.2f)
        {
            return;
        }

        Require(Icon(0).color.a < 0.55f && Icon(1).transform.localScale.x > 1.1f, "Spent/current cartridges look the same");
        Require(!IsLit(2) && !_hud.GetComponent<StackedUpgradeTooltip>().IsVisible, "Hover state was not cleared");
        run.StartCoroutine(_drum.Reload());
        _step = 3;
    }

    private static void CheckTransfer()
    {
        bool visibleArc = _effects.GetComponentsInChildren<RawImage>().Any(image =>
            image.name == "Comet core" && image.rectTransform.anchoredPosition.y > 28f);
        if (!visibleArc)
        {
            return;
        }

        Require(_drum.Used == 0 && _drum.Profiles[2].Properties.Burst == 2,
            "Reload arc must follow the actual repeat and grant calculation");
        Require(_drum.Profiles[5].Properties.Pierce == 2, "Socket trigger and repeated grant did not apply");
        Capture("transfer");
        _step = 4;
    }

    private static void CheckIntermission(RunDirector run)
    {
        if (!run.AwaitingReward)
        {
            Time.timeScale = 8;
            foreach (Enemy enemy in G.Enemies.ToArray())
            {
                enemy.TakeDamage(99999, Color.white, Vector3.zero);
            }
            return;
        }

        Require(!_hud.gameObject.activeSelf && _effects.GetComponentsInChildren<RawImage>(true).Length == 0,
            "Combat HUD or transfer effects survived opening intermission");
        if (RunUI.Instance.UpgradeScreen.Presentation.Bandolier.Progress < 0.99f)
        {
            return;
        }

        UpgradeSlotHover source = GameObject.Find("Upgrade slot 1").GetComponent<UpgradeSlotHover>();
        source.OnPointerEnter(null);
        RawImage destination = GameObject.Find("Upgrade slot 2").transform.Find("Trigger destination").GetComponent<RawImage>();
        Require(destination.enabled, "Bandolier did not highlight the target");
        Canvas canvas = _hud.GetComponentInParent<Canvas>();
        RectTransform canvasRect = (RectTransform)canvas.transform;
        TooltipView[] views = canvas.GetComponentsInChildren<TooltipView>();
        foreach (TooltipView view in views)
        {
            Vector3 right = view.Rect.TransformPoint(new Vector3(view.Rect.rect.xMax, 0, 0));
            float edge = canvasRect.InverseTransformPoint(right).x;
            Require(edge <= canvasRect.rect.xMin + canvasRect.rect.width * 0.405f, "Tooltip obscures trigger targets");
        }
        Capture("bandolier");
        source.OnPointerExit(null);
        Require(!destination.enabled, "Bandolier did not clear the target");
        Debug.Log("COMBAT_CARTRIDGE_HUD_VALIDATION_PASSED");
        Finish(0);
    }

    private static Transform Socket(int index)
    {
        return _hud.transform.Find("Socket " + (index + 1));
    }

    private static RawImage Icon(int index)
    {
        return Socket(index).Find("Cartridge visual").GetComponent<RawImage>();
    }

    private static bool IsLit(int index)
    {
        return Socket(index).Find("Chamber marker").GetComponent<Image>().color.g > 0.9f;
    }

    private static void Capture(string name)
    {
        const int width = 1280;
        const int height = 720;
        Camera camera = Camera.main;
        Canvas canvas = _hud.GetComponentInParent<Canvas>();
        RenderTexture target = RenderTexture.GetTemporary(width, height, 24);
        Texture2D pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        int originalOrder = canvas.sortingOrder;
        try
        {
            camera.targetTexture = target;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.sortingOrder = 32760;
            canvas.planeDistance = 1f;
            Canvas.ForceUpdateCanvases();
            BandolierUpgradeScreen screen = RunUI.Instance.UpgradeScreen;
            if (screen.IsOpen)
            {
                screen.Presentation.RenderNow(width, height);
                screen.RefreshLayout();
                screen.Tooltips.RefreshPosition();
                Canvas.ForceUpdateCanvases();
            }
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            const string artifacts = ".utmp/Artifacts/combat-cartridge-hud-review";
            Directory.CreateDirectory(artifacts);
            File.WriteAllBytes(artifacts + "/" + name + ".png", pixels.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = originalOrder;
            canvas.worldCamera = null;
            RenderTexture.ReleaseTemporary(target);
            UnityEngine.Object.Destroy(pixels);
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Finish(int code)
    {
        EditorApplication.update -= Tick;
        Time.timeScale = 1f;
        EditorApplication.playModeStateChanged += OnPlayModeChanged;
        EditorApplication.isPlaying = false;

        void OnPlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.playModeStateChanged -= OnPlayModeChanged;
                EditorSettings.enterPlayModeOptionsEnabled = _lastOptionsEnabled;
                EditorSettings.enterPlayModeOptions = _lastOptions;
                EditorApplication.delayCall += () => EditorApplication.Exit(code);
            }
        }
    }
}
