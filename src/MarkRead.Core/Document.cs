using Markdig;
using Markdig.Extensions.AutoIdentifiers;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Syntax;

namespace MarkRead.Core;

public sealed record Document(string? FilePath, MarkdownDocument Blocks)
{
    public const int MaxFileBytes = 4 * 1024 * 1024;
    public const int MaxImageBytes = 8 * 1024 * 1024;
    public static readonly string[] Extensions = [".md", ".markdown", ".mdown", ".mkd", ".mkdn"];
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder
        {
            MaximumNestingDepth = 48
        }
        .DisableHtml()
        .UseAutoIdentifiers(AutoIdentifierOptions.GitHub)
        .UseAutoLinks()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UseTaskLists()
        .UsePipeTables()
        .Build();

    public static Document Parse(string text, string? path = null)
    {
        var markdown = Markdown.Parse(text, Pipeline);
        if (markdown.Descendants().Skip(25_000).Any())
            throw new InvalidDataException("Слишком много элементов в документе.");
        return new Document(path, markdown);
    }

    public static async Task<Document> ReadAsync(string path, CancellationToken token)
    {
        var full = Path.GetFullPath(path);
        if (!Extensions.Contains(Path.GetExtension(full), StringComparer.OrdinalIgnoreCase) || !LocalFile(full))
            throw new InvalidDataException("Выберите локальный Markdown-файл без перенаправлений.");
        var bytes = await ReadBytesAsync(full, MaxFileBytes, token);
        using var reader = new StreamReader(new MemoryStream(bytes), detectEncodingFromByteOrderMarks: true);
        var text = await reader.ReadToEndAsync(token);
        return Parse(text, full);
    }

    public static async Task<byte[]> ReadBytesAsync(string path, int limit, CancellationToken token)
    {
        await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.Asynchronous | FileOptions.SequentialScan);
        var length = stream.Length;
        if (length > limit) throw new InvalidDataException($"Файл больше {limit / 1024 / 1024} МБ.");
        var data = new byte[length];
        await stream.ReadExactlyAsync(data, token);
        return data;
    }

    // Only relative references beneath the opened file's directory. Resolve and check each
    // component before reading: a directory junction can otherwise leave that directory.
    public string? ResolveLocal(string reference, bool image)
    {
        if (FilePath is null || string.IsNullOrWhiteSpace(reference)) return null;
        try
        {
            var name = Uri.UnescapeDataString(reference.Split('#', '?')[0]).Replace('\\', '/');
            if (name.StartsWith('/') || name.Contains(':') || name.Any(char.IsControl)) return null;
            if (name.Split('/').Any(s => s.TrimEnd() == ".." || (s != "." && s.EndsWith('.')))) return null;
            if (!image && !Extensions.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase))
                return null;
            var directory = Path.GetDirectoryName(FilePath)!;
            var candidate = Path.GetFullPath(name, directory);
            var relative = Path.GetRelativePath(directory, candidate);
            if (Path.IsPathRooted(relative) || relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar))
                return null;
            return LocalFile(candidate) ? candidate : null;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    static bool LocalFile(string path)
    {
        if (path.StartsWith(@"\\") || path.StartsWith("//")) return false;
        var root = Path.GetPathRoot(path)!;
        if (OperatingSystem.IsWindows() && new DriveInfo(root).DriveType == DriveType.Network) return false;
        var part = root;
        foreach (var component in path[root.Length..].Split(Path.DirectorySeparatorChar))
        {
            part = Path.Combine(part, component);
            if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0) return false;
        }
        return !File.GetAttributes(path).HasFlag(FileAttributes.Directory);
    }
}
