using ChatNavigator.Core;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace ChatNavigator.Desktop;

internal static class AttachmentCard
{
    private static readonly HashSet<string> Pictures = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".bmp", ".gif" };
    private static readonly HashSet<string> Openable = new(Pictures, StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".txt", ".mp3", ".wav", ".ogg", ".opus", ".m4a", ".mp4", ".mov", ".webp" };

    public static FrameworkElement Create(Attachment file, string folder)
    {
        var panel = new StackPanel();
        var box = new Border { Background = new SolidColorBrush(Color.FromRgb(239, 245, 240)),
            Padding = new Thickness(12), CornerRadius = new CornerRadius(5), Margin = new Thickness(0, 0, 0, 8), Child = panel };
        panel.Children.Add(new TextBlock { Text = file.Name, FontWeight = FontWeights.SemiBold });
        string? path;
        try { path = file.Resolve(folder); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { path = null; }
        if (path == null)
        {
            panel.Children.Add(new TextBlock { Text = file.Omitted ? "Экспорт содержит только отметку о вложении." :
                "Файл не найден рядом с TXT или в подпапке Media." });
            return box;
        }
        var extension = Path.GetExtension(path);
        if (Pictures.Contains(extension))
        {
            try
            {
                using var stream = File.OpenRead(path);
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.DecodePixelWidth = 750;
                bitmap.StreamSource = stream;
                bitmap.EndInit();
                bitmap.Freeze();
                panel.Children.Add(new Image { Source = bitmap, Stretch = Stretch.Uniform, MaxHeight = 250, Margin = new Thickness(0, 8, 0, 4) });
            }
            catch (Exception ex) when (ex is IOException or NotSupportedException or FormatException or ArgumentException or
                UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
            { panel.Children.Add(new TextBlock { Text = "Предпросмотр недоступен." }); }
        }
        if (Openable.Contains(extension))
        {
            var button = new Button { Content = "Открыть файл", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
            button.Click += (_, _) =>
            {
                try
                {
                    if (file.Resolve(folder) is not { } current) throw new FileNotFoundException("Вложение перемещено или удалено.");
                    Process.Start(new ProcessStartInfo(current) { UseShellExecute = true, Verb = "open" });
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException or UnauthorizedAccessException or InvalidOperationException)
                { MessageBox.Show(ex.Message, "Не удалось открыть вложение"); }
            };
            panel.Children.Add(button);
        }
        else panel.Children.Add(new TextBlock { Text = "Файл найден. Открытие этого типа из программы не поддерживается." });
        return box;
    }
}
