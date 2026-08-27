# Архитектура проекта

## Главная сцена

В Build Settings включена одна сцена: `Assets/Scenes/Game.unity`. В ней находятся отдельные корневые объекты-менеджеры:

| GameObject | Компонент | Ответственность |
|---|---|---|
| `InventorySystem` | `InventoryManager` | Деньги, семена и урожай |
| `TradeSystem` | `TradeManager` | Спрос, торговые заказы и расчёт сделки |
| `MarsColonySystem` | `MarsColonyManager` | Население, питание и развитие |
| `GameEventSystem` | `EventManager` | Случайные временные события |
| `EnergySystem` | `EnergyManager` | Энергетический баланс |
| `RobotSystem` | `RobotManager` | Парк роботов и распределение задач |
| `BuildingSystem` | `BuildingSystem` | Панель и размещение построек |

Также в сцене присутствуют `Canvas`, `EventSystem`, платформа, шаттл, стартовые грядки, солнечная панель и аккумулятор. Постройки имеют слой `Buildings`, роботы — слой `Robots`.

## Связи систем

```text
Plot ── урожай/семена ──> InventoryManager
Plot ── потребление ────> EnergyManager <──── SolarPanel / Battery
InventoryManager ───────> TradeManager ─────> Shuttle
                                      рейс     │
MarsColonyManager <──── доставленный урожай ──┘
       │                    │
       └── спрос ───────────┘

EventManager ── множители ─> TradeManager
EventManager ── множители ─> MarsColonyManager
EventManager ── множители ─> SolarPanel

RobotManager ── задачи ────> Robot ──> Plot / SolarPanel
BuildingSystem ── создаёт ─> Plot / SolarPanel / Battery
```

Менеджеры реализованы как scene singleton через статическое свойство `Instance`. UI получает данные напрямую из менеджеров и обновляется по их событиям.

## Конфигурация

Баланс культур, торговли, генераторов, аккумуляторов и событий вынесен в `ScriptableObject`:

- `PlotConfig` — рост, расход энергии, урожай и выпадение семян;
- `TradeProductConfig` — цены, спрос, питание и вклад в развитие;
- `GeneratorConfig` — выработка и накопление пыли;
- `BatteryConfig` — дополнительная ёмкость;
- `GameEventSO` — длительность и множители события.

Основные ассеты находятся в `Assets/Configs/`.

## Событийная модель

- `InventoryManager.OnInventoryChanged` обновляет склад, торговлю и покупку роботов.
- `TradeManager.OnTradeDataChanged` обновляет спрос и торговую панель.
- `MarsColonyManager.OnColonyDataChanged` обновляет панель колонии.
- `EnergyManager.OnEnergyChanged` обновляет энергетический UI.
- `EventManager.OnEventsUpdated` обновляет список событий.
- `RobotManager.OnRobotsUpdated` обновляет панель роботов.

## Временные и постоянные данные

Инвентарь, спрос, состояние колонии, количество роботов и их роли записываются в `PlayerPrefs`. Состояние объектов сцены, построенные в рантайме здания, текущая энергия, пыль, задачи роботов и активные события существуют только до перезапуска.
