using System;
using System.Collections.Generic;
using System.Linq;
using LogHub.Creational;
using LogHub.Interfaces;
using LogHub.Models;
using LogHub.Structural;
using Xunit;

namespace LogHub.Tests;

public class Lab8Tests
{
    private sealed class MemoryTestSink : ILogSink
    {
        public List<LogRecord> Items { get; } = new();
        public void Emit(LogRecord record) => Items.Add(record);
    }

    // --- 1. Фабричный метод (3 теста) ---

    [Fact]
    public void FactoryMethod_CreatesJournaldImporterByConfig()
    {
        var raw = "_SYSTEMD_UNIT=nginx.service\nPRIORITY=3\nMESSAGE=Fail";
        var factory = ImporterFactorySelector.GetFactory("journald", () => raw);
        var importer = factory.CreateImporter();

        var records = importer.Import();
        Assert.Equal("JournaldExport", importer.SourceName);
        Assert.Single(records);
        Assert.Equal("nginx.service", records[0].Unit);
    }

    [Fact]
    public void FactoryMethod_CreatesInMemoryImporterByConfig()
    {
        var sample = new[] { new LogRecord { Severity = "Info", Unit = "app", Message = "ok" } };
        var factory = ImporterFactorySelector.GetFactory("inmemory", memoryRecords: sample);
        var importer = factory.CreateImporter();

        Assert.Equal("InMemory", importer.SourceName);
        Assert.Single(importer.Import());
    }

