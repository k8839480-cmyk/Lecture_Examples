using System;
using System.Collections.Generic;
using LogHub.Pipeline;
using LogHub.Pipeline.Entries;
using LogHub.Pipeline.Filters;
using LogHub.Pipeline.Mediator;
using LogHub.Pipeline.Observers;
using LogHub.Pipeline.Visitors;
using Xunit;

namespace LogHub.Tests;

public class Lab7Tests
{
    // --- 1. Цепочка обязанностей ---

    [Fact]
    public void Chain_RejectsRecordsByEachFilterIndividually()
    {
        var now = new DateTime(2026, 11, 15, 12, 0, 0, DateTimeKind.Utc);

        var priorityFilter = new PriorityFilterHandler("Warning");
        var ageFilter = new AgeFilterHandler(TimeSpan.FromMinutes(10), () => now);
        var dupFilter = new DuplicateFilterHandler();

        priorityFilter.SetNext(ageFilter).SetNext(dupFilter);

        var debugLog = new SimpleLogEntry { Date = now, Severity = "Debug", Unit = "nginx", Message = "Trace" };
        var expiredLog = new SimpleLogEntry { Date = now.AddMinutes(-30), Severity = "Error", Unit = "nginx", Message = "Old error" };
        var validLog = new SimpleLogEntry { Date = now.AddMinutes(-2), Severity = "Error", Unit = "nginx", Message = "Valid error" };
        var duplicateLog = new SimpleLogEntry { Date = now.AddMinutes(-1), Severity = "Error", Unit = "nginx", Message = "Valid error" };

        Assert.False(priorityFilter.Handle(debugLog));
        Assert.False(ageFilter.Handle(expiredLog));
        Assert.True(priorityFilter.Handle(validLog));
        Assert.False(priorityFilter.Handle(duplicateLog));
    }

    [Fact]
    public void Chain_EmptyChain_PassesAllRecords()
    {
        var pipeline = new LogProcessingPipeline(filterHead: null);
        var entry = new SimpleLogEntry { Severity = "Debug", Unit = "app.service", Message = "Any message" };

        Assert.True(pipeline.Process(entry));
        Assert.Equal(1, pipeline.AcceptedCount);
    }

[Fact]
    public void Chain_ConfigurationOrder_ChangesDeduplicationOutcome()
    {
        var now = DateTime.UtcNow;
        var factories = new Dictionary<string, Func<ILogFilterHandler>>
        {
            ["priority"] = () => new PriorityFilterHandler("Error"),
            ["age"] = () => new AgeFilterHandler(TimeSpan.FromMinutes(5), () => now),
            ["dedup"] = () => new DuplicateFilterHandler()
        };

        // Запись с высоким приоритетом (Error), но устаревшая (20 минут назад)
        var oldError1 = new SimpleLogEntry { Date = now.AddMinutes(-20), Severity = "Error", Unit = "api", Message = "timeout" };
        var oldError2 = new SimpleLogEntry { Date = now.AddMinutes(-20), Severity = "Error", Unit = "api", Message = "timeout" };
        // Свежая запись с тем же текстом и приоритетом
        var freshError = new SimpleLogEntry { Date = now, Severity = "Error", Unit = "api", Message = "timeout" };

        // Конфигурация 1: ["age", "dedup"] -> устаревшая запись отсекается до dedup, поэтому свежая проходит
        var chainAgeFirst = FilterChainBuilder.BuildFromConfiguration(new[] { "age", "dedup" }, factories)!;
        Assert.False(chainAgeFirst.Handle(oldError1));
        Assert.True(chainAgeFirst.Handle(freshError));

        // Конфигурация 2: ["dedup", "age"] -> dedup срабатывает первым и запоминает (api|Error|timeout),
        // поэтому свежая запись с тем же ключом уже считается дубликатом и отсекается!
        var chainDedupFirst = FilterChainBuilder.BuildFromConfiguration(new[] { "dedup", "age" }, factories)!;
        Assert.False(chainDedupFirst.Handle(oldError2));
        Assert.False(chainDedupFirst.Handle(freshError));
    }

    // --- 2. Посетитель ---

