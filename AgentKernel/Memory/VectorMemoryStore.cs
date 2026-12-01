using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Memory;

public sealed class VectorMemoryStore(IOptions<AgentOptions> options)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _path = ResolvePath(options.Value);
    private List<MemoryEntry> _entries = [];
    private bool _loaded;

    public async Task RememberAsync(string text, float[] embedding, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(text))
            throw new ArgumentException("Memory text cannot be empty.");
        if (text.Length > 10_000)
            throw new ArgumentException("Memory text exceeds 10,000 characters.");
        if (embedding.Length == 0)
            throw new ArgumentException("Memory embedding cannot be empty.");

        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            _entries.Add(new MemoryEntry(Guid.NewGuid(), text.Trim(), embedding, DateTimeOffset.UtcNow));
            if (_entries.Count > 3000)
                _entries.RemoveRange(0, _entries.Count - 3000);
            await SaveAsync(cancellationToken);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<IReadOnlyList<MemoryMatch>> SearchAsync(
        float[] queryEmbedding,
        int count,
        CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            await EnsureLoadedAsync(cancellationToken);
            return _entries
                .Select(entry => new MemoryMatch(entry.Text, entry.CreatedAt, CosineSimilarity(queryEmbedding, entry.Embedding)))
                .Where(match => double.IsFinite(match.Score))
                .OrderByDescending(match => match.Score)
                .Take(Math.Clamp(count, 1, 10))
                .ToArray();
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task EnsureLoadedAsync(CancellationToken cancellationToken)
    {
        if (_loaded)
            return;
        _loaded = true;
        if (!File.Exists(_path))
            return;

        try
        {
            await using var stream = File.OpenRead(_path);
            _entries = await JsonSerializer.DeserializeAsync<List<MemoryEntry>>(stream, JsonOptions, cancellationToken) ?? [];
        }
        catch (JsonException)
        {
            _entries = [];
        }
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
        var tempPath = _path + ".tmp";
        await using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await JsonSerializer.SerializeAsync(stream, _entries, JsonOptions, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        File.Move(tempPath, _path, overwrite: true);
    }

    private static string ResolvePath(AgentOptions options)
    {
        var path = Path.IsPathRooted(options.MemoryStorePath)
            ? options.MemoryStorePath
            : Path.Combine(options.WorkspaceRoot, options.MemoryStorePath);
        return Path.GetFullPath(path);
    }

    private static double CosineSimilarity(IReadOnlyList<float> left, IReadOnlyList<float> right)
    {
        if (left.Count == 0 || left.Count != right.Count)
            return double.NaN;
        double dot = 0;
        double leftNorm = 0;
        double rightNorm = 0;
        for (var i = 0; i < left.Count; i++)
        {
            dot += left[i] * right[i];
            leftNorm += left[i] * left[i];
            rightNorm += right[i] * right[i];
        }
        return leftNorm == 0 || rightNorm == 0 ? double.NaN : dot / (Math.Sqrt(leftNorm) * Math.Sqrt(rightNorm));
    }

    private sealed record MemoryEntry(Guid Id, string Text, float[] Embedding, DateTimeOffset CreatedAt);
}

public sealed record MemoryMatch(string Text, DateTimeOffset CreatedAt, double Score);
