using System.Collections.Generic;
using System.Linq;

namespace LogHub.Graphs;

public class DependencyGraph
{
    private readonly Dictionary<ServiceNode, List<ServiceNode>> _adjacency = new();

    public void AddService(ServiceNode node)
    {
        if (!_adjacency.ContainsKey(node))
            _adjacency[node] = new List<ServiceNode>();
    }

    public void AddDependency(ServiceNode from, ServiceNode to)
    {
        AddService(from);
        AddService(to);
        if (!_adjacency[from].Contains(to))
            _adjacency[from].Add(to);
    }

    public bool Contains(ServiceNode node) => _adjacency.ContainsKey(node);

    public IReadOnlyList<ServiceNode> GetDependencies(ServiceNode node)
        => _adjacency.TryGetValue(node, out var deps) ? deps : System.Array.Empty<ServiceNode>();

    // Обход в глубину (DFS) через yield return
    public IEnumerable<ServiceNode> DepthFirst(ServiceNode start)
    {
        if (!_adjacency.ContainsKey(start))
            yield break;

        var visited = new HashSet<ServiceNode>();
        var stack = new Stack<ServiceNode>();
        stack.Push(start);

        while (stack.Count > 0)
        {
            var current = stack.Pop();
            if (!visited.Add(current))
                continue;

            yield return current;

            var deps = _adjacency[current];
            for (int i = deps.Count - 1; i >= 0; i--)
            {
                if (!visited.Contains(deps[i]))
                    stack.Push(deps[i]);
            }
        }
    }

    // Обход в ширину (BFS) через yield return
    public IEnumerable<ServiceNode> BreadthFirst(ServiceNode start)
    {
        if (!_adjacency.ContainsKey(start))
            yield break;

        var visited = new HashSet<ServiceNode> { start };
        var queue = new Queue<ServiceNode>();
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            yield return current;

            foreach (var dep in _adjacency[current])
            {
                if (visited.Add(dep))
                    queue.Enqueue(dep);
            }
        }
    }

    // Ручные итераторы (отдельные объекты IEnumerable/IEnumerator)
    public IEnumerable<ServiceNode> DepthFirstManual(ServiceNode start)
        => new ManualGraphEnumerable(this, start, useBfs: false);

    public IEnumerable<ServiceNode> BreadthFirstManual(ServiceNode start)
        => new ManualGraphEnumerable(this, start, useBfs: true);

    // Поиск пути циклической зависимости в графе
    public IReadOnlyList<ServiceNode> FindCycle()
    {
        var state = new Dictionary<ServiceNode, int>(); // 0 - не посещён, 1 - в текущем пути, 2 - завершён
        var path = new List<ServiceNode>();

        foreach (var node in _adjacency.Keys)
        {
            if (state.GetValueOrDefault(node) == 0 && DfsCycle(node, state, path, out var cycle))
                return cycle;
        }

        return System.Array.Empty<ServiceNode>();
    }

    private bool DfsCycle(
        ServiceNode current,
        Dictionary<ServiceNode, int> state,
        List<ServiceNode> path,
        out List<ServiceNode> cycle)
    {
        state[current] = 1;
        path.Add(current);

        foreach (var next in _adjacency[current])
        {
            var nextState = state.GetValueOrDefault(next);
            if (nextState == 1)
            {
                var startIdx = path.IndexOf(next);
                cycle = path.Skip(startIdx).Append(next).ToList();
                return true;
            }

            if (nextState == 0 && DfsCycle(next, state, path, out cycle))
            {
                return true;
            }
        }

        path.RemoveAt(path.Count - 1);
        state[current] = 2;
        cycle = new List<ServiceNode>();
        return false;
    }
}