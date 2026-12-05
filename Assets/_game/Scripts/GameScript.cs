using System;
using UnityEngine;

public static class GameScript
{
    private static WaveSettings _settings;

    public static WaveSettings Settings
    {
        get
        {
            if (_settings == null)
            {
                _settings = Resources.Load<WaveSettings>("Enemies/WaveSettings");
                if (_settings == null)
                {
                    throw new InvalidOperationException("Missing Resources/Enemies/WaveSettings asset.");
                }
            }

            return _settings;
        }
    }

    public static int WaveCount => Settings.WaveCount;

    public static float GroupCooldown(int wave, int group)
    {
        return Settings.GetWave(wave).Groups[group].CooldownToNext;
    }

    public static int[][] Round(int number)
    {
        return Array.ConvertAll(Settings.GetWave(number).Groups, group =>
            Array.ConvertAll(group.Enemies, enemy => enemy.Health));
    }
}
