using ChatNavigator.Core;
using System.Text;
using System.Text.Json;

Console.OutputEncoding = Encoding.UTF8;
string samples = Path.Combine(AppContext.BaseDirectory, "samples");
string sample(string file) => Path.Combine(samples, file);
var parser = new WhatsAppParser();
ChatDocument parse(string text, DateOrder order = DateOrder.DayFirst) => parser.Parse("chat.txt", text, order);
var practice = Storage.Open(sample("Practice/demo_chat1.txt"));
var workshop = Storage.Open(sample("Workshop/_chat.txt"));
var trip = Storage.Open(sample("Trip/Trip.txt"));
int passed = 0, failed = 0;
void check(string name, Action test)
{
    try { test(); Console.WriteLine("OK  " + name); passed++; }
    catch (Exception ex) { Console.Error.WriteLine("ОШИБКА  " + name + " — " + ex.Message); failed++; }
}
void expect(bool value) { if (!value) throw new Exception("Результат отличается от ожидаемого."); }
void rejects<T>(Action action) where T : Exception
{
    try { action(); } catch (T) { return; }
    throw new Exception("Ожидалось исключение " + typeof(T).Name);
}
check("Оригинал преподавателя: 37 записей, 7 служебных, 5 участников", () =>
    expect(practice.Entries.Count == 37 && practice.Entries.OfType<SystemEntry>().Count() == 7 && practice.Authors.Count == 5));
check("Опрос и блок кода сохраняют переносы", () =>
    expect(practice.Entries.Any(e => e.Text.Contains("ОПРОС:\n") && e.Text.Contains("ОПЦИЯ:")) &&
           practice.Entries.Any(e => e.Text.Contains("```csharp\nint[]") && e.Text.Contains("Ожидаю: 2, 4."))));
check("Все четыре отметки отсутствующих медиа распознаны", () =>
    expect(practice.Entries.SelectMany(x => x.Files).Count(a => a.Omitted) == 4));
check("Имя вложения из задания и подпись прочитаны", () =>
    expect(workshop.Entries[4].Files.Single().Name == "00000025-PHOTO-2025-08-02-22-34-58.jpg" &&
           workshop.Entries[4].Text.Contains("Схема расстановки")));
check("Фото и PDF найдены, отсутствующий JPEG помечен", () =>
    expect(workshop.Entries.SelectMany(e => e.Files).Select(f => f.Resolve(workshop.Folder) != null)
        .SequenceEqual(new[] { true, true, false })));
check("Android: дата, английская отметка и подпапка Media", () =>
    expect(trip.Entries.Count == 7 && trip.Entries[0].Time == new DateTime(2025,9,14,8,15,0) &&
        trip.Entries[2].Files.Single().Resolve(trip.Folder) != null && trip.Entries[4].Files.Single().Omitted));
check("Несколько файлов в одной записи", () =>
    expect(parse("[1.2.25, 09:00] А: <attached: 1.jpg>\n<прикреплено: 2.jpg>").Entries.Single().Files.Count == 2));
check("Неоднозначная дата: DMY, MDY и AM/PM", () =>
{
    const string line = "3/4/25, 9:17 PM - A: ok";
    expect(parse(line).Entries[0].Time == new DateTime(2025,4,3,21,17,0));
    expect(parse(line, DateOrder.MonthFirst).Entries[0].Time == new DateTime(2025,3,4,21,17,0));
});
check("ISO-дата, 12 AM, скрытые символы и BOM", () =>
    expect(parse("\uFEFF[2025-08-02, 12:01\u202fAM] \u202aИра\u202c: да").Entries[0] is UserEntry
        { Author: "Ира", Time.Hour: 0, Time.Month: 8 }));
check("Преамбула и пустая строка внутри сообщения", () =>
{
    var c = parse("Преамбула\n[1.2.25, 09:00] А: один\n\nтри");
    expect(c.SkippedLines == 1 && c.Entries.Single().Text == "один\n\nтри");
});
check("Пустой экспорт и несуществующая дата отклонены", () =>
{
    rejects<InvalidDataException>(() => parse(""));
    rejects<InvalidDataException>(() => parse("[31.02.2025, 09:00] А: нет"));
});
check("Режим, автор и поиск применяются вместе, регистр не важен", () =>
{
    var w = new Workspace(workshop);
    w.SetFilter(new ChatFilter("PHOTO", "илья", ViewMode.Attachments));
    expect(w.Visible().Single().Id == 5);
    w.SetFilter(new ChatFilter("несуществующий запрос"));
    expect(!w.Visible().Any());
});
check("Закладка добавляется и снимается, представление получает события", () =>
{
    var w = new Workspace(workshop); int events = 0;
    w.Changed += (_, _) => events++;
    w.ToggleBookmark(5); w.SetFilter(new ChatFilter(Mode: ViewMode.Bookmarks));
    expect(w.Visible().Single().Id == 5);
    w.ToggleBookmark(5);
    expect(!w.Visible().Any() && events == 3);
});
check("Пути во внешние папки не интерпретируются как вложения", () =>
    expect(new[] { "../_chat.txt", @"..\_chat.txt", workshop.SourcePath, "x:y" }
        .All(n => new Attachment(n).Resolve(workshop.Folder) == null)));
var scratch = Directory.CreateTempSubdirectory("ChatNavigator-").FullName;
try
{
    check("Состояние переживает замену файла, удаление TXT и перенос папки", () =>
    {
        string folder = Path.Combine(scratch, "original");
        Directory.CreateDirectory(folder);
        string txt = Path.Combine(folder, "_chat.txt"), state = Path.Combine(folder, "сеанс.json");
        File.Copy(workshop.SourcePath, txt);
        string photo = workshop.Entries[4].Files.Single().Name;
        File.Copy(Path.Combine(workshop.Folder, photo), Path.Combine(folder, photo));
        var w = new Workspace(Storage.Open(txt));
        Storage.Save(state, w);
        w.ToggleBookmark(5); w.SetFilter(new ChatFilter("Схема", "Илья", ViewMode.Bookmarks)); w.Select(5);
        Storage.Save(state, w);
        File.Delete(txt);
        string moved = Path.Combine(scratch, "moved");
        Directory.Move(folder, moved);
        var loaded = Storage.Load(Path.Combine(moved, "сеанс.json"));
        expect(loaded.Filter == w.Filter && loaded.SelectedId == 5 && loaded.Bookmarks.SetEquals([5]) &&
            loaded.Visible().Single().Files.Single().Resolve(loaded.Chat.Folder) == Path.Combine(moved, photo));
    });
    check("Повреждённое и несовместимое состояние отклоняется", () =>
    {
        var path = Path.Combine(scratch, "broken.json");
        File.WriteAllText(path, "{"); rejects<JsonException>(() => Storage.Load(path));
        File.WriteAllText(path, """{"Version":42}"""); rejects<InvalidDataException>(() => Storage.Load(path));
    });
}
finally { Directory.Delete(scratch, true); }
Console.WriteLine($"Проверок пройдено: {passed}; ошибок: {failed}.");
return failed == 0 ? 0 : 1;
