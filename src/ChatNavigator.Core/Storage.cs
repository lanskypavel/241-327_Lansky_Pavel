using System.Text;
using System.Text.Json;

namespace ChatNavigator.Core;

public static class Storage
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) };
    private sealed record Snapshot(int Version, string Source, string Text, DateOrder Order, ChatFilter Filter, int[] Bookmarks, int? Selected);
    public static ChatDocument Open(string path, DateOrder order = DateOrder.DayFirst) =>
        new WhatsAppParser().Parse(path, File.ReadAllText(path, new UTF8Encoding(false, true)), order);

    public static void Save(string path, Workspace ws)
    {
        var source = Path.GetRelativePath(Path.GetDirectoryName(Path.GetFullPath(path))!, ws.Chat.SourcePath);
        WriteJson(path, new Snapshot(1, source, ws.Chat.RawText, ws.Chat.Order, ws.Filter, ws.Bookmarks.Order().ToArray(), ws.SelectedId));
    }
    public static Workspace Load(string path)
    {
        var s = JsonSerializer.Deserialize<Snapshot>(File.ReadAllText(path), Options);
        if (s is null || s.Version != 1 || string.IsNullOrWhiteSpace(s.Source) || string.IsNullOrEmpty(s.Text)
            || s.Filter?.Query == null || s.Bookmarks == null || !Enum.IsDefined(s.Order) || !Enum.IsDefined(s.Filter.Mode))
            throw new InvalidDataException("Неверный формат или версия файла состояния.");
        var source = Path.GetFullPath(s.Source, Path.GetDirectoryName(Path.GetFullPath(path))!);
        var ws = new Workspace(new WhatsAppParser().Parse(source, s.Text, s.Order));
        foreach (int id in s.Bookmarks.Distinct())
        {
            if (id < 1 || id > ws.Chat.Entries.Count) throw new InvalidDataException("Некорректный номер закладки.");
            ws.ToggleBookmark(id);
        }
        ws.SetFilter(s.Filter);
        ws.Select(s.Selected);
        return ws;
    }
    public static void WriteJson<T>(string path, T data)
    {
        path = Path.GetFullPath(path);
        string folder = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(folder);
        string temp = Path.Combine(folder, $".{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(data, Options));
            File.Move(temp, path, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

public sealed record Preferences(bool LargeText = false, DateOrder Order = DateOrder.DayFirst)
{
    public static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ChatNavigator", "settings.json");
    public static Preferences Read()
    {
        try
        {
            var p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(FilePath));
            if (p != null && Enum.IsDefined(p.Order)) return p;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        return new();
    }
    public void Save() => Storage.WriteJson(FilePath, this);
}
