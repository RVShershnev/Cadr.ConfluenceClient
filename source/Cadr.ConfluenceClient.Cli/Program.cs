using System.Text;
using System.Text.Json;
using Cadr.ConfluenceClient;
using Cadr.ConfluenceClient.Cli.Commands;
using DecEA.ConfluencePublisher.Models;

namespace Cadr.ConfluenceClient.Cli;

internal class Program
{
    private const string Version = "1.0.0";
    private const string Author = "CADR Team";
    private const string RepositoryUrl = "https://github.com/RVShershnev/Cadr.ConfluenceClient";

    static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        Console.InputEncoding = Encoding.UTF8;

        // Обработка команды -version
        if (args.Length > 0 && (args[0] == "-version" || args[0] == "--version" || args[0] == "/version" || args[0] == "-v"))
        {
            ShowVersion();
            return 0;
        }

        // Определение режима вывода
        var outputMode = DetermineOutputMode(args);
        ConsoleOutput.SetMode(outputMode);

        // Парсинг аргументов
        var arguments = ParseArguments(args);

        // Определение режима работы
        var interactiveMode = ShouldUseInteractiveMode(arguments);

        try
        {
            if (interactiveMode)
            {
                // Режим 1: Интерактивный режим (последовательное выполнение команд через цикл)
                return await RunInteractiveModeAsync();
            }
            else
            {
                // Режим 2: Режим выполнения одной команды и выход
                return await ExecuteCommandModeAsync(arguments);
            }
        }
        catch (Exception ex)
        {
            ConsoleOutput.WriteError($"Ошибка: {ex.Message}");
            if (ex.InnerException != null && outputMode == OutputMode.Verbose)
            {
                ConsoleOutput.WriteError($"Внутренняя ошибка: {ex.InnerException.Message}");
                ConsoleOutput.WriteLineVerbose($"Стек вызовов: {ex.StackTrace}");
            }
            return 1;
        }
    }

    private static OutputMode DetermineOutputMode(string[] args)
    {
        foreach (var arg in args)
        {
            var normalized = arg.TrimStart('-', '/').ToLowerInvariant();
            if (normalized == "verbose" || normalized == "v")
                return OutputMode.Verbose;
            if (normalized == "quiet" || normalized == "q")
                return OutputMode.Quiet;
        }
        return OutputMode.Normal;
    }

    private static bool ShouldUseInteractiveMode(Dictionary<string, string?> arguments)
    {
        // Интерактивный режим, если:
        // 1. Нет аргументов вообще
        // 2. Явно указан флаг -interactive или -i
        // 3. Нет команды и нет файла команд
        if (arguments.Count == 0)
            return true;

        if (arguments.ContainsKey("interactive") || arguments.ContainsKey("i"))
            return true;

        // Если есть команда или файл команд - не интерактивный режим
        if (arguments.ContainsKey("command") || arguments.ContainsKey("cmd") ||
            arguments.ContainsKey("commands") || arguments.ContainsKey("command-file"))
            return false;

        // Если нет команды, но есть другие аргументы - возможно это ошибка, но все равно интерактивный
        return true;
    }

    private static async Task<int> RunInteractiveModeAsync()
    {
        ConsoleOutput.WriteLine("═══════════════════════════════════════════════════════════");
        ConsoleOutput.WriteLine("   Cadr.ConfluenceClient.Cli - Интерактивный режим");
        ConsoleOutput.WriteLine("═══════════════════════════════════════════════════════════");
        ConsoleOutput.WriteLine();

        // Настройка подключения
        var connection = await ConfigureConnectionInteractiveAsync();
        if (connection == null)
        {
            ConsoleOutput.WriteError("Ошибка при настройке подключения. Выход из программы.");
            return 1;
        }

        using var service = new ConfluenceService(connection.Url, connection.Username, connection.Password);
        var commandHandler = new CommandHandler(service);

        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Интерактивный режим запущен. Введите команды или 'help' для справки, 'exit' для выхода.");
        ConsoleOutput.WriteLine();

        // Главный цикл
        while (true)
        {
            try
            {
                Console.Write("confluence> ");
                var input = Console.ReadLine()?.Trim();

                if (string.IsNullOrEmpty(input))
                    continue;

                if (input.Equals("exit", StringComparison.OrdinalIgnoreCase) ||
                    input.Equals("quit", StringComparison.OrdinalIgnoreCase) ||
                    input.Equals("q", StringComparison.OrdinalIgnoreCase))
                {
                    ConsoleOutput.WriteLine("Выход из программы.");
                    return 0;
                }

                if (input.Equals("help", StringComparison.OrdinalIgnoreCase) ||
                    input.Equals("h", StringComparison.OrdinalIgnoreCase) ||
                    input.Equals("?", StringComparison.OrdinalIgnoreCase))
                {
                    ShowInteractiveHelp();
                    continue;
                }

                if (input.Equals("clear", StringComparison.OrdinalIgnoreCase) ||
                    input.Equals("cls", StringComparison.OrdinalIgnoreCase))
                {
                    Console.Clear();
                    continue;
                }

                // Парсинг команды из строки
                var commandParts = ParseCommandLine(input);
                if (commandParts.Count == 0)
                    continue;

                var command = commandParts[0].ToLowerInvariant();
                commandParts.RemoveAt(0);

                // Преобразование в словарь аргументов
                var arguments = ParseCommandArgs(commandParts);

                // Добавление учетных данных подключения
                arguments["url"] = connection.Url;
                arguments["login"] = connection.Username;
                arguments["password"] = connection.Password;

                ConsoleOutput.WriteLineVerbose($"Выполнение команды: {command}");

                // Выполнение команды
                var result = await commandHandler.ExecuteAsync(command, arguments);
                
                if (result != 0)
                {
                    ConsoleOutput.WriteError($"Команда завершилась с кодом ошибки: {result}");
                }

                ConsoleOutput.WriteLine();
            }
            catch (Exception ex)
            {
                ConsoleOutput.WriteError($"Ошибка: {ex.Message}");
                if (ConsoleOutput.IsVerbose())
                {
                    ConsoleOutput.WriteLineVerbose($"Детали: {ex}");
                }
            }
        }
    }

    private static List<string> ParseCommandLine(string input)
    {
        var result = new List<string>();
        var current = new StringBuilder();
        bool inQuotes = false;

        foreach (var c in input)
        {
            if (c == '"' || c == '\'')
            {
                inQuotes = !inQuotes;
            }
            else if (char.IsWhiteSpace(c) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    result.Add(current.ToString());
                    current.Clear();
                }
            }
            else
            {
                current.Append(c);
            }
        }

        if (current.Length > 0)
        {
            result.Add(current.ToString());
        }

        return result;
    }

    private static Dictionary<string, string?> ParseCommandArgs(List<string> parts)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < parts.Count; i++)
        {
            var part = parts[i];
            if (part.StartsWith("-") || part.StartsWith("/"))
            {
                var key = part.TrimStart('-', '/');
                var value = i + 1 < parts.Count && !parts[i + 1].StartsWith("-") && !parts[i + 1].StartsWith("/")
                    ? parts[++i]
                    : null;
                result[key] = value;
            }
        }

        return result;
    }

    private static async Task<ConnectionInfo?> ConfigureConnectionInteractiveAsync()
    {
        ConsoleOutput.WriteLine("Настройка подключения к Confluence:");
        ConsoleOutput.WriteLine();

        Console.Write("URL Confluence (например, https://confluence.example.com): ");
        var url = Console.ReadLine()?.Trim();

        if (string.IsNullOrEmpty(url))
        {
            ConsoleOutput.WriteError("URL не может быть пустым.");
            return null;
        }

        Console.Write("Имя пользователя: ");
        var username = Console.ReadLine()?.Trim();

        if (string.IsNullOrEmpty(username))
        {
            ConsoleOutput.WriteError("Имя пользователя не может быть пустым.");
            return null;
        }

        Console.Write("Пароль или API токен: ");
        var password = ReadPassword();

        if (string.IsNullOrEmpty(password))
        {
            ConsoleOutput.WriteError("Пароль не может быть пустым.");
            return null;
        }

        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteSuccess("Подключение настроено успешно!");
        ConsoleOutput.WriteLineVerbose($"URL: {url}");
        ConsoleOutput.WriteLineVerbose($"Пользователь: {username}");

        return new ConnectionInfo { Url = url, Username = username, Password = password };
    }

    private static string ReadPassword()
    {
        string password = "";
        ConsoleKeyInfo key;

        do
        {
            key = Console.ReadKey(true);

            if (key.Key != ConsoleKey.Backspace && key.Key != ConsoleKey.Enter)
            {
                password += key.KeyChar;
                Console.Write("*");
            }
            else if (key.Key == ConsoleKey.Backspace && password.Length > 0)
            {
                password = password.Substring(0, password.Length - 1);
                Console.Write("\b \b");
            }
        }
        while (key.Key != ConsoleKey.Enter);

        ConsoleOutput.WriteLine();
        return password;
    }

    private static void ShowInteractiveHelp()
    {
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Доступные команды:");
        ConsoleOutput.WriteLine("  get-page -pageId <id>                    Получить страницу по ID");
        ConsoleOutput.WriteLine("  get-content -pageId <id>                 Получить содержимое страницы");
        ConsoleOutput.WriteLine("  find-page -title <title> -spaceKey <key> Найти страницу по заголовку");
        ConsoleOutput.WriteLine("  create-page -spaceKey <key> -title <t> -contentFile <file>  Создать страницу");
        ConsoleOutput.WriteLine("  update-page -pageId <id> -contentFile <file>  Обновить страницу");
        ConsoleOutput.WriteLine("  upsert-page -spaceKey <key> -title <t> -contentFile <file>  Обновить/создать страницу");
        ConsoleOutput.WriteLine("  list-pages -spaceKey <key>               Получить все страницы пространства");
        ConsoleOutput.WriteLine("  list-spaces                              Получить доступные пространства");
        ConsoleOutput.WriteLine("  get-children -pageId <id>                Получить дочерние страницы");
        ConsoleOutput.WriteLine("  get-ancestors -pageId <id>               Получить родительские страницы");
        ConsoleOutput.WriteLine("  sync-space -spaceKey <key>               Синхронизировать пространство");
        ConsoleOutput.WriteLine("  download-space -spaceKey <key> [-outputDir <dir>] [-force]");
        ConsoleOutput.WriteLine("                                           Скачать пространство как HTML (инкрементально)");
        ConsoleOutput.WriteLine("  replace-region -pageId <id> -newContentFile <file>  Заменить содержимое региона");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Служебные команды:");
        ConsoleOutput.WriteLine("  help, h, ?                               Показать эту справку");
        ConsoleOutput.WriteLine("  exit, quit, q                            Выход из программы");
        ConsoleOutput.WriteLine("  clear, cls                               Очистить консоль");
        ConsoleOutput.WriteLine();
    }

    private static async Task<int> ExecuteCommandModeAsync(Dictionary<string, string?> arguments)
    {
        ConsoleOutput.WriteLineVerbose("Режим выполнения команды");

        // Режим последовательного выполнения команд (если указан файл с командами)
        if (arguments.ContainsKey("commands") || arguments.ContainsKey("command-file"))
        {
            var commandFile = arguments.GetValueOrDefault("commands") ?? arguments.GetValueOrDefault("command-file");
            if (!string.IsNullOrEmpty(commandFile) && File.Exists(commandFile))
            {
                return await ExecuteCommandsFromFileAsync(commandFile);
            }
        }

        // Режим выполнения одной команды
        return await ExecuteSingleCommandAsync(arguments);
    }

    private static Dictionary<string, string?> ParseArguments(string[] args)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < args.Length; i++)
        {
            var arg = args[i];
            
            // Удаляем префиксы - и --
            if (arg.StartsWith("-") || arg.StartsWith("/"))
            {
                arg = arg.TrimStart('-', '/');
                
                // Проверяем, есть ли значение в следующем аргументе
                if (i + 1 < args.Length && !args[i + 1].StartsWith("-") && !args[i + 1].StartsWith("/"))
                {
                    result[arg] = args[i + 1];
                    i++; // Пропускаем следующий аргумент, так как он уже использован
                }
                else
                {
                    result[arg] = null;
                }
            }
            else
            {
                // Если аргумент без префикса, считаем его значением команды
                if (!result.ContainsKey("command"))
                {
                    result["command"] = arg;
                }
            }
        }

        return result;
    }

    private static async Task<int> ExecuteSingleCommandAsync(Dictionary<string, string?> arguments)
    {
        // Загрузка конфигурации из файла, если указан
        string? configFile = arguments.GetValueOrDefault("config") ?? arguments.GetValueOrDefault("config-file");
        var config = LoadConfig(configFile);

        // Объединение аргументов с конфигурацией (аргументы имеют приоритет)
        var mergedArgs = MergeConfigWithArgs(config, arguments);

        // Получение учетных данных
        var url = mergedArgs.GetValueOrDefault("url") ?? mergedArgs.GetValueOrDefault("baseurl") 
                  ?? mergedArgs.GetValueOrDefault("base-url");
        var login = mergedArgs.GetValueOrDefault("login") ?? mergedArgs.GetValueOrDefault("username") 
                    ?? mergedArgs.GetValueOrDefault("user");
        var password = mergedArgs.GetValueOrDefault("password") ?? mergedArgs.GetValueOrDefault("pass") 
                       ?? mergedArgs.GetValueOrDefault("token");

        if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
        {
            ConsoleOutput.WriteError("Ошибка: Не указаны обязательные параметры подключения (-url, -login, -password)");
            ShowHelp();
            return 1;
        }

        // Определение команды
        var command = mergedArgs.GetValueOrDefault("command") ?? mergedArgs.GetValueOrDefault("cmd");

        if (string.IsNullOrEmpty(command))
        {
            ConsoleOutput.WriteError("Ошибка: Не указана команда для выполнения");
            ShowHelp();
            return 1;
        }

        // Создание сервиса
        using var service = new ConfluenceService(url, login, password);

        // Выполнение команды
        var commandHandler = new CommandHandler(service);
        return await commandHandler.ExecuteAsync(command, mergedArgs);
    }

    private static async Task<int> ExecuteCommandsFromFileAsync(string commandFile)
    {
        var commands = await LoadCommandsFromFileAsync(commandFile);
        
        if (commands == null || commands.Length == 0)
        {
            ConsoleOutput.WriteError("Ошибка: Файл с командами пуст или имеет неверный формат");
            return 1;
        }

        int exitCode = 0;
        
        foreach (var commandConfig in commands)
        {
            ConsoleOutput.WriteLine($"\n{new string('=', 70)}");
            ConsoleOutput.WriteLine($"Выполнение команды: {commandConfig.Command ?? "не указана"}");
            ConsoleOutput.WriteLine($"{new string('=', 70)}\n");

            try
            {
                // Получение учетных данных для команды
                var url = commandConfig.Url ?? commandConfig.BaseUrl;
                var login = commandConfig.Login ?? commandConfig.Username;
                var password = commandConfig.Password ?? commandConfig.Token;

                if (string.IsNullOrEmpty(url) || string.IsNullOrEmpty(login) || string.IsNullOrEmpty(password))
                {
                    ConsoleOutput.WriteError("Ошибка: Не указаны учетные данные для команды");
                    exitCode = 1;
                    continue;
                }

                // Преобразование конфигурации в словарь аргументов
                var args = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
                
                if (!string.IsNullOrEmpty(commandConfig.Command))
                    args["command"] = commandConfig.Command;
                if (!string.IsNullOrEmpty(url))
                    args["url"] = url;
                if (!string.IsNullOrEmpty(login))
                    args["login"] = login;
                if (!string.IsNullOrEmpty(password))
                    args["password"] = password;

                // Добавление всех дополнительных параметров
                if (commandConfig.Parameters != null)
                {
                    foreach (var param in commandConfig.Parameters)
                    {
                        args[param.Key] = param.Value;
                    }
                }

                // Выполнение команды
                using var service = new ConfluenceService(url, login, password);
                var commandHandler = new CommandHandler(service);
                
                var result = await commandHandler.ExecuteAsync(commandConfig.Command!, args);
                
                if (result != 0)
                {
                    exitCode = result;
                    ConsoleOutput.WriteError($"Команда завершилась с ошибкой (код: {result})");
                }
            }
            catch (Exception ex)
            {
                ConsoleOutput.WriteError($"Ошибка при выполнении команды: {ex.Message}");
                if (ConsoleOutput.IsVerbose())
                {
                    ConsoleOutput.WriteLineVerbose($"Детали: {ex}");
                }
                exitCode = 1;
            }
        }

        return exitCode;
    }

    private static Dictionary<string, string?>? LoadConfig(string? configFile)
    {
        if (string.IsNullOrEmpty(configFile) || !File.Exists(configFile))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(configFile, Encoding.UTF8);
            var config = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
            
            if (config == null)
                return null;

            var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            foreach (var kvp in config)
            {
                result[kvp.Key] = kvp.Value.ValueKind == JsonValueKind.String 
                    ? kvp.Value.GetString() 
                    : kvp.Value.GetRawText();
            }
            
            return result;
        }
            catch (Exception ex)
            {
                ConsoleOutput.WriteWarning($"Предупреждение: Не удалось загрузить конфигурацию из {configFile}: {ex.Message}");
                return null;
            }
    }

    private static async Task<CommandConfig[]?> LoadCommandsFromFileAsync(string commandFile)
    {
        try
        {
            var json = await File.ReadAllTextAsync(commandFile, Encoding.UTF8);
            return JsonSerializer.Deserialize<CommandConfig[]>(json);
        }
            catch (Exception ex)
            {
                ConsoleOutput.WriteError($"Ошибка при загрузке файла команд: {ex.Message}");
                return null;
            }
    }

    private static Dictionary<string, string?> MergeConfigWithArgs(Dictionary<string, string?>? config, Dictionary<string, string?> arguments)
    {
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

        // Сначала загружаем конфигурацию
        if (config != null)
        {
            foreach (var kvp in config)
            {
                result[kvp.Key] = kvp.Value;
            }
        }

        // Затем перезаписываем аргументами (аргументы имеют приоритет)
        foreach (var kvp in arguments)
        {
            result[kvp.Key] = kvp.Value;
        }

        return result;
    }

    private static void ShowVersion()
    {
        ConsoleOutput.WriteLine($"Cadr.ConfluenceClient.Cli версия {Version}");
        ConsoleOutput.WriteLine($"Автор: {Author}");
        ConsoleOutput.WriteLine($"Репозиторий: {RepositoryUrl}");
    }

    private static void ShowHelp()
    {
        ConsoleOutput.WriteLine("Cadr.ConfluenceClient.Cli - Консольный инструмент для работы с Confluence");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Использование:");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe -command <команда> -url <url> -login <user> -password <pass> [опции]");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Обязательные параметры подключения:");
        ConsoleOutput.WriteLine("  -url, -baseurl, -base-url     URL Confluence (например, https://confluence.example.com)");
        ConsoleOutput.WriteLine("  -login, -username, -user      Имя пользователя");
        ConsoleOutput.WriteLine("  -password, -pass, -token      Пароль или API токен");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Общие опции:");
        ConsoleOutput.WriteLine("  -version, -v                  Показать версию программы");
        ConsoleOutput.WriteLine("  -config, -config-file         Путь к файлу конфигурации (JSON)");
        ConsoleOutput.WriteLine("  -commands, -command-file      Путь к файлу с последовательностью команд (JSON)");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Доступные команды:");
        ConsoleOutput.WriteLine("  get-page                      Получить страницу по ID");
        ConsoleOutput.WriteLine("    Обязательные: -pageId");
        ConsoleOutput.WriteLine("    Опциональные: -expand, -output, -output-file");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  get-content                   Получить содержимое страницы");
        ConsoleOutput.WriteLine("    Обязательные: -pageId");
        ConsoleOutput.WriteLine("    Опциональные: -output, -output-file");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  find-page                     Найти страницу по заголовку");
        ConsoleOutput.WriteLine("    Обязательные: -title, -spaceKey");
        ConsoleOutput.WriteLine("    Опциональные: -output, -output-file");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  create-page                   Создать новую страницу");
        ConsoleOutput.WriteLine("    Обязательные: -spaceKey, -title, -content или -contentFile");
        ConsoleOutput.WriteLine("    Опциональные: -parentPageId, -representation");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  update-page                   Обновить страницу");
        ConsoleOutput.WriteLine("    Обязательные: -pageId, -content или -contentFile");
        ConsoleOutput.WriteLine("    Опциональные: -title, -representation");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  upsert-page                   Обновить или создать страницу");
        ConsoleOutput.WriteLine("    Обязательные: -spaceKey, -title, -content или -contentFile");
        ConsoleOutput.WriteLine("    Опциональные: -pageId, -parentPageId, -representation");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  update-from-file              Обновить страницу из файла");
        ConsoleOutput.WriteLine("    Обязательные: -pageId, -contentFile");
        ConsoleOutput.WriteLine("    Опциональные: -title, -representation");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  list-pages                    Получить все страницы пространства");
        ConsoleOutput.WriteLine("    Обязательные: -spaceKey");
        ConsoleOutput.WriteLine("    Опциональные: -output, -output-file");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  list-spaces                   Получить доступные пространства (ключ и наименование)");
        ConsoleOutput.WriteLine("    Опциональные: -output, -output-file");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  get-children                  Получить дочерние страницы");
        ConsoleOutput.WriteLine("    Обязательные: -pageId");
        ConsoleOutput.WriteLine("    Опциональные: -output, -output-file");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  get-ancestors                 Получить родительские страницы (предки)");
        ConsoleOutput.WriteLine("    Обязательные: -pageId");
        ConsoleOutput.WriteLine("    Опциональные: -output, -output-file");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  sync-space                    Синхронизировать пространство");
        ConsoleOutput.WriteLine("    Обязательные: -spaceKey");
        ConsoleOutput.WriteLine("    Опциональные: -outputDir, -ignoreFile");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  download-space                Скачать пространство как HTML по иерархии");
        ConsoleOutput.WriteLine("    Повторный запуск докачивает только изменённые/новые страницы");
        ConsoleOutput.WriteLine("    (манифест .confluence-download.json в каталоге пространства).");
        ConsoleOutput.WriteLine("    Обязательные: -spaceKey");
        ConsoleOutput.WriteLine("    Опциональные: -outputDir, -force | -forceFull | -force-full");
        ConsoleOutput.WriteLine("                  (-force — полная перекачка, игнорировать манифест)");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  replace-region                Заменить содержимое региона на странице");
        ConsoleOutput.WriteLine("    Обязательные: -pageId, -newContent или -newContentFile");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("Примеры:");
        ConsoleOutput.WriteLine("  # Интерактивный режим");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe -interactive -verbose");
        ConsoleOutput.WriteLine();
        ConsoleOutput.WriteLine("  # Режим одной команды");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe -command get-page -url \"https://confluence.example.com\" -login \"user\" -password \"pass\" -pageId \"123\"");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe -command create-page -url \"https://confluence.example.com\" -login \"user\" -password \"pass\" -spaceKey \"TEST\" -title \"Новая страница\" -contentFile \"content.html\"");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe -command download-space -url \"https://confluence.example.com\" -login \"user\" -password \"pass\" -spaceKey \"TEST\" -outputDir \"C:\\export\"");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe -command download-space -url \"https://confluence.example.com\" -login \"user\" -password \"pass\" -spaceKey \"TEST\" -outputDir \"C:\\export\" -force");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe -config \"config.json\" -command get-page -pageId \"123\" -verbose");
        ConsoleOutput.WriteLine("  Cadr.ConfluenceClient.Cli.exe -commands \"commands.json\" -quiet");
    }
}

// Класс для хранения информации о подключении
internal class ConnectionInfo
{
    public string Url { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

// Класс для загрузки последовательности команд
public class CommandConfig
{
    public string? Command { get; set; }
    public string? Url { get; set; }
    public string? BaseUrl { get; set; }
    public string? Login { get; set; }
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? Token { get; set; }
    public Dictionary<string, string?>? Parameters { get; set; }
}
