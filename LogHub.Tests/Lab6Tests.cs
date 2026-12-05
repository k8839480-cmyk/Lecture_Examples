using System;
using System.Collections.Generic;
using System.Linq;
using LogHub.Graphs;
using LogHub.Import;
using LogHub.Interfaces;
using LogHub.Models;
using Xunit;

namespace LogHub.Tests;

public class Lab6Tests
{
    private sealed class FakeSink : ILogSink
    {
        public List<LogRecord> Received { get; } = new();
        public void Emit(LogRecord record) => Received.Add(record);
    }

    // --- Часть А. Стратегия и Шаблонный метод (9 тестов) ---

    [Fact]
    public void Strategy_SwitchingImporterAtRuntime_ChangesProcessedLogs()
    {
        var sink = new FakeSink();
        var memImporter = new InMemoryLogImporter(new[]
        {
            new LogRecord { Date = DateTime.UnixEpoch, Severity = "Info", Unit = "app.service", Message = "Memory log" }
        });
        var journaldImporter = new JournaldLogImporter(() =>
            "_SYSTEMD_UNIT=nginx.service\nPRIORITY=3\nMESSAGE=Journald log\n__REALTIME_TIMESTAMP=1700000000000000");

        var processor = new LogProcessor(memImporter, new[] { sink });
        processor.ImportAndProcess();
        Assert.Single(sink.Received);
        Assert.Equal("Memory log", sink.Received[0].Message);

        processor.SetImporter(journaldImporter);
        processor.ImportAndProcess();
        Assert.Equal(2, sink.Received.Count);
        Assert.Equal("Journald log", sink.Received[1].Message);
        Assert.Equal("nginx.service", sink.Received[1].Unit);
        Assert.Equal("Error", sink.Received[1].Severity);
    }

    [Fact]
    public void JournaldImporter_ParsesUnitAndPriorityCorrectly()
    {
        var raw = """
                  __REALTIME_TIMESTAMP=1700000000000000
                  _SYSTEMD_UNIT=postgresql.service
                  PRIORITY=2
                  MESSAGE=Database connection lost

                  __REALTIME_TIMESTAMP=1700000005000000
                  _SYSTEMD_UNIT=sshd.service
                  PRIORITY=6
                  MESSAGE=Accepted publickey
                  """;

        var importer = new JournaldLogImporter(() => raw);
        var records = importer.Import();

        Assert.Equal(2, records.Count);
        Assert.Equal("postgresql.service", records[0].Unit);
        Assert.Equal("Critical", records[0].Severity);
        Assert.Equal("Database connection lost", records[0].Message);

        Assert.Equal("sshd.service", records[1].Unit);
        Assert.Equal("Info", records[1].Severity);
    }

    [Fact]
    public void JournaldImporter_SkipsMalformedEntriesGracefully()
    {
        var raw = """
                  BROKEN_LINE_WITHOUT_EQUALS

                  _SYSTEMD_UNIT=docker.service
                  PRIORITY=99
                  MESSAGE=Invalid priority

                  _SYSTEMD_UNIT=docker.service
                  PRIORITY=4
                  MESSAGE=Valid warning
                  """;

        var importer = new JournaldLogImporter(() => raw);
        var records = importer.Import();

        Assert.Single(records);
        Assert.Equal("Valid warning", records[0].Message);
        Assert.Equal("Warning", records[0].Severity);
    }

    [Fact]
    public void PlainTextImporter_ParsesValidLinesAndSkipsCorrupted()
    {
        var lines = new[]
        {
            "[2026-11-15T12:00:00Z] [Error] [api.service] Failed request",
            "corrupted line",
            "[2026-11-15T12:01:00Z] [Info] [worker.service] Job done"
        };

        var importer = new PlainTextLogImporter(() => lines);
        var records = importer.Import();

        Assert.Equal(2, records.Count);
        Assert.Equal("api.service", records[0].Unit);
        Assert.Equal("Error", records[0].Severity);
    }

