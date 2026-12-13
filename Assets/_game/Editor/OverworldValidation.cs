using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class OverworldValidation
{
    private static double _deadline;
    private static int _mainFights;
    private static int _detours;
    private static int _rewards;
    private static int _services;
    private static int _campfires;
    private static int _lastBattle;
    private static RunPhase? _observed;
    private static bool _pendingClick;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/_game/Scenes/Game.unity");
        EditorSettings.enterPlayModeOptionsEnabled = true;
        EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
        _deadline = EditorApplication.timeSinceStartup + 110;
        EditorApplication.update += Tick;
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            Require(EditorApplication.timeSinceStartup < _deadline, "Timed out.");
            EditorApplication.QueuePlayerLoopUpdate();
            RunDirector run = RunDirector.Instance;
            if (!Application.isPlaying || run == null || RunUI.Instance == null)
            {
                return;
            }

            if (_observed != run.Phase)
            {
                _observed = run.Phase;
                _pendingClick = false;
                ObservePhase(run);
            }

            if (run.Phase == RunPhase.Overworld && !_pendingClick)
            {
                SelectDestination();
            }
            if (run.Phase == RunPhase.Combat)
            {
                typeof(RunDirector).GetField("_skipWaveRequested", BindingFlags.Instance | BindingFlags.NonPublic)
                    .SetValue(run, true);
            }
            if (run.Phase == RunPhase.Campfire && GameObject.Find("Campfire screen") != null && !_pendingClick)
            {
                CompleteCampfire(run);
            }
            if (run.AwaitingReward)
            {
                CompleteStage(run);
            }
            if (run.Victory)
            {
                Require(_mainFights == GameScript.WaveCount, "Main encounters missing.");
                Require(_campfires == 2, "Campfires missing.");
                Require(_rewards <= GameScript.WaveCount - 1, "Rewards duplicated.");
                Require(_mainFights + _detours == 2 * (_rewards + _services + _campfires),
                    "Expected twice as many encounters as upgrade or campfire stops.");
                Require(run.Economy.Inventory.Coins > 0, "Route did not grant loot.");
                Debug.Log($"OVERWORLD_PASSED main={_mainFights} detours={_detours} rewards={_rewards} services={_services}");
                Exit(0);
            }
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            Exit(1);
        }
    }

    private static void ObservePhase(RunDirector run)
    {
        if (run.Phase == RunPhase.Combat)
        {
            if (_lastBattle == run.Round)
            {
                _detours++;
            }
            else
            {
                Require(run.Round == _lastBattle + 1, "Primary progression advanced incorrectly.");
                _mainFights++;
                if (run.Round == 1)
                {
                    Require(run.PlayerHealth.TryTakeDamage(45), "Cannot arrange campfire injury.");
                }
                _lastBattle = run.Round;
            }
        }
        if (run.Phase == RunPhase.Overworld)
        {
            Require(Time.timeScale == 0 && !run.Coins.IsCollecting, "Map opened before the fight or payout ended.");
        }
        if (run.AwaitingReward)
        {
            if (run.CurrentStage == WaveSettings.IntermissionStage.Rewards)
            {
                _rewards++;
            }
            else
            {
                _services++;
            }
        }
    }

    private static void SelectDestination()
    {
        Transform map = GameObject.Find("Overworld")?.transform;
        if (map == null)
        {
            return;
        }
        Button[] markers = map.GetComponentsInChildren<Button>();
        if (_mainFights == 0)
        {
            Require(map.Find("Map/Fog of war").gameObject.activeSelf, "Fog must cover the initial distant route.");
            Require(markers.Length < map.GetComponentsInChildren<Button>(true).Length,
                "Distant nodes must be hidden behind fog.");
            GameObject unknown = GameObject.Find("Unknown node");
            Require(unknown != null && unknown.GetComponent<Image>().sprite != null
                && unknown.GetComponent<Button>() == null, "Frontier node must have anonymous noninteractive art.");
            Require(map.Find("Map/Frontier trails").GetComponentsInChildren<Image>().Length > 0,
                "Expected a visible trail leading into the fog.");
        }
        Require(markers.All(marker => marker.GetComponent<Image>().sprite != null), "A node sprite did not import.");
        var available = markers.Where(marker => marker.interactable).ToArray();
        Require(available.Length >= 1 && available.Length <= 3, "Broken or unrestricted route.");
        if (_mainFights > 0)
        {
            Require(map.GetComponentsInChildren<Image>().Any(image => image.name == "Completed" && image.enabled && image.sprite != null),
                "A completed node is missing its marker.");
        }

        bool campfireAvailable = available.Any(marker => marker.name == "Костёр");
        if (campfireAvailable)
        {
            Require(available.Length >= 2 && available.All(marker => !marker.name.StartsWith("Бой")),
                "A campfire should compete with upgrades instead of a direct route to battle.");
        }

        Button choice = available.FirstOrDefault(marker => marker.name == "\u041a\u043e\u0441\u0442\u0451\u0440")
            ?? available.FirstOrDefault(marker => marker.name.Contains("\u0434\u043e\u043f\u043e\u043b\u043d\u0438\u0442\u0435\u043b\u044c\u043d\u0430\u044f")) ?? available[0];
        Button locked = markers.First(marker => !marker.interactable);
        locked.onClick.Invoke();
        choice.onClick.Invoke();
        _pendingClick = true;
    }

    private static void CompleteCampfire(RunDirector run)
    {
        _campfires++;
        _pendingClick = true;
        GameObject panel = GameObject.Find("Campfire screen");
        Button[] buttons = panel.GetComponentsInChildren<Button>();
        Button confirm = buttons.Single(button => button.name == "Confirm sacrifice");
        Button first = buttons.Single(button => button.name == "Campfire slot 1");
        if (_campfires == 1)
        {
            AmmoItem oldCartridge = run.Drum.Cartridges[0];
            AmmoItem module = run.Drum.Sockets[0];
            float expected = Mathf.Min(run.PlayerHealth.MaximumHealth,
                run.PlayerHealth.Health + 20 * ((int)oldCartridge.Rarity + 1));
            Require(first.interactable && !confirm.interactable, "Campfire did not require a cartridge selection.");
            first.onClick.Invoke();
            confirm.onClick.Invoke();
            Require(Mathf.Approximately(run.PlayerHealth.Health, expected), "Incorrect campfire healing.");
            AmmoItem replacement = run.Drum.Cartridges[0];
            Require(replacement != oldCartridge && replacement.Rarity == BulletRarity.Common
                && replacement.Archetype == null && replacement.Trigger == AmmoTrigger.None
                && run.Drum.Sockets[0] == module, "Invalid replacement cartridge or lost socket module.");
            confirm.onClick.Invoke();
            Require(run.Drum.Cartridges[0] == replacement, "A second sacrifice was allowed.");
        }

        buttons.Single(button => button.name == "Back to map").onClick.Invoke();
    }

    private static void CompleteStage(RunDirector run)
    {
        if (!run.RewardsComplete)
        {
            Require(!run.ContinueAfterRewards(), "Mandatory rewards were skipped.");
            run.Choose(0, 0);
            run.Choose(0, 0);
        }
        Require(run.ContinueAfterRewards(), "Cannot return to the route from the stage.");
    }

    private static void Require(bool expected, string message)
    {
        if (!expected)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void Exit(int status)
    {
        EditorApplication.update -= Tick;
        EditorApplication.Exit(status);
    }
}
