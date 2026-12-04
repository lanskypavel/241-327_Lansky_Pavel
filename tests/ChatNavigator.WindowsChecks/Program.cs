using System.Windows;
using System.Windows.Controls;
using ChatNavigator.Desktop;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.InitializeComponent();
        var window = new MainWindow([]);
        try
        {
            window.Show();
            window.UpdateLayout();
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            T get<T>(string name) where T : class => (T)window.FindName(name);
            void check(bool result, string title)
            {
                if (!result) throw new InvalidOperationException(title);
                Console.WriteLine("OK  " + title);
            }
            var entries = get<ListBox>("Entries");
            var mode = get<ComboBox>("Mode");
            check(entries.Items.Count == 10 && entries.SelectedIndex == 4, "Старт с фото в записи 5");
            var card = (Border)get<StackPanel>("Attachments").Children[0];
            var content = (StackPanel)card.Child;
            check(content.Children.OfType<Image>().Single().Source != null, "Предпросмотр JPEG создан");
            get<Button>("Bookmark").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            mode.SelectedIndex = 2;
            check(entries.Items.Count == 1 && get<Button>("Bookmark").Content.ToString() == "Убрать закладку", "Режим закладок");
            mode.SelectedIndex = 1;
            check(entries.Items.Count == 3, "Три записи с вложениями");
            get<TextBox>("Search").Text = "общий-кадр";
            check(entries.Items.Count == 1 && get<TextBox>("Body").Text.Contains("старом телефоне"), "Поиск и выбор отсутствующего файла");
            get<TextBox>("Search").Text = "ничего такого нет";
            check(entries.Items.Count == 0 && !get<Button>("Bookmark").IsEnabled, "Пустая выборка");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { window.Close(); app.Shutdown(); }
    }
}
