# Nezerko's 100 Syringes — 100 шприцов для People Playground

Автор: **nezerko**. Целевая версия игры: **People Playground 1.28.2a** (`GameVersion` в `mod.json` = `1.28.2`).

В мод входят 100 шприцов с разными эффектами, у каждого своя иконка (128×128) и свой цвет жидкости, плюс обложка мода. Полный список — в [EFFECTS.md](EFFECTS.md).

> **Статус проверки.** Мод собран по структуре и API открытых примеров модов (см. ниже), проверена структура архива, количество регистраций и ресурсов, а код прошёл компиляцию против *заглушек* API. **Запуск в самой игре 1.28.2a не выполнялся**, поэтому работоспособность в игре не подтверждена. Если что-то не загрузится — смотрите консоль игры (`~`) и пишите об ошибках.

## Установка

1. Скачайте `NezerkoSyringes100-v1.0.1.zip`.
2. Распакуйте архив. Получится папка `NezerkoSyringes100` (внутри `mod.json`, `Core.cs`, `Catalog.Generated.cs`, `thumbnail.png`, папка `img/`).
3. Положите папку **целиком** в каталог модов игры:
   - Windows: `Документы\People Playground\mods\` (или `%USERPROFILE%\Documents\People Playground\mods\`)
   - Либо откройте его из игры: **Mods → Open mods folder** (название кнопки может отличаться).
   
   Итоговый путь: `...\mods\NezerkoSyringes100\mod.json`. Не должно быть лишней вложенности (`mods\NezerkoSyringes100\NezerkoSyringes100\...`).
4. Запустите игру → меню **Mods** → найдите **Nezerko's 100 Syringes** и включите мод (при запросе разрешите запуск скриптов).
5. В игре откройте категорию **Chemistry** — шприцы называются `#001 …` … `#100 …`.

## Обновление с версии 1.0

Версия 1.0 не компилировалась в игре (ошибка «`LimbBehaviour.MotorStrength` — доступ только для чтения»). В 1.0.1 запись заменена на `BaseStrength`. Чтобы заменить: закройте игру, **удалите** старую папку `mods\NezerkoSyringes100`, распакуйте туда архив `v1.0.1`, запустите игру и включите мод заново.

## Как пользоваться

Возьмите шприц и введите содержимое в человека — эффект начнётся, когда жидкость попадёт в тело. Повторный укол тем же шприцем продлевает действие. Когда эффект заканчивается, изменённые параметры тела (гравитация, масса, цвет, прочность и т. п.) возвращаются к исходным. Эффекты со временем (замедление/ускорение) меняют скорость всей игры на время действия.

## Состав и структура

```
NezerkoSyringes100/
├── mod.json               метаданные (автор nezerko, EntryPoint Mod.Mod)
├── Core.cs                ядро: регистрация, жидкость, исполнитель эффектов
├── Catalog.Generated.cs   100 эффектов (генерируется)
├── thumbnail.png          обложка 512×512
├── img/syringe_001..100.png   иконки шприцов 128×128
├── README.ru.md
└── EFFECTS.md
```

Каждый шприц — это `Empty Syringe` (`ModAPI.Register(new Modification{...})`), в который после появления заливается собственная жидкость `NEZERKO NNN` (`ModAPI.RegisterLiquid`). Эффект запускается в `Liquid.OnEnterLimb`.

## На чём основана совместимость

Использованы только те части API, которые встречаются в открытых модах: `ModAPI.Register`, `Modification` (`OriginalItem`, `NameOverride`, `NameToOrderByOverride`, `DescriptionOverride`, `CategoryOverride`, `ThumbnailOverride`, `AfterSpawn`), `ModAPI.FindSpawnable/FindCategory/LoadSprite/RegisterLiquid`, `Liquid`, `SyringeBehaviour`, `LimbBehaviour`, `PersonBehaviour`; формат `mod.json` — как в примерах.

- [contentapple/infinite-empty-syringe](https://github.com/contentapple/infinite-empty-syringe) (мод для 1.27 — шприцы, `mod.json`, `thumbnail.png`)
- [CraicX/PeoplePlaygroundMods](https://github.com/CraicX/PeoplePlaygroundMods) (кастомная жидкость `RegisterLiquid`, `LoadSprite`, поля `LimbBehaviour`/`PersonBehaviour`)
- [EythenGitHub/PeoplePlayground-Modding-Tutorial](https://github.com/EythenGitHub/PeoplePlayground-Modding-Tutorial) (базовый каркас)

Не подтверждено без игры: точные типы и сигнатуры некоторых членов (`Rigidbody2D.velocity`, `LimbBehaviour.Broken`, `ShotDamageMultiplier` и др.) в сборке 1.28.2a; поведение `OnEnterLimb` при каждой инъекции; отображение иконок. Поле `CreatorUGCIdentity` оставлено пустым — заполняется при публикации в Steam Workshop.

## Сборка из исходников

```
python3 -I tools/generate.py        # генерирует build/ и dist/*.zip
python3 -I tools/verify.py          # проверка структуры, 100 регистраций, 100 иконок
sh tools/compile-check/run.sh       # компиляция против заглушек + негативный тест read-only MotorStrength (нужен .NET SDK)
```
Заглушки в `tools/compile-check/Stubs.cs` — наши собственные, это не библиотеки игры: успешная сборка не заменяет запуск в игре.
