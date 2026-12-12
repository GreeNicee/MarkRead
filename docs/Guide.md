# MarkRead guide

[English README](../README.md) · [Русский README](../README.ru.md)

MarkRead is a read-only Markdown viewer built with C# and Avalonia. It does not need a vault, WebView, account, or subscription. The interface is currently in Russian. Published builds are for Windows 11 x64 only.

## Reading controls

Open a Markdown file with **Ctrl+O** or drag it into the window. **Ctrl+,** opens settings. Use **Ctrl++**, **Ctrl+−**, and **Ctrl+0** to change or reset text size.

Choose a comfortable, wide, full-width, or custom column. Tables fill the column and scroll when they would otherwise be too wide. The settings also include adjustable line spacing, light/dark/system themes, five accent colors, and code wrapping and line numbers. MarkRead remembers window size, position, display, and maximized state. If that display is disconnected, it uses the primary display.

Under **Интеграция с Windows**, opt in to adding MarkRead to **Open with**. To make it the default for `.md`, open the Windows default-app settings from MarkRead and select it there yourself. Remove the registration from MarkRead before moving a registered portable folder.

## Network and privacy

Choose automatic loading, permission for the current document, or offline. Automatic mode loads remote images when a file opens; a link preview requests the page's title and description only after a short hover. The reader does not crawl all links. Remote HTTP(S) servers still see your IP and the requested URL. MarkRead doesn't send cookies, referrer headers, or the document itself. External links open in your browser only after you confirm; browser behavior is separate.

Embedded HTML is displayed as text, not executed. Local images and Markdown links must use relative paths within the document's folder or subfolders; paths outside that folder, network shares, and symbolic links are not followed. Image support is PNG, JPEG, WebP, and still GIF (not SVG or data URLs). The reader is not intended to reproduce every part of GitHub's renderer.

## Build and test

Requires the [.NET SDK 10 or later](https://learn.microsoft.com/dotnet/core/install/).

~~~powershell
dotnet restore MarkRead.slnx --locked-mode
dotnet build MarkRead.slnx -c Release --no-restore
dotnet test --project tests/MarkRead.Tests/MarkRead.Tests.csproj -c Release --no-restore
dotnet run --project src/MarkRead -c Release --no-restore
~~~

On a Windows graphical desktop, run the native smoke checks with `dotnet run --project tests/MarkRead.Smoke -c Release --no-restore` (uses isolated preferences and synthetic network responses). See [Windows packaging](../packaging/README.md) to build the ZIP and installer. Linux and macOS builds are not part of this release.

## Inspiration and license

[MarkText's preferences](https://github.com/marktext/marktext/blob/develop/packages/website/content/docs/end-user/PREFERENCES.md) inspired the width, text, and code controls. [Obsidian's appearance settings](https://obsidian.md/help/settings#Appearance) and [typography reference](https://github.com/obsidianmd/obsidian-developer-docs/blob/main/en/Reference/CSS%20variables/Foundations/Typography.md) inspired the separation of accent colors, heading levels, and paragraph spacing. No code, CSS, or artwork was copied from either app.

MarkRead is [MIT licensed](../LICENSE). See [third-party notices](../THIRD-PARTY-NOTICES.md) for dependency licenses.
