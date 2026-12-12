# Windows x64 packaging

Use PowerShell 7, .NET SDK 10 or later and NSIS 3.12. To reproduce, obtain the compiler from the [official NSIS release](https://sourceforge.net/projects/nsis/files/NSIS%203/3.12/). MarkRead can be built with a locally extracted compiler; NSIS does not have to be installed. The NSIS 3.12 setup binary hash published by SourceForge is `3bc2b06253a7e4957111be152ac6a536e0c7478a706e19da814038db5d706495`.

```powershell
./packaging/Build-Windows.ps1 -Compiler 'path/to/makensis.exe' -Version 0.3.0 -Verify
```

This stages and verifies two independent self-contained packages: a portable ZIP and a user-level offline installer. A self-contained build carries Microsoft .NET runtime notices alongside the application notices. The setup executable itself is not signed. The installer targets `%LOCALAPPDATA%\Programs\MarkRead` for the current Windows user, adds a Start Menu entry and an Installed Apps uninstall entry. Uninstall attempts to clear only the matching MarkRead Open With registration and removes the package files; it leaves user settings and unrelated files in place. The installer does not set the default .md application or register this app automatically. Use the MarkRead settings to opt in.

`-Verify` compiles an installer from the same script with registry/shortcut integration disabled and a fixture install directory, then performs an unattended install and uninstall in project artifacts. It launches only the fixture executable, checks an unrelated sentinel file survives, and tests the extracted portable ZIP separately using a temporary offline profile. It does not exercise the real Windows uninstall registration or default association.


The installer uses the stock NSIS engine and zlib compressor. See the [NSIS license](https://nsis.sourceforge.io/License).
