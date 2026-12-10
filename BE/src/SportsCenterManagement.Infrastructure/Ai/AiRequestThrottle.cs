using System.Collections.Concurrent;
using Microsoft.Extensions.Options;

namespace SportsCenterManagement.Infrastructure.Ai;

/// <summary>
/// Keeps the free Groq quota usable for everyone by limiting each signed-in account to a small
/// number of calls per minute. One shared instance keeps the counters across requests.
/// </summary>
public sealed class AiRequestThrottle(IOptions<AiOptions> options)
{
    private const long WindowMs = 60_000;

    private readonly ConcurrentDictionary<string, Queue<long>> _hits = new(StringComparer.Ordinal);
    private readonly int _limit = options.Value.RequestsPerMinute;

    public bool TryAcquire(string key)
    {
        if (_limit <= 0)
        {
            return true;
        }

        var now = Environment.TickCount64;
        var windowStart = now - WindowMs;
        var queue = _hits.GetOrAdd(key, static _ => new Queue<long>());

        lock (queue)
        {
            while (queue.Count > 0 && queue.Peek() <= windowStart)
            {
                queue.Dequeue();
            }

            if (queue.Count >= _limit)
            {
                return false;
            }

            queue.Enqueue(now);
            return true;
        }
    }
}