    private sealed class AuditExportVisitor : ILogEntryVisitor
    {
        public List<string> VisitedTypes { get; } = new();
        public void Visit(SimpleLogEntry entry) => VisitedTypes.Add("Simple");
        public void Visit(ExceptionLogEntry entry) => VisitedTypes.Add("Exception");
        public void Visit(MetricLogEntry entry) => VisitedTypes.Add("Metric");
    }

    [Fact]
    public void Visitor_NewVisitorAddedWithoutChangingEntryClasses()
    {
        var entries = new PipelineLogEntry[]
        {
            new SimpleLogEntry { Unit = "u1", Message = "msg" },
            new ExceptionLogEntry { Unit = "u2", Message = "err", StackTrace = "at Program.Main()" },
            new MetricLogEntry { Unit = "u3", MetricName = "cpu_load", Value = 0.72 }
        };

        var auditVisitor = new AuditExportVisitor();
        foreach (var entry in entries)
            entry.Accept(auditVisitor);

        Assert.Equal(new[] { "Simple", "Exception", "Metric" }, auditVisitor.VisitedTypes);
    }

    [Fact]
    public void Visitor_DispatchesToExactOverloadForEachEntryType()
    {
        var stats = new StatisticsVisitor();
        var formatter = new TextFormattingVisitor();

        PipelineLogEntry simple = new SimpleLogEntry { Severity = "Info", Unit = "sshd", Message = "Login ok" };
        PipelineLogEntry exception = new ExceptionLogEntry { Severity = "Error", Unit = "api", Message = "Timeout", StackTrace = "line 10" };
        PipelineLogEntry metric = new MetricLogEntry { Severity = "Info", Unit = "node", MetricName = "mem_mb", Value = 512 };

        simple.Accept(stats);
        exception.Accept(stats);
        metric.Accept(stats);

        Assert.Equal(1, stats.SimpleCount);
        Assert.Equal(1, stats.ExceptionCount);
        Assert.Equal(1, stats.MetricCount);
        Assert.Equal(3, stats.TotalCount);

        exception.Accept(formatter);
        Assert.Contains("EXCEPTION: Timeout", formatter.FormattedText);
        Assert.Contains("line 10", formatter.FormattedText);

        metric.Accept(formatter);
        Assert.Contains("METRIC mem_mb=512", formatter.FormattedText);
    }

    // --- 3. Наблюдатель (Push, Pull, отписка, изоляция исключений) ---

    [Fact]
    public void Observer_UnsubscribedObserver_StopsReceivingEvents()
    {
        var pipeline = new LogProcessingPipeline();
        var counter = new ProcessedCountObserver();

        pipeline.Subscribe(counter);
        pipeline.Process(new SimpleLogEntry { Message = "first" });
        Assert.Equal(1, counter.Count);

        pipeline.Unsubscribe(counter);
        pipeline.Process(new SimpleLogEntry { Message = "second" });
        Assert.Equal(1, counter.Count);
    }

    private sealed class ThrowingObserver : ILogPipelineObserver
    {
        public void OnEntryProcessed(PipelineNotification notification)
            => throw new InvalidOperationException("Subscriber crashed");
    }

    [Fact]
    public void Observer_ExceptionInOneSubscriber_DoesNotBreakOthers()
    {
        var pipeline = new LogProcessingPipeline();
        var broken = new ThrowingObserver();
        var counter = new ProcessedCountObserver();
        var alerts = new CriticalAlertObserver();

        pipeline.Subscribe(broken);
        pipeline.Subscribe(counter);
        pipeline.Subscribe(alerts);

        pipeline.Process(new SimpleLogEntry { Severity = "Critical", Message = "Kernel panic" });

        Assert.Equal(1, counter.Count);
        Assert.Single(alerts.Alerts);
    }

