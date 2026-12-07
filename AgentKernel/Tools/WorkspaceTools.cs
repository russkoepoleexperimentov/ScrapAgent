using System.Text.Json;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Tools;

public abstract class WorkspaceTool(IOptions<AgentOptions> options) : IAgentTool
{
    private readonly string _root = Path.GetFullPath(options.Value.WorkspaceRoot);
    protected string WorkspaceRoot => _root;

    public abstract string Name { get; }
    public abstract string Description { get; }
    public abstract JsonElement Parameters { get; }
    public virtual bool RequiresApproval(JsonElement arguments) => false;

    protected string ResolvePath(string? relativePath)
    {
        var path = string.IsNullOrWhiteSpace(relativePath) ? "." : relativePath;
        var fullPath = Path.GetFullPath(Path.Combine(_root, path));
        var relative = Path.GetRelativePath(_root, fullPath);
        if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new UnauthorizedAccessException("Path escapes the configured workspace root.");

        // A lexically contained path can still escape through a symlink/junction.
        var current = _root;
        foreach (var segment in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
        {
            if (segment is "" or ".")
                continue;
            current = Path.Combine(current, segment);
            if ((File.Exists(current) || Directory.Exists(current)) &&
                (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new UnauthorizedAccessException("Workspace tools do not follow symlinks or junctions.");
        }
        return fullPath;
    }

    protected static JsonElement Schema(string json) => JsonDocument.Parse(json).RootElement.Clone();

    public abstract Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken);
}

public sealed class ListWorkspaceTool(IOptions<AgentOptions> options) : WorkspaceTool(options)
{
    public override string Name => "list_workspace";
    public override string Description => "List files and folders under the configured workspace. Use this to inspect the project hierarchy.";
    public override JsonElement Parameters => Schema("""
        {"type":"object","properties":{"path":{"type":"string","description":"Relative directory path; defaults to workspace root"},"maxDepth":{"type":"integer","minimum":1,"maximum":6}},"additionalProperties":false}
        """);

    public override Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var path = ResolvePath(arguments.TryGetProperty("path", out var pathValue) ? pathValue.GetString() : ".");
        if (!Directory.Exists(path))
            throw new DirectoryNotFoundException("Requested directory does not exist.");

        var maxDepth = arguments.TryGetProperty("maxDepth", out var depthValue) && depthValue.TryGetInt32(out var parsedDepth)
            ? Math.Clamp(parsedDepth, 1, 6)
            : 3;
        var lines = new List<string>();
        Enumerate(path, path, 0, maxDepth, lines, cancellationToken);
        return Task.FromResult(string.Join(Environment.NewLine, lines.Take(1000)));
    }

    private static readonly HashSet<string> Ignored = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", ".vs", "bin", "obj", "node_modules", ".venv", "venv", "packages"
    };

    private static void Enumerate(string root, string current, int depth, int maxDepth, List<string> lines, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (depth >= maxDepth)
            return;

        foreach (var entry in Directory.EnumerateFileSystemEntries(current).OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var name = Path.GetFileName(entry);
            if (Directory.Exists(entry))
            {
                if (Ignored.Contains(name) || (File.GetAttributes(entry) & FileAttributes.ReparsePoint) != 0)
                    continue;
                lines.Add($"{Path.GetRelativePath(root, entry)}{Path.DirectorySeparatorChar}");
                Enumerate(root, entry, depth + 1, maxDepth, lines, cancellationToken);
            }
            else
            {
                lines.Add(Path.GetRelativePath(root, entry));
            }
        }
    }
}

public sealed class ReadWorkspaceFileTool(IOptions<AgentOptions> options) : WorkspaceTool(options)
{
    public override string Name => "read_file";
    public override string Description => "Read a UTF-8 text file inside the configured workspace.";
    public override JsonElement Parameters => Schema("""
        {"type":"object","properties":{"path":{"type":"string","description":"File path relative to workspace root"}},"required":["path"],"additionalProperties":false}
        """);

    public override async Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var path = ResolvePath(arguments.GetProperty("path").GetString());
        var info = new FileInfo(path);
        if (!info.Exists)
            throw new FileNotFoundException("Requested file does not exist.");
        if (info.Length > 512_000)
            throw new InvalidOperationException("File exceeds the 512 KB read limit.");
        return await File.ReadAllTextAsync(path, cancellationToken);
    }
}

public sealed class WriteWorkspaceFileTool(IOptions<AgentOptions> options) : WorkspaceTool(options)
{
    public override bool RequiresApproval(JsonElement arguments) => true;
    public override string Name => "write_file";
    public override string Description => "Create or replace a UTF-8 text file inside the configured workspace. Only use when the user requested a file change.";
    public override JsonElement Parameters => Schema("""
        {"type":"object","properties":{"path":{"type":"string","description":"File path relative to workspace root"},"content":{"type":"string","description":"Complete new file contents"}},"required":["path","content"],"additionalProperties":false}
        """);

    public override async Task<string> ExecuteAsync(JsonElement arguments, CancellationToken cancellationToken)
    {
        var path = ResolvePath(arguments.GetProperty("path").GetString());
        var content = arguments.GetProperty("content").GetString() ?? string.Empty;
        if (content.Length > 512_000)
            throw new InvalidOperationException("File content exceeds the 512 KB write limit.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllTextAsync(path, content, cancellationToken);
        return $"Wrote {content.Length} characters to {Path.GetRelativePath(WorkspaceRoot, path)}.";
    }
}
