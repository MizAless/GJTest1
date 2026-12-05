using System;
using System.IO;
using System.Collections.Generic;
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
    private static float _layoutStarted;
    private static CombatCartridgeHudSettings _settings;
    private static float _savedSpacing;
    private static float _iconHeightBeforeAdjustment;
    private static int _spacingProbe;
    private static float _restingBadgeY;
    private static float _restingIconScale;
    private static int _step;
    private static bool _sawEjection;
    private static bool _sawTailFade;
    private static float _ejectionStartY;
    private static RectTransform _ejections;
    private static bool _sawReloadArc;
    private static bool _sawReloadFade;
    private static int _reloadClicks;
    private static float _reloadStarted;
    private static readonly List<Vector2Int> ReloadActions = new List<Vector2Int>();
    private static int _bandolierFadePhase;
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
                    CheckIdleAndHover();
                    break;
                case 2:
                    CheckHoverAndSpend();
                    break;
                case 3:
                    CheckSpentAndReload(run);
                    break;
                case 4:
                    CheckTransfer();
                    break;
                case 5:
                    CheckReloadFlash();
                    break;
                case 6:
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
        _settings = Resources.Load<CombatCartridgeHudSettings>(CombatCartridgeHudSettings.ResourcePath);
        Require(_settings != null, "Cartridge spacing asset is missing");
        _savedSpacing = _settings.CartridgeSpacing;
        SetSpacing(1f);
        _effects = (RectTransform)_hud.transform.Find("Trigger effects");
        _ejections = (RectTransform)_hud.transform.Find("Cartridge ejections");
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
        _drum.Cartridges[0].Rarity = BulletRarity.Rare;
        _drum.Cartridges[1].Rarity = BulletRarity.Epic;
        _drum.Cartridges[2].Rarity = BulletRarity.Legendary;
        _drum.Rebuild();
        _layoutStarted = Time.unscaledTime;
        _step = 1;
    }

    private static void CheckIdleAndHover()
    {
        if (Time.unscaledTime - _layoutStarted < 0.25f)
        {
            return;
        }

        Canvas canvas = _hud.GetComponentInParent<Canvas>();
        RectTransform root = (RectTransform)_hud.transform;
        Rect canvasRect = ((RectTransform)canvas.transform).rect;
        float widthFraction = root.rect.width / canvasRect.width;
        if (!CheckLiveSpacing(widthFraction))
        {
            return;
        }
        Require(Mathf.Abs(widthFraction - 0.125f) < 0.005f, "Incorrect default spacing");
        float oldHeight = Mathf.Min(canvasRect.width * 0.305f / 6f / 0.75f, canvasRect.height * 0.16f);
        Require(Mathf.Abs(Icon(0).rectTransform.rect.height / oldHeight - 1.3f) < 0.02f, "Cartridge size did not grow by 30%");
        Require(Mathf.Abs(Icon(0).color.r / Icon(1).color.r - 1.1f) < 0.01f, "The current cartridge is not 10% brighter");
        Transform badge = Badge(0).transform;
        Image fill = badge.Find("Rarity color").GetComponent<Image>();
        Require(fill.color == AmmoItem.RarityColor(BulletRarity.Rare) && Badge(0).alpha > 0.95f,
            "Badge must display cartridge rarity at rest");
        Require(badge.GetComponent<Image>().color == Color.black
            && fill.rectTransform.offsetMin == Vector2.one && fill.rectTransform.offsetMax == new Vector2(-1, 0),
            "Badge must have a black border on three sides");
        _restingBadgeY = ((RectTransform)badge).anchoredPosition.y;
        _restingIconScale = Icon(0).transform.localScale.x;
        Capture("idle");
        Socket(0).GetComponent<UpgradeSlotHover>().OnPointerEnter(null);
        _layoutStarted = Time.unscaledTime;
        _step = 2;
    }

    private static bool CheckLiveSpacing(float widthFraction)
    {
        if (_spacingProbe == 0)
        {
            _iconHeightBeforeAdjustment = Icon(0).rectTransform.rect.height;
            SetSpacing(1.8f);
            _spacingProbe = 1;
            return false;
        }
        if (_spacingProbe == 1)
        {
            if (Mathf.Abs(widthFraction - 0.225f) >= 0.005f)
            {
                return false;
            }
            Require(Mathf.Approximately(_iconHeightBeforeAdjustment, Icon(0).rectTransform.rect.height),
                "Adjusting spacing resized the cartridge icon");
            SetSpacing(1f);
            _spacingProbe = 2;
            return false;
        }

        return Mathf.Abs(widthFraction - 0.125f) < 0.005f;
    }

    private static void SetSpacing(float value)
    {
        SerializedObject settings = new SerializedObject(_settings);
        settings.FindProperty("_cartridgeSpacing").floatValue = value;
        settings.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void CheckHoverAndSpend()
    {
        if (Time.unscaledTime - _layoutStarted < 0.25f)
        {
            return;
        }
        Require(Icon(0).transform.localScale.x > 1.08f * _restingIconScale, "Hover did not enlarge the cartridge");
        Require(((RectTransform)Badge(0).transform).anchoredPosition.y > _restingBadgeY + 10f
            && Badge(0).alpha < 0.05f, "Rarity badge did not hide upward on hover");
        Require(_hud.GetComponentsInChildren<UpgradeSlotHover>().Length == 6, "Expected six cartridges");
        Require(Icon(0).texture is RenderTexture && Icon(0).texture == Icon(2).texture,
            "The HUD must reuse the prefab-rendered icon per archetype");
        Require(_hud.GetComponent<StackedUpgradeTooltip>().HasModule, "HUD tooltip did not show both ammo and module");
        Require(IsLit(1) && IsLit(2) && IsLit(5) && !IsLit(3), "Hover targets differ from reload and socket triggers");
        Require(_effects.childCount == 0, "Equipment rebuild replayed reload effects");
        Capture("hover");
        Socket(0).GetComponent<UpgradeSlotHover>().OnPointerExit(null);
        RectTransform origin = Icon(0).rectTransform;
        _ejectionStartY = _ejections.InverseTransformPoint(origin.TransformPoint(origin.rect.center)).y;
        Require(_drum.BeginShot(out int index) && index == 0, "Could not spend first cartridge");
        _elapsedSinceShot = Time.time;
        Time.timeScale = 0.35f;
        _step = 3;
    }

    private static void CheckSpentAndReload(RunDirector run)
    {
        RectTransform spent = (RectTransform)Socket(0);
        RectTransform next = (RectTransform)Socket(1);
        CanvasGroup returning = spent.GetComponent<CanvasGroup>();
        _sawTailFade |= returning.alpha > 0f && returning.alpha < 1f;
        RawImage ejected = _ejections.GetComponentInChildren<RawImage>();
        if (ejected != null)
        {
            Require(!ejected.raycastTarget && ejected.color.a == 1f,
                "The falling cartridge must stay opaque and non-interactive");
            if (!_sawEjection && ejected.rectTransform.anchoredPosition.y > _ejectionStartY + 4f)
            {
                _sawEjection = true;
                Capture("ejection");
            }
        }
        // Rotation advances on the scaled clock, including when a capture stalls a frame.
        if (Time.time - _elapsedSinceShot < 0.19f)
        {
            return;
        }

        Time.timeScale = 1f;
        Require(_sawEjection && _sawTailFade, "Expected a physical ejection and simultaneous fade at the tail");
        Require(Mathf.Approximately(spent.anchorMin.x, 5f / 6f)
            && Mathf.Abs(next.anchorMin.x) < 0.0001f && Mathf.Approximately(returning.alpha, 1f),
            "The cartridge row did not wrap to the left");
        Require(Icon(0).color.a < 0.55f && Icon(1).transform.localScale.x > 1.1f, "Spent/current cartridges look the same");
        Require(!IsLit(2) && !_hud.GetComponent<StackedUpgradeTooltip>().IsVisible, "Hover state was not cleared");
        Require(Badge(0).alpha > 0.45f, "Rarity badge did not return after hover");
        Capture("spent");
        _reloadStarted = Time.time;
        _drum.ReloadTransferred += RecordReloadAction;
        GameAudio.Played += RecordAudio;
        run.StartCoroutine(_drum.Reload());
        Require(_drum.IsReloading && ReloadActions.Count == 1
            && _drum.Profiles[1].Properties.Burst == 1 && _drum.Profiles[2].Properties.Burst == 0,
            "Reload must start with the first grant, then wait for the next step");
        _step = 4;
    }

    private static void RecordAudio(SoundCue cue)
    {
        if (cue == SoundCue.ReloadClose)
        {
            _reloadClicks++;
        }
    }

    private static void RecordReloadAction(int source, int target, float time)
    {
        if (ReloadActions.Count == 0)
        {
            Require(Mathf.Abs(time - 1f / 7f) < 0.01f, "Reload did not divide its duration into seven equal steps");
        }
        ReloadActions.Add(new Vector2Int(source, target));
    }

    private static void CheckTransfer()
    {
        if (_drum.IsReloading)
        {
            Require(_reloadClicks == 0, "The closing click played before reload finished");
            float alpha = Icon(0).color.a;
            _sawReloadFade |= alpha > 0.58f && alpha < 0.98f;
            if (!_sawReloadArc && _effects.GetComponentsInChildren<RawImage>().Any(image => image.name == "Comet core"))
            {
                _sawReloadArc = true;
                Capture("transfer");
            }
            return;
        }

        Require(_ejections.GetComponentsInChildren<RawImage>(true).Length == 0,
            "The ejected cartridge did not leave the screen and clean up");
        _drum.ReloadTransferred -= RecordReloadAction;
        GameAudio.Played -= RecordAudio;
        Require(_sawReloadFade && _reloadClicks == 1,
            "Expected a gradual opacity recovery and exactly one closing click");
        Require(_sawReloadArc && Time.time - _reloadStarted >= 1f, "Triggers did not animate during the reload");
        Vector2Int[] expected =
        {
            new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(0, 5), new Vector2Int(1, 0),
            new Vector2Int(0, 1), new Vector2Int(0, 2), new Vector2Int(0, 5)
        };
        Require(ReloadActions.SequenceEqual(expected), "Reload actions ran out of order");
        Require(_drum.Used == 0 && _drum.Profiles[2].Properties.Burst == 2,
            "Reload did not finish with the actual repeat and grant calculation");
        Require(_drum.Profiles[5].Properties.Pierce == 2, "Socket trigger and repeated grant did not apply");
        Require(Mathf.Approximately(((RectTransform)Socket(0)).anchorMin.x, 0f), "Reload did not reset the visible row");
        _step = 5;
    }

    private static void CheckReloadFlash()
    {
        RawImage unusedHalo = Socket(4).Find("Cartridge motion/Cartridge highlight").GetComponent<RawImage>();
        if (!unusedHalo.enabled)
        {
            return;
        }

        Require(Enumerable.Range(0, _drum.MaxBullets).All(index =>
            Socket(index).Find("Cartridge motion/Cartridge highlight").GetComponent<RawImage>().enabled),
            "Reload completion did not flash every cartridge");
        Capture("reload-finish");
        _step = 6;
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
        RawImage destination = GameObject.Find("Upgrade slot 2").transform.Find("Trigger destination").GetComponent<RawImage>();
        if (_bandolierFadePhase == 0)
        {
            source.OnPointerEnter(null);
            Require(!destination.enabled && destination.color.a == 0f, "Highlight must start transparent");
            _bandolierFadePhase = 1;
            return;
        }
        if (_bandolierFadePhase == 2)
        {
            if (!destination.enabled)
            {
                Require(destination.color.a == 0f, "Highlight did not fade to transparent");
                Debug.Log("COMBAT_CARTRIDGE_HUD_VALIDATION_PASSED");
                Finish(0);
            }
            return;
        }
        if (!Mathf.Approximately(destination.color.a, 0.15f))
        {
            return;
        }
        Require(destination.enabled, "Target highlight is not visible");
        Canvas canvas = _hud.GetComponentInParent<Canvas>();
        RectTransform canvasRect = (RectTransform)canvas.transform;
        TooltipView[] views = canvas.GetComponentsInChildren<TooltipView>();
        foreach (TooltipView view in views)
        {
            Vector3 right = view.Rect.TransformPoint(new Vector3(view.Rect.rect.xMax, 0, 0));
            float edge = canvasRect.InverseTransformPoint(right).x;
            Require(edge <= canvasRect.rect.xMax, "Tooltip extends beyond the canvas");
        }
        Capture("bandolier");
        source.OnPointerExit(null);
        Require(destination.enabled && destination.color.a > 0f, "Highlight disappeared immediately");
        _bandolierFadePhase = 2;
    }

    private static Transform Socket(int index)
    {
        return _hud.transform.Find("Socket " + (index + 1));
    }

    private static RawImage Icon(int index)
    {
        return Socket(index).Find("Cartridge motion/Cartridge visual").GetComponent<RawImage>();
    }

    private static CanvasGroup Badge(int index)
    {
        return Socket(index).Find("Cartridge motion/Rarity badge").GetComponent<CanvasGroup>();
    }

    private static bool IsLit(int index)
    {
        RawImage highlight = Socket(index).Find("Cartridge motion/Trigger destination").GetComponent<RawImage>();
        return highlight.enabled && Mathf.Approximately(highlight.color.a, 0.15f);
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
            const string artifacts = ".utmp/Artifacts/combat-cartridge-hud-slider";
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
        if (_settings != null)
        {
            SetSpacing(_savedSpacing);
        }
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