    [Fact]
    public void Observer_PushAndPullModels_ProduceIdenticalResults()
    {
        var entries = new PipelineLogEntry[]
        {
            new SimpleLogEntry { Date = DateTime.UnixEpoch, Severity = "Info", Unit = "nginx", Message = "Ready" },
            new ExceptionLogEntry { Date = DateTime.UnixEpoch, Severity = "Critical", Unit = "db", Message = "Crash", StackTrace = "st" }
        };

        var pushOutput = new List<string>();
        var pushPipeline = new LogProcessingPipeline(notificationMode: NotificationMode.Push);
        var pushCounter = new ProcessedCountObserver();
        var pushAlerts = new CriticalAlertObserver();
        pushPipeline.Subscribe(pushCounter);
        pushPipeline.Subscribe(pushAlerts);
        pushPipeline.Subscribe(new ConsoleLogObserver(pushOutput.Add));

        var pullOutput = new List<string>();
        var pullPipeline = new LogProcessingPipeline(notificationMode: NotificationMode.Pull);
        var pullCounter = new ProcessedCountObserver();
        var pullAlerts = new CriticalAlertObserver();
        pullPipeline.Subscribe(pullCounter);
        pullPipeline.Subscribe(pullAlerts);
        pullPipeline.Subscribe(new ConsoleLogObserver(pullOutput.Add));

        foreach (var e in entries)
        {
            pushPipeline.Process(e);
            pullPipeline.Process(e);
        }

        Assert.Equal(pushCounter.Count, pullCounter.Count);
        Assert.Equal(pushAlerts.Alerts.Count, pullAlerts.Alerts.Count);
        Assert.Equal(pushOutput, pullOutput);
    }

    [Fact]
    public void Observer_CriticalAlertObserver_CollectsOnlyCriticalEntries()
    {
        var pipeline = new LogProcessingPipeline();
        var alerts = new CriticalAlertObserver();
        pipeline.Subscribe(alerts);

        pipeline.Process(new SimpleLogEntry { Severity = "Error", Message = "Regular error" });
        pipeline.Process(new SimpleLogEntry { Severity = "Critical", Message = "Critical failure" });

        Assert.Single(alerts.Alerts);
        Assert.Equal("Critical failure", alerts.Alerts[0].Message);
    }

    // --- 4. Посредник (на 5 баллов) ---

    private sealed class FakePausableImporter : IPausableImporter
    {
        public bool IsPaused { get; private set; }
        public bool WasPaused { get; private set; }

        public void Pause()
        {
            IsPaused = true;
            WasPaused = true;
        }

        public void Resume() => IsPaused = false;
    }

    [Fact]
    public void Mediator_PausesImporterOnOverloadWithoutDirectReference()
    {
        var importer = new FakePausableImporter();
        var mediator = new BackpressureMediator(importer, threshold: 3);
        var pipeline = new LogProcessingPipeline(mediator: mediator, overloadLimit: 3);

        pipeline.ProcessBatch(new[]
        {
            new SimpleLogEntry { Message = "1" },
            new SimpleLogEntry { Message = "2" },
            new SimpleLogEntry { Message = "3" }
        });

        Assert.True(importer.WasPaused);
        Assert.False(importer.IsPaused);
        Assert.Equal(3, pipeline.AcceptedCount);
    }

    [Fact]
    public void Mediator_DoesNotPauseImporter_WhenLoadIsNormal()
    {
        var importer = new FakePausableImporter();
        var mediator = new BackpressureMediator(importer, threshold: 5);
        var pipeline = new LogProcessingPipeline(mediator: mediator, overloadLimit: 5);

        pipeline.ProcessBatch(new[] { new SimpleLogEntry { Message = "1" } });

        Assert.False(importer.WasPaused);
    }

    [Fact]
    public void Pipeline_IntegratesChainVisitorAndObserverTogether()
    {
        var filter = new PriorityFilterHandler("Error");
        var stats = new StatisticsVisitor();
        var counter = new ProcessedCountObserver();

        var pipeline = new LogProcessingPipeline(filter);
        pipeline.AddVisitor(stats);
        pipeline.Subscribe(counter);

        pipeline.Process(new SimpleLogEntry { Severity = "Info", Message = "Filtered" });
        pipeline.Process(new ExceptionLogEntry { Severity = "Error", Message = "Passed", StackTrace = "trace" });

        Assert.Equal(1, stats.ExceptionCount);
        Assert.Equal(1, stats.TotalCount);
        Assert.Equal(1, counter.Count);
    }
}