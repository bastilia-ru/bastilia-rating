using System.Diagnostics;
using System.Text;

namespace Bastilia.Rating.UiTests;

/// <summary>Ручной запуск: портал с вымышленными данными под выбранной ролью, пока не нажат Ctrl+C.</summary>
internal static class ManualRun
{
    private const string Usage = """
        dotnet run --project ./Bastilia.Rating.UiTests -- [роль] [параметры]

        Роли: guest, member, coordinator, president (по умолчанию), admin
          --port 5391                         порт, по умолчанию любой свободный
          --no-browser                        не открывать браузер
          --set UiStyles:WithoutBootstrap=true   настройка портала, можно несколько раз
        """;

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        var role = TestRole.President;
        int port = 0;
        bool openBrowser = true;
        Dictionary<string, string> settings = [];

        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i])
            {
                case "--no-browser":
                    openBrowser = false;
                    break;
                case "--port" when i + 1 < args.Length && int.TryParse(args[i + 1], out port):
                    i++;
                    break;
                case "--set" when i + 1 < args.Length && args[i + 1].Split('=', 2) is [var key, var value]:
                    settings[key] = value;
                    i++;
                    break;
                case var name when char.IsLetter(name.FirstOrDefault()) && Enum.TryParse(name, ignoreCase: true, out role):
                    break;
                default:
                    Console.Error.WriteLine(Usage);
                    return 1;
            }
        }

        // До запуска: Ctrl+C во время старта тоже должен удалить базу.
        using var stop = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            stop.Cancel();
        };

        Console.WriteLine("Запускаю базу и портал…");
        await using var portal = await PortalHost.Start(port, settings);

        var url = new Uri(portal.BaseAddress, TestLogin.GetLoginPath(role));
        Console.WriteLine($"""
            Портал: {portal.BaseAddress}
            Войти как {role.GetDescription()}: {url}
            Сменить роль: {new Uri(portal.BaseAddress, "/login")}
            Данные вымышлены, изменения пропадут. Остановить — Ctrl+C.
            """);
        if (openBrowser && !stop.IsCancellationRequested)
        {
            Process.Start(new ProcessStartInfo(url.ToString()) { UseShellExecute = true })?.Dispose();
        }

        await Task.Delay(Timeout.Infinite, stop.Token).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        return 0;
    }
}
