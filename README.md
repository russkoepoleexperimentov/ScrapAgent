# ScrapAgent

Персональный ассистент с ядром на C# и отдельным клиентом на Java. Java-клиент отправляет сообщения в HTTP API C#-сервиса; сам C#-сервис ведёт диалог, обращается к моделям только через LiteLLM Proxy и исполняет зарегистрированные инструменты.

## Что уже есть

- Самостоятельный цикл агента с нативным tool calling через OpenAI-совместимый endpoint LiteLLM.
- Чтение, создание и редактирование файлов только внутри заданного workspace; просмотр иерархии каталогов.
- Чтение `AGENTS.md` и `SKILL.md` из workspace.
- Сохранение истории диалога между перезапусками и compaction старой части контекста.
- Долговременная память с локальным векторным поиском; embeddings тоже идут через LiteLLM.
- MCP-клиент для настроенных stdio-серверов.
- PowerShell 7 внутри контейнера агента. Shell-инструмент отключён при запуске C#-сервиса непосредственно на хосте.
- HTTP API с SSE-событиями, которые может читать Java CLI.
- Настройка LiteLLM с PostgreSQL для ключей, расхода, логов и бюджетов.

В репозитории пока остаются отдельные заглушки авторизации устройств и админки. Их контроллеры помечены как незавершённая работа. Поисковый веб-инструмент, напоминания, Telegram, календарь и GitHub-интеграция ещё не подключены.

## Что установить на Windows

1. [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0), чтобы собирать и запускать C#-сервис.
2. [Docker Desktop](https://www.docker.com/products/docker-desktop/), чтобы запускать API в контейнере с PowerShell 7, LiteLLM и PostgreSQL.
3. [Ollama](https://ollama.com/download/windows) для локальных моделей.

Java CLI — отдельный проект напарника; для него нужен установленный JDK согласно его настройкам.

## Подготовить локальные модели

Сначала скачай модели через Ollama:

```powershell
ollama pull qwen3:8b
ollama pull nomic-embed-text
```

LiteLLM запускается в Docker, а Ollama — в Windows. Чтобы контейнер LiteLLM мог достучаться до Ollama, настрой переменную `OLLAMA_HOST` для пользователя и полностью перезапусти Ollama:

```powershell
[Environment]::SetEnvironmentVariable('OLLAMA_HOST', '0.0.0.0:11434', 'User')
```

Проверь, что Ollama отвечает на хосте:

```powershell
Invoke-RestMethod http://localhost:11434/api/tags
```

На компьютере должен быть доступен TCP-порт 11434 для Docker Desktop. Не публикуй его в интернет.

## Настроить LiteLLM и запустить сервисы

Из корня репозитория создай локальный `.env`:

```powershell
Copy-Item .env.example .env
notepad .env
```

Замени значения-заглушки на длинные случайные секреты. Файл `.env` не коммитится. Не используй `LITELLM_MASTER_KEY` в Java CLI или в агенте: это административный ключ шлюза.

Запусти сервисы:

```powershell
docker compose up --build -d
```

Открой LiteLLM UI: [http://localhost:4000/ui](http://localhost:4000/ui). В конфигурации уже объявлены модели `assistant-local` и `memory-embedding`. Создай virtual key с доступом к этим моделям и лимитом бюджета. Скопируй ключ в `.env` как `AGENT_LITELLM_API_KEY`, затем перезапусти API:

```powershell
docker compose up -d --force-recreate agent
```

Если поменяешь `config/litellm.yaml`, перезапусти LiteLLM:

```powershell
docker compose restart litellm
```

Состояние API: [http://localhost:5000/health](http://localhost:5000/health). Вызовы модели, токены и расход смотри в LiteLLM UI. Для локальных моделей тариф за токен выставлен в ноль; счётчики токенов сохраняются.

Остановить сервисы, сохранив данные:

```powershell
docker compose down
```

Чтобы удалить данные PostgreSQL с ключами и журналами, отдельно удали volume `litellm-data`; операция необратима.

## Контракт Java CLI ↔ C# API

Java отправляет сообщение в SSE endpoint:

```http
POST http://localhost:5000/api/v1/conversations/{conversationId}/messages
Content-Type: application/json
```

```json
{
  "userId": "stable-user-id",
  "text": "Найди в проекте настройки модели"
}
```

Ответ имеет `Content-Type: text/event-stream`. Каждое событие заканчивается пустой строкой:

```text
event: tool.started
data: {"name":"list_workspace","displayName":"List files and folders under the configured workspace."}

event: message.delta
data: {"text":"Настройки модели находятся..."}

event: usage
data: {"model":"assistant-local","inputTokens":420,"outputTokens":85,"cost":0}

event: turn.completed
data: {"conversationId":"abc"}
```

Основные типы событий: `status`, `tool.started`, `tool.completed`, `message.delta`, `usage`, `turn.completed`, `error`. Тексты ответов приходят в `message.delta`; CLI может выводить их по мере чтения. Для продолжения беседы Java-клиент должен повторно передавать те же `userId` и `conversationId`. История и долговременная память хранятся в workspace и доступны всем клиентам этого backend.

Упрощённый запрос из PowerShell:

```powershell
$body = @{
  userId = 'java-cli-user'
  text = 'Перечисли основные папки проекта'
} | ConvertTo-Json

Invoke-WebRequest `
  -Method Post `
  -Uri 'http://localhost:5000/api/v1/conversations/demo/messages' `
  -ContentType 'application/json' `
  -Body $body
```

Java CLI должен читать SSE-поток, пока не получит `turn.completed` или `error`.

## MCP-серверы

Добавляй серверы в `Agent:McpServers` в `Host/appsettings.json`. Для каждого укажи имя процесса и аргументы. Процесс запускается внутри контейнера агента; нужная команда и её runtime должны быть установлены в Dockerfile. Протокол использует stdio JSON-RPC; инструменты сервера появляются для модели с префиксом `mcp_<server>_`.

## Сборка C#-сервиса

Из корня репозитория:

```powershell
dotnet build .\ScrapAgent.sln -m:1
```

Параметр `-m:1` использует один процесс MSBuild; в этой рабочей среде многопроцессный запуск MSBuild нестабилен.
