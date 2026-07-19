# Cadr.ConfluenceClient

Клиентская библиотека и консольный инструмент для работы с Confluence REST API: чтение, создание и обновление страниц, синхронизация и инкрементальная выгрузка пространств.

Репозиторий: [github.com/RVShershnev/Cadr.ConfluenceClient](https://github.com/RVShershnev/Cadr.ConfluenceClient)

## Состав решения

| Проект | Описание |
|--------|----------|
| `Cadr.ConfluenceClient` | Библиотека (`ConfluenceService`) для вызовов Confluence REST API |
| `Cadr.ConfluenceClient.Cli` | Консольное приложение (AOT-ready) поверх библиотеки |

Целевой фреймворк: **.NET 10**.

## Требования

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- Доступ к Confluence Server / Data Center (REST API)
- Учётные данные: логин и пароль либо API-токен (Basic Auth)

## Сборка и запуск

```bash
cd source
dotnet build Cadr.ConfluenceClient.sln
dotnet run --project Cadr.ConfluenceClient.Cli
```

Публикация CLI:

```bash
dotnet publish source/Cadr.ConfluenceClient.Cli -c Release
```

## Режимы работы CLI

### 1. Интерактивный режим

Запуск без команды (или с `-interactive` / `-i`):

```bash
dotnet run --project source/Cadr.ConfluenceClient.Cli
```

После ввода URL, логина и пароля открывается цикл `confluence>`. Справка: `help`, выход: `exit`.

### 2. Одна команда

```bash
dotnet run --project source/Cadr.ConfluenceClient.Cli -- `
  -command get-page `
  -url "https://confluence.example.com" `
  -login "user" `
  -password "pass_or_token" `
  -pageId "123456"
```

### 3. Конфигурация из JSON

```bash
dotnet run --project source/Cadr.ConfluenceClient.Cli -- `
  -config "config.json" `
  -command get-page `
  -pageId "123456"
```

Пример (`source/Cadr.ConfluenceClient.Cli/examples/config-example.json`):

```json
{
  "url": "https://confluence.example.com",
  "login": "username",
  "password": "password_or_token",
  "command": "get-page",
  "pageId": "123456"
}
```

Аргументы командной строки перекрывают значения из файла.

### 4. Пакет команд из файла

```bash
dotnet run --project source/Cadr.ConfluenceClient.Cli -- -commands "commands.json"
```

Пример: `source/Cadr.ConfluenceClient.Cli/examples/commands-example.json`.

## Параметры подключения

| Параметр | Синонимы |
|----------|----------|
| `-url` | `-baseurl`, `-base-url` |
| `-login` | `-username`, `-user` |
| `-password` | `-pass`, `-token` |

## Общие опции

| Опция | Описание |
|-------|----------|
| `-version`, `-v` | Версия CLI |
| `-config`, `-config-file` | JSON-конфиг |
| `-commands`, `-command-file` | Файл последовательности команд |
| `-verbose` | Подробный вывод |
| `-quiet` | Только ошибки и результат |
| `-interactive`, `-i` | Интерактивный режим |

## Команды

| Команда | Назначение | Обязательные параметры |
|---------|------------|------------------------|
| `get-page` | Страница по ID | `-pageId` |
| `get-content` | Содержимое страницы | `-pageId` |
| `find-page` | Поиск по заголовку | `-title`, `-spaceKey` |
| `create-page` | Создать страницу | `-spaceKey`, `-title`, `-content` или `-contentFile` |
| `update-page` | Обновить страницу | `-pageId`, `-content` или `-contentFile` |
| `upsert-page` | Обновить или создать | `-spaceKey`, `-title`, `-content` или `-contentFile` |
| `update-from-file` | Обновить из файла | `-pageId`, `-contentFile` |
| `list-pages` | Все страницы пространства | `-spaceKey` |
| `list-spaces` | Доступные пространства | — |
| `get-children` | Дочерние страницы | `-pageId` |
| `get-ancestors` | Предки страницы | `-pageId` |
| `sync-space` | Синхронизация в каталоги (`content.html` + `metadata.json`) | `-spaceKey` |
| `download-space` | Инкрементальная выгрузка пространства как HTML | `-spaceKey` |
| `replace-region` | Замена содержимого региона `lmd` | `-pageId`, `-newContent` или `-newContentFile` |

Частые опциональные параметры:

- `-output json` / `-output-file <path>` — вывод в JSON или файл
- `-parentPageId` — родитель при создании
- `-representation` — `storage` (по умолчанию) или `wiki`
- `-outputDir` — каталог для `sync-space` / `download-space`
- `-ignoreFile` — файл `.confluence.ignore` для `sync-space`
- `-force` — полная перекачка для `download-space` (игнорировать манифест)

## Примеры

```bash
# Список пространств
dotnet run --project source/Cadr.ConfluenceClient.Cli -- `
  -command list-spaces -url "..." -login "..." -password "..."

# Создать страницу из HTML
dotnet run --project source/Cadr.ConfluenceClient.Cli -- `
  -command create-page -url "..." -login "..." -password "..." `
  -spaceKey "TEST" -title "Новая страница" -contentFile "content.html"

# Инкрементальная выгрузка пространства
dotnet run --project source/Cadr.ConfluenceClient.Cli -- `
  -command download-space -url "..." -login "..." -password "..." `
  -spaceKey "TEST" -outputDir "C:\export"

# Полная перекачка
dotnet run --project source/Cadr.ConfluenceClient.Cli -- `
  -command download-space -url "..." -login "..." -password "..." `
  -spaceKey "TEST" -outputDir "C:\export" -force
```

## Выгрузка пространства (`download-space`)

Страницы сохраняются как HTML с учётом иерархии. Повторный запуск докачивает только новые и изменённые страницы по манифесту `.confluence-download.json` в каталоге пространства. Удалённые в Confluence страницы убираются локально.

## Синхронизация (`sync-space`)

Каждая страница сохраняется в отдельную папку:

```
<outputDir>/<spaceKey>/<Page Title>/
  content.html
  metadata.json
```

Опционально можно указать `.confluence.ignore` (точные имена или шаблоны с `*`).

## Использование библиотеки

```csharp
using Cadr.ConfluenceClient;

using var service = new ConfluenceService(
    "https://confluence.example.com",
    "username",
    "password_or_token");

var page = await service.GetPageAsync("123456");
var content = await service.GetPageContentAsync("123456");

await service.UpsertPageAsync(
    spaceKey: "TEST",
    title: "Документ",
    content: "<p>Содержимое</p>");
```

Основные методы `ConfluenceService`: `GetPageAsync`, `GetPageContentAsync`, `FindPageByTitleAsync`, `CreatePageAsync`, `UpdatePageAsync`, `UpsertPageAsync`, `GetSpacesAsync`, `GetAllPagesBySpaceAsync`, `GetChildPagesAsync`, `GetAncestorsAsync`, `SyncSpaceAsync`, `DownloadSpaceAsync`, `ReplaceRegionContent`.

## Структура репозитория

```
├── README.md
└── source/
    ├── Cadr.ConfluenceClient.sln
    ├── Cadr.ConfluenceClient/          # библиотека
    └── Cadr.ConfluenceClient.Cli/      # CLI + examples/
```

## Лицензия

Проект распространяется под лицензией [MIT](LICENSE).
