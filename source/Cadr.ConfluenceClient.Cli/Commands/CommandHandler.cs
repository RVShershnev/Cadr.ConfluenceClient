using System.Text;
using System.Text.Json;
using Cadr.ConfluenceClient;
using Cadr.ConfluenceClient.Models;
using DecEA.ConfluencePublisher.Models;

namespace Cadr.ConfluenceClient.Cli.Commands;

public class CommandHandler
{
    private readonly ConfluenceService _service;

    public CommandHandler(ConfluenceService service)
    {
        _service = service;
    }

    public async Task<int> ExecuteAsync(string command, Dictionary<string, string?> arguments)
    {
        return command.ToLowerInvariant() switch
        {
            "get-page" => await GetPageAsync(arguments),
            "get-content" => await GetContentAsync(arguments),
            "find-page" => await FindPageAsync(arguments),
            "create-page" => await CreatePageAsync(arguments),
            "update-page" => await UpdatePageAsync(arguments),
            "update-page-anchor-template" => await UpdatePageAnchorTemplateAsync(arguments),
            "upsert-page" => await UpsertPageAsync(arguments),
            "update-from-file" => await UpdateFromFileAsync(arguments),
            "list-pages" => await ListPagesAsync(arguments),
            "list-spaces" => await ListSpacesAsync(arguments),
            "get-children" => await GetChildrenAsync(arguments),
            "get-ancestors" => await GetAncestorsAsync(arguments),
            "sync-space" => await SyncSpaceAsync(arguments),
            "download-space" => await DownloadSpaceAsync(arguments),
            "replace-region" => await ReplaceRegionAsync(arguments),
            _ => UnknownCommand(command)
        };
    }

    private int UnknownCommand(string command)
    {
        Console.Error.WriteLine($"Неизвестная команда: {command}");
        return 1;
    }

