using ChatNavigator.Core;
using System.Text;

Console.OutputEncoding = new UTF8Encoding(false);
const string help = """
Навигатор по чату WhatsApp · CLI
  stats <чат.txt> [--mdy]
  search <чат.txt> <текст> [--author "Имя"] [--mdy]
  attachments <чат.txt> [--mdy]
  session <состояние.json>
Команды принимают пути в кавычках. --mdy читает даты как месяц/день/год.
""";
if (args.Length == 0 || args[0] is "--help" or "-h")
{
    Console.WriteLine(help);
    return 0;
}
try
{
    if (args.Length < 2) throw new ArgumentException("Укажите входной файл.");
    string cmd = args[0];
    if (cmd is not ("stats" or "search" or "attachments" or "session"))
        throw new ArgumentException("Неизвестная команда.");
    if (cmd == "search" && args.Length < 3) throw new ArgumentException("Укажите текст поиска.");
    var order = DateOrder.DayFirst;
    string? author = null;
    for (int i = cmd == "search" ? 3 : 2; i < args.Length; i++)
    {
        if (args[i] == "--mdy" && cmd != "session") order = DateOrder.MonthFirst;
        else if (args[i] == "--author" && cmd == "search" && i + 1 < args.Length) author = args[++i];
        else throw new ArgumentException("Неизвестный или неполный параметр: " + args[i]);
    }
    var ws = cmd == "session" ? Storage.Load(args[1]) : new Workspace(Storage.Open(args[1], order));
    if (cmd == "stats")
    {
        Console.WriteLine($"Записей: {ws.Chat.Entries.Count}; служебных: {ws.Chat.Entries.OfType<SystemEntry>().Count()}; участников: {ws.Chat.Authors.Count}; вложений: {ws.Chat.Entries.Sum(x => x.Files.Count)}.");
        foreach (var group in ws.Chat.Entries.OfType<UserEntry>().GroupBy(x => x.Author).OrderByDescending(g => g.Count()))
            Console.WriteLine($"{group.Key} — {group.Count()}");
    }
    else if (cmd == "attachments")
    {
        foreach (var e in ws.Chat.Entries)
            foreach (var f in e.Files)
                Console.WriteLine($"#{e.Id}  {e.Sender}  {f.Name}  [{(f.Omitted ? "без файла в экспорте" : f.Resolve(ws.Chat.Folder) is null ? "не найден" : "доступен")}]");
    }
    else
    {
        if (cmd == "search") ws.SetFilter(new ChatFilter(args[2], author));
        if (cmd == "session") Console.WriteLine($"Чат: {ws.Chat.Title}; закладок: {ws.Bookmarks.Count}; выбранная запись: {ws.SelectedId?.ToString() ?? "—"}");
        var entries = ws.Visible().ToArray();
        foreach (var e in entries) Console.WriteLine($"#{e.Id}  {e.Stamp}  {e.Sender}\n{e.Text}\n");
        Console.WriteLine($"Показано: {entries.Length}.");
    }
    if (ws.Chat.SkippedLines > 0) Console.Error.WriteLine($"Строк до первой записи пропущено: {ws.Chat.SkippedLines}.");
    return 0;
}
catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or System.Text.Json.JsonException or InvalidDataException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}
