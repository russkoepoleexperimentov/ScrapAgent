# ScrepaAgent CLI

Консольный клиент на Java 21 для backend API. Для запуска из исходников нужны Git и JDK 21 (именно JDK, не только JRE); отдельная установка Gradle не нужна — в репозитории есть Gradle Wrapper.

## Установить Java 21

Установи JDK 21 от любого поставщика OpenJDK, например Eclipse Temurin. После установки открой новое окно терминала и проверь:

```text
java -version
javac -version
```

Обе команды должны показать версию 21. Если команда `java` не найдена, добавь каталог JDK `bin` в системный `PATH` и задай `JAVA_HOME` как каталог установки JDK.

Windows PowerShell с winget:

```powershell
winget install EclipseAdoptium.Temurin.21.JDK
java -version
javac -version
```

Если winget недоступен, скачай установщик JDK 21 для Windows x64 с сайта Eclipse Temurin и установи его с параметрами добавления Java в PATH и настройки JAVA_HOME.

Ubuntu / Debian:

```sh
sudo apt update
sudo apt install openjdk-21-jdk
java -version
javac -version
```

На Linux-дистрибутивах, где пакет называется иначе или JDK 21 отсутствует в стандартном репозитории, установи OpenJDK 21 от поставщика дистрибутива или Temurin.

macOS с Homebrew:

```sh
brew install --cask temurin@21
java -version
javac -version
```

## Получить проект и запустить

Windows PowerShell:

```powershell
git clone <ссылка-на-репозиторий>
cd ScrepaAgent
.`gradlew.bat` --version
.`screpa.ps1`
```

Если PowerShell запрещает запуск локальных скриптов, разово разреши их только в текущем окне:

```powershell
Set-ExecutionPolicy -Scope Process Bypass
.`screpa.ps1`
```

Можно запустить без скрипта:

```powershell
$env:JAVA_TOOL_OPTIONS = "-Dfile.encoding=UTF-8"
.`gradlew.bat` --console=plain run
```

Linux / macOS:

```sh
git clone <ссылка-на-репозиторий>
cd ScrepaAgent
chmod +x gradlew
./gradlew --console=plain run
```

Первый запуск Wrapper может скачать Gradle. Gradle соберёт приложение и откроет интерактивный CLI. Для выхода введи `/exit`.

## Настроить backend

В корне проекта создай `screpa.properties`:

```properties
api.baseUrl=http://localhost:5000
```

Укажи адрес backend вместо `http://localhost:5000`. Если сервер запущен на другом компьютере, укажи его сетевое имя или IP, например `http://192.168.1.25:5000`. `localhost` всегда означает текущий компьютер.

Приоритет настроек: аргумент `--api-url`, переменная `SCREPA_API_URL`, затем `screpa.properties`. Если файла нет, приложение создаст его со значением localhost.

Примеры:

```powershell
.`gradlew.bat` --console=plain run --args="--api-url http://192.168.1.25:5000"
$env:SCREPA_API_URL = "http://192.168.1.25:5000"
.`screpa.ps1`
```

Перед подключением проверь backend:

```powershell
Invoke-RestMethod http://localhost:5000/health
```

## Авторизация устройства

При первом подключении CLI нужно зарегистрировать как устройство через регистрационный код, выданный администратором backend:

```
/register <код>
```

Подтверди заявку в админке. CLI сохранит токены в локальном файле `.screpa/state.json`, обновит их по refresh endpoint и будет передавать Bearer access token для защищённых маршрутов. Не публикуй и не отправляй этот файл: в нём находятся секреты сессии устройства.

Полезные команды:

- `/sessions` — получить общий список чатов backend;
- `/session <conversationId>` — выбрать чат;
- `/new` — начать чат с новым UUID;
- `/history` — загрузить историю выбранного чата;
- `/notifications` — получить уведомления;
- `/ack <id>` — подтвердить уведомление;
- `/device` — показать зарегистрированное устройство;
- `/logout` и `/logout-all` — отозвать токены;
- `/help` — справка.

Один и тот же `conversationId` позволяет продолжить общий диалог из Telegram или другого авторизованного клиента.

## Работа без backend

Для демонстрации SSE-конвейера можно включить fixtures:

```powershell
.`screpa.ps1` --mock --demo
.`screpa.ps1` --mock --fixture error
.`screpa.ps1` --mock --fixture tool-failure
.`screpa.ps1` --mock --fixture disconnect
```

## Кодировка Windows

PowerShell-скрипт запуска выставляет UTF-8 для текущего процесса. Если запускаешь Gradle напрямую из старой консоли Windows и видишь кракозябры, используй Windows Terminal или PowerShell с UTF-8:

```powershell
chcp 65001
$env:JAVA_TOOL_OPTIONS = "-Dfile.encoding=UTF-8"
.`gradlew.bat` --console=plain run
```

## Сборка Windows app-image

С установленным JDK 21 (включает `jpackage`) можно создать переносимую папку с exe и встроенной Java:

```powershell
.`gradlew.bat` packageWindows
```

Результат: `build/jpackage/ScrepaAgent`. Передавать нужно всю папку целиком. Это необязательная упаковка; запуск из исходников выше не требует exe.

## Примечания

Backend хранит авторитетную историю. Локально CLI держит выбранные ID, отображённую историю и usage-кэш. События SSE читаются до `turn.completed` или `error`; автоматический повтор POST после обрыва не выполняется.

Admin routes не являются частью CLI. Setup пароля, создание регистрационных кодов и подтверждение устройств выполняются отдельно через админку.
