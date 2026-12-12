using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

namespace PlanningLab;

public sealed record SimulationOptions(TimeSpan StepDelay, TimeSpan Timeout, int QueueCapacity = 8, int HistoryCapacity = 32)
{
    public static SimulationOptions Default => new(TimeSpan.FromMilliseconds(900), TimeSpan.FromSeconds(5));
}
public sealed record SimulationInput(string Json, string Scenario);
public sealed record SimulatedResult(string ScheduleName, int TaskCount, string InputSha256, bool IsNativeMpp = false);
public sealed record SimulationJob(string Id, string State, string Scenario, DateTimeOffset SubmittedAt,
    DateTimeOffset? StartedAt = null, DateTimeOffset? FinishedAt = null, SimulatedResult? Result = null, string? Error = null);

public interface IProjectAdapter
{
    Task<SimulatedResult> GenerateAsync(SimulationInput input, CancellationToken cancellationToken);
}

// Deliberately does not launch a process, touch COM or write an artifact.
public sealed class FakeProjectAdapter(SimulationOptions options) : IProjectAdapter
{
    public async Task<SimulatedResult> GenerateAsync(SimulationInput input, CancellationToken cancellationToken)
    {
        await Task.Delay(options.StepDelay, cancellationToken);
        if (input.Scenario == "failure") throw new InvalidOperationException("Injected fake-adapter failure. Microsoft Project was not started.");
        if (input.Scenario == "timeout") await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        await Task.Delay(options.StepDelay, cancellationToken);
        using var document = JsonDocument.Parse(input.Json);
        return new(document.RootElement.GetProperty("name").GetString()!,
            document.RootElement.GetProperty("tasks").GetArrayLength(),
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input.Json))));
    }
}

public sealed class SimulationQueue(IProjectAdapter adapter, SimulationOptions options) : BackgroundService
{
    private sealed record Entry(SimulationJob Snapshot, string Json, CancellationTokenSource Cancellation);
    private readonly object gate = new();
    private readonly Dictionary<string, Entry> jobs = new(StringComparer.Ordinal);
    private readonly Channel<string> queue = Channel.CreateBounded<string>(new BoundedChannelOptions(options.QueueCapacity)
    {
        SingleReader = true, FullMode = BoundedChannelFullMode.Wait
    });
    private static bool Terminal(string state) => state is "succeeded" or "failed" or "canceled" or "timedOut";

    public SimulationJob? Submit(string json, string scenario)
    {
        lock (gate)
        {
            if (jobs.Count >= options.HistoryCapacity) return null;
            var snapshot = new SimulationJob(Guid.NewGuid().ToString("N"), "queued", scenario, DateTimeOffset.UtcNow);
            var entry = new Entry(snapshot, json, new());
            jobs.Add(snapshot.Id, entry);
            if (!queue.Writer.TryWrite(snapshot.Id))
            {
                jobs.Remove(snapshot.Id);
                entry.Cancellation.Dispose();
                return null;
            }
            return snapshot;
        }
    }

    public IReadOnlyList<SimulationJob> List()
    {
        lock (gate) return jobs.Values.Select(e => e.Snapshot).OrderByDescending(j => j.SubmittedAt).ToArray();
    }

    public SimulationJob? Find(string id)
    {
        lock (gate) return jobs.TryGetValue(id, out var entry) ? entry.Snapshot : null;
    }

    public SimulationJob? Cancel(string id)
    {
        lock (gate)
        {
            if (!jobs.TryGetValue(id, out var entry)) return null;
            if (Terminal(entry.Snapshot.State)) return entry.Snapshot;
            entry.Cancellation.Cancel();
            // Running jobs acknowledge cancellation before another job can start.
            if (entry.Snapshot.State == "queued")
                jobs[id] = entry with { Snapshot = entry.Snapshot with { State = "canceled", FinishedAt = DateTimeOffset.UtcNow }, Json = "" };
            return jobs[id].Snapshot;
        }
    }

    public int ClearFinished()
    {
        lock (gate)
        {
            var ids = jobs.Where(p => Terminal(p.Value.Snapshot.State)).Select(p => p.Key).ToArray();
            foreach (var id in ids)
            {
                jobs[id].Cancellation.Dispose();
                jobs.Remove(id);
            }
            return ids.Length;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var id in queue.Reader.ReadAllAsync(stoppingToken))
            {
                Entry entry;
                lock (gate)
                {
                    if (!jobs.TryGetValue(id, out var found) || Terminal(found.Snapshot.State)) continue;
                    entry = found with { Snapshot = found.Snapshot with { State = "running", StartedAt = DateTimeOffset.UtcNow } };
                    jobs[id] = entry;
                }
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(entry.Cancellation.Token, stoppingToken);
                deadline.CancelAfter(options.Timeout);
                try
                {
                    var result = await adapter.GenerateAsync(new(entry.Json, entry.Snapshot.Scenario), deadline.Token);
                    deadline.Token.ThrowIfCancellationRequested();
                    Finish(id, "succeeded", result, null);
                }
                catch (OperationCanceledException) when (deadline.IsCancellationRequested)
                {
                    Finish(id, entry.Cancellation.IsCancellationRequested || stoppingToken.IsCancellationRequested ? "canceled" : "timedOut",
                        null, "Simulation stopped; no native MPP was created and Microsoft Project was not started.");
                }
                catch (Exception)
                {
                    Finish(id, "failed", null, "Injected or unexpected fake-adapter failure; no native MPP was created.");
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally
        {
            lock (gate)
                foreach (var id in jobs.Keys.ToArray())
                {
                    var entry = jobs[id];
                    if (!Terminal(entry.Snapshot.State))
                        jobs[id] = entry with { Snapshot = entry.Snapshot with { State = "canceled", FinishedAt = DateTimeOffset.UtcNow }, Json = "" };
                }
        }
    }

    private void Finish(string id, string state, SimulatedResult? result, string? error)
    {
        lock (gate)
        {
            var entry = jobs[id];
            jobs[id] = entry with { Snapshot = entry.Snapshot with { State = state, Result = result, Error = error, FinishedAt = DateTimeOffset.UtcNow }, Json = "" };
        }
    }

    public override void Dispose()
    {
        base.Dispose();
        lock (gate) foreach (var entry in jobs.Values) entry.Cancellation.Dispose();
    }
}
