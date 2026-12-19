# Pro Wrestling Revolution 2.0

PWR is an offline Windows wrestling management simulator inspired by Total Extreme Wrestling. This repository is the permanent source foundation, not a completed game.

## Build and run

Install Visual Studio Community 2026 with the .NET desktop development workload and .NET 10 SDK. Open `ProWrestlingRevolution.sln`, set PWR as the startup project, restore packages and press F5. The application targets x64 Windows. For database inspection, install Microsoft 365 Access Runtime matching the application's architecture (64-bit). Existing 32-bit Office may require a deliberate x86 build instead; do not mix provider and process bitness.

The home page starts without an MDB or Access Runtime. Database Diagnostics lets you select and inspect the two existing MDB files independently. It opens them read-only, lists user tables, and reports failures without modifying schema or records. Logs are stored under `%LOCALAPPDATA%\ProWrestlingRevolution\Logs`.

Run the tests in Visual Studio Test Explorer, or from the repository root:

```powershell
dotnet restore ProWrestlingRevolution.sln
dotnet build ProWrestlingRevolution.sln -c Release --no-restore
dotnet test ProWrestlingRevolution.sln -c Release --no-build
dotnet publish PWR/PWR.csproj -c Release -r win-x64 --self-contained true -o publish
```

The published folder includes the .NET runtime; Access Runtime is a separate Windows prerequisite for MDB operations. Package restore requires internet or a prepared local NuGet cache at development time only. The game does not require a server, API, browser or internet at runtime.

## Current scope

The solution includes the WPF shell, shared XAML styles, centralized view model navigation, read-only Access diagnostics, logging and initial unit tests. The user-supplied default MDB is the master editor template, installed locally as `System/PWRDefault.mdb`; the template-copy service creates a separate editable database without overwriting existing files. Editor now provides Create Database with a modal name prompt. The new named folder contains empty Intros and SaveGames folders and PWRDefault.mdb. Database selection, individual editor screens and physical schema inspection remain pending. New Game and operational gameplay remain pending the approved default-to-save mapping and integration. Never treat the default database as a live save, or assume that default and save schemas are identical.

See DEVELOPMENT.md for permanent development rules. No MDB schema changes or unapproved gameplay mechanics are permitted.