    private async Task<int> GetPageAsync(Dictionary<string, string?> args)
    {
        var pageId = GetRequiredArg(args, "pageId");
        if (pageId == null) return 1;

        var expand = GetOptionalArg(args, "expand");

        try
        {
            var page = await _service.GetPageAsync(pageId, expand);
            
            var output = GetOptionalArg(args, "output");
            var outputFile = GetOptionalArg(args, "output-file");

            if (!string.IsNullOrEmpty(outputFile))
            {
                var json = JsonSerializer.Serialize(page, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(outputFile, json, Encoding.UTF8);
                Console.WriteLine($"Информация о странице сохранена в файл: {outputFile}");
            }
            else if (output == "json")
            {
                var json = JsonSerializer.Serialize(page, new JsonSerializerOptions { WriteIndented = true });
                Console.WriteLine(json);
            }
            else
            {
                DisplayPageInfo(page);
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при получении страницы: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> GetContentAsync(Dictionary<string, string?> args)
    {
        var pageId = GetRequiredArg(args, "pageId");
        if (pageId == null) return 1;

        try
        {
            var content = await _service.GetPageContentAsync(pageId);
            
            var outputFile = GetOptionalArg(args, "output-file");
            if (!string.IsNullOrEmpty(outputFile))
            {
                await File.WriteAllTextAsync(outputFile, content, Encoding.UTF8);
                Console.WriteLine($"Содержимое страницы сохранено в файл: {outputFile}");
            }
            else
            {
                Console.WriteLine(content);
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при получении содержимого: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> FindPageAsync(Dictionary<string, string?> args)
    {
        var title = GetRequiredArg(args, "title");
        var spaceKey = GetRequiredArg(args, "spaceKey");
        
        if (title == null || spaceKey == null) return 1;

        try
        {
            var page = await _service.FindPageByTitleAsync(title, spaceKey);
            
            if (page == null)
            {
                Console.Error.WriteLine($"Страница с заголовком '{title}' не найдена в пространстве '{spaceKey}'");
                return 1;
            }

            var output = GetOptionalArg(args, "output");
            var outputFile = GetOptionalArg(args, "output-file");

            if (!string.IsNullOrEmpty(outputFile))
            {
                var json = JsonSerializer.Serialize(page, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(outputFile, json, Encoding.UTF8);
                Console.WriteLine($"Информация о странице сохранена в файл: {outputFile}");
            }
            else if (output == "json")
            {
                var json = JsonSerializer.Serialize(page, new JsonSerializerOptions { WriteIndented = true });
                Console.WriteLine(json);
            }
            else
            {
                DisplayPageInfo(page);
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при поиске страницы: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> CreatePageAsync(Dictionary<string, string?> args)
    {
        var spaceKey = GetRequiredArg(args, "spaceKey");
        var title = GetRequiredArg(args, "title");
        
        if (spaceKey == null || title == null) return 1;

        var content = GetOptionalArg(args, "content");
        var contentFile = GetOptionalArg(args, "contentFile") ?? GetOptionalArg(args, "content-file");
        
        if (string.IsNullOrEmpty(content) && !string.IsNullOrEmpty(contentFile))
        {
            if (!File.Exists(contentFile))
            {
                Console.Error.WriteLine($"Файл не найден: {contentFile}");
                return 1;
            }
            content = await File.ReadAllTextAsync(contentFile, Encoding.UTF8);
        }

        if (string.IsNullOrEmpty(content))
        {
            Console.Error.WriteLine("Ошибка: Не указано содержимое страницы (-content или -contentFile)");
            return 1;
        }

        var parentPageId = GetOptionalArg(args, "parentPageId") ?? GetOptionalArg(args, "parent-page-id");
        var representation = GetOptionalArg(args, "representation") ?? "storage";

        try
        {
            var page = await _service.CreatePageAsync(spaceKey, title, content, parentPageId, representation);
            Console.WriteLine($"✅ Страница успешно создана!");
            DisplayPageInfo(page);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при создании страницы: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> UpdatePageAsync(Dictionary<string, string?> args)
    {
        var pageId = GetRequiredArg(args, "pageId");
        if (pageId == null) return 1;

        var content = GetOptionalArg(args, "content");
        var contentFile = GetOptionalArg(args, "contentFile") ?? GetOptionalArg(args, "content-file");
        
        if (string.IsNullOrEmpty(content) && !string.IsNullOrEmpty(contentFile))
        {
            if (!File.Exists(contentFile))
            {
                Console.Error.WriteLine($"Файл не найден: {contentFile}");
                return 1;
            }
            content = await File.ReadAllTextAsync(contentFile, Encoding.UTF8);
        }

        if (string.IsNullOrEmpty(content))
        {
            Console.Error.WriteLine("Ошибка: Не указано содержимое страницы (-content или -contentFile)");
            return 1;
        }

        var title = GetOptionalArg(args, "title");
        var representation = GetOptionalArg(args, "representation") ?? "storage";

        try
        {
            var page = await _service.UpdatePageAsync(pageId, content, title, representation);
            Console.WriteLine($"✅ Страница успешно обновлена!");
            DisplayPageInfo(page);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при обновлении страницы: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> UpdatePageAnchorTemplateAsync(Dictionary<string, string?> args)
    {
        var pageId = GetRequiredArg(args, "pageId");
        if (pageId == null) return 1;

        var content = GetOptionalArg(args, "content");
        var contentFile = GetOptionalArg(args, "contentFile") ?? GetOptionalArg(args, "content-file");

        if (string.IsNullOrEmpty(content) && !string.IsNullOrEmpty(contentFile))
        {
            if (!File.Exists(contentFile))
            {
                Console.Error.WriteLine($"Файл не найден: {contentFile}");
                return 1;
            }
            content = await File.ReadAllTextAsync(contentFile, Encoding.UTF8);
        }

        if (string.IsNullOrEmpty(content))
        {
            Console.Error.WriteLine("Ошибка: Не указано содержимое страницы (-content или -contentFile)");
            return 1;
        }

        var title = GetOptionalArg(args, "title");
        var representation = GetOptionalArg(args, "representation") ?? "storage";

        var JsonTemplates = GetOptionalArg(args, "title");
        List<AnchorTemplate> templates = JsonSerializer.Deserialize<List<AnchorTemplate>>(JsonTemplates);

        try
        {
            var page = await _service.UpdatePageWithAnchorTemplateAsync(pageId, content, templates, title, representation);
            Console.WriteLine($"✅ Страница успешно обновлена!");
            DisplayPageInfo(page);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при обновлении страницы: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> UpsertPageAsync(Dictionary<string, string?> args)
    {
        var spaceKey = GetRequiredArg(args, "spaceKey");
        var title = GetRequiredArg(args, "title");
        
        if (spaceKey == null || title == null) return 1;

        var content = GetOptionalArg(args, "content");
        var contentFile = GetOptionalArg(args, "contentFile") ?? GetOptionalArg(args, "content-file");
        
        if (string.IsNullOrEmpty(content) && !string.IsNullOrEmpty(contentFile))
        {
            if (!File.Exists(contentFile))
            {
                Console.Error.WriteLine($"Файл не найден: {contentFile}");
                return 1;
            }
            content = await File.ReadAllTextAsync(contentFile, Encoding.UTF8);
        }

        if (string.IsNullOrEmpty(content))
        {
            Console.Error.WriteLine("Ошибка: Не указано содержимое страницы (-content или -contentFile)");
            return 1;
        }

        var pageId = GetOptionalArg(args, "pageId");
        var parentPageId = GetOptionalArg(args, "parentPageId") ?? GetOptionalArg(args, "parent-page-id");
        var representation = GetOptionalArg(args, "representation") ?? "storage";

        try
        {
            var page = await _service.UpsertPageAsync(spaceKey, title, content, pageId, parentPageId, representation);
            Console.WriteLine($"✅ Страница успешно обновлена или создана!");
            DisplayPageInfo(page);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при upsert страницы: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> UpdateFromFileAsync(Dictionary<string, string?> args)
    {
        var pageId = GetRequiredArg(args, "pageId");
        var contentFile = GetRequiredArg(args, "contentFile") ?? GetRequiredArg(args, "content-file");
        
        if (pageId == null || contentFile == null) return 1;

        if (!File.Exists(contentFile))
        {
            Console.Error.WriteLine($"Файл не найден: {contentFile}");
            return 1;
        }

        var title = GetOptionalArg(args, "title");
        var representation = GetOptionalArg(args, "representation") ?? "storage";

        try
        {
            var page = await _service.UpdatePageFromFileAsync(pageId, contentFile, title, representation);
            Console.WriteLine($"✅ Страница успешно обновлена из файла!");
            DisplayPageInfo(page);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при обновлении страницы из файла: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> ListPagesAsync(Dictionary<string, string?> args)
    {
        var spaceKey = GetRequiredArg(args, "spaceKey");
        if (spaceKey == null) return 1;

        try
        {
            var pages = await _service.GetAllPagesBySpaceAsync(spaceKey);
            
            var output = GetOptionalArg(args, "output");
            var outputFile = GetOptionalArg(args, "output-file");

            if (!string.IsNullOrEmpty(outputFile))
            {
                var json = JsonSerializer.Serialize(pages, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(outputFile, json, Encoding.UTF8);
                Console.WriteLine($"Список страниц сохранен в файл: {outputFile}");
            }
            else if (output == "json")
            {
                var json = JsonSerializer.Serialize(pages, new JsonSerializerOptions { WriteIndented = true });
                Console.WriteLine(json);
            }
            else
            {
                Console.WriteLine($"Найдено страниц: {pages.Count}");
                int index = 1;
                foreach (var page in pages)
                {
                    Console.WriteLine($"{index}. [{page.Id}] {page.Title}");
                    Console.WriteLine($"   Пространство: {page.Space?.Key} | Версия: {page.Version?.Number}");
                    index++;
                }
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при получении списка страниц: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> ListSpacesAsync(Dictionary<string, string?> args)
    {
        try
        {
            var spaces = await _service.GetSpacesAsync();

            var output = GetOptionalArg(args, "output");
            var outputFile = GetOptionalArg(args, "output-file");

            if (!string.IsNullOrEmpty(outputFile))
            {
                var json = JsonSerializer.Serialize(spaces, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(outputFile, json, Encoding.UTF8);
                Console.WriteLine($"Список пространств сохранен в файл: {outputFile}");
            }
            else if (output == "json")
            {
                var json = JsonSerializer.Serialize(spaces, new JsonSerializerOptions { WriteIndented = true });
                Console.WriteLine(json);
            }
            else
            {
                Console.WriteLine($"Найдено пространств: {spaces.Count}");
                int index = 1;
                foreach (var space in spaces)
                {
                    Console.WriteLine($"{index}. [{space.Key}] {space.Name}");
                    if (!string.IsNullOrEmpty(space.Type))
                    {
                        Console.WriteLine($"   Тип: {space.Type}");
                    }
                    index++;
                }
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при получении списка пространств: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> GetChildrenAsync(Dictionary<string, string?> args)
    {
        var pageId = GetRequiredArg(args, "pageId");
        if (pageId == null) return 1;

        try
        {
            var pages = await _service.GetChildPagesAsync(pageId);
            
            var output = GetOptionalArg(args, "output");
            var outputFile = GetOptionalArg(args, "output-file");

            if (!string.IsNullOrEmpty(outputFile))
            {
                var json = JsonSerializer.Serialize(pages, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(outputFile, json, Encoding.UTF8);
                Console.WriteLine($"Список дочерних страниц сохранен в файл: {outputFile}");
            }
            else if (output == "json")
            {
                var json = JsonSerializer.Serialize(pages, new JsonSerializerOptions { WriteIndented = true });
                Console.WriteLine(json);
            }
            else
            {
                Console.WriteLine($"Найдено дочерних страниц: {pages.Count}");
                if (pages.Count == 0)
                {
                    Console.WriteLine("Дочерние страницы не найдены.");
                }
                else
                {
                    int index = 1;
                    foreach (var page in pages)
                    {
                        Console.WriteLine($"{index}. [{page.Id}] {page.Title}");
                        Console.WriteLine($"   Пространство: {page.Space?.Key} | Версия: {page.Version?.Number}");
                        index++;
                    }
                }
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при получении дочерних страниц: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> GetAncestorsAsync(Dictionary<string, string?> args)
    {
        var pageId = GetRequiredArg(args, "pageId");
        if (pageId == null) return 1;

        try
        {
            var ancestors = await _service.GetAncestorsAsync(pageId);
            
            var output = GetOptionalArg(args, "output");
            var outputFile = GetOptionalArg(args, "output-file");

            if (!string.IsNullOrEmpty(outputFile))
            {
                var json = JsonSerializer.Serialize(ancestors, new JsonSerializerOptions { WriteIndented = true });
                await File.WriteAllTextAsync(outputFile, json, Encoding.UTF8);
                Console.WriteLine($"Список предков сохранен в файл: {outputFile}");
            }
            else if (output == "json")
            {
                var json = JsonSerializer.Serialize(ancestors, new JsonSerializerOptions { WriteIndented = true });
                Console.WriteLine(json);
            }
            else
            {
                Console.WriteLine($"Найдено предков: {ancestors.Count}");
                if (ancestors.Count == 0)
                {
                    Console.WriteLine("Предки не найдены (страница является корневой).");
                }
                else
                {
                    int index = 1;
                    foreach (var ancestor in ancestors)
                    {
                        Console.WriteLine($"{index}. [{ancestor.Id}] {ancestor.Title}");
                        Console.WriteLine($"   Пространство: {ancestor.Space?.Key}");
                        index++;
                    }
                }
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при получении предков: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> SyncSpaceAsync(Dictionary<string, string?> args)
    {
        var spaceKey = GetRequiredArg(args, "spaceKey");
        if (spaceKey == null) return 1;

        var outputDir = GetOptionalArg(args, "outputDir") ?? GetOptionalArg(args, "output-dir");
        var ignoreFile = GetOptionalArg(args, "ignoreFile") ?? GetOptionalArg(args, "ignore-file");

        try
        {
            await _service.SyncSpaceAsync(spaceKey, outputDir, ignoreFile);
            Console.WriteLine($"✅ Синхронизация пространства '{spaceKey}' завершена успешно!");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при синхронизации пространства: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> DownloadSpaceAsync(Dictionary<string, string?> args)
    {
        var spaceKey = GetRequiredArg(args, "spaceKey");
        if (spaceKey == null) return 1;

        var outputDir = GetOptionalArg(args, "outputDir") ?? GetOptionalArg(args, "output-dir");
        var forceFull = args.ContainsKey("force")
                        || args.ContainsKey("forceFull")
                        || args.ContainsKey("force-full");

        try
        {
            var (spaceDirectory, savedCount, skippedCount) =
                await _service.DownloadSpaceAsync(spaceKey, outputDir, forceFull);
            Console.WriteLine(
                $"✅ Пространство '{spaceKey}' скачано: обновлено {savedCount}, пропущено {skippedCount} -> {spaceDirectory}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при скачивании пространства: {ex.Message}");
            return 1;
        }
    }

    private async Task<int> ReplaceRegionAsync(Dictionary<string, string?> args)
    {
        var pageId = GetRequiredArg(args, "pageId");
        if (pageId == null) return 1;

        var newContent = GetOptionalArg(args, "newContent") ?? GetOptionalArg(args, "new-content");
        var newContentFile = GetOptionalArg(args, "newContentFile") ?? GetOptionalArg(args, "new-content-file");
        
        if (string.IsNullOrEmpty(newContent) && !string.IsNullOrEmpty(newContentFile))
        {
            if (!File.Exists(newContentFile))
            {
                Console.Error.WriteLine($"Файл не найден: {newContentFile}");
                return 1;
            }
            newContent = await File.ReadAllTextAsync(newContentFile, Encoding.UTF8);
        }

        if (string.IsNullOrEmpty(newContent))
        {
            Console.Error.WriteLine("Ошибка: Не указано новое содержимое (-newContent или -newContentFile)");
            return 1;
        }

        try
        {
            var currentContent = await _service.GetPageContentAsync(pageId);
            var updatedContent = _service.ReplaceRegionContent(currentContent, newContent);

            if (string.IsNullOrEmpty(updatedContent))
            {
                Console.Error.WriteLine("Не удалось найти регион 'lmd' на странице.");
                return 1;
            }

            var page = await _service.UpdatePageAsync(pageId, updatedContent);
            Console.WriteLine($"✅ Содержимое региона успешно заменено!");
            DisplayPageInfo(page);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Ошибка при замене содержимого региона: {ex.Message}");
            return 1;
        }
    }

    private string? GetRequiredArg(Dictionary<string, string?> args, string key)
    {
        if (args.TryGetValue(key, out var value) && !string.IsNullOrEmpty(value))
        {
            return value;
        }

        // Попытка найти с дефисом
        var keyWithDash = key.Replace("_", "-");
        if (args.TryGetValue(keyWithDash, out value) && !string.IsNullOrEmpty(value))
        {
            return value;
        }

        Console.Error.WriteLine($"Ошибка: Не указан обязательный параметр: {key}");
        return null;
    }

    private string? GetOptionalArg(Dictionary<string, string?> args, string key)
    {
        if (args.TryGetValue(key, out var value))
        {
            return value;
        }

        // Попытка найти с дефисом
        var keyWithDash = key.Replace("_", "-");
        if (args.TryGetValue(keyWithDash, out value))
        {
            return value;
        }

        return null;
    }

    private void DisplayPageInfo(ConfluencePage page)
    {
        Console.WriteLine("\n" + new string('=', 70));
        Console.WriteLine("ИНФОРМАЦИЯ О СТРАНИЦЕ:");
        Console.WriteLine(new string('=', 70));
        Console.WriteLine($"ID: {page.Id}");
        Console.WriteLine($"Заголовок: {page.Title}");
        Console.WriteLine($"Тип: {page.Type}");
        Console.WriteLine($"Пространство: {page.Space?.Key} ({page.Space?.Name})");
        Console.WriteLine($"Версия: {page.Version?.Number}");
        
        if (page.Links?.WebUi != null)
        {
            Console.WriteLine($"URL: {page.Links.WebUi}");
        }

        if (page.Body?.Storage != null)
        {
            var content = page.Body.Storage.Value;
            var preview = content.Length > 200 ? content.Substring(0, 200) + "..." : content;
            Console.WriteLine($"\nСодержимое (превью):\n{preview}");
        }

        Console.WriteLine(new string('=', 70));
    }
}

