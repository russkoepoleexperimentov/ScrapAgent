# HTTP API

Контракты C# backend API для внешних клиентов.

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
| `POST /api/v1/conversations/{conversationId}/messages` | Bearer access token | `{"userId":"owner","text":"...","approvalMode":"auto"}`; `userId` игнорируется; `approvalMode`: `auto` или `confirm` | `200 text/event-stream` |
| `POST /api/v1/approvals/{actionId}/decision` | Bearer access token | `{"approved":true}` или `{"approved":false}` | `204`; `404` если запрос не найден/истёк, `409` если уже решён |
| `GET /api/v1/notifications` | Bearer access token | — | `200`: список `id`, `ownerId`, `text`, `dueAt`, `queuedAt`, `acknowledgedAt` |
| `POST /api/v1/notifications/{id}/ack` | Bearer access token | пустое тело | `204`; если уведомление не найдено — `404` |

SSE-события имеют вид `event: <name>\ndata: <JSON>\n\n`: `message.delta {text}`, `tool.started {name,displayName}`, `tool.completed {name,success}`, `approval.required {actionId,toolName,description,arguments,expiresAt}`, `usage {model,inputTokens,outputTokens,cost}`, `turn.completed {conversationId}`, `error {code,message}`. В режиме `auto` действия выполняются сразу. В режиме `confirm` перед изменениями файлов, запуском shell-команд, записью в память, созданием/отменой напоминаний, изменением личного календаря, созданием GitHub issue и вызовами MCP-клиент получает `approval.required` и должен отправить решение на endpoint выше. Чтение и поиск выполняются без подтверждения. Ожидание решения длится до 2 минут; после этого действие отклоняется. Режим по умолчанию — `auto`. Читай поток до `turn.completed` или `error`.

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

