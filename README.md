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
- Веб-поиск через SearXNG, который запускается отдельным контейнером.
- Напоминания с постоянным хранилищем, фоновым диспетчером и общей очередью уведомлений.
- Личный календарь ассистента (создание/просмотр/удаление событий) и чтение внешнего iCalendar/ICS feed.
- GitHub REST-интеграция: поиск репозиториев, чтение репозитория, просмотр и создание issues.
- Дополнительные навыки: поиск товаров на Ozon/Wildberries/Yandex Market через SearXNG; базовое управление светом и выключателями через Home Assistant REST API.
- HTTP API с SSE для отдельного Java CLI. Запросы используют общую FIFO-очередь агента; история и долговременная память общие для backend.
- Telegram-бот в отдельном контейнере; он обращается к API по внутреннему адресу Docker-сети.
- Регистрация устройств по одноразовому коду, JWT access-токены, ротация refresh-токенов, отзыв устройств и JSON API администратора.
- Структурированные логи, ActivitySource spans и Prometheus-совместимые счётчики на `/metrics`; затраты и детализация вызовов модели доступны в LiteLLM UI.
- Опциональный экспорт HTTP/agent traces и метрик по OTLP gRPC в OpenTelemetry Collector/Jaeger.
- Настройка LiteLLM с PostgreSQL для ключей, расхода, логов и бюджетов.

Персональный календарь хранится локально в JSON. Для расписания ВУЗа укажи публичную или подписную ICS-ссылку. Прямой синхронизации с Google Calendar/Exchange/CalDAV в этой версии нет. GitHub private access и внешний ICS feed включаются через локальный `.env`.

## Что установить на Windows

