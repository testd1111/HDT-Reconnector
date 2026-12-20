# HDT-Reconnector

[Русская версия](README.ru.md)

HDT-Reconnector is a Windows x64 plugin for Hearthstone Deck Tracker (HDT). It lets you reconnect to a Hearthstone match using an overlay button or a configurable hotkey.

**HDT 1.61 and later require HDT-Plugin-Loader.** HearthSim removed built-in plugin support on November 30, 2026. Launch HDT through the loader to restore plugin loading and the `PLUGINS` menu. [HearthSim announcement](https://help.hearthsim.net/en/articles/18470784-why-does-hdt-no-longer-support-plugins)

## Installation

1. Download and extract [HDT-Plugin-Loader](https://github.com/numbereleven-a/HDT-Plugin-Loader/releases/latest).
2. Download HDT-Reconnector 2.9.5 from [Releases](https://github.com/testd1111/HDT-Reconnector/releases/latest).
3. Close HDT and extract `HDT-Reconnector.dll` into `%APPDATA%\HearthstoneDeckTracker\Plugins`.
4. Run `HDT-Plugin-Loader.exe` and enable **REC** under **PLUGINS → Manage Plugins…**.

## Building from source

Use MSBuild with the .NET Framework 4.7.2 targeting pack. Restore the NuGet packages with `msbuild HDT-Reconnector.sln /t:Restore /p:RestorePackagesConfig=true`, then build with `msbuild HDT-Reconnector.sln /p:Configuration=Release /p:Platform=x64 /p:HdtReferenceDir="<HDT reference directory>"`. Use the HDT executable, `BobsBuddy.dll` and `HearthDb.dll` from the same pre-1.61 HDT distribution with the legacy plugin API. These are build-time references. To run the plugin on current HDT, use the loader as described above.

The public source uses the system Segoe UI font for the overlay.

## License

This release contains a modified build of the [original HDT-Reconnector](https://github.com/haoruan/HDT-Reconnector). Distributed under the [Apache License 2.0](LICENSE).

Copyright © Hao Ruan 2022.

## ☕ Support development

If you find this project useful, you can support its continued development.

- **Boosty** — [boosty.to/numbereleven](https://boosty.to/numbereleven)
- **Telegram Wallet** — USDT on the TON network

![TON wallet QR code](.github/assets/TON.png)

~~~
UQCPR4mSZ_FgQ54Ng-0pHg8ZuBA3OtPQFccw9CKCyFGWBPFU
~~~

Thank you for your support!
