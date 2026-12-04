namespace ChatNavigator.Core;

public enum DateOrder { DayFirst, MonthFirst }
public enum ViewMode { All, Attachments, Bookmarks }

public abstract record ChatEntry(int Id, DateTime Time, string Text)
{
    public abstract string Sender { get; }
    public string Summary
    {
        get
        {
            int end = Text.IndexOf('\n');
            int length = end < 0 ? Text.Length : end;
            return length > 140 ? Text[..140] + "…" : Text[..length];
        }
    }
    public string Stamp => Time.ToString("dd.MM.yyyy  HH:mm:ss");
    public virtual IReadOnlyList<Attachment> Files => Array.Empty<Attachment>();
}
public sealed record SystemEntry(int Number, DateTime At, string Body) : ChatEntry(Number, At, Body)
{
    public override string Sender => "Система";
}
public sealed record UserEntry(int Number, DateTime At, string Body, string Author, IReadOnlyList<Attachment> Media)
    : ChatEntry(Number, At, Body)
{
    public override string Sender => Author;
    public override IReadOnlyList<Attachment> Files => Media;
}
public sealed record Attachment(string Name, bool Omitted = false)
{
    // Only plain filenames from this export are eligible for opening.
    public string? Resolve(string folder)
    {
        if (Omitted || string.IsNullOrWhiteSpace(Name) || Name is "." or ".." ||
            Name.IndexOfAny("/\\:*?\"<>|\0".ToCharArray()) >= 0 || Name.Any(char.IsControl))
            return null;

        foreach (var directory in new[] { folder, Path.Combine(folder, "Media") })
        {
            if (!Directory.Exists(directory)) continue;
            if (new DirectoryInfo(directory).Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
            string path = Path.Combine(directory, Name);
            if (File.Exists(path) && !File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
                return path;
        }
        return null;
    }
}
public sealed record ChatDocument(string SourcePath, string RawText, DateOrder Order, IReadOnlyList<ChatEntry> Entries,
    int SkippedLines)
{
    public string Folder => Path.GetDirectoryName(SourcePath)!;
    public string Title => Path.GetFileName(SourcePath);
    public IReadOnlyList<string> Authors { get; } = Entries.OfType<UserEntry>().Select(x => x.Author)
        .Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.OrdinalIgnoreCase).ToArray();
}

public interface IChatParser
{
    ChatDocument Parse(string sourcePath, string text, DateOrder order = DateOrder.DayFirst);
}
