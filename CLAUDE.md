@AGENTS.md

# Beeline

The rules for working on Beeline are in `AGENTS.md` (above). The general C# rules of CSharp Coding Kit are in `.claude/rules/csharp-coding-kit/` (not in the repository: get them from [github.com/artstisen/csharp-coding-kit](https://github.com/artstisen/csharp-coding-kit)). **Where they differ, `AGENTS.md` comes first** for what Beeline does and how (files, texts, languages, releases, and the exceptions below).

**Code style: always the latest C# style**, as the kit describes it and `.editorconfig` sets it (file-scoped namespaces, collection expressions, pattern matching, `is null` ...), so the codebase stays consistent for anyone who builds on it. This also goes for new code next to older code written another way: don't copy an older style, and bring code you change up to date. `dotnet format Beeline.sln` applies the style, and `dotnet format Beeline.sln --verify-no-changes` must pass (the GitHub workflow checks it). The kit's advice to match existing conventions in brownfield code does not apply to style here.

## Project
- **What it is:** Beeline, a line editor in a window of its own: the shell writes its lines on an AsciiCanvas window (an embedded console). Files are changed with commands typed at a prompt, as in `ed`. Until 0.4.0 called Beeline EC, beside the terminal program `bln` (now the older terminal version, a separate repository); derived from the shell of Blyant 1.6.3
- **Type:** a window program (`WinExe`) that writes lines of text on AsciiCanvas (`CanvasApp.RunTerminal`, no full screen), `Beeline/Beeline.csproj` (the program is `Beeline`, `Beeline.exe` on Windows; the prompt is the directory alone, `~/../novel>`); tests in `Beeline.Tests` (xUnit 2). It takes **no command-line arguments**: everything is typed at the prompt of the window
- **Target:** `net10.0`, C# 14, nullable reference types on
- **One dependency besides .NET: AsciiCanvas** (and the Avalonia packages it brings), cloned into `external/AsciiCanvas` (`tools/get-asciicanvas.ps1`, not part of the repository). No other packages (see `AGENTS.md`)
- **GitHub:** no remote yet. It will be `artstisen/beeline-editor` (home page beeline-editor.com). Never push to `artstisen/beeline` (the terminal version) or to Blyant

## Commands
```powershell
./tools/get-asciicanvas.ps1
dotnet build Beeline.sln
dotnet test Beeline.sln
dotnet format Beeline.sln
dotnet format Beeline.sln --verify-no-changes
dotnet run --project Beeline
```

## Where the kit rules do not apply
- **No host, DI container or `ILogger`**: Beeline is a synchronous program started from `Main`; AsciiCanvas runs it on a thread of its own, where it reads keys and waits for them as at a console. Logging goes through `EventLog`, files through `FileIo` and `FileOperations` (see `AGENTS.md`). Don't add `Microsoft.Extensions.*`, the options pattern, `IHttpClientFactory` or async code to make the kit rules fit
- **No NuGet packages** besides those AsciiCanvas brings: the package advice of the kit (FluentValidation, Serilog, Polly, HybridCache ...) does not apply. The kit rules on EF Core, web APIs and architecture do not apply either
- **Errors**: keep the way Beeline handles errors now. `catch (Exception)` is used on purpose where a failure must not close the program or lose a file; don't narrow such catches or bring in a Result type unless asked
- **Time**: take the time in UTC, never local time: `DateTime.UtcNow`, and the UTC times of files (`LastWriteTimeUtc`, `GetLastWriteTimeUtc`). Never `DateTime.Now`, `DateTime.Today`, `DateTimeOffset.Now` or `LastWriteTime`. Convert to local time only as the last step, where a time is shown to the user or written for a person to read (a timestamp in a text, `$date`, the log, a file name), with the helpers in `IsoDateTime.cs` (`IsoDateTime.Local`, `IsoDateTime.Today`). Times kept in lists on disk are UTC, written and read with `IsoDateTime.Stored` and `IsoDateTime.TryParseStored` (with `Z`; older lines without it are local time). A clock that tests replace is a `Func<DateTime>` that gives UTC (`ShellRegisters.Clock`); new logic that depends on time and needs tests may take a `TimeProvider`
- **Output**: Beeline writes lines through the `TextWriter`s of `ShellSession` (the `TextTerminal`s of the split window, `SplitWindow`), and never `System.Console` (`WindowTests` checks it). The window decides how lines look: it colors its parts (the line typed green, the lower part gray), keeps the line typed at the bottom, paints the texture, and colors and wraps the lines of a peek (`SplitWindow.ShowStyledLine`). What the commands write is text, the same as in Beeline; what the window adds comes through callbacks of `ShellSession` (see `AGENTS.md`)
- **Tests**: xUnit 2 with `[Fact]`, `[Theory]` and `[UnixFact]`. Test names say what happens (`Open_MakesTheFileFile_AtTheLine_AndShowsTheLinesThere`), not the `Method_Scenario_ExpectedResult` pattern of the kit. No Testcontainers or WebApplicationFactory
- **Texts**: text shown to the user goes through `Lang.T` / `Lang.F`, and the language rules of `AGENTS.md` apply to texts, guides and the changelog

## Reference files (read on demand)
These are part of CSharp Coding Kit ([github.com/artstisen/csharp-coding-kit](https://github.com/artstisen/csharp-coding-kit)), in `.claude/csharp-coding-kit/reference/` when the kit is installed (not in the repository):
- `antipatterns.md`: code Claude must not write, with the right way
- `snippets.md`: code snippets (most are for web projects)

## Corrections learned
<!-- When Claude gets something wrong and you correct it, add a line here. -->
