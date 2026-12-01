# Nezerko's 180 Syringes — 180 шприцов для People Playground

Автор: **nezerko**. Целевая версия игры: **People Playground 1.28.2a** (`GameVersion` в `mod.json` = `1.28.2`).

В мод входят 180 шприцов с разными эффектами (в том числе плавное лечение, регенерация конечностей, баффы силы и стойкости), у каждого своя иконка (128×128) и свой цвет жидкости, плюс обложка мода. Шприцы лежат в собственной категории **Nezerko Syringes** и появляются уже заполненными. Полный список — в [EFFECTS.md](EFFECTS.md).

> **Статус проверки.** Мод собран по структуре и API открытых примеров модов (см. ниже), проверена структура архива, количество регистраций и ресурсов, а код прошёл компиляцию против *заглушек* API. **Запуск в самой игре 1.28.2a не выполнялся**, поэтому работоспособность в игре не подтверждена. Если что-то не загрузится — смотрите консоль игры (`~`) и пишите об ошибках.

## Установка

1. Скачайте `NezerkoSyringes180-v1.1.0.zip`.
2. Распакуйте архив. Получится папка `NezerkoSyringes180` (внутри `mod.json`, `Core.cs`, `Catalog.Generated.cs`, `thumbnail.png`, папка `img/`).
3. Положите папку **целиком** в каталог модов игры:
   - Windows: `Документы\People Playground\mods\` (или `%USERPROFILE%\Documents\People Playground\mods\`)
   - Либо откройте его из игры: **Mods → Open mods folder** (название кнопки может отличаться).
   
   Итоговый путь: `...\mods\NezerkoSyringes180\mod.json`. Не должно быть лишней вложенности (`mods\NezerkoSyringes180\NezerkoSyringes180\...`).
4. Запустите игру → меню **Mods** → найдите **Nezerko's 180 Syringes** и включите мод (при запросе разрешите запуск скриптов).
5. В игре откройте категорию **Nezerko Syringes** — шприцы называются `#001 …` … `#180 …` и спавнятся уже заполненными. Если игра не даст создать категорию, шприцы окажутся в **Chemistry** (мод при этом продолжит работать).

## Обновление с версии 1.0.x

Закройте игру, **удалите** старую папку `mods\NezerkoSyringes100` (две папки с одним модом конфликтуют: одинаковые id жидкостей), распакуйте архив `v1.1.0` в `mods\`, запустите игру и включите мод заново. Номера и жидкости прежних шприцов `#001–#100` не менялись; новые — `#101–#180`.

В версии 1.0.1 исправлена ошибка «`LimbBehaviour.MotorStrength` — доступ только для чтения»: запись заменена на `BaseStrength`.

## Что нового в 1.1.0 и об отращивании конечностей

- +80 шприцов: плавное лечение и регенерация (101–120), баффы силы (121–140), регенерация и стойкость (141–160), боевые комбо (161–180).
- Все шприцы вынесены в категорию **Nezerko Syringes** (приём создания категории взят из генератора [PPG-Mod-Creator](https://github.com/Monsler/PPG-Mod-Creator)).
- «Регенерация конечностей», «Ростки», «Отращивание-плюс», «Росомаха» и др. **восстанавливают повреждённые, но присоединённые конечности**: здоровье (тем быстрее, чем сильнее повреждение, вплоть до нуля), кости, раны и кровотечение (`HealBone`, `CirculationBehaviour.HealBleeding`, счётчики ран и синяков — как в `LimbRecover` мода PP-NPC).
- **Ограничение:** полностью отделённые части тела (`IsDismembered`) мод не пришивает и не создаёт заново. В найденных открытых модах и примерах нет API для повторного присоединения или создания утраченной конечности, поэтому я его не выдумывал. Эффекты пропускают отделённые части. Как поведёт себя в игре визуальное состояние раздавленной конечности после подъёма здоровья — не проверено.
- Баффы силы меняют `BaseStrength` (из него считается `MotorStrength`), баффы регенерации — `RegenerationSpeed` плюс явное лечение; единицы `RegenerationSpeed` в игре не документированы, поэтому эффект лечения не зависит только от него.

## Как пользоваться

Возьмите шприц и введите содержимое в человека — эффект начнётся, когда жидкость попадёт в тело. Повторный укол тем же шприцем продлевает действие. Когда эффект заканчивается, изменённые параметры тела (гравитация, масса, цвет, прочность и т. п.) возвращаются к исходным. Эффекты со временем (замедление/ускорение) меняют скорость всей игры на время действия.

## Состав и структура

```
NezerkoSyringes180/
├── mod.json               метаданные (автор nezerko, EntryPoint Mod.Mod)
├── Core.cs                ядро: регистрация, жидкость, исполнитель эффектов
├── Catalog.Generated.cs   180 эффектов (генерируется)
├── thumbnail.png          обложка 512×512
├── img/syringe_001..180.png   иконки шприцов 128×128
├── README.ru.md
└── EFFECTS.md
```

Каждый шприц — это `Empty Syringe` (`ModAPI.Register(new Modification{...})`), в который после появления заливается собственная жидкость `NEZERKO NNN` (`ModAPI.RegisterLiquid`). Эффект запускается в `Liquid.OnEnterLimb`.

## На чём основана совместимость

Использованы только те части API, которые встречаются в открытых модах: `ModAPI.Register`, `Modification` (`OriginalItem`, `NameOverride`, `NameToOrderByOverride`, `DescriptionOverride`, `CategoryOverride`, `ThumbnailOverride`, `AfterSpawn`), `ModAPI.FindSpawnable/FindCategory/LoadSprite/RegisterLiquid`, `Liquid`, `SyringeBehaviour`, `LimbBehaviour`, `PersonBehaviour`; формат `mod.json` — как в примерах.

- [contentapple/infinite-empty-syringe](https://github.com/contentapple/infinite-empty-syringe) (мод для 1.27 — шприцы, `mod.json`, `thumbnail.png`)
- [CraicX/PeoplePlaygroundMods](https://github.com/CraicX/PeoplePlaygroundMods) (кастомная жидкость `RegisterLiquid`, `LoadSprite`, поля `LimbBehaviour`/`PersonBehaviour`)
- [EythenGitHub/PeoplePlayground-Modding-Tutorial](https://github.com/EythenGitHub/PeoplePlayground-Modding-Tutorial) (базовый каркас)

Не подтверждено без игры: создание категории (`CatalogBehaviour`/`Category` из примера для более старой версии), `IsDismembered`, `CirculationBehaviour.*`, `BruiseCount`, `BurnProgress`, имена частей тела в `LimbBehaviour.name` (для баффов рук/ног), точные типы и сигнатуры некоторых членов (`Rigidbody2D.velocity`, `LimbBehaviour.Broken`, `ShotDamageMultiplier` и др.) в сборке 1.28.2a; поведение `OnEnterLimb` при каждой инъекции; отображение иконок. Поле `CreatorUGCIdentity` оставлено пустым — заполняется при публикации в Steam Workshop.

## Сборка из исходников

```
python3 -I tools/generate.py        # генерирует build/ и dist/*.zip
python3 -I tools/verify.py          # проверка структуры, 180 регистраций, 180 иконок
sh tools/compile-check/run.sh       # компиляция против заглушек + негативный тест read-only MotorStrength (нужен .NET SDK)
```
Заглушки в `tools/compile-check/Stubs.cs` — наши собственные, это не библиотеки игры: успешная сборка не заменяет запуск в игре.