1. [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0), чтобы собирать и запускать C#-сервис.
2. [Docker Desktop](https://www.docker.com/products/docker-desktop/), чтобы запускать API в контейнере с PowerShell 7, LiteLLM, PostgreSQL и SearXNG.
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

Замени значения-заглушки на длинные случайные секреты. Укажи `COHERE_API_KEY` от Cohere: это ключ провайдера модели, который LiteLLM передаёт в Cohere. `AGENT_LITELLM_API_KEY` — отдельный virtual key LiteLLM для ScrapAgent; создай его после запуска LiteLLM UI и модели. `LITELLM_MASTER_KEY` — административный ключ шлюза, не используй его в Java CLI или в агенте. Файл `.env` не коммитится.

Файловые инструменты агента ограничены рабочей папкой. По умолчанию это корень репозитория, из которого запускается `docker compose`. Чтобы выбрать другую папку, задай в `.env` `WORK_ROOT` абсолютным путём или путём относительно файла `docker-compose.yml`; только она будет подключена агенту для работы с файлами.

Запусти сервисы (API, LiteLLM, PostgreSQL, SearXNG и Telegram-бот):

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

### Настроить Telegram-бота

Создай бота через [@BotFather](https://t.me/BotFather) и укажи его токен в корневом `.env` (`TELEGRAM_BOT_TOKEN`). Чтобы ограничить доступ, добавь числовые Telegram ID пользователей в `ALLOWED_TELEGRAM_IDS` через запятую. Пустой список разрешает доступ любому пользователю, который найдёт бота. При необходимости настрой имя устройства (`TELEGRAM_DEVICE_NAME`) и частоту опроса уведомлений (`TELEGRAM_POLL_INTERVAL_SECONDS`). Данные бота и его токены хранятся в Docker volume `telegram-bot-data`.

Зарегистрируй Telegram-бота как устройство API. Сначала создай одноразовый код в админ-панели ScrapAgent, затем выполни в PowerShell из корня репозитория:

```powershell
$env:REGISTRATION_CODE = "код-из-админ-панели"
docker compose run --rm -e REGISTRATION_CODE telegram-bot python -m bot.app register
Remove-Item Env:REGISTRATION_CODE
```

Одобри запрос устройства в админ-панели. После одобрения запусти или пересоздай бота:

```powershell
docker compose up -d --build telegram-bot
```

Compose задаёт боту `API_BASE_URL=http://agent:5000`: запросы идут напрямую к API внутри общей Docker-сети, без обращения к опубликованному порту хоста. Бот и API используют историю диалогов и очередь напоминаний backend; команды бота: `/start`, `/new`, `/chats`, `/open <номер>`, `/history`, `/notifications`, `/help`, `/logout` и `/logout-all`.

Состояние API: [http://localhost:5000/health](http://localhost:5000/health). Вызовы модели, токены и расход смотри в LiteLLM UI. Для локальных моделей тариф за токен выставлен в ноль; счётчики токенов сохраняются.
Счётчики агента: [http://localhost:5000/metrics](http://localhost:5000/metrics).
Чтобы отправлять traces и метрики в свой OpenTelemetry Collector или Jaeger OTLP receiver, заполни в `.env` `OTEL_EXPORTER_OTLP_ENDPOINT` (например, `http://host.docker.internal:4317`). Если endpoint не задан, exporter не включается; локальные счётчики всё равно доступны на `/metrics`.

### Включить необязательные интеграции

- GitHub: положи PAT в `GITHUB_TOKEN`. Для публичного поиска токен не обязателен; чтение приватных репозиториев и создание issue требуют токена с минимальными нужными правами.
- Внешнее расписание: положи ссылку на ICS/iCalendar feed в `EXTERNAL_CALENDAR_ICS_URL`. Ссылка может содержать секретный токен и хранится только в `.env`.
- Умный дом: укажи адрес Home Assistant и долгоживущий токен в `HOME_ASSISTANT_URL` и `HOME_ASSISTANT_TOKEN`. Разрешены чтение состояний и команды только для `light`, `switch`, `input_boolean`.

Напоминания попадают в постоянную очередь после наступления срока. Java CLI проверяет `GET /api/v1/notifications` с Bearer access token и подтверждает получение через `POST /api/v1/notifications/{id}/ack`.

### Зарегистрировать Java CLI

Для администрирования открой [http://localhost:5000/](http://localhost:5000/). При первом запуске задай пароль администратора (минимум 12 символов). Затем создай в панели одноразовый код и передай его Java CLI. Когда CLI отправит заявку, одобри её в разделе «Заявки на регистрацию». В этой же панели можно просматривать подключённые устройства и отзывать доступ.

1. Первый администратор создаёт пароль через `POST /admin/account/setup` с JSON `{"password":"не менее 12 символов"}`. Сохрани session cookie.
2. С администраторской cookie создай одноразовый код через `POST /admin/registration/codes/create`.
3. CLI отправляет `POST /api/v1/auth/registration-requests` с JSON `{"registrationCode":"...","deviceName":"My CLI","deviceType":1,"clientIdentifier":"..."}`. `deviceType: 1` означает CLI. Ответ содержит `requestId` и `pollingSecret`.
4. CLI опрашивает `GET /api/v1/auth/registration-requests/{requestId}` с заголовком `X-Polling-Secret`. Администратор принимает заявку через `POST /admin/registration/requests/{requestId}/approve`.
5. CLI вызывает `POST /api/v1/auth/registration-requests/{requestId}/exchange` с JSON `{"pollingSecret":"..."}` и получает `accessToken` и `refreshToken`. Access token отправляется как `Authorization: Bearer <accessToken>`. Refresh выполняется через `POST /api/v1/auth/refresh` с JSON `{"refreshToken":"..."}`.

Остановить сервисы, сохранив данные:

```powershell
docker compose down
```

Чтобы удалить данные PostgreSQL с ключами и журналами, отдельно удали volume `litellm-data`; операция необратима.

## Контракт Java CLI ↔ C# API

Java отправляет сообщение в SSE endpoint:

```http
POST http://localhost:5000/api/v1/conversations/{conversationId}/messages
Authorization: Bearer <accessToken>
Content-Type: application/json
```

```json
{
  "userId": "owner",
  "text": "Найди в проекте настройки модели"
}
```

Чтобы создать отдельный чат, Java-клиент генерирует новый `conversationId` (например UUID) и вызывает `POST .../{conversationId}/messages`. Тот же ID продолжает этот диалог. Список и видимую историю можно получить через GET routes ниже. Backend использует настроенный `Agent:OwnerId` как owner ID; поле `userId` оставлено для обратной совместимости и игнорируется. История хранится между перезапусками.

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
  userId = 'owner'
  text = 'Перечисли основные папки проекта'
} | ConvertTo-Json

Invoke-WebRequest `
  -Method Post `
  -Uri 'http://localhost:5000/api/v1/conversations/demo/messages' `
  -ContentType 'application/json' `
  -Headers @{ Authorization = 'Bearer <accessToken>' } `
  -Body $body
```

Java CLI должен читать SSE-поток, пока не получит `turn.completed` или `error`.

## Все HTTP-контракты

JSON использует `camelCase`; enum значения передаются числами. Все пути ниже относительны `http://localhost:5000`.

### Устройство и токены

| Метод и путь | Авторизация | Запрос | Успех |
|---|---|---|---|
| `POST /api/v1/auth/registration-requests` | нет | `{"registrationCode":"...","deviceName":"Java CLI","deviceType":1,"clientIdentifier":"..."}` | `202`: `requestId`, `pollingSecret`, `status`, `expiresAt` |
| `GET /api/v1/auth/registration-requests/{id}` | `X-Polling-Secret: ...` | — | `200`: `requestId`, `status`, `expiresAt` |
| `POST /api/v1/auth/registration-requests/{id}/exchange` | polling secret в JSON | `{"pollingSecret":"..."}` | `200`: `accessToken`, `refreshToken`, `tokenType`, `expiresIn` |
| `POST /api/v1/auth/refresh` | нет | `{"refreshToken":"..."}` | `200`: новая пара токенов |
| `POST /api/v1/auth/logout` | Bearer access token | `{"refreshToken":"..."}` | `204` |
| `POST /api/v1/auth/logout-all` | Bearer access token | пустое тело | `204` |
| `GET /api/v1/devices/me` | Bearer access token | — | `200`: `id`, `name`, `type`, `status`, `createdAt`, `lastSeenAt` |

`deviceType`: `1` CLI, `2` Telegram client type, `3` mobile, `4` web, `99` other. Статус заявки: `1` pending, `2` approved, `3` rejected, `4` expired, `5` completed. Ошибка: `{"error":"code","message":"description"}`.

### Диалог и напоминания

| Метод и путь | Авторизация | Запрос | Успех |
|---|---|---|---|
| `GET /api/v1/conversations` | Bearer access token | — | `200`: список `{conversationId,updatedAt,preview}` |
| `GET /api/v1/conversations/{conversationId}` | Bearer access token | — | `200 {conversationId,messages:[{role,text}]}`; только user/assistant; если нет — `404` |
| `POST /api/v1/conversations/{conversationId}/messages` | Bearer access token | `{"userId":"owner","text":"..."}`; `userId` игнорируется | `200 text/event-stream` |
| `GET /api/v1/notifications` | Bearer access token | — | `200`: список `id`, `ownerId`, `text`, `dueAt`, `queuedAt`, `acknowledgedAt` |
| `POST /api/v1/notifications/{id}/ack` | Bearer access token | пустое тело | `204`; если уведомление не найдено — `404` |

SSE-события имеют вид `event: <name>\ndata: <JSON>\n\n`: `message.delta {text}`, `tool.started {name,displayName}`, `tool.completed {name,success}`, `approval.required {actionId,toolName,description,arguments,expiresAt}`, `usage {model,inputTokens,outputTokens,cost}`, `turn.completed {conversationId}`, `error {code,message}`. Запрос сообщения принимает `approvalMode`: `auto` (по умолчанию) или `confirm`. В режиме подтверждения backend приостанавливает изменяющее действие до `POST /api/v1/approvals/{actionId}/decision` с `{"approved":true|false}`. Подробнее — в [контрактах API](docs/API.md).

### Администрирование

После первого `POST /admin/account/setup` cookie сессии сохраняется клиентом; последующие admin routes требуют эту cookie. Setup/login body: `{"password":"..."}`. Пароль должен содержать минимум 12 символов.

| Метод и путь | Запрос | Успех |
|---|---|---|
| `GET /admin/account/login` | — | `200 {"setupRequired":true/false}` |
| `POST /admin/account/setup` | пароль | `200 {"authenticated":true}` + session cookie; повторный setup — `409` |
| `POST /admin/account/login` | пароль | `200 {"authenticated":true}` + cookie; неверный пароль — `401` |
| `POST /admin/account/logout` | cookie | `200 {"authenticated":false}` |
| `GET /admin` | cookie | `200 {"activeDevicesCount":0,"pendingRequestsCount":0,"activeRegistrationCodesCount":0}` |
| `GET /admin/registration/codes` | cookie | `200`: список кодов; поле `code` пустое, так как секрет показывается один раз при создании |
| `POST /admin/registration/codes/create` | cookie | `200`: `id`, `code`, `createdAt`, `expiresAt`, `status` |
| `GET /admin/registration/requests` | cookie | `200`: список заявок без polling-secret hash |
| `POST /admin/registration/requests/{id}/approve` | cookie | `204` |
| `POST /admin/registration/requests/{id}/reject` | cookie | `204` |
| `GET /admin/devices` | cookie | `200`: список устройств |
| `POST /admin/devices/{id}/revoke` | cookie | `204` |

Также доступны `GET /health` (`{"status":"ok"}`) и `GET /metrics` (Prometheus text). Неверный/отозванный Bearer token возвращает `401`; для защищённого admin route без сессии — `401 {"error":"admin_auth_required"}`.

## MCP-серверы

Добавляй серверы в `Agent:McpServers` в `Host/appsettings.json`. Для каждого укажи имя процесса и аргументы. Процесс запускается внутри контейнера агента; нужная команда и её runtime должны быть установлены в Dockerfile. Протокол использует stdio JSON-RPC; инструменты сервера появляются для модели с префиксом `mcp_<server>_`.

## Сборка C#-сервиса

Из корня репозитория:

```powershell
dotnet build .\ScrapAgent.sln -m:1
```

Параметр `-m:1` использует один процесс MSBuild; в этой рабочей среде многопроцессный запуск MSBuild нестабилен.
