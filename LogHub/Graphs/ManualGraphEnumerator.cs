using System;
using System.Collections;
using System.Collections.Generic;

namespace LogHub.Graphs;

public sealed class ManualGraphEnumerable : IEnumerable<ServiceNode>
{
    private readonly DependencyGraph _graph;
    private readonly ServiceNode _start;
    private readonly bool _useBfs;

    public ManualGraphEnumerable(DependencyGraph graph, ServiceNode start, bool useBfs)
    {
        _graph = graph ?? throw new ArgumentNullException(nameof(graph));
        _start = start ?? throw new ArgumentNullException(nameof(start));
        _useBfs = useBfs;
    }

    public IEnumerator<ServiceNode> GetEnumerator()
        => new ManualGraphEnumerator(_graph, _start, _useBfs);

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}

public sealed class ManualGraphEnumerator : IEnumerator<ServiceNode>
{
    private readonly DependencyGraph _graph;
    private readonly ServiceNode _start;
    private readonly bool _useBfs;
    private readonly HashSet<ServiceNode> _visited = new();
    private readonly Stack<ServiceNode> _stack = new();
    private readonly Queue<ServiceNode> _queue = new();
    private ServiceNode? _current;
    private bool _started;

    public ManualGraphEnumerator(DependencyGraph graph, ServiceNode start, bool useBfs)
    {
        _graph = graph;
        _start = start;
        _useBfs = useBfs;
        Reset();
    }

    public ServiceNode Current => _current ?? throw new InvalidOperationException("Итератор не установлен на элемент.");

    object IEnumerator.Current => Current;

    public bool MoveNext()
    {
        if (!_started)
        {
            _started = true;
            if (!_graph.Contains(_start))
                return false;

            if (_useBfs)
            {
                _visited.Add(_start);
                _queue.Enqueue(_start);
            }
            else
            {
                _stack.Push(_start);
            }
        }

        if (_useBfs)
        {
            if (_queue.Count == 0)
                return false;

            var node = _queue.Dequeue();
            _current = node;

            foreach (var dep in _graph.GetDependencies(node))
            {
                if (_visited.Add(dep))
                    _queue.Enqueue(dep);
            }
            return true;
        }
        else
        {
            while (_stack.Count > 0)
            {
                var node = _stack.Pop();
                if (!_visited.Add(node))
                    continue;

                _current = node;
                var deps = _graph.GetDependencies(node);
                for (int i = deps.Count - 1; i >= 0; i--)
                {
                    if (!_visited.Contains(deps[i]))
                        _stack.Push(deps[i]);
                }
                return true;
            }
            return false;
        }
    }

    public void Reset()
    {
        _visited.Clear();
        _stack.Clear();
        _queue.Clear();
        _current = null;
        _started = false;
    }

    public void Dispose()
    {
        _visited.Clear();
        _stack.Clear();
        _queue.Clear();
    }
}