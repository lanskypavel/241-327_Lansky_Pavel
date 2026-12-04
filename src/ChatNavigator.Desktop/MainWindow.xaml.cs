using ChatNavigator.Core;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace ChatNavigator.Desktop;

public partial class MainWindow : Window
{
    private Workspace? workspace;
    private Preferences preferences = Preferences.Read();
    private bool syncing;
    private const string DemoFile = "Workshop/_chat.txt";
    private const string HelpText = """
    Откройте TXT через Ctrl+O. Если экспорт в ZIP, сначала распакуйте всю папку.
    Слева — поиск, участники и режим просмотра. Справа — полное сообщение и вложения.
    Фото можно увидеть в карточке. Кнопка открытия передаёт поддерживаемый файл приложению Windows.

    Ctrl+F — найти текст       Ctrl+D — закладка
    Alt+← / Alt+→ — соседняя запись в текущей выборке
    Ctrl+S — сохранить состояние       Ctrl+L — загрузить состояние
    F1 — эта справка

    Запуск окна с файлом: ChatNavigator.Desktop.exe "путь к чату.txt"
    Восстановление: ChatNavigator.Desktop.exe --state "сеанс.json"
    Консоль из корня проекта:
    dotnet run --project src/ChatNavigator.Cli -- stats "чат.txt"
    dotnet run --project src/ChatNavigator.Cli -- attachments "чат.txt"
    dotnet run --project src/ChatNavigator.Cli -- search "чат.txt" "текст"
    Все параметры: dotnet run --project src/ChatNavigator.Cli -- --help
    """;
    public MainWindow(string[] args)
    {
        InitializeComponent();
        ApplyPreferences();
        Loaded += (_, _) => Guard(() =>
        {
            if (args.Length == 0) OpenDemo(DemoFile);
            else if (args is ["--state", var path]) SetWorkspace(Storage.Load(path));
            else if (args is ["--help"] or ["-h"]) ShowHelp();
            else if (args.Length == 1) OpenText(args[0]);
            else throw new ArgumentException("Ожидается путь к TXT или --state и путь к JSON. Справка — F1.");
        });
    }
    private void OpenDemo(string relative)
    {
        var chat = Storage.Open(Path.Combine(AppContext.BaseDirectory, "samples", relative));
        var demo = new Workspace(chat);
        if (relative == DemoFile) demo.Select(5);
        SetWorkspace(demo);
    }
    private void OpenText(string path) => SetWorkspace(new Workspace(Storage.Open(path, preferences.Order)));
    private void SetWorkspace(Workspace next)
    {
        if (workspace != null) workspace.Changed -= WorkspaceChanged;
        workspace = next;
        next.Changed += WorkspaceChanged;
        syncing = true;
        try
        {
            Search.Text = next.Filter.Query;
            Authors.ItemsSource = new[] { "Все участники" }.Concat(next.Chat.Authors).ToArray();
            Authors.SelectedIndex = next.Filter.Author == null ? 0 : Authors.Items.IndexOf(next.Filter.Author);
            Mode.SelectedIndex = (int)next.Filter.Mode;
            ChatTitle.Text = next.Chat.Title;
            Title = $"{next.Chat.Title} • Навигатор WhatsApp";
        }
        finally { syncing = false; }
        RefreshEntries();
    }
    private void WorkspaceChanged(object? sender, EventArgs e) => RefreshEntries();
    private void FiltersChanged(object sender, RoutedEventArgs e)
    {
        if (workspace == null || syncing) return;
        workspace.SetFilter(new ChatFilter(Search.Text, Authors.SelectedIndex > 0 ? (string)Authors.SelectedItem : null,
            (ViewMode)Math.Max(0, Mode.SelectedIndex)));
    }
    private void RefreshEntries()
    {
        if (workspace == null) return;
        int? wanted = workspace.SelectedId;
        var rows = workspace.Visible().ToList();
        syncing = true;
        try
        {
            Entries.ItemsSource = rows;
            Entries.SelectedItem = rows.Find(e => e.Id == wanted) ?? rows.FirstOrDefault();
        }
        finally { syncing = false; }
        Empty.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Status.Text = $"Показано {rows.Count} из {workspace.Chat.Entries.Count}   •   Участников {workspace.Chat.Authors.Count}   •   Закладок {workspace.Bookmarks.Count}";
        if (workspace.Chat.SkippedLines > 0) Status.Text += $"   •   Строк до начала чата пропущено: {workspace.Chat.SkippedLines}";
        ShowSelected();
    }
    private void EntryChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!syncing && workspace != null) ShowSelected();
    }
    private void ShowSelected()
    {
        var entry = Entries.SelectedItem as ChatEntry;
        workspace?.Select(entry?.Id);
        RecordNumber.Text = entry == null ? "" : $"СООБЩЕНИЕ  /  {entry.Id:D3}";
        Sender.Text = entry?.Sender ?? "Нет выбранной записи";
        Timestamp.Text = entry?.Stamp ?? "";
        Body.Text = entry?.Text ?? "";
        Attachments.Children.Clear();
        DetailScroll.ScrollToTop();
        Bookmark.IsEnabled = entry != null;
        Previous.IsEnabled = Entries.SelectedIndex > 0;
        Next.IsEnabled = Entries.SelectedIndex >= 0 && Entries.SelectedIndex + 1 < Entries.Items.Count;
        Bookmark.Content = entry != null && workspace!.Bookmarks.Contains(entry.Id) ? "Убрать закладку" : "В закладки";
        if (entry == null || workspace == null) return;
        Entries.ScrollIntoView(entry);
        foreach (var file in entry.Files)
            Attachments.Children.Add(AttachmentCard.Create(file, workspace.Chat.Folder));
    }
    private void Move(int step)
    {
        int target = Entries.SelectedIndex + step;
        if (target >= 0 && target < Entries.Items.Count) Entries.SelectedIndex = target;
    }
    private void ToggleBookmark()
    {
        if (workspace?.SelectedId is int id) workspace.ToggleBookmark(id);
    }
    private void OpenDialog()
    {
        var dialog = new OpenFileDialog { Filter = "Экспорт WhatsApp (*.txt)|*.txt", Title = "Открыть текст переписки" };
        if (dialog.ShowDialog(this) == true) Guard(() => OpenText(dialog.FileName));
    }
    private void LoadDialog()
    {
        var dialog = new OpenFileDialog { Filter = "Состояние (*.json)|*.json", Title = "Восстановить сеанс" };
        if (dialog.ShowDialog(this) == true) Guard(() => SetWorkspace(Storage.Load(dialog.FileName)));
    }
    private void SaveDialog()
    {
        if (workspace == null) return;
        var dialog = new SaveFileDialog { Filter = "Состояние (*.json)|*.json", FileName = "chat-session.json", DefaultExt = ".json" };
        if (dialog.ShowDialog(this) == true) Guard(() =>
        {
            Storage.Save(dialog.FileName, workspace);
            Status.Text = $"Состояние сохранено: {dialog.FileName}";
        });
    }
    private void KeyPressed(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        switch ((Keyboard.Modifiers, key))
        {
            case (ModifierKeys.None, Key.F1): ShowHelp(); break;
            case (ModifierKeys.Control, Key.O): OpenDialog(); break;
            case (ModifierKeys.Control, Key.F): Search.Focus(); Search.SelectAll(); break;
            case (ModifierKeys.Control, Key.S): SaveDialog(); break;
            case (ModifierKeys.Control, Key.L): LoadDialog(); break;
            case (ModifierKeys.Control, Key.D): ToggleBookmark(); break;
            case (ModifierKeys.Alt, Key.Left): Move(-1); break;
            case (ModifierKeys.Alt, Key.Right): Move(1); break;
            default: return;
        }
        e.Handled = true;
    }
    private void ApplyPreferences()
    {
        Large.IsChecked = preferences.LargeText;
        UsDates.IsChecked = preferences.Order == DateOrder.MonthFirst;
        Body.FontSize = preferences.LargeText ? 21 : 16;
        Entries.FontSize = preferences.LargeText ? 17 : 14;
    }
    private void PreferencesClick(object sender, RoutedEventArgs e) => Guard(() =>
    {
        preferences = new Preferences(Large.IsChecked, UsDates.IsChecked ? DateOrder.MonthFirst : DateOrder.DayFirst);
        ApplyPreferences();
        preferences.Save();
    });
    private void ShowHelp() => MessageBox.Show(this, HelpText, "Справка • Навигатор WhatsApp", MessageBoxButton.OK, MessageBoxImage.Information);
    private void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException or NotSupportedException)
        {
            MessageBox.Show(this, ex.Message, "Не удалось выполнить действие", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }
    private void OpenClick(object sender, RoutedEventArgs e) => OpenDialog();
    private void SaveClick(object sender, RoutedEventArgs e) => SaveDialog();
    private void LoadClick(object sender, RoutedEventArgs e) => LoadDialog();
    private void DemoClick(object sender, RoutedEventArgs e) => Guard(() => OpenDemo((string)((MenuItem)sender).Tag));
    private void ExitClick(object sender, RoutedEventArgs e) => Close();
    private void PreviousClick(object sender, RoutedEventArgs e) => Move(-1);
    private void NextClick(object sender, RoutedEventArgs e) => Move(1);
    private void BookmarkClick(object sender, RoutedEventArgs e) => ToggleBookmark();
    private void HelpClick(object sender, RoutedEventArgs e) => ShowHelp();
}
