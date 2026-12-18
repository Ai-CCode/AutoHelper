# AutoHelper

Небольшая утилита для Windows (WinForms, C#) для просмотра и управления автозагрузкой.

> Сделано методом вайбкодинга — и это не отрицается.

## Возможности

- Показывает записи автозагрузки из:
  - `HKCU/HKLM\Software\Microsoft\Windows\CurrentVersion\Run`
  - `HKCU/HKLM\...\RunOnce` (включая 32-bit ветку на x64)
  - папок автозагрузки пользователя и всех пользователей
- Поиск по имени, команде и источнику
- Включение / отключение / удаление записей (через кнопки или ПКМ)
- Открытие расположения файла, копирование пути/имени
- Вкладка настроек: светлая/тёмная тема, подтверждение удаления
- Настройки сохраняются в `%AppData%\AutoHelper\settings.json`

## Автор

- GitHub: https://github.com/Ai-CCode

## Требования

- Windows
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (или совместимый SDK для сборки)

## Запуск

```powershell
dotnet run --project src/AutoHelper/AutoHelper.csproj
```

## Сборка

```powershell
dotnet build -c Release
```

Готовый exe:

```text
src/AutoHelper/bin/Release/net10.0-windows/AutoHelper.exe
```

## Публикация одного файла (опционально)

```powershell
dotnet publish src/AutoHelper/AutoHelper.csproj -c Release -r win-x64 -p:PublishSingleFile=true --self-contained false
```

## Примечания

- Отключение записей из `HKLM` и общей папки автозагрузки может требовать запуск от имени администратора.
- Отключённые через AutoHelper записи реестра сохраняются в `HKCU\Software\AutoHelper\Disabled` для восстановления.
- Отключённые элементы из папки автозагрузки переносятся в подпапку `Disabled.AutoHelper`.
