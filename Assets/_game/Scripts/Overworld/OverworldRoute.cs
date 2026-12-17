using System.Collections.Generic;

internal enum RouteActivity
{
    Battle,
    FastBattle,
    EliteBattle,
    Boss,
    Rewards,
    Shop,
    Craft,
    Campfire
}

internal sealed class OverworldRoute
{
    internal sealed class Node
    {
        public readonly RouteActivity Activity;
        public readonly int Wave;
        public readonly int Column;
        public readonly int Lane;
        public readonly bool OptionalBattle;
        public readonly List<Node> Next = new List<Node>();

        public Node(RouteActivity activity, int wave, int column, int lane, bool optionalBattle)
        {
            Activity = activity;
            Wave = wave;
            Column = column;
            Lane = lane;
            OptionalBattle = optionalBattle;
        }
    }

    private readonly System.Random _random;
    public readonly List<Node> Nodes = new List<Node>();
    public Node First => Nodes[0];
    public int LastColumn { get; private set; }

    public OverworldRoute(int seed)
    {
        _random = new System.Random(seed);
        var previous = new List<Node>();
        const int earlyCampfire = 2;
        int lateCampfire = GameScript.WaveCount - _random.Next(1, 3);
        int shortLeg = _random.Next(1, GameScript.WaveCount);
        for (int wave = 1; wave <= GameScript.WaveCount; wave++)
        {
            bool final = wave == GameScript.WaveCount;
            RouteActivity battle = final ? RouteActivity.Boss : RouteActivity.Battle;
            if (wave > 1 && !final)
            {
                battle = RandomBattle();
            }

            Node encounter = Add(battle, wave);
            Connect(previous, encounter);
            if (final)
            {
                break;
            }

            LastColumn++;
            bool campfire = wave == earlyCampfire || wave == lateCampfire;
            previous = new List<Node> { encounter };
            bool extraBattle = wave != shortLeg;
            bool battleFirst = wave > 1 && extraBattle && _random.Next(2) == 0;
            if (battleFirst)
            {
                previous = AddBattleChoices(previous, wave);
            }

            if (wave == 1)
            {
                previous = AddChoices(previous, wave, new List<RouteActivity> { RouteActivity.Rewards },
                    optionalBattle: false);
            }
            else
            {
                previous = AddIntermission(previous, wave, campfire);
            }
            if (extraBattle && !battleFirst)
            {
                previous = AddBattleChoices(previous, wave);
            }
        }
    }

    private List<Node> AddIntermission(List<Node> sources, int wave, bool campfire)
    {
        var upgrades = new List<RouteActivity>();
        foreach (WaveSettings.IntermissionStage stage in GameScript.Settings.GetWave(wave).StagesAfterWave)
        {
            RouteActivity activity = Service(stage);
            if (!upgrades.Contains(activity))
            {
                upgrades.Add(activity);
            }
        }

        if (upgrades.Count == 0)
        {
            return sources;
        }

        var choices = new List<RouteActivity>();
        if (campfire)
        {
            choices.Add(RouteActivity.Campfire);
        }

        int targetCount = System.Math.Min(upgrades.Count + choices.Count, _random.Next(2, 4));
        while (choices.Count < targetCount)
        {
            choices.Add(TakeRandomUpgrade(upgrades));
        }

        return AddChoices(sources, wave, choices, optionalBattle: false);
    }

    private List<Node> AddBattleChoices(List<Node> sources, int wave)
    {
        return AddChoices(sources, wave, new List<RouteActivity> { RandomBattle() }, optionalBattle: true);
    }

    private List<Node> AddChoices(List<Node> sources, int wave, List<RouteActivity> choices, bool optionalBattle)
    {
        var exits = new List<Node>();
        int laneDirection = _random.Next(2) == 0 ? -1 : 1;
        for (int index = 0; index < choices.Count; index++)
        {
            int lane = GetLane(index, choices.Count) * laneDirection;
            Node branch = Add(choices[index], wave, lane, optionalBattle);
            Connect(sources, branch);
            exits.Add(branch);
        }
        LastColumn++;
        return exits;
    }

    private RouteActivity RandomBattle()
    {
        return (RouteActivity)_random.Next(3);
    }

    private RouteActivity TakeRandomUpgrade(List<RouteActivity> upgrades)
    {
        int index = _random.Next(upgrades.Count);
        RouteActivity activity = upgrades[index];
        upgrades.RemoveAt(index);
        return activity;
    }

    private static int GetLane(int index, int count)
    {
        switch (count)
        {
            case 1: return 0;
            case 2: return index * 2 - 1;
            default: return index - 1;
        }
    }

    private static void Connect(List<Node> sources, Node target)
    {
        foreach (Node source in sources)
        {
            source.Next.Add(target);
        }
    }

    private static RouteActivity Service(WaveSettings.IntermissionStage stage)
    {
        switch (stage)
        {
            case WaveSettings.IntermissionStage.Shop:
                return RouteActivity.Shop;
            case WaveSettings.IntermissionStage.Craft:
                return RouteActivity.Craft;
            default:
                return RouteActivity.Rewards;
        }
    }

    private Node Add(RouteActivity activity, int wave, int lane = 0, bool optionalBattle = false)
    {
        var node = new Node(activity, wave, LastColumn, lane, optionalBattle);
        Nodes.Add(node);
        return node;
    }
}
