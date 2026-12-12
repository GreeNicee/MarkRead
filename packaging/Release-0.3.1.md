# MarkRead Setup 0.3.1 · Windows 11 x64

## English

The installer now offers a **Create a desktop shortcut** checkbox on the shortcuts page. It's checked on a fresh interactive installation. When upgrading, check it if you didn't already have a MarkRead desktop shortcut created by Setup. The shortcut is for the current Windows user and uses the existing MarkRead app icon. Uninstall removes only the shortcut created by Setup and keeps your preferences.

Silent setup (`/S`) leaves the desktop unchanged unless you also pass `/DESKTOPSHORTCUT=1` to add the shortcut or `/DESKTOPSHORTCUT=0` to remove the one managed by Setup. An unrelated shortcut with the same name is left in place.

Only Setup has changed. It installs the same MarkRead 0.3.0 app. The [portable ZIP is still in the 0.3.0 release](https://github.com/GreeNicee/MarkRead/releases/tag/v0.3.0). Setup is unsigned; see `SHA256SUMS.txt` to verify the download.

## Русский

На странице «Ярлыки» появилась галочка **«Создать ярлык на рабочем столе»**. При новой установке она уже отмечена. При обновлении поставьте её, если раньше ярлыка от установщика не было. Ярлык создаётся для текущего пользователя со знаком MarkRead. При удалении установщик убирает только свой ярлык и сохраняет настройки программы.

При тихой установке (`/S`) рабочий стол не меняется без явного параметра `/DESKTOPSHORTCUT=1` (добавить) или `/DESKTOPSHORTCUT=0` (убрать свой ярлык). Чужой ярлык с тем же именем не заменяется.

Обновлён только установщик. Внутри то же приложение MarkRead 0.3.0, [портативный ZIP остаётся в релизе 0.3.0](https://github.com/GreeNicee/MarkRead/releases/tag/v0.3.0). Установщик не подписан, SHA-256 записан в `SHA256SUMS.txt`.
