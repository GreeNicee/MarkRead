# MarkRead 0.3.0 · Windows 11 x64

## English

I built MarkRead to read Markdown files on a wide screen without opening a full editor. This is the first public Windows release.

- Tables fill the reading column and scroll independently when they need more space.
- More distinct heading levels and five accent colors for light and dark themes. Optional code line numbers follow source lines even when code wraps.
- Register in **Open with** from MarkRead settings. Selecting the default app for `.md` still happens in Windows.

**Portable.zip:** Extract the entire folder somewhere writable, then run `MarkRead.exe`. The app keeps settings in `Data/settings.json`. Remove any Open with registration before moving the folder.

**Setup.exe:** Installs for the current user without admin rights. Includes a Start Menu entry and an uninstaller. It doesn't change your default app. Uninstall leaves preferences in place.

Both downloads include .NET and are **unsigned**. Compare their hashes with `SHA256SUMS.txt`.

## Русский

Сделал MarkRead для себя: хотелось читать Markdown-файлы на широком экране без редактора. Это первый публичный релиз для Windows.

- Таблицы растягиваются на ширину колонки. Длинные прокручиваются отдельно.
- Шесть уровней заголовков, пять акцентов для обеих тем с предпросмотром и сбросом. Номера строк кода можно включить: перенос не сбивает нумерацию.
- В настройках можно добавить MarkRead в «Открыть с помощью». Приложение по умолчанию для `.md` по-прежнему выбираете вы в Windows.

**Portable.zip:** Распакуйте всю папку туда, где можно сохранять файлы, и запустите `MarkRead.exe`. Настройки будут рядом, в `Data/settings.json`. Перед переносом уберите регистрацию в «Открыть с помощью».

**Setup.exe:** Устанавливается для текущего пользователя без прав администратора. Добавляет ярлык в меню «Пуск». Удаление предусмотрено через системные настройки, пользовательские настройки остаются.

Обе сборки включают .NET и **не подписаны**. Их контрольные суммы записаны в `SHA256SUMS.txt`.
