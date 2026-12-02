# GaGa — состояние

Форк Beluki/GaGa: Solomag/GaGa. Локальная ветка `fork-master` → push `fork-master:master` в remote `fork`.
- Windows: трей-плеер, C# .NET 4, `Source/GaGa`.
- macOS: Swift/AppKit порт, `macOS/`.

## Версия
- 2026.12.02 (текущая выпущенная, по «да» пользователя, 29.11): в сообщениях «нет связи с GitHub» есть прямая ссылка на релиз (страница обновления или /releases/latest). exe 584 704 байт, dmg снова 573 КБ.
- macOS .dmg 2026.12.01 был 798 КБ: внутри то же приложение (версия 2026.12.01, 7z test ок), лишние ~224 КБ — неиспользуемые байты, которые hdiutil разово оставил на CI. Безвредно; если повторится — пересжимать через `hdiutil convert` в `macOS/package.sh`.
- 2026.12.01 (по «да» пользователя, по «да» пользователя, 29.11): обновление при обрыве связи (DNS и т. п.) повторяет скачивание до 3 раз, потом пишет «no connection to GitHub» и предлагает повторить; раньше сразу падало с системным текстом ошибки. exe 584 192 байт.
- 2026.11.30 (по «да» пользователя): громкость — свой `VolumeSlider` вместо TrackBar (тонкая линия, круглый бегунок, 0 и 100% у самых краёв; мышь, колесо, стрелки, диктор). exe 583 680 байт.
- 2026.11.29 (по «да» пользователя): кнопки блока плеера — свой `PanelButton` (рисует ▶/■/☆/★ фигурами по центру, неактивная в тёмной теме без чёрной заливки). exe 581 120 байт.
- 2026.11.28 (по «да» пользователя): новое меню трея и окно поиска по ТЗ Игоря, кнопки ▶/☆ 26 px. Приёмка Sonnet-субагентом перед релизом: блокирующих нет; заметки — жанр только из 300 частых тегов, нет Alt-мнемоник, при нескольких группах «Edit streams file…» в главном меню (так по ТЗ), тёмного снимка с раскрытой группой без перекрытия нет.
- 2026.11.20: один экземпляр на пользователя (Mutex в `Program.cs`). Повод — у Игоря два пункта автозагрузки, и обе GaGa обновлялись одновременно.
- 2026.11.17: Ogg Vorbis/Opus через декодирование в WAV (NVorbis + Concentus вшиты в exe).

## Новое меню и поиск (28.11, по ТЗ Игоря)
- Сверху меню блок плеера `Controls/PlayerPanel.cs` (ToolStripControlHost): ▶/■, станция (жирным) и трек с многоточием, наведение показывает трек целиком, клик копирует его, ☆/★ добавляет станцию в Favorites или убирает её, Mute/Unmute + громкость + %. Клавиши при открытом меню: Ctrl+P, Ctrl+M, Ctrl+F, Ctrl+C, Ctrl+Plus/Minus.
- Порядок меню: Favorites → группы из Streams.ini → Recent → Search… → Track history / Recording / Sleep timer → Options / Exit. «Edit streams file…» стоит в конце единственной группы пользователя (группа определяется по структуре, а не по имени). Если групп несколько, их нет или файл не читается — пункт в главном меню.
- Поиск (`Search/SearchDialog.cs`): поле имени, фильтры Country и Genre, пауза набора 450 мс, Enter ищет сразу, точное совпадение имени первым, «☆ Add to favorites» рядом с Listen. Лимит выдачи: 500 по имени, 10000 при просмотре страны или жанра.
- Размер exe: 571 392 → 579 072 байт (+7 680), обе версии собраны build.cmd.
- Скриншоты README (02.12, по просьбе пользователя через Главного): `Screenshot/menu-{favorites,options,recording}-{light,dark}.png`, `search-{light,dark}.png`, новый `menu-nested-light.png` (в обоих разделах README, включая «Original GaGa README», старые Screenshot1/2.png из Win7 больше нигде не используются, но лежат в репо). Снимает стенд: сценарии `readme-light`, `readme-dark`, `nested`; фон и обрезка — скрипт PIL. Стенд теперь включает визуальные стили, как Program.cs (без них выделение в тёмной теме было бледно-голубым только на снимках), и открывает меню в фиксированной точке, а не у мыши (на втором мониторе с другим DPI снимок ломался).
- Проверка: стенд `Documentation/menu-redesign/Harness.cs` (+ build.cmd рядом; в `.git/info/exclude`) — сценарии menu-light, menu-dark, renamed, groups, nofav, badfile, rootstation, search [dark]. Скриншоты лежат в `Documentation/menu-redesign/screens/`, макеты Игоря — там же. Мышью и на реальном трее не проверялось.

## Сборка и выпуск
- Сборка: `powershell -NoProfile -Command "& cmd.exe /c E:\Radio\GaGa\build.cmd [outdir]"` (csc из .NET 4, без VS).
- Выпуск только с согласия пользователя:
  1. версия в `Source/GaGa/Assembly/AssemblyInfo.cs` и `macOS/build.sh` (CRLF в AssemblyInfo не ломать, без sed);
  2. commit, `git push fork fork-master:master`;
  3. `gh run watch`, затем `gh run download`;
  4. переименовать mac-файлы в `GaGa-macOS-<ver>.dmg/.zip`;
  5. `gh release create <ver> --repo Solomag/GaGa`;
  6. скопировать exe в `Build\GaGa.exe`.
- Схема версий: дата (2026.11.17).
- Исходники хранятся с CRLF (autocrlf=true). Edit/sed иногда оставляют LF — перед коммитом проверь `git diff --stat` (вся строка файла в диффе = сломанные концы строк).

## Ключевые места
- `NotifyIconPlayer/HttpsRelay.cs`: локальный relay для https, ICY, HLS, Ogg FLAC→FLAC (`OggFlacRemuxer`), Vorbis/Opus→WAV (`OggDecoder`), запись (`StreamRecorder`).
- `Program.cs`: загрузка вшитых DLL (AssemblyResolve), single-instance Mutex.
- `Updater.cs`: проверка релизов GitHub, замена exe (.old/.new), перезапуск.
- `Search/`: окно поиска radio-browser.

## Решения пользователя
- Отвечать по-русски. Push, релиз и публикация — только с явного «да».
- В git-коммитах noreply-почта, не личная.
- Режим «весь каталог» (61 МБ) отброшен, оставлен просмотр по стране.
- 28.11: в SOLO на /mp3 нет названий треков, потому что сервер не шлёт ICY (`send_icy_metadata=false` в `E:\Radio\radio.liq`). Пользователь выбрал чинить на сервере (сессия Радио Solo_mag); в GaGa ничего не меняем. В /flac названия есть, и GaGa их показывает.

## Открыто
- Сообщение Игорю о релизе 2026.11.28 — ждёт «да» пользователя.
- Откуда у Игоря второй пункт автозагрузки GaGa — не выяснено (GaGa пишет только `HKCU\...\Run\GaGa`). Возможно, ярлык в папке «Автозагрузка».
- macOS-сборка на реальном Mac не проверялась (новое меню и поиск сделаны только для Windows).
