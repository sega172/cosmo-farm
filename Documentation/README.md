# Документация Cosmo Farm

Эта папка описывает фактически реализованные системы проекта. Документация составлена по состоянию активной сцены `Assets/Scenes/Game.unity`, скриптов, префабов, конфигурационных ассетов и настроек Unity.

Актуальный снимок:

- Unity: 6000.3.9f1;
- целевая платформа: Standalone Windows 64-bit;
- сцена сборки: `Assets/Scenes/Game.unity`;
- рендеринг: Universal Render Pipeline;
- интерфейс: uGUI и TextMesh Pro;
- анимация шаттла: DOTween;
- постоянные игровые данные: `PlayerPrefs`.

## Карта документации

- [Архитектура проекта](architecture.md) — связи менеджеров, сцена и общий поток данных.
- [Инвентарь и торговля](systems/inventory-and-trade.md) — ресурсы, корзина, спрос, рейсы шаттла.
- [Фермерство и энергия](systems/farming-and-energy.md) — грядки, культуры, производство, потребление и аккумуляторы.
- [Колония и события](systems/colony-and-events.md) — население, питание, развитие и временные модификаторы.
- [Роботы](systems/robots.md) — покупка, роли, подбор и выполнение задач.
- [Строительство](systems/construction.md) — панель, drag-and-drop, сетка, проверка занятости и слои.
- [Исследования и технологии](systems/technology.md) — исследовательский пункт, очки науки и модификаторы.
- [Переработка и биотопливо](systems/processing-and-biofuel.md) — рецепты, очередь переработчика и топливный генератор.
- [Интерфейс и ввод](systems/ui-and-input.md) — игровые панели, подсказки, камера и блокировка ввода.
- [Сохранение и сброс](systems/persistence.md) — ключи `PlayerPrefs`, несохраняемые данные и отладочный сброс.

## Правило актуальности

Перед изменением системы нужно прочитать её страницу и страницу архитектуры. После изменения необходимо обновить описание поведения, связей, конфигурации и ограничений. Если код и документация расходятся, код и текущее состояние Unity являются источником истины, а документация исправляется в той же задаче.

## Быстрая карта файлов

| Область | Основные файлы |
|---|---|
| Инвентарь | `Assets/Scripts/InventoryManager.cs`, `InventoryUI.cs` |
| Торговля | `TradeManager.cs`, `TradeUI.cs`, `TradeProductConfig.cs`, `Shuttle.cs` |
| Фермерство | `Plot.cs`, `PlotConfig.cs`, `PlantVisual.cs` |
| Энергия | `EnergyManager.cs`, `IEnergyComponents.cs`, `SolarPanel.cs`, `Battery.cs` |
| Колония | `MarsColonyManager.cs`, `MarsUI.cs` |
| События | `Assets/Scripts/Events/` |
| Роботы | `Assets/Scripts/Robots/` |
| Строительство | `BuildingSystem.cs`, `BuildingDragSource.cs`, `Assets/Scripts/Buildings/` |
| Технологии | `TechnologyManager.cs`, `TechnologyDefinition.cs`, `ResearchStation.cs`, `TechnologyUI.cs` |
| Переработка | `Processor.cs`, `ProcessingRecipeDefinition.cs`, `BiofuelGenerator.cs`, `BuildingLogistics.cs` |
| Общий UI | `PlotTooltip.cs`, `ProgressBar.cs`, `UIInputBlocker.cs` |

## Известные незавершённые части

- Состав, типы, клетки, поворот зданий, выбор культуры, очередь переработки и бак генератора сохраняются; состояние общей энергетической сети пока не сохраняется.
- Текущее количество энергии, заряд аккумуляторов и загрязнение солнечных панелей не сохраняются.
- Инженер выполняет перестройку грядок и ремонт; реализована первая технология, но полноценные ветви и зависимости дерева ещё не добавлены.
- `CameraController.cs` является пустой заготовкой; рабочая логика находится в `IsometricCameraController.cs`.
