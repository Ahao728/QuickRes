# Third-Party Notices & Dependency Audit

QuickRes is distributed under the **MIT License** (see [LICENSE](LICENSE)).

## Runtime Dependencies

QuickRes does **not** bundle or redistribute any third-party libraries, binaries, icons, or copyleft components. It relies exclusively on standard operating system interfaces provided by Microsoft Windows:

- **Microsoft Windows Win32 Display API** (`user32.dll`, `kernel32.dll`) — Display enumeration and mode switching (`EnumDisplayDevices`, `EnumDisplaySettingsEx`, `ChangeDisplaySettingsEx`).
- **Microsoft .NET Framework 4.x System Assemblies** (`System`, `System.Core`, `System.Drawing`, `System.Runtime.Serialization`, `System.Windows.Forms`, `System.Xaml`, `WindowsBase`, `PresentationCore`, `PresentationFramework`) — Pre-installed OS components on Windows 10/11.

All vector icons (SVG path data) and UI styles in `src/UI/` are original works authored specifically for this project under the MIT License.
