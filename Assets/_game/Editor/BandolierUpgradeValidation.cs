using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class BandolierUpgradeValidation
{
    private static double _started;
    private static float _phaseStarted;
    private static int _phase;
    private static AmmoItem _expectedReward;
    private static AmmoItem _beforeConfirmation;
    private static BandolierUpgradeScreen _screen;
    private static bool _originalOptionsEnabled;
    private static EnterPlayModeOptions _originalOptions;
    private static string _artifactFolder;
    private static int _exitCode;

    public static void Run()
    {
        _artifactFolder = ".utmp/Artifacts/upgrade-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        _originalOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
        _originalOptions = EditorSettings.enterPlayModeOptions;
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        _started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            EditorApplication.QueuePlayerLoopUpdate();
            Require(EditorApplication.timeSinceStartup - _started < 180, "Upgrade test timed out at phase " + _phase + ", run phase: " + RunDirector.Instance?.Phase);
            if (!Application.isPlaying)
            {
                return;
            }
            if (EditorApplication.isPaused)
            {
                EditorApplication.isPaused = false;
                return;
            }
            RunDirector run = RunDirector.Instance;
            if (run == null || run.Shooter == null || RunUI.Instance == null)
            {
                return;
            }
            _screen = RunUI.Instance.UpgradeScreen;
            if (_phase == 0)
            {
                if (run.Phase == RunPhase.Overworld)
                {
                    // Enter the regular reward stage without depending on the randomly generated route.
                    var stage = typeof(RunDirector).GetMethod("PlayRouteStage", BindingFlags.Instance | BindingFlags.NonPublic);
                    IEnumerator rewards = (IEnumerator)stage.Invoke(run, new object[] { WaveSettings.IntermissionStage.Rewards });
                    run.StopAllCoroutines();
                    typeof(RunDirector).GetProperty(nameof(RunDirector.Round)).SetValue(run, 1);
                    GameObject.Find("Overworld")?.SetActive(false);
                    run.StartCoroutine(rewards);
                    return;
                }
                if (!run.AwaitingReward)
                {
                    Time.timeScale = 8;
                    foreach (Enemy enemy in G.Enemies.ToArray())
                    {
                        enemy.TakeDamage(99999, Color.white, Vector3.zero);
                    }
                    return;
                }
                Require(!run.ChoosingModule && _screen.IsOpen && Time.timeScale == 0, "Expected paused bullet upgrade stage");
                Require(_screen.Presentation.ChestLayout, "Cartridge stage did not open the chest layout");
                Require(Resources.Load<Sprite>("Upgrades/RewardChestBase") != null
                    && Resources.Load<Sprite>("Upgrades/RewardChestLid") != null, "Chest sprites failed to import");
                _phaseStarted = Time.unscaledTime;
                _phase = 1;
            }
            else if (_phase == 1 && Time.unscaledTime - _phaseStarted > 1.8f)
            {
                Require(_screen.Presentation.Bandolier.Progress > 0.99f, "Bandolier did not unroll while paused");
                Vector2 left = _screen.Presentation.OfferViewportPosition(0);
                Vector2 center = _screen.Presentation.OfferViewportPosition(1);
                Vector2 right = _screen.Presentation.OfferViewportPosition(2);
                Require(left.x < center.x && center.x < right.x
                    && left.y > UpgradePresentation.ChestMouth.y && right.y > UpgradePresentation.ChestMouth.y
                    && _screen.Presentation.SlotViewportPosition(0).y < UpgradePresentation.ChestMouth.y,
                    "Cartridges and bandolier did not settle on opposite sides of the chest");
                Require(GameObject.Find("Upgrade offer 1").GetComponent<Button>().IsInteractable(),
                    "Offer was not clickable after revealing");
                Capture("upgrades-bullets.png");
                AmmoItem first = run.Drum.Cartridges[0];
                AmmoItem module = run.Drum.Sockets[0];
                Click("Upgrade slot 1");
                Click("Upgrade slot 2");
                Require(ReferenceEquals(run.Drum.Cartridges[1], first), "Two slot clicks did not swap cartridges");
                Require(ReferenceEquals(run.Drum.Sockets[0], module), "Module moved with a cartridge");
                Click("Upgrade slot 1");
                _phaseStarted = Time.unscaledTime;
                _phase = 2;
            }
            else if (_phase == 2 && Time.unscaledTime - _phaseStarted > 0.35f)
            {
                Transform cartridge = _screen.Presentation.Bandolier.GetCartridge(0);
                Require(cartridge.localPosition.y > 1.5f, "Selected cartridge did not lift out of the loop");
                Capture("upgrades-picked-cartridge.png");
                _screen.Selection.Reset();
                Click("Upgrade offer 1");
                _phaseStarted = Time.unscaledTime;
                _phase = 3;
            }
            else if (_phase == 3 && Time.unscaledTime - _phaseStarted > 0.35f)
            {
                var properties = new MaterialPropertyBlock();
                _screen.Presentation.transform.Find("Offer visual 0").GetComponent<CartridgeVisual>().Casing.GetPropertyBlock(properties);
                Require(properties.GetFloat("_SpinAmount") > 0.8f, "Selected offer has no animated surface spin");
                _beforeConfirmation = run.Drum.Cartridges[2];
                Click("Upgrade slot 3");
                Require(_screen.Selection.AwaitingConfirmation, "Offer-first selection did not request confirmation");
                Require(ReferenceEquals(run.Drum.Cartridges[2], _beforeConfirmation), "Replacement happened before confirmation");
                Capture("upgrades-confirmation.png");
                Click("Cancel replacement");
                Require(ReferenceEquals(run.Drum.Cartridges[2], _beforeConfirmation), "Cancel changed the drum");
                Click("Upgrade slot 1");
                _expectedReward = run.Offers[1];
                Click("Upgrade offer 2");
                Require(_screen.Selection.AwaitingConfirmation, "Slot-first selection did not request confirmation");
                Click("Confirm replacement");
                Require(ReferenceEquals(run.Drum.Cartridges[0], _expectedReward), "Bullet reward not installed");
                Require(run.AwaitingReward && run.ChoosingModule && _screen.IsOpen && Time.timeScale == 0,
                    "Bullet confirmation closed the upgrade screen or resumed combat");
                Require(_screen.Presentation.ChestLayout && _screen.Presentation.OfferReveal(0) == 0,
                    "Module stage did not replay the chest reveal");
                Require(!GameObject.Find("Upgrade offer 1").GetComponent<Button>().IsInteractable(),
                    "A module was clickable before appearing");
                Require(_screen.Presentation.Bandolier.Progress > 0.99f, "Module stage restarted the opening animation");
                AmmoItem installed = run.Drum.Cartridges[0];
                Click("Upgrade slot 1");
                Click("Upgrade slot 4");
                Require(ReferenceEquals(run.Drum.Cartridges[3], installed), "Rearranging became locked in module stage");
                _phaseStarted = Time.unscaledTime;
                _phase = 4;
            }
            else if (_phase == 4 && Time.unscaledTime - _phaseStarted > 1f)
            {
                Transform moduleVisual = _screen.Presentation.transform.Find("Offer module 0");
                Vector2 moduleViewport = _screen.Presentation.Camera.WorldToViewportPoint(moduleVisual.position);
                Require(moduleVisual.gameObject.activeSelf && moduleViewport.y > UpgradePresentation.ChestMouth.y,
                    "Module did not rise above the chest");
                Require(GameObject.Find("Upgrade offer 1").GetComponent<Button>().IsInteractable(),
                    "Module did not become clickable after the reveal");
                Capture("upgrades-modules.png");
                int moduleSlot = Array.FindIndex(run.Drum.Sockets, item => item != null);
                GameObject.Find("Upgrade slot " + (moduleSlot + 1)).GetComponent<UpgradeSlotHover>()
                    .OnPointerEnter(new PointerEventData(EventSystem.current) { position = Input.mousePosition });
                Require(_screen.Tooltips.HasModule, "Slot did not show a separate module tooltip");
                Capture("upgrades-stacked-tooltips.png");
                _screen.Tooltips.HideAll();
                _expectedReward = run.Offers[0];
                Click("Upgrade offer 1");
                Click("Upgrade slot 5");
                _screen.Selection.SelectSlot(1);
                Require(_screen.Selection.Slot == 4, "Confirmation allowed selecting another slot");
                Vector2 slotBeforeCompletion = _screen.Presentation.SlotViewportPosition(4);
                Click("Confirm replacement");
                Require(ReferenceEquals(run.Drum.Sockets[4], _expectedReward), "Module reward not installed");
                Require(run.RewardsComplete && run.AwaitingReward && _screen.IsOpen && Time.timeScale == 0,
                    "Both rewards must leave intermission open");
                Require(_screen.Presentation.ChestLayout
                    && Vector2.Distance(slotBeforeCompletion, _screen.Presentation.SlotViewportPosition(4)) < 0.001f,
                    "Completed rewards moved the bandolier");
                Require(GameObject.Find("Reward chest") != null && GameObject.Find("Rewards complete") != null
                    && GameObject.Find("Upgrade offer 1") == null && !moduleVisual.gameObject.activeSelf,
                    "Completed rewards did not show an empty chest and completion text");
                Capture("upgrades-complete.png");
                while (run.AwaitingReward)
                {
                    Click("Next wave");
                }
                Require(!run.AwaitingReward && !_screen.IsOpen, "Continuing did not close intermission");
                Require(!run.SwapRewardCartridges(0, 1), "Rearranging is allowed outside the upgrade screen");
                Debug.Log("BANDOLIER_UPGRADE_VALIDATION_PASSED: unscaled unroll, lift, swaps, spin, both selection orders, cancel, confirmation, stages and stacked tooltips");
                Finish();
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Finish(1);
        }
    }

    private static void Click(string name)
    {
        GameObject.Find(name).GetComponent<Button>().onClick.Invoke();
    }

    private static void Capture(string name)
    {
        Canvas canvas = GameObject.Find("Run interface").GetComponent<Canvas>();
        Camera camera = Camera.main;
        var texture = new RenderTexture(1280, 720, 24);
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camera;
        canvas.planeDistance = 1;
        camera.targetTexture = texture;
        int originalMask = camera.cullingMask;
        // The covered arena disables camera layers. Include the canvas temporarily for offscreen capture.
        const int captureLayer = 31;
        Transform[] canvasNodes = canvas.GetComponentsInChildren<Transform>(true);
        int[] originalLayers = canvasNodes.Select(node => node.gameObject.layer).ToArray();
        foreach (Transform node in canvasNodes)
        {
            node.gameObject.layer = captureLayer;
        }
        camera.cullingMask = 1 << captureLayer;
        Canvas.ForceUpdateCanvases();
        // Capture uses a different framebuffer from the editor's Game View.
        _screen.Presentation.RenderNow(1280, 720);
        _screen.RefreshLayout();
        _screen.Tooltips.RefreshPosition();
        Canvas.ForceUpdateCanvases();
        _screen.Tooltips.RefreshPosition();
        Debug.Log("UPGRADE_CAPTURE: " + name + " cameraAspect=" + _screen.Presentation.Camera.aspect
            + " canvas=" + ((RectTransform)canvas.transform).rect.size
            + " stage=" + _screen.Presentation.Bandolier.transform.localScale);
        Require(Mathf.Abs(_screen.Presentation.Camera.aspect - 1280f / 720) < 0.001f,
            "Capture changed the presentation aspect ratio");
        camera.Render();
        RenderTexture.active = texture;
        var capture = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        capture.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        capture.Apply();
        Directory.CreateDirectory(_artifactFolder);
        File.WriteAllBytes(_artifactFolder + "/" + name, capture.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        camera.cullingMask = originalMask;
        for (int index = 0; index < canvasNodes.Length; index++)
        {
            canvasNodes[index].gameObject.layer = originalLayers[index];
        }
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        UnityEngine.Object.Destroy(capture);
        UnityEngine.Object.Destroy(texture);
    }

    private static void Finish(int exitCode = 0)
    {
        _exitCode = exitCode;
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
        EditorSettings.enterPlayModeOptionsEnabled = _originalOptionsEnabled;
        EditorSettings.enterPlayModeOptions = _originalOptions;
        EditorApplication.delayCall += () => EditorApplication.Exit(_exitCode);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