    private sealed class SpyTemplateImporter : BaseLogImporter
    {
        public List<string> CallOrder { get; } = new();
        public override string SourceName => "Spy";

        protected override void OpenSource() => CallOrder.Add(nameof(OpenSource));

        protected override IEnumerable<string> ReadRawEntries()
        {
            CallOrder.Add(nameof(ReadRawEntries));
            return new[] { "raw1" };
        }

        protected override bool TryParseEntry(string rawEntry, out LogRecord? record)
        {
            CallOrder.Add(nameof(TryParseEntry));
            record = new LogRecord { Message = rawEntry, Unit = "spy.service" };
            return true;
        }

        protected override bool ValidateRecord(LogRecord record)
        {
            CallOrder.Add(nameof(ValidateRecord));
            return true;
        }

        protected override void CloseSource() => CallOrder.Add(nameof(CloseSource));

        protected override void ReleaseResources() => CallOrder.Add(nameof(ReleaseResources));
    }

    [Fact]
    public void TemplateMethod_ExecutesStepsInExactOrder()
    {
        var spy = new SpyTemplateImporter();
        _ = spy.Import();

        Assert.Equal(
            new[] { "OpenSource", "ReadRawEntries", "TryParseEntry", "ValidateRecord", "CloseSource", "ReleaseResources" },
            spy.CallOrder);
    }

    private sealed class FailingImporter : BaseLogImporter
    {
        public bool IsClosed { get; private set; }
        public bool IsReleased { get; private set; }
        public override string SourceName => "Failing";

        protected override IEnumerable<string> ReadRawEntries() => throw new InvalidOperationException("Read failure");
        protected override bool TryParseEntry(string rawEntry, out LogRecord? record) { record = null; return false; }
        protected override void CloseSource() => IsClosed = true;
        protected override void ReleaseResources() => IsReleased = true;
    }

    [Fact]
    public void TemplateMethod_ReleasesResourcesEvenWhenExceptionThrown()
    {
        var importer = new FailingImporter();
        Assert.Throws<InvalidOperationException>(() => importer.Import());
        Assert.True(importer.IsClosed);
        Assert.True(importer.IsReleased);
    }

    [Fact]
    public void DefaultHook_DoesNotFilterOutRecordsInImportersWithoutOverride()
    {
        var importer = new InMemoryLogImporter(new[]
        {
            new LogRecord { Date = DateTime.UnixEpoch, Severity = "Debug", Unit = "", Message = "No unit record" }
        });

        var records = importer.Import();
        Assert.Single(records);
    }

    [Fact]
    public void OverriddenHook_InJournaldImporter_RejectsRecordsWithoutUnitOrMessage()
    {
        var raw = """
                  PRIORITY=6
                  MESSAGE=Missing unit

                  _SYSTEMD_UNIT=cron.service
                  PRIORITY=6
                  MESSAGE=   

                  _SYSTEMD_UNIT=cron.service
                  PRIORITY=6
                  MESSAGE=Valid cron entry
                  """;

        var importer = new JournaldLogImporter(() => raw);
        var records = importer.Import();

        Assert.Single(records);
        Assert.Equal("Valid cron entry", records[0].Message);
    }

    [Fact]
    public void JournaldImporter_EmptyInput_ReturnsEmptyList()
    {
        var importer = new JournaldLogImporter(() => "   ");
        Assert.Empty(importer.Import());
    }

    // --- Часть В. Итератор и обход графа (9 тестов) ---

    private static DependencyGraph CreateSampleGraph(
        out ServiceNode a, out ServiceNode b, out ServiceNode c, out ServiceNode d, out ServiceNode e)
    {
        a = new ServiceNode("Gateway");
        b = new ServiceNode("Auth");
        c = new ServiceNode("Billing");
        d = new ServiceNode("Redis");
        e = new ServiceNode("Postgres");

        var graph = new DependencyGraph();
        graph.AddDependency(a, b);
        graph.AddDependency(a, c);
        graph.AddDependency(b, d);
        graph.AddDependency(c, e);
        return graph;
    }

