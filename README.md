# CardInBridge

A bridge to use a physical ACR122U NFC card reader to send card insert commands to [spice2x](https://github.com/sp2x/spice2x). Tap a card and its mapped card code is inserted as a card into the running game automatically.

The bridge watches the reader, looks up each tapped card's physical UID in a mapping file, and sends the corresponding code to spice2x over its TCP/JSON API.

## What it does

- **Tap-to-card-in**: present a card, and the bridge inserts its mapped code into the running game.
- **Live dashboard**: a themed status view shows API connection, reader state, recent taps, and a scrolling event log while the bridge is running.
- **Card management**: an interactive menu (or CLI subcommands) to add, remove, and inspect physical-card → code mappings.
- **Fallback code**: an optional default code is inserted when an unmapped card is tapped.
- **Reader controls**: list readers, read a single card's UID, and toggle the reader's card-detection buzzer.

## Requirements

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- Windows (the bridge P/Invokes `winscard.dll` for the smart-card reader)
- An ACR122U NFC reader with its driver installed (windows ships with default ones, they should work fine)
- A running spice2x instance started with the `-api` flag (and a matching API password if one is set)

## Build and run

```sh
# Build the whole solution
dotnet build

# Run the CLI (no subcommand opens the interactive menu)
dotnet run --project CardInBridge

# Run a specific subcommand
dotnet run --project CardInBridge -- <subcommand>
```

Run the tests:

```sh
dotnet test Spice2x.Api.Tests/Spice2x.Api.Tests.csproj
```

> The Spice2x.Api test project enforces **100% line coverage** via coverlet on every `dotnet test`; adding code to `Spice2x.Api` requires matching tests or the build fails.

## Commands

Running the app without a subcommand opens an interactive menu covering the most common tasks. The subcommands are:

| Command | Description |
| --- | --- |
| `bridge` | Run the tap-to-card-in bridge (`--log-file <PATH>` to also write the event log to a file). |
| `scan` | Read the UID of the card on the reader and show whether it maps to a code (`--timeout <SECONDS>`). |
| `map` | Print the current card mappings and connection settings. |
| `list` | List the detected smart-card readers. |
| `add <UID> <CODE>` | Add or replace a card mapping (`--name <NAME>` for a human-friendly label). |
| `remove <UID>` | Remove a card mapping. |
| `settings` | Interactive editor for the connection and default-code settings. |
| `selftest` | Insert a code directly without tapping a card (`--code <HEX>`, `--player <0\|1>`). |
| `buzz <on\|off>` | Set the reader's card-detection buzzer immediately. |

All subcommands accept `--config <PATH>` to point at an alternate `cardmap.json`.

## Configuration

The bridge stores its configuration at:

```
%APPDATA%\CardInBridge\cardmap.json
```

Key settings:

| Field | Description |
| --- | --- |
| `ApiHost` / `ApiPort` | spice2x API endpoint (default `127.0.0.1:1337`). |
| `ApiPassword` | Optional API password (plaintext, local single-user tool). |
| `Reader` | Preferred reader name, or blank for automatic selection. |
| `Player` | Default player slot the code is inserted into (`0` = P1, `1` = P2). |
| `DefaultCode` | 16-hex code inserted when a tapped card has no mapping. |
| `MuteBuzzer` | When `true`, tells the reader to stay silent on card detection. |
| `Cards` | The mapping list. Each entry has `Uid` (uppercase hex), `Code` (exactly 16 hex characters), and an optional `Name`. |

## Project layout

```
Spice2x.Api/           Standalone spice2x TCP/JSON API client (net10.0)
Spice2x.Api.Tests/     xUnit tests, enforced 100% line coverage
CardInBridge/          Windows console app (Spectre.Console.Cli)
CardInBridge.Tests/    End-to-end command tests
```

## Notes

- The smart-card hardware layer (`SmartReader`) requires a real ACR122U reader and therefore has no automated tests.
