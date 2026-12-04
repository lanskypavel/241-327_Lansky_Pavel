namespace ChatNavigator.Core;

public sealed record ChatFilter(string Query = "", string? Author = null, ViewMode Mode = ViewMode.All);
public sealed class Workspace
{
    public ChatDocument Chat { get; }
    public ChatFilter Filter { get; private set; } = new();
    public int? SelectedId { get; private set; }
    private readonly HashSet<int> bookmarks = [];
    public IReadOnlySet<int> Bookmarks => bookmarks;
    public event EventHandler? Changed;
    public Workspace(ChatDocument chat) => Chat = chat;

    public IEnumerable<ChatEntry> Visible()
    {
        return Chat.Entries.Where(e =>
            (Filter.Mode != ViewMode.Bookmarks || bookmarks.Contains(e.Id)) &&
            (Filter.Mode != ViewMode.Attachments || e.Files.Count > 0) &&
            (Filter.Author == null || e is UserEntry && string.Equals(e.Sender, Filter.Author, StringComparison.OrdinalIgnoreCase)) &&
            (Filter.Query.Length == 0 || e.Text.Contains(Filter.Query, StringComparison.OrdinalIgnoreCase)
             || e.Sender.Contains(Filter.Query, StringComparison.OrdinalIgnoreCase)));
    }
    public void SetFilter(ChatFilter filter)
    {
        Filter = filter;
        Changed?.Invoke(this, EventArgs.Empty);
    }
    public void Select(int? id)
    {
        SelectedId = id is > 0 && id <= Chat.Entries.Count ? id : null;
    }
    public void ToggleBookmark(int id)
    {
        if (id < 1 || id > Chat.Entries.Count) throw new ArgumentOutOfRangeException(nameof(id));
        if (!bookmarks.Remove(id)) bookmarks.Add(id);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
