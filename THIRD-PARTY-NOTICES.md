# Third-Party Notices

KeyClick's application binaries have **zero external runtime NuGet dependencies**.
They rely solely on the .NET 10 Windows Desktop Runtime (installed separately by the user) and standard Windows OS APIs.

## Runtime Prerequisites (Not Bundled)

- **.NET 10 Desktop Runtime (Windows x64)** — Microsoft Corporation
  - Framework-dependent distribution; not included in KeyClick release artifacts.
  - Subject to Microsoft's [.NET Library License](https://dotnet.microsoft.com/en-us/dotnet_library_license.htm) and Windows-specific distribution terms documented in [dotnet/core license information](https://github.com/dotnet/core/blob/main/license-information-windows.md).
  - WPF source code is licensed under the MIT License ([dotnet/wpf](https://github.com/dotnet/wpf/blob/main/LICENSE.TXT)).

## Development & Test Dependencies (Not Redistributed)

The test projects (`tests/KeyClick.Core.Tests`, `tests/KeyClick.IntegrationTests`) use the following MIT-licensed packages during build and test execution only:

### Microsoft.NET.Test.Sdk / MSTest (`MSTest.TestAdapter`, `MSTest.TestFramework`)
- Copyright (c) Microsoft Corporation. All rights reserved.
- License: MIT License (<https://github.com/microsoft/testfx/blob/main/LICENSE.md>)

Full locked dependency graphs (including transitive dependencies) are recorded in `packages.lock.json` inside each test project directory.
