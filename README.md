# MarkRead

[Русский](README.ru.md)

I made MarkRead for myself: I wanted to open a Markdown file, read it comfortably on a wide screen, and get on with my day. I'm sharing it in case it's useful to you, too.

MarkRead is a native, read-only Markdown viewer built with C# and Avalonia. No WebView, account, ads, or subscription.

## Download

The [latest release](../../releases/latest) is for **Windows 11 x64**. Both downloads include the .NET runtime. The application interface is currently in Russian.

- **Portable ZIP:** Extract the entire archive and run `MarkRead.exe`. Preferences are stored in `Data/settings.json` in the extracted folder.
- **Setup:** Installs for the current Windows user, without administrator rights. It does not change the default Markdown app.

The downloads are unsigned. Compare a file's SHA-256 hash with `SHA256SUMS.txt` from the release before running it.

## Reading

- Open a file with **Ctrl+O** or drag it into the window. Read CommonMark with GFM tables, task lists, strikethrough, links, quotes, and code. Tables expand to the available width and scroll horizontally when needed.
- Use the separate settings window to pick a comfortable, wide, full-width, or custom column. Adjust text size and line spacing, choose a system, light, or dark theme and one of five accent colors, or turn on code wrapping and line numbers. **Ctrl++**, **Ctrl+−**, and **Ctrl+0** adjust or reset text size.
- MarkRead remembers its window size, position, display, and maximized state. If that display is disconnected, it uses the primary display.
- Under **Windows integration** in settings, opt in to adding MarkRead to **Open with**. To make it the default for `.md`, open the Windows default-app settings from MarkRead and select it there yourself. Remove the registration from MarkRead before moving a registered portable folder.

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

On a Windows graphical desktop, run the native smoke checks with `dotnet run --project tests/MarkRead.Smoke -c Release --no-restore` (uses isolated preferences and synthetic network responses). See [Windows packaging](packaging/README.md) to build the ZIP and installer. Linux and macOS builds are not part of this release.

## Inspiration and license

[MarkText's preferences](https://github.com/marktext/marktext/blob/develop/packages/website/content/docs/end-user/PREFERENCES.md) inspired the width, text, and code controls. [Obsidian's appearance settings](https://obsidian.md/help/settings#Appearance) and [typography reference](https://github.com/obsidianmd/obsidian-developer-docs/blob/main/en/Reference/CSS%20variables/Foundations/Typography.md) inspired the separation of accent colors, heading levels, and paragraph spacing. No code, CSS, or artwork was copied from either app.

MarkRead is [MIT licensed](LICENSE). See [third-party notices](THIRD-PARTY-NOTICES.md) for dependency licenses.