    [Fact]
    public void Graph_DfsTraversal_ReturnsExpectedOrder()
    {
        var graph = CreateSampleGraph(out var a, out var b, out var c, out var d, out var e);
        Assert.Equal(new[] { a, b, d, c, e }, graph.DepthFirst(a).ToList());
    }

    [Fact]
    public void Graph_BfsTraversal_ReturnsExpectedOrder()
    {
        var graph = CreateSampleGraph(out var a, out var b, out var c, out var d, out var e);
        Assert.Equal(new[] { a, b, c, d, e }, graph.BreadthFirst(a).ToList());
    }

    [Fact]
    public void Graph_NestedForeachLoops_WorkWithoutInterference()
    {
        var graph = CreateSampleGraph(out var a, out _, out _, out _, out _);
        var pairs = new List<string>();

        foreach (var service in graph.DepthFirst(a))
        {
            foreach (var dependency in graph.BreadthFirst(service))
            {
                pairs.Add($"{service}->{dependency}");
            }
        }

        Assert.Contains("Gateway->Auth", pairs);
        Assert.Contains("Auth->Redis", pairs);
        Assert.Contains("Billing->Postgres", pairs);
        Assert.Equal(11, pairs.Count);
    }

    [Fact]
    public void Graph_WithCycle_DoesNotHangAndFindsCyclePath()
    {
        var a = new ServiceNode("A");
        var b = new ServiceNode("B");
        var c = new ServiceNode("C");

        var graph = new DependencyGraph();
        graph.AddDependency(a, b);
        graph.AddDependency(b, c);
        graph.AddDependency(c, a);

        var visited = graph.DepthFirst(a).ToList();
        var cycle = graph.FindCycle();

        Assert.Equal(new[] { a, b, c }, visited);
        Assert.Equal(new[] { a, b, c, a }, cycle);
    }

    [Fact]
    public void Graph_EmptyGraph_ReturnsEmptyEnumeration()
    {
        var graph = new DependencyGraph();
        var missing = new ServiceNode("Unknown");

        Assert.Empty(graph.DepthFirst(missing));
        Assert.Empty(graph.BreadthFirst(missing));
        Assert.Empty(graph.DepthFirstManual(missing));
        Assert.Empty(graph.BreadthFirstManual(missing));
    }

    [Fact]
    public void Graph_SingleNode_ReturnsOnlyThatNode()
    {
        var graph = new DependencyGraph();
        var single = new ServiceNode("Standalone");
        graph.AddService(single);

        Assert.Equal(new[] { single }, graph.DepthFirst(single).ToList());
        Assert.Equal(new[] { single }, graph.BreadthFirst(single).ToList());
    }

    [Fact]
    public void Graph_ManualAndYieldDfs_ProduceSameSequence()
    {
        var graph = CreateSampleGraph(out var a, out _, out _, out _, out _);
        Assert.Equal(graph.DepthFirst(a).ToList(), graph.DepthFirstManual(a).ToList());
    }

    [Fact]
    public void Graph_ManualAndYieldBfs_ProduceSameSequence()
    {
        var graph = CreateSampleGraph(out var a, out _, out _, out _, out _);
        Assert.Equal(graph.BreadthFirst(a).ToList(), graph.BreadthFirstManual(a).ToList());
    }

    [Fact]
    public void Graph_ManualEnumerator_ResetRestartsTraversal()
    {
        var graph = CreateSampleGraph(out var a, out _, out _, out _, out _);
        using var enumerator = graph.BreadthFirstManual(a).GetEnumerator();

        var firstRun = new List<ServiceNode>();
        while (enumerator.MoveNext())
            firstRun.Add(enumerator.Current);

        enumerator.Reset();

        var secondRun = new List<ServiceNode>();
        while (enumerator.MoveNext())
            secondRun.Add(enumerator.Current);

        Assert.Equal(firstRun, secondRun);
    }
}