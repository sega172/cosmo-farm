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
| `BuildingSystem` | `BuildingSystem` | Панель, размещение построек и расширение платформы |
| `TechnologySystem` | `TechnologyManager`, `TechnologyUI` | Очки исследования, открытые технологии и их модификаторы |
| `PanelManager` | `PanelManager` | Распределение UI по группам (Static/Overlay), взаимное исключение панелей и закрытие по клику вне зоны |

Также в сцене присутствуют `Canvas` (с дочерними группами `StaticUI` и `OverlayUI`), `EventSystem`, платформа, шаттл, стартовые грядки, солнечная панель и аккумулятор. Постройки имеют слой `Buildings`, роботы — слой `Robots`.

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
BuildingSystem ── создаёт ─> Plot / SolarPanel / Battery / Processor / BiofuelGenerator
ResearchStation ── очки ──> TechnologyManager ── модификаторы ──> здания / роботы / строительство
InventoryManager ── сырьё ──> Processor ── biofuel ──> BiofuelGenerator ──> EnergyManager
```

Менеджеры реализованы как scene singleton через статическое свойство `Instance`. UI получает данные напрямую из менеджеров и обновляется по их событиям.

## Конфигурация

Баланс культур, торговли, генераторов, аккумуляторов и событий вынесен в `ScriptableObject`:

- `PlotConfig` — рост, расход энергии, урожай и выпадение семян;
- `BuildingDefinition` — тип, категория, префаб, стоимость строительства и возврат при демонтаже;
- `BuildingDurabilityConfig` — интервал и шанс поломки, эффективность повреждённого здания и длительность ремонта;
- `TradeProductConfig` — цены, спрос, питание и вклад в развитие;
- `GeneratorConfig` — выработка и накопление пыли;
- `BatteryConfig` — дополнительная ёмкость;
- `GameEventSO` — длительность и множители события.
- `ResearchStationConfig` — скорость исследования и энергопотребление пункта;
- `TechnologyDefinition` — цена технологии и набор мультипликативных модификаторов.
- `ProcessingRecipeDefinition` — тип и количество сырья, выход биотоплива и длительность;
- `ProcessorConfig` — энергопотребление и доступные рецепты;
- `BiofuelGeneratorConfig` — выработка, расход топлива и ёмкость бака.

Основные ассеты находятся в `Assets/Configs/`.

## Событийная модель

- `InventoryManager.OnInventoryChanged` обновляет склад, торговлю и покупку роботов.
- `TradeManager.OnTradeDataChanged` обновляет спрос и торговую панель.
- `MarsColonyManager.OnColonyDataChanged` обновляет панель колонии.
- `EnergyManager.OnEnergyChanged` обновляет энергетический UI.
- `EventManager.OnEventsUpdated` обновляет список событий.
- `RobotManager.OnRobotsUpdated` обновляет панель роботов.
- `TechnologyManager.OnTechnologyChanged` обновляет очки, скорость исследования и доступность покупки технологии.

## Временные и постоянные данные

Инвентарь, биотопливо, спрос, состояние колонии, количество роботов, их роли, очки и открытые технологии, а также версионированный снимок построек записываются в `PlayerPrefs`. Снимок здания содержит стабильный GUID, тип, клетку, поворот, состояние грядки, исправность, очередь переработчика и бак генератора. Текущая энергия, пыль, задачи роботов и активные события пока существуют только до перезапуска.
