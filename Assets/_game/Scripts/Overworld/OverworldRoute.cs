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
        Node previous = null;
        Node campfire = null;
        for (int wave = 1; wave <= GameScript.WaveCount; wave++)
        {
            bool final = wave == GameScript.WaveCount;
            RouteActivity battle = RouteActivity.Battle;
            if (final)
            {
                battle = RouteActivity.Boss;
            }
            else if (wave > 1)
            {
                battle = (RouteActivity)_random.Next(3);
            }

            Node encounter = Add(battle, wave);
            previous?.Next.Add(encounter);
            campfire?.Next.Add(encounter);
            campfire = null;
            if (final)
            {
                break;
            }

            LastColumn++;
            previous = AddIntermission(encounter, wave);
            if (wave % 2 == 0)
            {
                campfire = Add(RouteActivity.Campfire, wave, 1);
                previous.Next.Add(campfire);
                LastColumn++;
            }
        }
    }

    private Node AddIntermission(Node previous, int wave)
    {
        var stages = new List<WaveSettings.IntermissionStage>(GameScript.Settings.GetWave(wave).StagesAfterWave);
        if (stages.Remove(WaveSettings.IntermissionStage.Rewards))
        {
            Node rewards = Add(RouteActivity.Rewards, wave);
            previous.Next.Add(rewards);
            previous = rewards;
            LastColumn++;
        }

        if (stages.Count == 0)
        {
            return previous;
        }

        bool twoServices = stages.Contains(WaveSettings.IntermissionStage.Shop)
            && stages.Contains(WaveSettings.IntermissionStage.Craft);
        bool shopFirst = !twoServices || _random.Next(2) == 0;
        RouteActivity destination = Service(stages[0]);
        RouteActivity alternative = RouteActivity.Craft;
        if (twoServices)
        {
            destination = shopFirst ? RouteActivity.Shop : RouteActivity.Craft;
            alternative = shopFirst ? RouteActivity.Craft : RouteActivity.Shop;
        }

        int battleLane = _random.Next(2) == 0 ? -1 : 1;
        RouteActivity risk = _random.Next(2) == 0 ? RouteActivity.FastBattle : RouteActivity.EliteBattle;
        Node detour = Add(risk, wave, battleLane, true);
        previous.Next.Add(detour);
        Node service = twoServices ? Add(alternative, wave, -battleLane) : null;

        LastColumn++;
        Node join = Add(destination, wave);
        LastColumn++;
        detour.Next.Add(join);
        if (service != null)
        {
            previous.Next.Add(service);
            service.Next.Add(join);
        }
        else
        {
            previous.Next.Add(join);
        }
        return join;
    }

    private static RouteActivity Service(WaveSettings.IntermissionStage stage)
    {
        return stage == WaveSettings.IntermissionStage.Shop ? RouteActivity.Shop : RouteActivity.Craft;
    }

    private Node Add(RouteActivity activity, int wave, int lane = 0, bool optionalBattle = false)
    {
        var node = new Node(activity, wave, LastColumn, lane, optionalBattle);
        Nodes.Add(node);
        return node;
    }
}
