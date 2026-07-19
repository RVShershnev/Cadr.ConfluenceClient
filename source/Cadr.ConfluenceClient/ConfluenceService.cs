using Cadr.ConfluenceClient.Models;
using DecEA.ConfluencePublisher.Models;
using Newtonsoft.Json;
using System.ComponentModel.DataAnnotations;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;

namespace Cadr.ConfluenceClient;

public class ConfluenceService : IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly string _baseUrl;
    private readonly string _auth;   
    private bool _disposed = false;

    public ConfluenceService(string baseUrl, string username, string password)
        : this(baseUrl, Convert.ToBase64String(Encoding.UTF8.GetBytes($"{username}:{password}"))) { }

    public ConfluenceService([Required] string baseUrl, [Required]string auth) 
    {
        _baseUrl = baseUrl.TrimEnd('/');

        _httpClient = new HttpClient
        {
            Timeout = TimeSpan.FromMinutes(5)
        };

        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Basic", auth);
        _httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }

    /// <summary>
    /// Получает информацию о странице по её ID
    /// </summary>
    /// <param name="pageId">ID страницы в Confluence</param>
    /// <param name="expand">Дополнительные поля для расширения (например, "body.storage,body.view,space,version")</param>
    /// <returns>Объект ConfluencePage с информацией о странице</returns>
    public async Task<ConfluencePage> GetPageAsync(string pageId, string? expand = null)
    {
        try
        {
            var expandParam = string.IsNullOrEmpty(expand)
                ? "body.storage,body.view,space,version,metadata.labels"
                : expand;

            var url = $"{_baseUrl}/rest/api/content/{pageId}?expand={expandParam}";

            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var page = JsonConvert.DeserializeObject<ConfluencePage>(json);

            if (page == null)
            {
                throw new Exception("Не удалось десериализовать ответ от Confluence API");
            }

            return page;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Ошибка при запросе к Confluence API: {ex.Message}", ex);
        }
        catch (Exception ex)
        {
            throw new Exception($"Ошибка при получении страницы: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Получает HTML содержимое страницы
    /// </summary>
    public async Task<string> GetPageContentAsync(string pageId)
    {
        var page = await GetPageAsync(pageId);
        return page.Body?.Storage?.Value ?? page.Body?.View?.Value ?? string.Empty;
    }

    /// <summary>
    /// Заменяет содержимое внутри блока &lt;region name="lmd"&gt;...&lt;/region&gt; в контенте страницы
    /// </summary>
    /// <param name="currentContent">Текущий контент страницы</param>
    /// <param name="newContent">Новое содержимое для вставки в регион</param>
    /// <returns>Контент с обновленным содержимым региона</returns>
    public string ReplaceRegionContent(string currentContent, string newContent)
    {
        if (string.IsNullOrWhiteSpace(currentContent))
        {
            // Если контента нет, создаем новый блок region
            return newContent;
        }

        // В Confluence Storage Format регионы могут быть представлены в разных форматах:
        // 1. <ac:structured-macro ac:name="region"><ac:parameter ac:name="name">lmd</ac:parameter><ac:rich-text-body>...</ac:rich-text-body></ac:structured-macro>
        // 2. <region name="lmd">...</region>
        // 3. <region=lmd>...</region>
                  

        // Если не найден формат ac:structured-macro, ищем простой формат <region name="lmd">...</region>
        var simplePattern = @"(<region\s+(?:name\s*=\s*[""']?lmd[""']?|lmd)\s*>)(.*?)(</region>)";
        var simpleMatch = Regex.Match(currentContent, simplePattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (simpleMatch.Success)
        {
            // Заменяем содержимое внутри региона
            return currentContent.Substring(0, simpleMatch.Index) + 
                   simpleMatch.Groups[1].Value + newContent + simpleMatch.Groups[3].Value + 
                   currentContent.Substring(simpleMatch.Index + simpleMatch.Length);
        }
        return "";
    }

    /// <summary>
    /// Обновляет содержимое страницы в Confluence
    /// </summary>
    /// <param name="pageId">ID страницы для обновления</param>
    /// <param name="content">Новое содержимое страницы (в формате Confluence Storage Format или HTML)</param>
    /// <param name="title">Новый заголовок страницы (опционально, если null - заголовок не изменяется)</param>
    /// <param name="representation">Формат представления контента: "storage" (по умолчанию) или "wiki"</param>
    /// <returns>Обновленная страница</returns>
    public async Task<ConfluencePage> UpdatePageAsync(string pageId, string content, string? title = null, string representation = "storage")
    {
        try
        {
            // Получаем текущую страницу для получения версии и других метаданных
            var currentPage = await GetPageAsync(pageId, "version,space");

            if (currentPage.Version == null)
            {
                throw new Exception("Не удалось получить версию страницы");
            }

            // Подготавливаем данные для обновления
            var updateData = new
            {
                id = pageId,
                type = "page",
                title = title ?? currentPage.Title,
                version = new
                {
                    number = currentPage.Version.Number + 1
                },
                body = new
                {
                    storage = new
                    {
                        value = content,
                        representation
                    }
                }
            };

            var json = JsonConvert.SerializeObject(updateData);
            var url = $"{_baseUrl}/rest/api/content/{pageId}";

            var contentData = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PutAsync(url, contentData);

            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            var updatedPage = JsonConvert.DeserializeObject<ConfluencePage>(responseJson);

            if (updatedPage == null)
            {
                throw new Exception("Не удалось десериализовать ответ от Confluence API");
            }

            return updatedPage;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Ошибка при обновлении страницы в Confluence API: {ex.Message}", ex);
        }
        catch (Exception ex)
        {
            throw new Exception($"Ошибка при обновлении страницы: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Заменяет содержимое внутри блока между макросами anchor EA.IN.lmd и EA.OUT.lmd в контенте страницы
    /// Добавляет цветовые метки только для нового добавленного текста (HTML-теги не окрашиваются)
    /// </summary>
    /// <param name="currentContent">Текущий контент страницы</param>
    /// <param name="newContent">Новое содержимое для вставки в регион</param>
    /// <returns>Контент с обновленным содержимым региона и цветовыми метками для добавленного текста</returns>
    public string ReplaceAnchorTemplate(string currentContent, string newContent, AnchorTemplate template)
    {
        if (string.IsNullOrEmpty(currentContent))
        {
            return currentContent;
        }
        try
        {

            var startPattern = $"{template.In}{AnchorTemplate.MacroEnd}";
            var endPattern = @$"{template.Out}{AnchorTemplate.MacroEnd}";
                        
            //var prevEndPattern = "<ac:structured-macro ac:name=\"anchor\" ac:schema-version=\"1\" ac:macro-id=\"ca8e6a78-cbd4-4611-91fa-2d8b723345b6\"><ac:parameter ac:name=\"\">";

            var startMatch = currentContent.IndexOf(startPattern);
            var endMatch = currentContent.IndexOf(endPattern);

            if (startMatch == -1 || endMatch == -1)
            {
                // Если не нашли anchor'ы, возвращаем исходный контент
                throw new Exception("startPattern or endPattern is not found");
            }

            var startIndex = startMatch + startPattern.Length;
            var endIndex = endMatch - AnchorTemplate.MacroStartLenght;

            // Проверяем, что startAnchor идет перед endAnchor
            if (startIndex > endIndex)
            {
                // Если порядок неправильный, возвращаем исходный контент
                throw new Exception("startPattern must be earlier than endPattern");
            }

            // Удаляем существующий контент между тегами и вставляем newContent
            var result = currentContent.Substring(0, startIndex) +
                       newContent +
                       currentContent.Substring(endIndex);

            // Приводим к структурированному формату HTML и проверяем корректность
            //result = ValidateAndFixHtml(result);
            result = result.Replace("<p><ac:structured-macro ac:name=\"anchor\" ac:schema-version=\"1\" ac:macro-id=", "<ac:structured-macro ac:name=\"anchor\" ac:schema-version=\"1\" ac:macro-id=");
            result = result.Replace($"{AnchorTemplate.MacroEnd}</p>", $"{AnchorTemplate.MacroEnd}");
            return result;
        }
        catch (Exception ex)
        {
            // В случае ошибки возвращаем исходный контент
            return currentContent;
        }
    }


    /// <summary>
    /// Обновляет содержимое страницы в Confluence
    /// </summary>
    /// <param name="pageId">ID страницы для обновления</param>
    /// <param name="content">Новое содержимое страницы (в формате Confluence Storage Format или HTML)</param>
    /// <param name="templates">Якоря для вставки контента</param>
    /// <param name="title">Новый заголовок страницы (опционально, если null - заголовок не изменяется)</param>
    /// <param name="representation">Формат представления контента: "storage" (по умолчанию) или "wiki"</param>
    /// <returns>Обновленная страница</returns>
    public async Task<ConfluencePage> UpdatePageWithAnchorTemplateAsync(string pageId, string content, List<AnchorTemplate> templates, string? title = null, string representation = "storage")
    {
        try
        {
            // Получаем текущую страницу для получения версии и других метаданных
            var currentPage = await GetPageAsync(pageId, "version,space,body.storage");            
            var currentContent = currentPage.Body?.Storage?.Value ?? string.Empty;

            if (currentPage.Version == null)
            {
                throw new Exception("Не удалось получить версию страницы");
            }

            string newContetnt = ReplaceAnchorTemplate(currentContent, content, templates[0]);
            for( var i = 1; i< templates.Count; i++)
            {
                newContetnt = ReplaceAnchorTemplate(currentContent, newContetnt, templates[i]);
            }
            if (newContetnt == null)
            {
                throw new Exception("Не удалось получить новый контент");
            }
            // Подготавливаем данные для обновления
            var updateData = new
            {
                id = pageId,
                type = "page",
                title = title ?? currentPage.Title,
                version = new
                {
                    number = currentPage.Version.Number + 1
                },
                body = new
                {
                    storage = new
                    {
                        value = newContetnt,
                        representation
                    }
                }
            };

            var json = JsonConvert.SerializeObject(updateData);
            var url = $"{_baseUrl}/rest/api/content/{pageId}";

            var contentData = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PutAsync(url, contentData);

            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            var updatedPage = JsonConvert.DeserializeObject<ConfluencePage>(responseJson);

            if (updatedPage == null)
            {
                throw new Exception("Не удалось десериализовать ответ от Confluence API");
            }

            return updatedPage;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Ошибка при обновлении страницы в Confluence API: {ex.Message}", ex);
        }
        catch (Exception ex)
        {
            throw new Exception($"Ошибка при обновлении страницы: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Обновляет содержимое страницы из файла
    /// </summary>
    /// <param name="pageId">ID страницы для обновления</param>
    /// <param name="contentFilePath">Путь к файлу с содержимым</param>
    /// <param name="title">Новый заголовок страницы (опционально)</param>
    /// <param name="representation">Формат представления контента: "storage" (по умолчанию) или "wiki"</param>
    /// <returns>Обновленная страница</returns>
    public async Task<ConfluencePage> UpdatePageFromFileAsync(string pageId, string contentFilePath, string? title = null, string representation = "storage")
    {
        if (!File.Exists(contentFilePath))
        {
            throw new FileNotFoundException($"Файл не найден: {contentFilePath}");
        }

        var content = File.ReadAllText(contentFilePath, Encoding.UTF8);
        return await UpdatePageAsync(pageId, content, title, representation);
    }

    /// <summary>
    /// Отправляет (пушит) изменения текста на страницу в Confluence
    /// Альтернативное название для UpdatePageAsync
    /// </summary>
    /// <param name="pageId">ID страницы для обновления</param>
    /// <param name="content">Новое содержимое страницы (в формате Confluence Storage Format или HTML)</param>
    /// <param name="title">Новый заголовок страницы (опционально, если null - заголовок не изменяется)</param>
    /// <param name="representation">Формат представления контента: "storage" (по умолчанию) или "wiki"</param>
    /// <returns>Обновленная страница</returns>
    public async Task<ConfluencePage> PushPageContentAsync(string pageId, string content, string? title = null, string representation = "storage")
    {
        return await UpdatePageAsync(pageId, content, title, representation);
    }

    /// <summary>
    /// Обновляет страницу из синхронизированной директории (из файла content.html)
    /// </summary>
    /// <param name="pageId">ID страницы для обновления</param>
    /// <param name="pageDirectory">Директория страницы, содержащая content.html и metadata.json</param>
    /// <param name="updateTitle">Обновлять ли заголовок из metadata.json (по умолчанию false)</param>
    /// <returns>Обновленная страница</returns>
    public async Task<ConfluencePage> UpdatePageFromSyncedDirectoryAsync(string pageId, string pageDirectory, bool updateTitle = false)
    {
        var contentFile = Path.Combine(pageDirectory, "content.html");
        if (!File.Exists(contentFile))
        {
            throw new FileNotFoundException($"Файл content.html не найден в директории: {pageDirectory}");
        }

        string? title = null;
        if (updateTitle)
        {
            var metadataFile = Path.Combine(pageDirectory, "metadata.json");
            if (File.Exists(metadataFile))
            {
                try
                {
                    var metadataJson = File.ReadAllText(metadataFile, Encoding.UTF8);
                    var metadata = JsonConvert.DeserializeObject<dynamic>(metadataJson);
                    if (metadata?.Title != null)
                    {
                        title = metadata.Title.ToString();
                    }
                }
                catch
                {
                    // Игнорируем ошибки при чтении metadata.json
                }
            }
        }

        var content = File.ReadAllText(contentFile, Encoding.UTF8);
        return await UpdatePageAsync(pageId, content, title);
    }

    /// <summary>
    /// Ищет страницу по заголовку в указанном пространстве
    /// </summary>
    /// <param name="title">Заголовок страницы для поиска</param>
    /// <param name="spaceKey">Ключ пространства</param>
    /// <returns>Найденная страница или null, если страница не найдена</returns>
    public async Task<ConfluencePage?> FindPageByTitleAsync(string title, string spaceKey)
    {
        try
        {
            var encodedSpaceKey = Uri.EscapeDataString(spaceKey);
            var encodedTitle = Uri.EscapeDataString($"\"{title}\"");
            var url = $"{_baseUrl}/rest/api/content?spaceKey={encodedSpaceKey}&type=page&title={encodedTitle}&expand=space,version";

            var response = await _httpClient.GetAsync(url);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return null;
            }

            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var pageList = JsonConvert.DeserializeObject<ConfluencePageList>(json);

            if (pageList?.Results != null && pageList.Results.Count > 0)
            {
                // Ищем точное совпадение заголовка (поиск может вернуть несколько результатов)
                var exactMatch = pageList.Results.FirstOrDefault(p =>
                    string.Equals(p.Title, title, StringComparison.OrdinalIgnoreCase));

                return exactMatch ?? pageList.Results.FirstOrDefault();
            }

            return null;
        }
        catch (HttpRequestException ex) when (ex.Message.Contains("404"))
        {
            return null;
        }
        catch (Exception ex)
        {
            throw new Exception($"Ошибка при поиске страницы по заголовку: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Создает новую страницу в Confluence
    /// </summary>
    /// <param name="spaceKey">Ключ пространства</param>
    /// <param name="title">Заголовок страницы</param>
    /// <param name="content">Содержимое страницы (в формате Confluence Storage Format или HTML)</param>
    /// <param name="parentPageId">ID родительской страницы (опционально, для создания дочерней страницы)</param>
    /// <param name="representation">Формат представления контента: "storage" (по умолчанию) или "wiki"</param>
    /// <returns>Созданная страница</returns>
    public async Task<ConfluencePage> CreatePageAsync(
        string spaceKey,
        string title,
        string content,
        string? parentPageId = null,
        string representation = "storage")
    {
        try
        {
            var createData = new
            {
                type = "page",
                title,
                space = new
                {
                    key = spaceKey
                },
                body = new
                {
                    storage = new
                    {
                        value = content,
                        representation
                    }
                },
                ancestors = parentPageId != null ? new[]
                {
                new { id = parentPageId }
            } : null
            };

            var json = JsonConvert.SerializeObject(createData);
            var url = $"{_baseUrl}/rest/api/content";

            var contentData = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _httpClient.PostAsync(url, contentData);

            response.EnsureSuccessStatusCode();

            var responseJson = await response.Content.ReadAsStringAsync();
            var createdPage = JsonConvert.DeserializeObject<ConfluencePage>(responseJson);

            if (createdPage == null)
            {
                throw new Exception("Не удалось десериализовать ответ от Confluence API");
            }

            return createdPage;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Ошибка при создании страницы в Confluence API: {ex.Message}", ex);
        }
        catch (Exception ex)
        {
            throw new Exception($"Ошибка при создании страницы: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Обновляет существующую страницу или создает новую, если страница не найдена
    /// </summary>
    /// <param name="spaceKey">Ключ пространства</param>
    /// <param name="title">Заголовок страницы</param>
    /// <param name="content">Содержимое страницы (в формате Confluence Storage Format или HTML)</param>
    /// <param name="pageId">ID страницы для обновления (опционально, если не указан - поиск по заголовку)</param>
    /// <param name="parentPageId">ID родительской страницы (опционально, используется только при создании новой страницы)</param>
    /// <param name="representation">Формат представления контента: "storage" (по умолчанию) или "wiki"</param>
    /// <returns>Обновленная или созданная страница</returns>
    public async Task<ConfluencePage> UpsertPageAsync(
        string spaceKey,
        string title,
        string content,
        string? pageId = null,
        string? parentPageId = null,
        string representation = "storage")
    {
        try
        {
            ConfluencePage? existingPage = null;

            // Если указан pageId, пытаемся получить страницу по ID
            if (!string.IsNullOrEmpty(pageId))
            {
                try
                {
                    existingPage = await GetPageAsync(pageId, "space,version");
                }
                catch
                {
                    // Если страница не найдена по ID, продолжаем поиск по заголовку
                    existingPage = null;
                }
            }

            // Если страница не найдена по ID, ищем по заголовку
            if (existingPage == null)
            {
                existingPage = await FindPageByTitleAsync(title, spaceKey);
            }

            // Если страница найдена - обновляем её
            if (existingPage != null)
            {
                return await UpdatePageAsync(existingPage.Id, content, title, representation);
            }

            // Если страница не найдена - создаём новую
            return await CreatePageAsync(spaceKey, title, content, parentPageId, representation);
        }
        catch (Exception ex)
        {
            throw new Exception($"Ошибка при обновлении или создании страницы: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Получает список пространств, доступных текущему пользователю
    /// </summary>
    /// <returns>Список пространств с ключом и наименованием</returns>
    public async Task<List<ConfluenceSpace>> GetSpacesAsync()
    {
        try
        {
            var spaces = new List<ConfluenceSpace>();
            var limit = 50;
            var start = 0;
            var hasMore = true;

            while (hasMore)
            {
                var url = $"{_baseUrl}/rest/api/space?limit={limit}&start={start}";

                var response = await _httpClient.GetAsync(url);
                response.EnsureSuccessStatusCode();

                var json = await response.Content.ReadAsStringAsync();
                var spaceList = JsonConvert.DeserializeObject<ConfluenceSpaceList>(json);

                if (spaceList?.Results == null || spaceList.Results.Count == 0)
                {
                    break;
                }

                spaces.AddRange(spaceList.Results);

                hasMore = !string.IsNullOrEmpty(spaceList.Links?.Next) ||
                          spaceList.Links?.Next == null && spaceList.Size == limit;

                start += limit;
            }

            return spaces;
        }
        catch (HttpRequestException ex)
        {
            throw new Exception($"Ошибка при запросе к Confluence API: {ex.Message}", ex);
        }
        catch (Exception ex)
        {
            throw new Exception($"Ошибка при получении списка пространств: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Получает все страницы пространства
    /// </summary>
    /// <param name="spaceKey">Ключ пространства</param>
    /// <param name="expand">Дополнительные поля для расширения</param>
    public async Task<List<ConfluencePage>> GetAllPagesBySpaceAsync(string spaceKey, string? expand = null)
    {
        var allPages = new List<ConfluencePage>();
        var limit = 25;
        var start = 0;
        var hasMore = true;
        var expandParam = string.IsNullOrEmpty(expand)
            ? "space,version,body.storage"
            : expand;

        while (hasMore)
        {
            // Правильно кодируем ключ пространства для URL (особенно важно для кириллицы)
            var encodedSpaceKey = Uri.EscapeDataString(spaceKey);
            var url = $"{_baseUrl}/rest/api/content?spaceKey={encodedSpaceKey}&type=page&limit={limit}&start={start}&expand={expandParam}";

            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var pageList = JsonConvert.DeserializeObject<ConfluencePageList>(json);

            if (pageList == null || pageList.Results == null || pageList.Results.Count == 0)
            {
                break;
            }

            allPages.AddRange(pageList.Results);

            // Для Confluence Server проверяем наличие следующей страницы через _links.next
            // Согласно документации: https://docs.atlassian.com/ConfluenceServer/rest/7.20.0/#content-search
            // Если _links.next присутствует, значит есть следующая страница
            // Fallback: если _links.next нет, но размер равен лимиту, возможно есть еще данные
            hasMore = !string.IsNullOrEmpty(pageList.Links?.Next) ||
                      pageList.Links?.Next == null && pageList.Size == limit;

            start += limit;
        }

        return allPages;
    }

    private const string DownloadManifestFileName = ".confluence-download.json";

    /// <summary>
    /// Скачивает пространство Confluence в структуру директорий по иерархии страниц.
    /// Каждая страница сохраняется как HTML-файл; дочерние страницы — в подпапке с именем родителя.
    /// Повторный запуск докачивает только новые и изменённые страницы (по манифесту .confluence-download.json).
    /// </summary>
    /// <param name="spaceKey">Ключ пространства</param>
    /// <param name="outputDirectory">Директория для сохранения (по умолчанию — текущая)</param>
    /// <param name="forceFullDownload">Игнорировать манифест и перекачать все страницы</param>
    /// <returns>Путь к корневой директории, число сохранённых и пропущенных страниц</returns>
    public async Task<(string SpaceDirectory, int SavedCount, int SkippedCount)> DownloadSpaceAsync(
        string spaceKey,
        string? outputDirectory = null,
        bool forceFullDownload = false)
    {
        outputDirectory ??= Directory.GetCurrentDirectory();
        var spaceDir = Path.Combine(outputDirectory, SanitizeFileName(spaceKey));
        Directory.CreateDirectory(spaceDir);

        Console.WriteLine($"Скачивание пространства '{spaceKey}'...");
        Console.WriteLine($"Директория вывода: {spaceDir}");
        if (forceFullDownload)
        {
            Console.WriteLine("Режим: полная перекачка (-force)");
        }

        // Фаза 1: лёгкий список без body
        var allPages = await GetAllPagesBySpaceAsync(spaceKey, "ancestors,space,version");
        Console.WriteLine($"Найдено страниц: {allPages.Count}");

        var pagesById = allPages.ToDictionary(p => p.Id, p => p);
        var (rootPages, childrenByParentId) = BuildPageTree(allPages, spaceKey, pagesById);
        Console.WriteLine($"Корневых страниц: {rootPages.Count}");

        var plannedEntries = BuildPlannedDownloadEntries(rootPages, childrenByParentId, allPages);
        var previousManifest = forceFullDownload ? null : LoadDownloadManifest(spaceDir);
        var previousById = previousManifest?.Pages.ToDictionary(p => p.Id, p => p)
                           ?? new Dictionary<string, SpaceDownloadPageEntry>();

        var savedCount = 0;
        var skippedCount = 0;
        var newManifestEntries = new List<SpaceDownloadPageEntry>();

        foreach (var planned in plannedEntries)
        {
            var absolutePath = Path.Combine(spaceDir, planned.RelativePath);
            previousById.TryGetValue(planned.Id, out var previous);
            var fileExists = File.Exists(absolutePath);

            var unchanged = !forceFullDownload
                            && previous != null
                            && previous.Version == planned.Version
                            && string.Equals(previous.RelativePath, planned.RelativePath, StringComparison.OrdinalIgnoreCase)
                            && fileExists;

            if (unchanged)
            {
                skippedCount++;
                newManifestEntries.Add(planned);
                Console.WriteLine($"Пропущена (без изменений): {planned.Title}");
                continue;
            }

            // Перемещение при той же версии: переносим локальный файл без повторной загрузки body
            if (!forceFullDownload
                && previous != null
                && previous.Version == planned.Version
                && !string.Equals(previous.RelativePath, planned.RelativePath, StringComparison.OrdinalIgnoreCase))
            {
                var oldAbsolutePath = Path.Combine(spaceDir, previous.RelativePath);
                if (File.Exists(oldAbsolutePath))
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(absolutePath)!);
                    if (fileExists)
                    {
                        File.Delete(absolutePath);
                    }
                    File.Move(oldAbsolutePath, absolutePath);
                    TryDeleteEmptyDirectories(Path.GetDirectoryName(oldAbsolutePath)!, spaceDir);
                    savedCount++;
                    newManifestEntries.Add(planned);
                    Console.WriteLine($"Перемещена страница: {planned.Title} -> {absolutePath}");
                    continue;
                }
            }

            var fullPage = await GetPageAsync(planned.Id, "body.storage,body.view,version,space");
            var content = fullPage.Body?.View?.Value
                          ?? fullPage.Body?.Storage?.Value
                          ?? string.Empty;
            var html = WrapAsHtmlDocument(fullPage.Title, content);

            Directory.CreateDirectory(Path.GetDirectoryName(absolutePath)!);
            File.WriteAllText(absolutePath, html, Encoding.UTF8);

            planned.Title = fullPage.Title;
            planned.Version = fullPage.Version?.Number ?? planned.Version;
            newManifestEntries.Add(planned);
            savedCount++;
            Console.WriteLine($"Сохранена страница: {planned.Title} -> {absolutePath}");
        }

        CleanupRemovedPages(spaceDir, previousById, newManifestEntries);
        SaveDownloadManifest(spaceDir, spaceKey, newManifestEntries);

        Console.WriteLine($"Скачивание завершено. Сохранено: {savedCount}, пропущено: {skippedCount}");
        return (spaceDir, savedCount, skippedCount);
    }

    private static (List<ConfluencePage> Roots, Dictionary<string, List<ConfluencePage>> ChildrenByParentId)
        BuildPageTree(
            List<ConfluencePage> allPages,
            string spaceKey,
            Dictionary<string, ConfluencePage> pagesById)
    {
        var childrenByParentId = new Dictionary<string, List<ConfluencePage>>();
        var rootPages = new List<ConfluencePage>();

        foreach (var page in allPages)
        {
            var parentId = GetParentPageId(page, spaceKey, pagesById);
            if (parentId == null)
            {
                rootPages.Add(page);
                continue;
            }

            if (!childrenByParentId.TryGetValue(parentId, out var children))
            {
                children = new List<ConfluencePage>();
                childrenByParentId[parentId] = children;
            }

            children.Add(page);
        }

        return (rootPages, childrenByParentId);
    }

    private List<SpaceDownloadPageEntry> BuildPlannedDownloadEntries(
        List<ConfluencePage> rootPages,
        Dictionary<string, List<ConfluencePage>> childrenByParentId,
        List<ConfluencePage> allPages)
    {
        var entries = new List<SpaceDownloadPageEntry>();
        var usedNames = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var plannedIds = new HashSet<string>();

        void Walk(ConfluencePage page, string currentDirRelative)
        {
            if (!plannedIds.Add(page.Id))
            {
                return;
            }

            var dirKey = currentDirRelative;
            var safeName = GetUniqueName(dirKey, SanitizeFileName(page.Title), usedNames);
            var relativePath = string.IsNullOrEmpty(currentDirRelative)
                ? $"{safeName}.html"
                : Path.Combine(currentDirRelative, $"{safeName}.html");

            entries.Add(new SpaceDownloadPageEntry
            {
                Id = page.Id,
                Title = page.Title,
                Version = page.Version?.Number ?? 0,
                RelativePath = relativePath
            });

            if (!childrenByParentId.TryGetValue(page.Id, out var children) || children.Count == 0)
            {
                return;
            }

            var childrenRelative = string.IsNullOrEmpty(currentDirRelative)
                ? safeName
                : Path.Combine(currentDirRelative, safeName);

            foreach (var child in children)
            {
                Walk(child, childrenRelative);
            }
        }

        foreach (var root in rootPages)
        {
            Walk(root, string.Empty);
        }

        foreach (var orphan in allPages.Where(p => !plannedIds.Contains(p.Id)))
        {
            Walk(orphan, string.Empty);
        }

        return entries;
    }

    private static string? GetParentPageId(
        ConfluencePage page,
        string spaceKey,
        Dictionary<string, ConfluencePage> pagesById)
    {
        var ancestors = page.Ancestors;
        if (ancestors == null || ancestors.Count == 0)
        {
            return null;
        }

        // Ближайший предок типа page из того же пространства
        for (var i = ancestors.Count - 1; i >= 0; i--)
        {
            var ancestor = ancestors[i];
            if (ancestor.Type != "page")
            {
                continue;
            }

            if (!string.IsNullOrEmpty(ancestor.Space?.Key) &&
                !string.Equals(ancestor.Space.Key, spaceKey, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (pagesById.ContainsKey(ancestor.Id))
            {
                return ancestor.Id;
            }
        }

        return null;
    }

    private static SpaceDownloadManifest? LoadDownloadManifest(string spaceDir)
    {
        var path = Path.Combine(spaceDir, DownloadManifestFileName);
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            return JsonConvert.DeserializeObject<SpaceDownloadManifest>(json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Предупреждение: не удалось прочитать манифест ({ex.Message}). Будет выполнена полная загрузка.");
            return null;
        }
    }

    private static void SaveDownloadManifest(string spaceDir, string spaceKey, List<SpaceDownloadPageEntry> pages)
    {
        var manifest = new SpaceDownloadManifest
        {
            SpaceKey = spaceKey,
            DownloadedAt = DateTimeOffset.UtcNow,
            Pages = pages
        };

        var path = Path.Combine(spaceDir, DownloadManifestFileName);
        File.WriteAllText(path, JsonConvert.SerializeObject(manifest, Formatting.Indented), Encoding.UTF8);
    }

    private static void CleanupRemovedPages(
        string spaceDir,
        Dictionary<string, SpaceDownloadPageEntry> previousById,
        List<SpaceDownloadPageEntry> currentEntries)
    {
        var currentIds = currentEntries.Select(p => p.Id).ToHashSet();
        var currentPaths = currentEntries
            .Select(p => p.RelativePath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var previous in previousById.Values)
        {
            if (currentIds.Contains(previous.Id))
            {
                // Страница ещё есть, но путь мог смениться — старый файл уже перенесён или перезаписан
                if (currentPaths.Contains(previous.RelativePath))
                {
                    continue;
                }
            }

            var absolutePath = Path.Combine(spaceDir, previous.RelativePath);
            if (!File.Exists(absolutePath))
            {
                continue;
            }

            // Не удаляем, если этот путь сейчас занят другой актуальной страницей
            if (currentPaths.Contains(previous.RelativePath))
            {
                continue;
            }

            File.Delete(absolutePath);
            Console.WriteLine($"Удалён локальный файл (страница отсутствует в Confluence): {absolutePath}");
            TryDeleteEmptyDirectories(Path.GetDirectoryName(absolutePath)!, spaceDir);
        }
    }

    private static void TryDeleteEmptyDirectories(string directory, string stopAtDirectory)
    {
        var current = Path.GetFullPath(directory);
        var stopAt = Path.GetFullPath(stopAtDirectory);

        while (!string.IsNullOrEmpty(current)
               && !string.Equals(current, stopAt, StringComparison.OrdinalIgnoreCase)
               && current.StartsWith(stopAt, StringComparison.OrdinalIgnoreCase))
        {
            if (!Directory.Exists(current) || Directory.EnumerateFileSystemEntries(current).Any())
            {
                break;
            }

            Directory.Delete(current);
            current = Path.GetDirectoryName(current) ?? string.Empty;
        }
    }

    private static string GetUniqueName(
        string directory,
        string baseName,
        Dictionary<string, HashSet<string>> usedNamesByDir)
    {
        if (string.IsNullOrWhiteSpace(baseName))
        {
            baseName = "page";
        }

        if (!usedNamesByDir.TryGetValue(directory, out var usedNames))
        {
            usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            usedNamesByDir[directory] = usedNames;
        }

        var name = baseName;
        var suffix = 2;
        while (!usedNames.Add(name))
        {
            name = $"{baseName}_{suffix}";
            suffix++;
        }

        return name;
    }

    private static string WrapAsHtmlDocument(string title, string bodyContent)
    {
        // body.view уже отдаёт HTML-фрагмент; storage — Confluence Storage Format.
        // Оборачиваем в полноценный документ для удобного просмотра в браузере.
        if (bodyContent.Contains("<html", StringComparison.OrdinalIgnoreCase))
        {
            return bodyContent;
        }

        return $"""
            <!DOCTYPE html>
            <html lang="ru">
            <head>
            <meta charset="utf-8" />
            <title>{System.Net.WebUtility.HtmlEncode(title)}</title>
            </head>
            <body>
            <h1>{System.Net.WebUtility.HtmlEncode(title)}</h1>
            {bodyContent}
            </body>
            </html>
            """;
    }

    /// <summary>
    /// Получает дочерние страницы
    /// </summary>
    public async Task<List<ConfluencePage>> GetChildPagesAsync(string pageId)
    {
        var allChildren = new List<ConfluencePage>();
        var limit = 100;
        var start = 0;
        var hasMore = true;

        while (hasMore)
        {
            var url = $"{_baseUrl}/rest/api/content/{pageId}/child/page?limit={limit}&start={start}&expand=space,version,body.storage";

            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var pageList = JsonConvert.DeserializeObject<ConfluencePageList>(json);

            if (pageList == null || pageList.Results == null || pageList.Results.Count == 0)
            {
                break;
            }

            allChildren.AddRange(pageList.Results);

            // Для Confluence Server проверяем наличие следующей страницы через _links.next
            // Согласно документации: https://docs.atlassian.com/ConfluenceServer/rest/7.20.0/#content-search
            // Если _links.next присутствует, значит есть следующая страница
            // Fallback: если _links.next нет, но размер равен лимиту, возможно есть еще данные
            hasMore = !string.IsNullOrEmpty(pageList.Links?.Next) ||
                      pageList.Links?.Next == null && pageList.Size == limit;

            start += limit;
        }

        return allChildren;
    }

    /// <summary>
    /// Получает предков страницы (родительские страницы)
    /// </summary>
    public async Task<List<ConfluencePage>> GetAncestorsAsync(string pageId)
    {
        try
        {
            var url = $"{_baseUrl}/rest/api/content/{pageId}?expand=ancestors";

            var response = await _httpClient.GetAsync(url);
            response.EnsureSuccessStatusCode();

            var json = await response.Content.ReadAsStringAsync();
            var page = JsonConvert.DeserializeObject<ConfluencePage>(json);

            return page?.Ancestors ?? new List<ConfluencePage>();
        }
        catch
        {
            return new List<ConfluencePage>();
        }
    }

    /// <summary>
    /// Синхронизирует пространство Confluence, скачивая все страницы в структуру директорий
    /// </summary>
    /// <param name="spaceKey">Ключ пространства (space key)</param>
    /// <param name="outputDirectory">Директория для сохранения страниц (по умолчанию - текущая директория)</param>
    /// <param name="ignoreFile">Путь к файлу .confluence.ignore (опционально)</param>
    public async Task SyncSpaceAsync(string spaceKey, string? outputDirectory = null, string? ignoreFile = null)
    {
        outputDirectory = outputDirectory ?? Directory.GetCurrentDirectory();
        var spaceDir = Path.Combine(outputDirectory, spaceKey);
        Directory.CreateDirectory(spaceDir);

        // Загружаем правила игнорирования
        var ignorePatterns = LoadIgnorePatterns(ignoreFile);

        Console.WriteLine($"Синхронизация пространства '{spaceKey}'...");
        Console.WriteLine($"Директория вывода: {spaceDir}");

        // Получаем все страницы пространства
        var allPages = await GetAllPagesBySpaceAsync(spaceKey);
        Console.WriteLine($"Найдено страниц: {allPages.Count}");

        // Определяем корневые страницы (страницы без предков-страниц в пространстве)
        // Для оптимизации проверяем предков только для страниц, которые могут быть корневыми
        var rootPages = new List<ConfluencePage>();
        var childPageIds = new HashSet<string>();

        Console.WriteLine("Определение корневых страниц...");

        // Сначала собираем все ID страниц, которые являются дочерними
        // Это поможет определить корневые страницы без проверки предков для каждой
        var pagesToCheck = new List<ConfluencePage>();
        foreach (var page in allPages)
        {
            try
            {
                var children = await GetChildPagesAsync(page.Id);
                foreach (var child in children)
                {
                    childPageIds.Add(child.Id);
                }
            }
            catch
            {
                // Игнорируем ошибки при получении дочерних страниц
            }
        }

        // Страницы, которые не являются дочерними ни для одной другой страницы, считаем корневыми
        rootPages = allPages.Where(p => !childPageIds.Contains(p.Id)).ToList();

        // Если не удалось определить корневые страницы (все страницы являются дочерними),
        // проверяем предков для всех страниц
        if (rootPages.Count == 0 || rootPages.Count == allPages.Count)
        {
            Console.WriteLine("Проверка предков для определения корневых страниц...");
            rootPages.Clear();
            var processedIds = new HashSet<string>();

            // Проверяем предков для каждой страницы (с ограничением для производительности)
            var maxChecks = Math.Min(50, allPages.Count); // Ограничиваем количество проверок
            for (int i = 0; i < maxChecks && i < allPages.Count; i++)
            {
                var page = allPages[i];
                if (processedIds.Contains(page.Id))
                    continue;

                var ancestors = await GetAncestorsAsync(page.Id);
                var hasPageAncestors = ancestors.Any(a => a.Type == "page" && a.Space?.Key == spaceKey);

                if (!hasPageAncestors)
                {
                    rootPages.Add(page);
                }

                processedIds.Add(page.Id);
            }

            // Если после проверки корневых страниц мало, добавляем остальные как потенциально корневые
            if (rootPages.Count == 0)
            {
                rootPages = allPages.Take(10).ToList(); // Берем первые 10 как корневые
            }
        }

        Console.WriteLine($"Найдено корневых страниц: {rootPages.Count}");

        var processedPages = new HashSet<string>();

        foreach (var rootPage in rootPages)
        {
            if (ShouldIgnorePage(rootPage.Title, ignorePatterns))
            {
                Console.WriteLine($"Пропущена страница (игнорируется): {rootPage.Title}");
                continue;
            }

            await ProcessPageRecursivelyAsync(rootPage, spaceDir, allPages, ignorePatterns, processedPages);
        }

        Console.WriteLine($"\nСинхронизация завершена. Обработано страниц: {processedPages.Count}");
    }


    private async Task ProcessPageRecursivelyAsync(
        ConfluencePage page,
        string currentDir,
        List<ConfluencePage> allPages,
        List<string> ignorePatterns,
        HashSet<string> processedPages)
    {
        if (processedPages.Contains(page.Id))
        {
            return;
        }

        processedPages.Add(page.Id);

        // Получаем полную информацию о странице с содержимым
        var fullPage = await GetPageAsync(page.Id, "body.storage,body.view,space,version");

        // Создаем безопасное имя файла из заголовка
        var safeFileName = SanitizeFileName(fullPage.Title);
        var pageDir = Path.Combine(currentDir, safeFileName);
        Directory.CreateDirectory(pageDir);

        // Сохраняем содержимое страницы
        var content = fullPage.Body?.Storage?.Value ?? fullPage.Body?.View?.Value ?? string.Empty;
        var contentFile = Path.Combine(pageDir, "content.html");
        File.WriteAllText(contentFile, content, Encoding.UTF8);

        // Сохраняем метаданные
        var metadata = new
        {
            fullPage.Id,
            fullPage.Title,
            Version = fullPage.Version?.Number ?? 0,
            Space = fullPage.Space?.Key ?? "",
            WebUrl = fullPage.Links?.WebUi ?? ""
        };
        var metadataFile = Path.Combine(pageDir, "metadata.json");
        File.WriteAllText(metadataFile, JsonConvert.SerializeObject(metadata, Formatting.Indented), Encoding.UTF8);

        Console.WriteLine($"Сохранена страница: {fullPage.Title} -> {pageDir}");

        // Обрабатываем дочерние страницы
        var children = await GetChildPagesAsync(page.Id);
        foreach (var child in children)
        {
            if (ShouldIgnorePage(child.Title, ignorePatterns))
            {
                Console.WriteLine($"  Пропущена дочерняя страница (игнорируется): {child.Title}");
                continue;
            }

            await ProcessPageRecursivelyAsync(child, pageDir, allPages, ignorePatterns, processedPages);
        }
    }

    private string SanitizeFileName(string fileName)
    {
        // Удаляем недопустимые символы для имен файлов
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = fileName;

        foreach (var c in invalidChars)
        {
            sanitized = sanitized.Replace(c, '_');
        }

        // Ограничиваем длину имени файла
        if (sanitized.Length > 200)
        {
            sanitized = sanitized.Substring(0, 200);
        }

        return sanitized.Trim();
    }

    private List<string> LoadIgnorePatterns(string? ignoreFile)
    {
        var patterns = new List<string>();

        if (string.IsNullOrEmpty(ignoreFile))
        {
            // Ищем .confluence.ignore в текущей директории
            ignoreFile = Path.Combine(Directory.GetCurrentDirectory(), ".confluence.ignore");
        }

        if (File.Exists(ignoreFile))
        {
            var lines = File.ReadAllLines(ignoreFile);
            foreach (var line in lines)
            {
                var trimmed = line.Trim();
                if (!string.IsNullOrEmpty(trimmed) && !trimmed.StartsWith("#"))
                {
                    patterns.Add(trimmed);
                }
            }
            Console.WriteLine($"Загружено правил игнорирования: {patterns.Count} из {ignoreFile}");
        }

        return patterns;
    }

    private bool ShouldIgnorePage(string pageTitle, List<string> ignorePatterns)
    {
        if (ignorePatterns.Count == 0)
        {
            return false;
        }

        foreach (var pattern in ignorePatterns)
        {
            // Поддержка простых паттернов (точное совпадение и wildcard)
            if (pattern.Contains("*"))
            {
                var regexPattern = "^" + Regex.Escape(pattern).Replace("\\*", ".*") + "$";
                if (Regex.IsMatch(pageTitle, regexPattern, RegexOptions.IgnoreCase))
                {
                    return true;
                }
            }
            else if (string.Equals(pageTitle, pattern, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (disposing)
            {
                _httpClient?.Dispose();
            }
            _disposed = true;
        }
    }
}