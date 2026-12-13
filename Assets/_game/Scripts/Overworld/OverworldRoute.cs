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
        int earlyCampfire = _random.Next(1, 3);
        int lateCampfire = GameScript.WaveCount - _random.Next(1, 3);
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
            previous = AddIntermission(encounter, wave, campfire);
        }
    }

    private List<Node> AddIntermission(Node encounter, int wave, bool campfire)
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
            return new List<Node> { encounter };
        }

        RouteActivity? shared = null;
        if (!campfire && upgrades.Count > 1)
        {
            int service = upgrades.FindIndex(activity => activity != RouteActivity.Rewards);
            if (upgrades.Count > 2 && _random.Next(2) == 0)
            {
                service = upgrades.FindLastIndex(activity => activity != RouteActivity.Rewards);
            }
            shared = upgrades[service];
            upgrades.RemoveAt(service);
        }

        Node fork = encounter;
        if (shared.HasValue && _random.Next(2) == 0)
        {
            fork = Add(shared.Value, wave);
            encounter.Next.Add(fork);
            LastColumn++;
            shared = null;
        }

        RouteActivity risk = _random.Next(2) == 0 ? RouteActivity.FastBattle : RouteActivity.EliteBattle;
        var choices = new List<RouteActivity> { campfire ? RouteActivity.Campfire : risk };
        choices.Add(TakeRandomUpgrade(upgrades));
        if (upgrades.Count > 0 && _random.Next(2) == 0)
        {
            choices.Add(TakeRandomUpgrade(upgrades));
        }

        var exits = new List<Node>();
        int laneDirection = _random.Next(2) == 0 ? -1 : 1;
        for (int index = 0; index < choices.Count; index++)
        {
            RouteActivity activity = choices[index];
            int lane = GetLane(index, choices.Count) * laneDirection;
            bool extraBattle = activity == risk;
            Node branch = Add(activity, wave, lane, extraBattle);
            fork.Next.Add(branch);
            exits.Add(branch);
        }
        LastColumn++;

        if (upgrades.Count > 0 && _random.Next(2) == 0)
        {
            int longerPath = campfire ? _random.Next(1, exits.Count) : 0;
            Node branch = exits[longerPath];
            Node extra = Add(TakeRandomUpgrade(upgrades), wave, branch.Lane);
            branch.Next.Add(extra);
            exits[longerPath] = extra;
            LastColumn++;
        }

        if (shared.HasValue)
        {
            Node join = Add(shared.Value, wave);
            Connect(exits, join);
            LastColumn++;
            return new List<Node> { join };
        }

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
        return count == 2 ? index * 2 - 1 : index - 1;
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
