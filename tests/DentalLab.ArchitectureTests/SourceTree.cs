// Small source-tree helper for architecture rules that need a file:line
// report (NetArchTest reports type names, not source locations). Comments and
// string literals are blanked so a rule cannot be triggered by prose.

using System.Collections.Concurrent;
using System.Text;

namespace DentalLab.ArchitectureTests;

internal static class SourceTree
{
    private static readonly ConcurrentDictionary<string, string> StrippedCache = new(StringComparer.OrdinalIgnoreCase);

    public static string Root { get; } = FindRoot();

    public static string ProjectDirectory(string project) =>
        Path.Combine(Root, "src", project);

    public static string ProjectFile(string project) =>
        Path.Combine(ProjectDirectory(project), project + ".csproj");

    public static string ReadProjectFile(string project) =>
        File.ReadAllText(ProjectFile(project));

    public static IEnumerable<string> EnumerateCs(string project, string? subdirectory)
    {
        var directory = subdirectory is null
            ? ProjectDirectory(project)
            : Path.Combine(ProjectDirectory(project), subdirectory);

        if (!Directory.Exists(directory))
            yield break;

        foreach (var file in EnumerateCsRecursive(directory))
            yield return file;
    }

    private static IEnumerable<string> EnumerateCsRecursive(string directory)
    {
        foreach (var file in Directory.EnumerateFiles(directory, "*.cs"))
        {
            if (!IsGeneratedPath(file)) yield return file;
        }

        foreach (var child in Directory.EnumerateDirectories(directory))
        {
            var name = Path.GetFileName(child);
            if (name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || name.Equals("obj", StringComparison.OrdinalIgnoreCase))
                continue;

            foreach (var file in EnumerateCsRecursive(child))
                yield return file;
        }
    }

    public static string ReadStripped(string file) =>
        StrippedCache.GetOrAdd(file, path => StripCommentsAndStrings(File.ReadAllText(path)));

    public static IEnumerable<(string File, int Line, string Text)> FindLines(
        string project, string? subdirectory, params string[] needles)
    {
        foreach (var file in EnumerateCs(project, subdirectory))
        {
            var relative = Path.GetRelativePath(Root, file).Replace('\\', '/');
            var lines = ReadStripped(file).Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                foreach (var needle in needles)
                {
                    if (lines[i].Contains(needle, StringComparison.Ordinal))
                    {
                        yield return (relative, i + 1, lines[i].Trim());
                        break;
                    }
                }
            }
        }
    }


    public static bool IsGeneratedPath(string path) =>
        path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
        || path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
        || path.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase)
        || path.Contains($"{Path.DirectorySeparatorChar}Migrations{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase);

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (Directory.Exists(Path.Combine(directory.FullName, "frontend", "src")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new InvalidOperationException("Repository root (frontend/src) not found from " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// Blanks comments and string/char literal contents while preserving line
    /// breaks, so line numbers still point at the original source line.
    /// </summary>
    public static string StripCommentsAndStrings(string text)
    {
        var output = new StringBuilder(text.Length);
        var state = State.Normal;

        for (var i = 0; i < text.Length; i++)
        {
            var current = text[i];
            var next = i + 1 < text.Length ? text[i + 1] : '\0';

            switch (state)
            {
                case State.Normal:
                    if (current == '/' && next == '/')
                    {
                        output.Append("  ");
                        i++;
                        state = State.LineComment;
                    }
                    else if (current == '/' && next == '*')
                    {
                        output.Append("  ");
                        i++;
                        state = State.BlockComment;
                    }
                    else if (current == '@' && next == '"')
                    {
                        output.Append("  ");
                        i++;
                        state = State.VerbatimString;
                    }
                    else if (current == '$' && next == '"')
                    {
                        output.Append("  ");
                        i++;
                        state = State.String;
                    }
                    else if (current == '"')
                    {
                        output.Append(' ');
                        state = State.String;
                    }
                    else if (current == '\'')
                    {
                        output.Append(' ');
                        state = State.Char;
                    }
                    else
                    {
                        output.Append(current);
                    }
                    break;

                case State.LineComment:
                    if (current == '\n')
                    {
                        output.Append('\n');
                        state = State.Normal;
                    }
                    else
                    {
                        output.Append(' ');
                    }
                    break;

                case State.BlockComment:
                    if (current == '*' && next == '/')
                    {
                        output.Append("  ");
                        i++;
                        state = State.Normal;
                    }
                    else
                    {
                        output.Append(current == '\n' ? '\n' : ' ');
                    }
                    break;

                case State.String:
                    if (current == '\\' && i + 1 < text.Length)
                    {
                        output.Append("  ");
                        i++;
                    }
                    else if (current == '"')
                    {
                        output.Append(' ');
                        state = State.Normal;
                    }
                    else
                    {
                        output.Append(current == '\n' ? '\n' : ' ');
                    }
                    break;

                case State.VerbatimString:
                    if (current == '"' && next == '"')
                    {
                        output.Append("  ");
                        i++;
                    }
                    else if (current == '"')
                    {
                        output.Append(' ');
                        state = State.Normal;
                    }
                    else
                    {
                        output.Append(current == '\n' ? '\n' : ' ');
                    }
                    break;

                case State.Char:
                    if (current == '\\' && i + 1 < text.Length)
                    {
                        output.Append("  ");
                        i++;
                    }
                    else if (current == '\'')
                    {
                        output.Append(' ');
                        state = State.Normal;
                    }
                    else
                    {
                        output.Append(current == '\n' ? '\n' : ' ');
                    }
                    break;
            }
        }

        return output.ToString();
    }

    private enum State
    {
        Normal,
        LineComment,
        BlockComment,
        String,
        VerbatimString,
        Char
    }
}
