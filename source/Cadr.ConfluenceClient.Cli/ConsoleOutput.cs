namespace Cadr.ConfluenceClient.Cli;

public enum OutputMode
{
    Normal,  // Обычный вывод
    Verbose, // Подробный вывод
    Quiet    // Минимальный вывод (только ошибки и результат)
}

public static class ConsoleOutput
{
    private static OutputMode _mode = OutputMode.Normal;

    public static void SetMode(OutputMode mode)
    {
        _mode = mode;
    }

    public static void WriteLine(string? message = null)
    {
        if (_mode != OutputMode.Quiet)
        {
            Console.WriteLine(message);
        }
    }

    public static void WriteLineVerbose(string message)
    {
        if (_mode == OutputMode.Verbose)
        {
            Console.WriteLine($"[VERBOSE] {message}");
        }
    }

    public static void WriteError(string message)
    {
        Console.Error.WriteLine(message);
    }

    public static void WriteSuccess(string message)
    {
        if (_mode != OutputMode.Quiet)
        {
            Console.WriteLine($"✅ {message}");
        }
    }

    public static void WriteInfo(string message)
    {
        if (_mode != OutputMode.Quiet)
        {
            Console.WriteLine($"ℹ️  {message}");
        }
    }

    public static void WriteWarning(string message)
    {
        if (_mode != OutputMode.Quiet)
        {
            Console.WriteLine($"⚠️  {message}");
        }
    }

    public static void WriteProgress(string message)
    {
        if (_mode == OutputMode.Verbose)
        {
            Console.Write($"\r⏳ {message}   ");
        }
        else if (_mode == OutputMode.Normal)
        {
            Console.Write($"\r⏳ {message}   ");
        }
    }

    public static void ClearProgress()
    {
        if (_mode != OutputMode.Quiet)
        {
            Console.Write("\r" + new string(' ', Console.WindowWidth) + "\r");
        }
    }

    public static bool IsVerbose()
    {
        return _mode == OutputMode.Verbose;
    }

    public static bool IsQuiet()
    {
        return _mode == OutputMode.Quiet;
    }
}