    [Fact]
    public void FactoryMethod_UnknownSourceType_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => ImporterFactorySelector.GetFactory("unknown_source"));
    }

    // --- 2. Абстрактная фабрика (3 теста) ---

    [Fact]
    public void AbstractFactory_DevelopmentFamily_CreatesCompatibleComponents()
    {
        var consoleLines = new List<string>();
        ILogEnvironmentFactory factory = new DevelopmentFactory(consoleLines.Add);

        var formatter = factory.CreateFormatter();
        var storage = factory.CreateStorage();
        var sink = factory.CreateSink(formatter, storage);

        sink.Emit(new LogRecord { Date = DateTime.UnixEpoch, Severity = "Error", Unit = "api", Message = "Boom" });

        Assert.Single(consoleLines);
        Assert.Contains("[DEV]", consoleLines[0]);
        Assert.Single(storage.ReadAll());
    }

    [Fact]
    public void AbstractFactory_ProductionFamily_CreatesCompatibleComponents()
    {
        ILogEnvironmentFactory factory = new ProductionFactory();
        var formatter = factory.CreateFormatter();
        var storage = factory.CreateStorage();
        var sink = factory.CreateSink(formatter, storage);

        sink.Emit(new LogRecord { Date = DateTime.UnixEpoch, Severity = "Error", Unit = "db", Message = "Timeout" });

        Assert.Single(storage.ReadAll());
        Assert.StartsWith("DB_ROW:", storage.ReadAll()[0]);
    }

    [Fact]
    public void AbstractFactory_MixingComponentsFromDifferentFamilies_ThrowsInvalidOperationException()
    {
        var devFactory = new DevelopmentFactory();
        var prodFactory = new ProductionFactory();

        var devFormatter = devFactory.CreateFormatter();
        var prodStorage = prodFactory.CreateStorage();

        Assert.Throws<InvalidOperationException>(() => devFactory.CreateSink(devFormatter, prodStorage));
    }

    // --- 3. Строитель (4 теста) ---

    [Fact]
    public void Builder_ClassicWithDirector_BuildsValidPipeline()
    {
        var sink = new MemoryTestSink();
        var importer = ImporterFactorySelector.GetFactory("inmemory").CreateImporter();
        var director = new PipelineDirector(new StandardPipelineBuilder());

        var bundle = director.BuildDefault(importer, sink);

        Assert.Equal("Warning", bundle.MinSeverity);
        Assert.Single(bundle.Sinks);
    }

    [Fact]
    public void Builder_FluentAndDirector_ProduceEquivalentConfigurations()
    {
        var sink = new MemoryTestSink();
        var records = new[] { new LogRecord { Severity = "Error", Unit = "u", Message = "m" } };
        var importer = ImporterFactorySelector.GetFactory("inmemory", memoryRecords: records).CreateImporter();

        var directorBundle = new PipelineDirector(new StandardPipelineBuilder()).BuildDefault(importer, sink);
        var fluentBundle = new FluentPipelineBuilder()
            .FromMemory(records)
            .FilterBySeverity("Warning")
            .WriteTo(sink)
            .Build();

        Assert.Equal(directorBundle.MinSeverity, fluentBundle.MinSeverity);
        Assert.Equal(directorBundle.Sinks.Count, fluentBundle.Sinks.Count);
        Assert.Equal(directorBundle.Importer.SourceName, fluentBundle.Importer.SourceName);
    }

    [Fact]
    public void Builder_MissingSource_ThrowsMeaningfulException()
    {
        var builder = new FluentPipelineBuilder().WriteTo(new MemoryTestSink());
        var ex = Assert.Throws<InvalidOperationException>(() => builder.Build());
        Assert.Contains("источник", ex.Message);
    }

    [Fact]
    public void Builder_MissingSink_ThrowsMeaningfulException()
    {
        var builder = new FluentPipelineBuilder().FromMemory(Array.Empty<LogRecord>());
        var ex = Assert.Throws<InvalidOperationException>(() => builder.Build());
        Assert.Contains("приёмник", ex.Message);
    }

    // --- 4. Прототип (2 теста) ---

    [Fact]
    public void Prototype_ShallowCopy_MutatingNestedFilterCorruptsOriginal()
    {
        var original = new LogHubProfile
        {
            ProfileName = "Base",
            Filter = new FilterSettings { MinSeverity = "Info", AllowedUnits = new List<string> { "nginx.service" } }
        };

        var shallowClone = original.ShallowClone();
        shallowClone.Filter.MinSeverity = "Critical";
        shallowClone.Filter.AllowedUnits.Add("sshd.service");

        Assert.Equal("Critical", original.Filter.MinSeverity);
        Assert.Contains("sshd.service", original.Filter.AllowedUnits);
    }

    [Fact]
    public void Prototype_DeepCopy_MutatingNestedFilterDoesNotAffectOriginal()
    {
        var original = new LogHubProfile
        {
            ProfileName = "Base",
            Filter = new FilterSettings { MinSeverity = "Info", AllowedUnits = new List<string> { "nginx.service" } }
        };

        var deepClone = original.DeepClone();
        deepClone.ProfileName = "Custom";
        deepClone.Filter.MinSeverity = "Critical";
        deepClone.Filter.AllowedUnits.Add("sshd.service");

        Assert.Equal("Base", original.ProfileName);
        Assert.Equal("Info", original.Filter.MinSeverity);
        Assert.Single(original.Filter.AllowedUnits);
    }

    // --- 5. Адаптер (4 теста) ---

    [Fact]
    public void Adapter_SqlObjectAdapter_ConvertsLogRecordToSqlRow()
    {
        var sqlWriter = new LegacySqlWriter();
        ILogSink adapter = new SqlSinkObjectAdapter(sqlWriter);

        adapter.Emit(new LogRecord { Date = DateTime.UnixEpoch, Severity = "Error", Unit = "auth", Message = "Denied" });

        Assert.Single(sqlWriter.Rows);
        Assert.Equal(3, sqlWriter.Rows[0].SeverityCode);
        Assert.Equal("[auth] Denied", sqlWriter.Rows[0].Message);
    }

    [Fact]
    public void Adapter_SqlClassAdapter_ConvertsLogRecordToSqlRow()
    {
        var adapter = new SqlSinkClassAdapter();
        ILogSink sink = adapter;

        sink.Emit(new LogRecord { Date = DateTime.UnixEpoch, Severity = "Warning", Unit = "cron", Message = "Slow" });

        Assert.Single(adapter.Rows);
        Assert.Equal(4, adapter.Rows[0].SeverityCode);
    }

    [Fact]
    public void Adapter_JsonObjectAdapter_PushesJsonDocument()
    {
        var client = new JsonDocumentPushClient();
        ILogSink adapter = new JsonSinkObjectAdapter(client);

        adapter.Emit(new LogRecord { Date = DateTime.UnixEpoch, Severity = "Info", Unit = "api", Message = "Started" });

        Assert.Single(client.PushedPayloads);
        Assert.Contains("\"unit\":\"api\"", client.PushedPayloads[0]);
    }

    [Fact]
    public void Adapter_JsonClassAdapter_PushesJsonDocument()
    {
        var adapter = new JsonSinkClassAdapter();
        ILogSink sink = adapter;

        sink.Emit(new LogRecord { Date = DateTime.UnixEpoch, Severity = "Critical", Unit = "kernel", Message = "Panic" });

        Assert.Single(adapter.PushedPayloads);
        Assert.Contains("\"severity\":\"Critical\"", adapter.PushedPayloads[0]);
    }

    // --- 6. Декоратор (4 теста) ---

    private sealed class FlakySink : ILogSink
    {
        private int _failuresRemaining;
        public int SuccessCount { get; private set; }

        public FlakySink(int failuresBeforeSuccess)
        {
            _failuresRemaining = failuresBeforeSuccess;
        }

        public void Emit(LogRecord record)
        {
            if (_failuresRemaining > 0)
            {
                _failuresRemaining--;
                throw new InvalidOperationException("Transient sink error");
            }
            SuccessCount++;
        }
    }

    [Fact]
    public void Decorator_RetryDecorator_RetriesTransientFailures()
    {
        var flaky = new FlakySink(failuresBeforeSuccess: 2);
        var retry = new RetrySinkDecorator(flaky, maxAttempts: 3);

        retry.Emit(new LogRecord { Message = "Hello" });

        Assert.Equal(1, flaky.SuccessCount);
        Assert.Equal(2, retry.RetryCount);
    }

    [Fact]
    public void Decorator_BufferingDecorator_FlushesRemainingRecordsOnDispose()
    {
        var inner = new MemoryTestSink();
        var buffer = new BufferingSinkDecorator(inner, batchSize: 3);

        buffer.Emit(new LogRecord { Message = "1" });
        buffer.Emit(new LogRecord { Message = "2" });
        Assert.Empty(inner.Items); // Ещё в буфере

        buffer.Dispose(); // Неполная пачка не теряется
        Assert.Equal(2, inner.Items.Count);
    }

    [Fact]
    public void Decorator_DifferentCompositionOrders_ProduceDifferentExecutionTraces()
    {
        var record = new LogRecord { Message = "Event" };

        // Порядок 1: Timing -> Buffering -> Inner (замеряет добавление в буфер)
        var trace1 = new List<string>();
        var sink1 = new TimingSinkDecorator(
            new BufferingSinkDecorator(new MemoryTestSink(), batchSize: 2, trace1),
            trace1);
        sink1.Emit(record);

        // Порядок 2: Buffering -> Timing -> Inner (таймер срабатывает только при сбросе пачки)
        var trace2 = new List<string>();
        var sink2 = new BufferingSinkDecorator(
            new TimingSinkDecorator(new MemoryTestSink(), trace2),
            batchSize: 2,
            trace2);
        sink2.Emit(record);

        Assert.Equal(new[] { "Timing:Start", "Buffer:Add", "Timing:End" }, trace1);
        Assert.Equal(new[] { "Buffer:Add" }, trace2);
    }

    [Fact]
    public void Decorator_TimingDecorator_RecordsDuration()
    {
        var timing = new TimingSinkDecorator(new MemoryTestSink());
        timing.Emit(new LogRecord { Message = "Test" });

        Assert.Single(timing.RecordedDurations);
    }

    // --- 7. Заместитель (3 теста) ---

    private sealed class FakeDbSession : IDbConnectionSession
    {
        public bool IsOpen { get; private set; }
        public int OpenCalls { get; private set; }
        public List<LogRecord> Inserted { get; } = new();

        public void Open()
        {
            IsOpen = true;
            OpenCalls++;
        }

        public void Insert(LogRecord record) => Inserted.Add(record);
    }

    [Fact]
    public void Proxy_VirtualDbProxy_DoesNotOpenConnectionUntilFirstEmit()
    {
        var session = new FakeDbSession();
        var proxy = new LazyDbSinkProxy(() => session);

        Assert.False(proxy.IsConnectionInitialized);
        Assert.Equal(0, session.OpenCalls);

        proxy.Emit(new LogRecord { Message = "First" });
        proxy.Emit(new LogRecord { Message = "Second" });

        Assert.True(proxy.IsConnectionInitialized);
        Assert.Equal(1, session.OpenCalls);
        Assert.Equal(2, session.Inserted.Count);
    }

    private sealed class SpyUnitCatalog : IUnitMetadataCatalog
    {
        public int LookupCount { get; private set; }

        public string GetUnitDescription(string unitName)
        {
            LookupCount++;
            return $"Service unit: {unitName}";
        }
    }

    [Fact]
    public void Proxy_CachingCatalogProxy_QueriesSourceOnlyOncePerKey()
    {
        var realCatalog = new SpyUnitCatalog();
        var proxy = new CachingUnitCatalogProxy(realCatalog);

        var d1 = proxy.GetUnitDescription("nginx.service");
        var d2 = proxy.GetUnitDescription("nginx.service");
        var d3 = proxy.GetUnitDescription("sshd.service");

        Assert.Equal(d1, d2);
        Assert.Equal("Service unit: sshd.service", d3);
        Assert.Equal(2, realCatalog.LookupCount);
    }

    // --- 8. Компоновщик (3 теста) ---

    [Fact]
    public void Composite_AndNotRule_EvaluatesComplexConditionCorrectly()
    {
        ILogFilterRule rule = new AndRule(
            new SeverityAtLeast("Warning"),
            new NotRule(new MessageContains("healthcheck")));

        var matching = new LogRecord { Severity = "Error", Message = "Database timeout" };
        var excludedHealthcheck = new LogRecord { Severity = "Error", Message = "GET /healthcheck failed" };
        var lowSeverity = new LogRecord { Severity = "Info", Message = "User logged in" };

        Assert.True(rule.IsMatch(matching));
        Assert.False(rule.IsMatch(excludedHealthcheck));
        Assert.False(rule.IsMatch(lowSeverity));
    }

    [Fact]
    public void Composite_OrRule_MatchesEitherBranch()
    {
        ILogFilterRule rule = new OrRule(
            new SeverityAtLeast("Critical"),
            new MessageContains("security"));

        Assert.True(rule.IsMatch(new LogRecord { Severity = "Info", Message = "security token rotated" }));
        Assert.True(rule.IsMatch(new LogRecord { Severity = "Critical", Message = "disk full" }));
        Assert.False(rule.IsMatch(new LogRecord { Severity = "Info", Message = "routine job" }));
    }

    [Fact]
    public void Composite_ClientWorksUniformlyWithLeafAndCompositeRules()
    {
        ILogFilterRule leaf = new SeverityAtLeast("Error");
        ILogFilterRule composite = new AndRule(leaf, new NotRule(new MessageContains("ignore")));

        var sample = new LogRecord { Severity = "Error", Message = "Real failure" };

        Assert.Equal(leaf.IsMatch(sample), composite.IsMatch(sample));
    }

    // --- 9. Фасад (2 теста) ---

    [Fact]
    public void Facade_RunsCompleteSystemWithDefaultConfig()
    {
        var summary = LogHub.LogHubRunner.Run();
        Assert.Equal(0, summary.ImportedCount);
        Assert.Equal(0, summary.ProcessedCount);
    }

    [Fact]
    public void Facade_ClientProgramFitsInFiveLinesWithoutInternalUsings()
    {
        // Демонстрация вызова клиента ровно в 4 строки без using внутренних пространств имён:
        var raw = "_SYSTEMD_UNIT=nginx.service\nPRIORITY=3\nMESSAGE=Real error\n\n_SYSTEMD_UNIT=nginx.service\nPRIORITY=3\nMESSAGE=healthcheck";
        var cfg = new LogHub.LogHubRunConfig { SourceType = "journald", RawInput = raw, MinSeverity = "Warning", ExcludeKeyword = "healthcheck" };
        var result = LogHub.LogHubRunner.Run(cfg);

        Assert.Equal(2, result.ImportedCount);
        Assert.Equal(1, result.ProcessedCount);
        Assert.Equal("Real error", result.AcceptedRecords[0].Message);
    }
}