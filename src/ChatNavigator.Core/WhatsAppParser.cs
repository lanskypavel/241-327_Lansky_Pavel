using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ChatNavigator.Core;

public sealed class WhatsAppParser : IChatParser
{
    private static readonly Regex Header = new(
        @"^(?:\[(?<d>\d{1,4}[-./]\d{1,2}[-./]\d{1,4}),?\s+(?<t>\d{1,2}:\d{2}(?::\d{2})?(?:\s*[AP]M)?)\]\s*|(?<d>\d{1,4}[-./]\d{1,2}[-./]\d{1,4}),?\s+(?<t>\d{1,2}:\d{2}(?::\d{2})?(?:\s*[AP]M)?)\s+[-–]\s+)(?<body>.*)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex Marks = new(@"[\u200e\u200f\u202a-\u202e\u2066-\u2069\ufeff]");
    private static readonly Regex Media = new(
        @"<\s*(?:прикреплено|attached)\s*:\s*(?<name>[^<>\r\n]+)>|^(?<name>[^<>\r\n]+?)\s*\((?:file attached|файл прикрепл[её]н)\)\s*$",
        RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
    private static readonly HashSet<string> Omitted = new(StringComparer.OrdinalIgnoreCase)
    {
        "<Media omitted>", "Media omitted", "изображение отсутствует", "аудиофайл отсутствует",
        "видео отсутствует", "документ отсутствует", "стикер отсутствует", "медиафайл отсутствует",
        "image omitted", "video omitted", "audio omitted", "document omitted", "sticker omitted"
    };
    public ChatDocument Parse(string sourcePath, string text, DateOrder order = DateOrder.DayFirst)
    {
        var entries = new List<ChatEntry>();
        using var reader = new StringReader(text);
        var body = new StringBuilder();
        DateTime? timestamp = null;
        int skipped = 0;
        void Finish()
        {
            if (timestamp.HasValue)
                entries.Add(CreateEntry(entries.Count + 1, timestamp.Value, body.ToString()));
        }
        while (reader.ReadLine() is { } raw)
        {
            string line = Marks.Replace(raw, "");
            var match = Header.Match(line);
            if (match.Success && TryTime(match.Groups["d"].Value, match.Groups["t"].Value, order, out var time))
            {
                Finish();
                timestamp = time;
                body.Clear().Append(match.Groups["body"].Value);
            }
            else if (timestamp.HasValue) body.Append('\n').Append(line);
            else if (!string.IsNullOrWhiteSpace(line)) skipped++;
        }
        Finish();
        if (entries.Count == 0) throw new InvalidDataException("В файле нет сообщений с распознаваемой датой и временем. Проверьте формат экспорта и порядок даты.");
        return new ChatDocument(Path.GetFullPath(sourcePath), text, order, entries.AsReadOnly(), skipped);
    }
    private static bool TryTime(string date, string clock, DateOrder order, out DateTime result)
    {
        result = default;
        var parts = date.Split('.', '/', '-');
        bool iso = parts[0].Length == 4;
        string year = iso ? parts[0] : parts[2];
        if (year.Length is not (2 or 4)) return false;
        int y = int.Parse(year, CultureInfo.InvariantCulture);
        if (year.Length == 2) y += 2000;
        int monthIndex = iso || order == DateOrder.DayFirst ? 1 : 0;
        int dayIndex = iso ? 2 : 1 - monthIndex;
        int m = int.Parse(parts[monthIndex], CultureInfo.InvariantCulture);
        int d = int.Parse(parts[dayIndex], CultureInfo.InvariantCulture);
        string t = Regex.Replace(clock.Trim().ToUpperInvariant(), @"\s*([AP]M)$", " $1");
        if (y < 1 || m is < 1 or > 12 || d < 1 || d > DateTime.DaysInMonth(y, m) ||
            !DateTime.TryParseExact(t, ["H:mm","H:mm:ss","h:mm tt","h:mm:ss tt"],
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)) return false;
        result = new DateTime(y, m, d, time.Hour, time.Minute, time.Second);
        return true;
    }
    private static ChatEntry CreateEntry(int id, DateTime time, string raw)
    {
        string first = raw.Split('\n', 2)[0];
        int separator = first.IndexOf(": ", StringComparison.Ordinal);
        if (separator < 0 && first.EndsWith(':')) separator = first.Length - 1;
        if (separator <= 0 || first.StartsWith("Группа создана контактом:", StringComparison.OrdinalIgnoreCase) ||
            first.Contains(": Сообщения и звонки защищены сквозным шифрованием", StringComparison.OrdinalIgnoreCase) ||
            first.Contains(": Messages and calls are end-to-end encrypted", StringComparison.OrdinalIgnoreCase))
            return new SystemEntry(id, time, raw);

        string author = raw[..separator].Trim().Replace('\u00a0', ' ').Replace('\u202f', ' ');
        string message = raw[(separator+1)..].TrimStart(' ');
        var files = Media.Matches(message).Select(m => new Attachment(m.Groups["name"].Value.Trim())).ToList();
        foreach (var line in message.Split('\n'))
            if (Omitted.Contains(line.Trim())) files.Add(new Attachment(line.Trim(), true));
        return new UserEntry(id, time, message, author, files.AsReadOnly());
    }
}
