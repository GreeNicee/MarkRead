# Third-party notices

MarkRead's own MIT license does not replace dependency licenses. Package versions and dependency trees are pinned in `packages.lock.json`. This is a notice inventory for the local Windows build, not a claim that every possible binary distribution is covered. Recheck the notices when changing dependencies, target, packaging or runtime.

## MIT components

- [Avalonia UI, Desktop, Fluent theme and related packages](https://github.com/AvaloniaUI/Avalonia), 12.2.1. Copyright (c) AvaloniaUI OÜ; Copyright 2013-2026 (c) The AvaloniaUI Project.
- [Html Agility Pack](https://github.com/zzzprojects/html-agility-pack), 1.13.1. Copyright (c) ZZZ Projects Inc.
- [MicroCom.Runtime](https://www.nuget.org/packages/MicroCom.Runtime/0.11.7), 0.11.7. Copyright 2021 (c) Nikita Tsukanov.
- [Tmds.DBus.Protocol](https://www.nuget.org/packages/Tmds.DBus.Protocol/0.94.1), 0.94.1. Copyright (c) Tom Deseyn.
- [SkiaSharp](https://github.com/mono/SkiaSharp), 3.119.4 and HarfBuzzSharp 8.3.1.3. Copyright (c) Microsoft Corporation. All rights reserved.

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

## Markdig (BSD-2-Clause)

[Markdig](https://github.com/xoofx/markdig/blob/1.6.0/license.txt), 1.6.0.
Copyright (c) 2016-2026, Alexandre Mutel. All rights reserved.

Redistribution and use in source and binary forms, with or without modification,
are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE
LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE
USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.

## Native libraries and tools

The Windows x64 publish target carries the original package notices in `licenses/`:
ANGLE (Avalonia.Angle.Windows.Natives 2.1.27548.20260419), SkiaSharp.NativeAssets.Win32 and HarfBuzzSharp.NativeAssets.Win32. Native components contain additional third-party code with separate terms; see those files.

The public Windows x64 downloads are **self-contained**. The app host and runtime are from [dotnet/runtime](https://github.com/dotnet/runtime), Copyright (c) .NET Foundation and Contributors (MIT); the Microsoft .NET runtime license and component notices are shipped in `licenses/`. A framework-dependent local build uses the installed runtime rather than bundling it. xUnit.net v3, Microsoft Testing Platform, and SDK/build tooling are development dependencies, not application features. Avalonia.BuildServices assets are excluded from this project's builds.
