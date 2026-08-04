# AGENTS.md

.NET 10 solution (`.slnx`) with three projects. No README, no CI, no linter/formatter config.

## Layout

- `Spice2x.Api/` — self-contained client for the spice2x TCP/JSON API (net10.0). **Must stay free of NuGet packages and Windows/OS-specific code** (the csproj comment notes it may become its own repo). `Modules/` = typed API modules, `Protocol/SpiceRc4.cs` = RC4 cipher. Public API is doc-commented (`GenerateDocumentationFile` on, warning 1591 suppressed).
- `Spice2x.Api.Tests/` — the only test project (xunit). Uses `FakeSpiceServer` (in-proc TCP server speaking the real wire protocol) + `InternalsVisibleTo`.
- `CardInBridge/` — Windows console app (net10.0-windows, Spectre.Console.Cli). P/Invokes `winscard.dll` for the ACR122U reader; requires real hardware, so it has no tests. `Program.cs` wires the CommandApp; default command is an interactive menu, subcommands: `bridge scan map list add remove settings selftest buzz`.

## Commands

- Build all: `dotnet build`
- Run the CLI: `dotnet run --project CardInBridge -- <subcommand>`
- Run tests (only check in the repo): `dotnet test Spice2x.Api.Tests/Spice2x.Api.Tests.csproj`

## Testing / coverage gate (important)

- The tests csproj enforces **100% line coverage on `Spice2x.Api`** via coverlet `<Threshold>100</Threshold>` on every `dotnet test`. Branch coverage is reported but not enforced.
- When adding code to `Spice2x.Api`, add matching tests to keep line coverage at 100% or the build fails.
- Coverage reports go to `Spice2x.Api.Tests/TestResults/` (gitignored).
- The coverlet version is pinned at 10.0.1 in both test projects and is committed.

## Wire protocol (know before touching SpiceClient/Modules)

- Request = UTF-8 JSON `{id, module, function, params}` terminated by a single `0x00` byte.
- If a password is set, the frame is XORed with a **single stateful RC4 keystream that is continuous across the whole connection** (request bytes, then response bytes). One `SpiceRc4` instance per connection. `control.session_refresh` (via `RefreshSessionAsync`) swaps the key mid-connection.
- Transport/socket failures throw `SpiceConnectionException`; server-reported `errors` throw `SpiceApiException` (these are distinct).
- `FakeSpiceServer` in the tests deliberately uses its own independent `TestRc4` implementation to cross-validate the client cipher — do not refactor it to reuse `SpiceRc4`.

## Bridge config & conventions

- `cardmap.json` lives at `%APPDATA%\CardInBridge\cardmap.json` (roaming profile), with a one-time migration from a legacy copy next to the exe. **It is gitignored because it contains card codes — never commit it.**
- Physical card UIDs are uppercase hex; e-AMUSEMENT codes are exactly 16 hex chars (`BridgeConfig.IsValidCode`/`NormalizeUid`).
- All logging/UI goes through Spectre markup — remember to `Markup.Escape` user-supplied strings (there was a prior crash from unescaped markup).
- `docs/ACR122U-*.txt` are text-extracted ACR122U vendor PDFs — reference them when editing `CardInBridge/SmartReader/WinSCard.cs` (GET UID APDU `FF CA 00 00 00`, buzzer control `FF 00 52 xx 00`).
