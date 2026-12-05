using System;
using System.Collections.Generic;
using LogHub.Graphs;
using LogHub.Import;
using LogHub.Interfaces;
using LogHub.Sinks;

namespace LogHub;

public static class DemoRunner
{
    public static void RunDemo()
    {
        var journaldSample = """
                             __REALTIME_TIMESTAMP=1700000000000000
                             _SYSTEMD_UNIT=nginx.service
                             PRIORITY=3
                             MESSAGE=Upstream connection failed
                             """;

        ILogImporter importer = new JournaldLogImporter(() => journaldSample);
        var sinks = new List<ILogSink> { new ConsoleSink() };

        var processor = new LogProcessor(importer, sinks);
        processor.ImportAndProcess();

        var graph = new DependencyGraph();
        var gateway = new ServiceNode("Gateway");
        var auth = new ServiceNode("Auth");
        graph.AddDependency(gateway, auth);

        foreach (var node in graph.DepthFirst(gateway))
        {
            Console.WriteLine($"Service: {node}");
        }
    }
}