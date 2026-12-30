# ImageViewer

Полноэкранный просмотр растровых изображений с навигацией по папке. Учебный проект № 1, образец — полноэкранный режим FastStone Image Viewer.

![Просмотр с панелью атрибутов](docs/viewer.png)

## Запуск

Нужен [.NET SDK 10](https://dotnet.microsoft.com/download/dotnet/10.0).

```bash
dotnet run --project src/ImageViewer.Desktop -- samples/01-sunrise.jpg
```

Программа открывает файл на весь экран, а дальше листает его папку. Вместо файла можно указать папку, а без аргументов откроется текущая. F1 показывает справку, Esc закрывает программу.

Полезные варианты:

```bash
# в окне, сразу с панелью атрибутов
dotnet run --project src/ImageViewer.Desktop -- samples/01-sunrise.jpg --windowed --panel

# слайд-шоу с паузой 2 секунды, файлы по дате
dotnet run --project src/ImageViewer.Desktop -- samples --slideshow 2 --sort date

# светлая тема и белый фон
dotnet run --project src/ImageViewer.Desktop -- samples --theme light --background "#FFFFFF"
```

Все параметры: `--help`.

В Visual Studio 2026 откройте `ImageViewer.slnx`. В Visual Studio Code откройте папку проекта и нажмите F5.

## Управление

| Клавиша | Действие |
|---|---|
| ← / →, PageUp / PageDown, Space | предыдущее и следующее изображение |
| Home / End | первое и последнее в папке |
| A | настоящий размер |
| B, 0 | вписать оптимально |
| Shift+W / Shift+H | вписать по ширине или по высоте |
| 1…9 | 100%…900% |
| + / − | увеличить, уменьшить |
| Shift+стрелки, ↑ / ↓ | сдвинуть изображение |
| R / L | повернуть по часовой стрелке и против |
| I | панель атрибутов: EXIF, гистограмма, комментарий |
| T | строка информации |
| F, F11 | полный экран |
| S | слайд-шоу |
| F2 | переименовать |
| Del | удалить в корзину |
| Shift+Del | удалить безвозвратно |
| F5 | обновить папку |
| Ctrl+O | открыть файл |
| Ctrl+S / Ctrl+L | сохранить и загрузить состояние |
| F12 | настройки |
| F1 | справка |
| Esc | выход |

На macOS вместо Ctrl работает и ⌘. Клавиши не зависят от раскладки: в русской тоже работают.

Колесо мыши и жест сведения меняют масштаб в точке под курсором, перетаскивание двигает изображение, двойной щелчок переключает 100%, правая кнопка открывает меню.

## Консольное приложение

`imgview` выполняет операции без окна и показывает, что библиотека работает отдельно от интерфейса.

```bash
dotnet run --project src/ImageViewer.Cli -- list samples
dotnet run --project src/ImageViewer.Cli -- info samples/04-night.heic
dotnet run --project src/ImageViewer.Cli -- histogram samples/01-sunrise.jpg
dotnet run --project src/ImageViewer.Cli -- bench samples
dotnet run --project src/ImageViewer.Cli -- open samples/01-sunrise.jpg
```

`open` запускает графическое приложение и показывает файл в том виде, в каком программу закрыли: в окне или на весь экран, с панелью и строкой информации или без них, с тем же порядком файлов. Масштаб и поворот восстанавливаются, только если это тот же файл.

Готовые примеры с выводом: [demo/demo.ipynb](demo/demo.ipynb).

### Установка

Чтобы запускать программы по имени, соберите обе в одну папку из `PATH`, например в `~/.local/bin`:

```bash
dotnet publish src/ImageViewer.Cli -c Release -r osx-arm64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o ~/.local/bin
dotnet publish src/ImageViewer.Desktop -c Release -r osx-arm64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o ~/.local/bin
imgview list samples
imgview open samples/01-sunrise.jpg
```

Получатся два файла, которым не нужен установленный .NET: `imgview` и графическое приложение `imgview-gui`, его запускает `imgview open`. `osx-arm64` — это Mac с Apple Silicon, для других систем укажите `osx-x64`, `linux-x64` или `win-x64`. После изменений в коде команды нужно повторить.

## Устройство

```
src/ImageViewer.Core      библиотека: вся логика, без графики
src/ImageViewer.Desktop   графическое приложение на Avalonia
src/ImageViewer.Cli       консольное приложение
tests/ImageViewer.Tests   тесты библиотеки и окна
samples/                  образцы в разных форматах
demo/                     ноутбук с примерами запуска
```

Основные классы библиотеки:

| Класс | За что отвечает |
|---|---|
| `ViewerEngine` | связывает папку, кэш и положение изображения, сообщает о переменах событиями |
| `ImageFolder` | список файлов папки, переходы, сортировка, переименование, удаление |
| `ImageCache` | кэш и предварительная загрузка с лимитом памяти |
| `Viewport` | масштаб, сдвиг и поворот |
| `IImageDecoder`, `MagickImageDecoder` | декодирование файлов |
| `ImageFileInfoReader` | атрибуты файла и EXIF |
| `IFileRemover` | удаление в корзину или безвозвратно |
| `ViewerCommands` | команды и клавиши: по этому списку работают клавиатура, меню и справка |
| `ViewerStorage`, `ViewerState` | настройки и состояние приложения в JSON |

Чтобы сделать другой интерфейс, например на WPF, достаточно подписаться на события `ViewerEngine` и рисовать `ViewerEngine.Image` по координатам из `Viewport`.

### Предварительная загрузка и память

- Соседние файлы декодируются в фоне, ближайшие и лежащие по ходу движения — первыми. Пока пользователь ждёт текущий файл, фоновая загрузка не начинает новых.
- Размер читается из заголовка до декодирования, и место резервируется заранее. Поэтому предзагрузка не превышает лимит (по умолчанию 1024 МБ). Если места не хватает, сначала выгружаются самые дальние снимки.
- Файл, который открыл сам пользователь, показывается, даже если он больше лимита.
- Декодер пишет сразу в память экранного растра, второй копии пикселей нет.
- Для больших снимков строятся уменьшенные копии. Благодаря им снимок 14032 × 10062 масштабируется плавно.

### Настройки и состояние

Настройки (F12) и последнее состояние хранятся в папке данных пользователя: `%APPDATA%\ImageViewer` в Windows, `~/Library/Application Support/ImageViewer` в macOS, `~/.config/ImageViewer` в Linux. Последнее состояние записывается при закрытии, его использует `imgview open`. Ctrl+S сохраняет состояние в отдельный файл, который открывается через Ctrl+L или `--state`. Если вместе с `--state` указать файл, он откроется в том же виде.

## Тесты

```bash
dotnet test tests/ImageViewer.Tests
```

Тесты проверяют библиотеку, консольные команды и настоящее главное окно: нажимают клавиши, двигают мышь и сверяют пиксели кадра. Окна при этом не появляются.

## Соответствие заданию

| Требование | Где сделано |
|---|---|
| Первый файл из командной строки, навигация по папке | `ViewerOptions`, `ImageFolder` |
| PNG, JPEG, TIFF, HEIF и другие | `MagickImageDecoder`, а также WebP, AVIF, BMP, GIF, JPEG 2000, JPEG XL, TGA, PSD |
| Масштабирование и перемещение | `Viewport`, `ImageCanvas` |
| Новое изображение: 100%, а если не помещается — вписать | `ZoomMode.Auto` |
| Строка: имя, размер, номер файла, масштаб | `InfoLine` |
| Горячие клавиши из задания | `ViewerCommands` |
| Предварительная загрузка с контролем памяти | `ImageCache` |
| Панель: размер, тип, формат, гистограмма, EXIF | `FilePanel`, `ImageFileInfoReader`, `Histogram` |
| Логика в переиспользуемой библиотеке | `ImageViewer.Core` |
| Графический интерфейс и командная строка | `ImageViewer.Desktop`, `ImageViewer.Cli` |
| Настройки: тема, фон, режим работы | `ViewerSettings`, F12 |
| F1 — справка по управлению и параметрам | `HelpDialog` |
| Сохранение состояния в файл и загрузка | `ViewerState`, Ctrl+S и Ctrl+L |
| Примеры запуска в Jupyter Notebook | `demo/demo.ipynb` |

## Ограничения

- В многостраничном TIFF и анимированном GIF показывается первый кадр.
- Проверено на macOS. Для Windows и Linux код предусмотрен (Avalonia, корзина, пути), но на них программа не запускалась.
