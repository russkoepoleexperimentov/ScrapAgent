using System.Text;
using Microsoft.Extensions.Options;
using ScrapAgent.AgentKernel.Configuration;

namespace ScrapAgent.AgentKernel.Context;

public sealed class InstructionContextProvider(IOptions<AgentOptions> options)
{
    private static readonly HashSet<string> IgnoredDirectories = new(StringComparer.OrdinalIgnoreCase)
    {
        ".git", ".vs", "bin", "obj", "node_modules", ".venv", "venv", "packages"
    };

    public string Load()
    {
        var root = Path.GetFullPath(options.Value.WorkspaceRoot);
        if (!Directory.Exists(root))
            return "Workspace directory does not exist yet. File tools are restricted to the configured workspace.";

        var files = EnumerateInstructionFiles(root).ToArray();
        var output = new StringBuilder();
        var limit = Math.Max(1000, options.Value.MaxInstructionCharacters);

        foreach (var file in files)
        {
            if (output.Length >= limit)
                break;

            var remaining = limit - output.Length;
            var content = File.ReadAllText(file);
            if (content.Length > remaining)
                content = content[..remaining];

            output.AppendLine($"--- Instructions: {Path.GetRelativePath(root, file)} ---");
            output.AppendLine(content);
        }

        return output.Length == 0
            ? "No AGENTS.md or SKILL.md files were found in the workspace."
            : output.ToString();
    }

    private static IEnumerable<string> EnumerateInstructionFiles(string root)
    {
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.TryPop(out var directory))
        {
            FileAttributes attributes;
            try
            {
                attributes = File.GetAttributes(directory);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            if ((attributes & FileAttributes.ReparsePoint) != 0 && !Path.GetFullPath(directory).Equals(root, StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var name in new[] { "AGENTS.md", "SKILL.md" })
            {
                var path = Path.Combine(directory, name);
                if (File.Exists(path))
                    yield return path;
            }

            IEnumerable<string> children;
            try
            {
                children = Directory.EnumerateDirectories(directory);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var child in children)
            {
                if (!IgnoredDirectories.Contains(Path.GetFileName(child)))
                    pending.Push(child);
            }
        }
    }
}
