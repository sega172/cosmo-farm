# Настройка agentmemory MCP для Antigravity IDE

## Что это

`agentmemory` — постоянная память AI-агента. Версия: `@agentmemory/agentmemory@0.9.29`.
Сервер работает на портах: **3111** (REST/MCP), **3112** (streams), **3113** (viewer UI).

---

## Требования

- Node.js 20+
- `iii.exe` v0.11.2 — находится в `C:\Users\_sega\.local\bin\iii.exe`
- npm-пакет `@agentmemory/agentmemory` установлен глобально

---

## Шаг 1 — Запустить сервер agentmemory

Сервер запускается автоматически при старте системы (или вручную):

```powershell
agentmemory
```

Проверить, что сервер живой:

```powershell
Invoke-WebRequest -Uri "http://127.0.0.1:3111/agentmemory/livez" -UseBasicParsing
```

Должен вернуть: `{"service":"agentmemory","status":"ok",...}`

Viewer (браузер): http://localhost:3113

---

## Шаг 2 — Настроить mcp_config.json

Файл: `C:\Users\_sega\.gemini\config\mcp_config.json`

Добавить секцию `agentmemory` в `mcpServers`:

```json
{
  "mcpServers": {
    "unityMCP": {
      "serverUrl": "http://127.0.0.1:8080/mcp",
      "type": "http",
      "disabled": false
    },
    "agentmemory": {
      "command": "node",
      "args": ["C:\\Users\\_sega\\AppData\\Roaming\\npm\\node_modules\\@agentmemory\\agentmemory\\dist\\standalone.mjs"],
      "env": {
        "AGENTMEMORY_URL": "http://127.0.0.1:3111"
      }
    }
  }
}
```

> Важно: транспорт — stdio через standalone.mjs, не HTTP напрямую.
> HTTP endpoint (/agentmemory/mcp) не поддерживается — только REST API.

---

## Шаг 3 — Перезапустить Antigravity IDE

После сохранения конфига перезапустить IDE.

---

## Шаг 4 — Проверить подключение

В чате с агентом написать: "проверь подключение с agentmemory"

Агент вызовет memory_recall — если вернёт JSON без ошибки, всё работает.

---

## Переустановка пакета (если нужно)

```powershell
npm install -g @agentmemory/agentmemory@latest
```

Путь к standalone после установки:
C:\Users\_sega\AppData\Roaming\npm\node_modules\@agentmemory\agentmemory\dist\standalone.mjs
