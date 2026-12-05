using System;
using System.Collections.Generic;

namespace LogHub.Pipeline.Filters;

public static class FilterChainBuilder
{
    public static ILogFilterHandler? BuildFromConfiguration(
        IEnumerable<string> configuredOrder,
        IReadOnlyDictionary<string, Func<ILogFilterHandler>> factories)
    {
        ILogFilterHandler? head = null;
        ILogFilterHandler? tail = null;

        foreach (var filterName in configuredOrder)
        {
            if (!factories.TryGetValue(filterName, out var factory))
                throw new ArgumentException($"Неизвестный фильтр в конфигурации: {filterName}");

            var handler = factory();
            if (head is null)
            {
                head = handler;
                tail = handler;
            }
            else
            {
                tail!.SetNext(handler);
                tail = handler;
            }
        }

        return head;
    }
}