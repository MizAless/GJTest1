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
            if (run.AwaitingReward)
            {
                CompleteStage(run);
            }
            if (run.Victory)
            {
                Require(_mainFights == GameScript.WaveCount, "Main encounters missing.");
                Require(_rewards == GameScript.WaveCount - 1, "Rewards missing or duplicated.");
                Require(_detours > 0 && _services > 0 && run.Economy.Inventory.Coins > 0, "Route did not grant loot or reach services.");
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
        Require(markers.All(marker => marker.GetComponent<Image>().sprite != null), "A node sprite did not import.");
        var available = markers.Where(marker => marker.interactable).ToArray();
        Require(available.Length >= 1 && available.Length <= 2, "Broken or unrestricted route.");
        Button choice = available.FirstOrDefault(marker => marker.name.Contains("\u0434\u043e\u043f\u043e\u043b\u043d\u0438\u0442\u0435\u043b\u044c\u043d\u0430\u044f")) ?? available[0];
        Button locked = markers.First(marker => !marker.interactable);
        locked.onClick.Invoke();
        choice.onClick.Invoke();
        _pendingClick = true;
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
