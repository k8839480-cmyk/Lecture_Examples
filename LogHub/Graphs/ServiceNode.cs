namespace LogHub.Graphs;

public sealed record ServiceNode(string Name)
{
    public override string ToString() => Name;
}