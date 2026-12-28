using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Vanta.Games.GTA6.Integration.Map;

/// <summary>Reads on several threads and gives the results in the order asked, each as soon as it and those before it are ready.</summary>
internal static class OrderedReading
{
    /// <summary>At most <paramref name="threads"/> read at once, and a few results wait: a slow one does not stop the others at once.</summary>
    public static IEnumerable<(TItem Item, TResult Result)> Run<TItem, TResult>(IEnumerable<TItem> items, Func<TItem, TResult> read, int threads, CancellationToken cancel)
    {
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        var token = stop.Token;
        using var free = new SemaphoreSlim(threads);
        var waiting = new Queue<(TItem Item, Task<TResult> Task)>();
        async Task<TResult> Start(TItem item)
        {
            await free.WaitAsync(token).ConfigureAwait(false);
            try { return await Task.Run(() => read(item), token).ConfigureAwait(false); }
            finally { free.Release(); }
        }
        try
        {
            foreach (var item in items)
            {
                waiting.Enqueue((item, Start(item)));
                if (waiting.Count < threads * 4) continue;
                var (first, task) = waiting.Dequeue();
                yield return (first, task.GetAwaiter().GetResult());
            }
            while (waiting.TryDequeue(out var next)) yield return (next.Item, next.Task.GetAwaiter().GetResult());
        }
        finally
        {
            // the caller stopped early: nothing may still be reading when this returns
            stop.Cancel();
            foreach (var (_, task) in waiting)
                try { task.GetAwaiter().GetResult(); } catch (Exception) { }
        }
    }
}
