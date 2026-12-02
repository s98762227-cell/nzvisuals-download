# ppgcs — experimental local C# mod loader for People Playground 1.28.61

Исходный код, тесты и Windows-инструкция локального загрузчика C#-модов (SER-6). Инструкция для пользователя: [docs/README-WINDOWS.ru.md](docs/README-WINDOWS.ru.md). Исследование и ограничения: [docs/ppg-1.28.61-modloader-research.md](../../docs/ppg-1.28.61-modloader-research.md).

Структура:

- `src/PpgCs.Loader` — маленькая сборка (netstandard2.0), которая работает внутри игры. Без ссылок на игровые/Unity-типы (только reflection).
- `src/PpgCs.Tool` — `ppgcs.exe`: проверка DLL по точному SHA256 и IL-отпечатку, патчер (Mono.Cecil), резервная копия/откат, Roslyn-компиляция, сканер, разрешения.
- `tests/` — 46+ автономных тестов с «подставной» игровой сборкой (`FakeGame`, свой код) и процессом-хостом (`FakeGameHost`). Игровых файлов в репозитории нет.

Сборка/тесты: `dotnet test tests/PpgCs.Tests`; Windows-архив: `./build-windows.sh`. Проверка на личной копии настоящей DLL: `PPGCS_REAL_DLL=<путь> dotnet test --filter RealDll`.

Игровые DLL, декомпилированный код и проприетарные файлы в репозиторий и архив не входят.
