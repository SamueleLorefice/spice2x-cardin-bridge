using System.Text.RegularExpressions;

namespace CardInBridge;

internal static class Program
{
    private static readonly CancellationTokenSource _shutdown = new();
    private static bool _startRequested;

    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("CardInBridge — ACR122U -> spice2x card bridge");
        Console.WriteLine($"Config: {CardMapConfig.ConfigPath}");
        Console.WriteLine();

        var cfg = CardMapConfig.Load();

        var options = ParseOptions(args, cfg);

        if (options.ShowHelp)
        {
            PrintHelp();
            return 0;
        }

        if (options.ListReaders)
        {
            ListReaders();
            return 0;
        }

        if (options.Map)
        {
            PrintMap(cfg);
            return 0;
        }

        if (options.Add is not null)
        {
            if (options.Add.Count < 2)
            {
                Console.Error.WriteLine("usage: --add <uid> <code> [--name <label>]");
                return 2;
            }
            var entry = new CardEntry
            {
                Uid = CardMapConfig.NormalizeUid(options.Add[0]),
                Code = options.Add[1].ToUpperInvariant(),
                Name = options.Name ?? "",
            };
            if (!CardMapConfig.IsValidCode(entry.Code))
            {
                Console.Error.WriteLine("code must be exactly 16 hex characters");
                return 2;
            }
            cfg.Cards.RemoveAll(c => string.Equals(CardMapConfig.NormalizeUid(c.Uid), entry.Uid, StringComparison.Ordinal));
            cfg.Cards.Add(entry);
            cfg.Save();
            Console.WriteLine($"Saved: {entry}");
            return 0;
        }

        if (options.Remove is not null)
        {
            string norm = CardMapConfig.NormalizeUid(options.Remove);
            int removed = cfg.Cards.RemoveAll(c => string.Equals(CardMapConfig.NormalizeUid(c.Uid), norm, StringComparison.Ordinal));
            if (removed == 0)
            {
                Console.WriteLine($"No mapping found for UID {norm}.");
                return 1;
            }
            cfg.Save();
            Console.WriteLine($"Removed mapping for {norm}.");
            return 0;
        }

        if (options.Scan)
        {
            string? reader = PickReader(cfg);
            if (reader is null)
            {
                Console.Error.WriteLine("no reader found");
                return 1;
            }
            Console.WriteLine($"Reader: {reader}");
            Console.WriteLine("Place a card on the reader (30s timeout)...");
            string? uid = WaitForCard(reader, 30);
            if (uid is null)
            {
                Console.WriteLine("No card detected within 30s.");
                return 1;
            }
            Console.WriteLine($"UID: {uid}");
            var match = cfg.FindByUid(uid);
            Console.WriteLine(match is null ? "No mapping for this card yet." : $"Maps to: {match.Code} ({match.Name})");
            return 0;
        }

        if (options.SelfTest)
        {
            return await SelfTestAsync(cfg, options.Code);
        }

        if (options.Menu)
        {
            await RunMenuAsync(cfg);
            return 0;
        }

        // default: no command => interactive management menu; --start => run the bridge
        if (!_startRequested)
        {
            await RunMenuAsync(cfg);
            return 0;
        }
        return await RunBridgeAsync(cfg);
    }

    // ------------------------------------------------------------------
    // Bridge
    // ------------------------------------------------------------------

    private static async Task<int> RunBridgeAsync(CardMapConfig cfg)
    {
        string? reader = PickReader(cfg);
        if (reader is null)
        {
            Console.Error.WriteLine("Could not determine the card reader.");
            Console.Error.WriteLine("Readers found:");
            foreach (var r in WinSCard.ListReaders())
                Console.Error.WriteLine($"  - {r}");
            Console.Error.WriteLine("Set one in cardmap.json ('reader') or with --reader.");
            return 1;
        }

        Console.WriteLine($"Reader : {reader}");
        Console.WriteLine($"API    : {cfg.ApiHost}:{cfg.ApiPort}{(string.IsNullOrEmpty(cfg.ApiPassword) ? "" : " (password set)")}");
        Console.WriteLine($"Player : {(cfg.Player == 0 ? "P1" : "P2")}");
        Console.WriteLine($"Cards  : {cfg.Cards.Count} mapped, default={(string.IsNullOrEmpty(cfg.DefaultCode) ? "none" : cfg.DefaultCode)}");
        Console.WriteLine();
        Console.WriteLine("Bridge running. Tap a card on the reader. Ctrl+C to stop.");
        Console.WriteLine();

        using var monitor = new CardMonitor(reader);

        // warm up config saves so edits persist
        cfg.Save();

        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            Console.WriteLine("\nShutting down...");
            _shutdown.Cancel();
        };

        try
        {
            await monitor.RunAsync(
                onCard: (uid, token) => HandleTapAsync(cfg, uid, token),
                onRemoved: _ => Console.WriteLine($"[{Now()}] card removed"),
                _shutdown.Token);
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"bridge error: {ex.Message}");
            return 1;
        }
        finally
        {
            _shutdown.Cancel();
        }

        Console.WriteLine("Bridge stopped.");
        return 0;
    }

    private static async Task HandleTapAsync(CardMapConfig cfg, string? uid, CancellationToken token)
    {
        try
        {
            if (uid is null)
            {
                Console.WriteLine($"[{Now()}] card tap detected, but UID could not be read.");
                return;
            }

            var entry = cfg.FindByUid(uid);
            string? code = entry?.Code;
            if (code is null && !string.IsNullOrEmpty(cfg.DefaultCode))
            {
                code = cfg.DefaultCode;
                Console.WriteLine($"[{Now()}] tap UID {uid} (no mapping, using default) -> {code}");
            }
            else if (code is null)
            {
                Console.WriteLine($"[{Now()}] tap UID {uid} (no mapping, default disabled) — nothing inserted. Add it via the management menu.");
                return;
            }
            else
            {
                Console.WriteLine($"[{Now()}] tap UID {uid} ({entry!.Name}) -> {code}");
            }

            var (ok, message) = await SpiceApi.InsertAsync(cfg.ApiHost, cfg.ApiPort, cfg.ApiPassword, cfg.Player, code);
            Console.WriteLine(ok
                ? $"[{Now()}] inserted card {code} OK"
                : $"[{Now()}] insert FAILED: {message}");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[{Now()}] error handling tap: {ex.Message}");
        }
    }

    // ------------------------------------------------------------------
    // Self test
    // ------------------------------------------------------------------

    private static async Task<int> SelfTestAsync(CardMapConfig cfg, string? code)
    {
        code ??= cfg.DefaultCode;
        if (string.IsNullOrEmpty(code) || !CardMapConfig.IsValidCode(code))
        {
            Console.Error.WriteLine("--selftest needs a code: set DefaultCode in cardmap.json or pass --code <16hex>");
            return 2;
        }
        Console.WriteLine($"Inserting {code} into player {(cfg.Player == 0 ? "P1" : "P2")} via API...");
        var (ok, message) = await SpiceApi.InsertAsync(cfg.ApiHost, cfg.ApiPort, cfg.ApiPassword, cfg.Player, code);
        Console.WriteLine(ok ? "OK — card inserted." : $"FAILED: {message}");
        return ok ? 0 : 1;
    }

    // ------------------------------------------------------------------
    // Management UI
    // ------------------------------------------------------------------

    private static async Task RunMenuAsync(CardMapConfig cfg)
    {
        bool quit = false;
        while (!quit)
        {
            Console.WriteLine();
            Console.WriteLine("=== CardInBridge menu ===");
            Console.WriteLine(" 1) Show card mappings");
            Console.WriteLine(" 2) Add / assign a card (scan physical card)");
            Console.WriteLine(" 3) Remove a mapping");
            Console.WriteLine(" 4) Edit mapping settings (API / reader / default code)");
            Console.WriteLine(" 5) Test: tap a card to see its UID and match");
            Console.WriteLine(" 6) Start bridge (tap to card-in)");
            Console.WriteLine(" 7) List card readers");
            Console.WriteLine(" Q) Quit");
            Console.Write("> ");

            var line = Console.ReadLine()?.Trim().ToLowerInvariant();
            switch (line)
            {
                case "1":
                    PrintMap(cfg);
                    break;
                case "2":
                    AddCard(cfg);
                    break;
                case "3":
                    RemoveCard(cfg);
                    break;
                case "4":
                    EditSettings(cfg);
                    break;
                case "5":
                    TestTap(cfg);
                    break;
                case "6":
                    await RunBridgeAsync(cfg);
                    break;
                case "7":
                    ListReaders();
                    break;
                case "q":
                    quit = true;
                    break;
                default:
                    Console.WriteLine("Unknown option.");
                    break;
            }
        }
    }

    private static void AddCard(CardMapConfig cfg)
    {
        string? reader = PickReader(cfg);
        if (reader is null)
        {
            Console.Error.WriteLine("no reader found");
            return;
        }

        Console.WriteLine($"Reader: {reader}");
        Console.WriteLine("Place the physical card on the reader now (30s timeout), or type the UID manually:");
        string? uid = WaitForCardOrInput(reader, 30);
        if (uid is null)
        {
            Console.WriteLine("Cancelled (no card detected).");
            return;
        }

        Console.Write($"UID: {uid}\nTarget E004 code (16 hex): ");
        string? code = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(code) || !CardMapConfig.IsValidCode(code))
        {
            Console.Error.WriteLine("Invalid code — must be 16 hex characters. Aborting.");
            return;
        }

        Console.Write("Name (optional): ");
        string? name = Console.ReadLine()?.Trim() ?? "";

        var existing = cfg.FindByUid(uid);
        if (existing is not null)
        {
            Console.WriteLine($"UID {uid} is already mapped to {existing.Code} ({existing.Name}) — replacing it.");
        }

        cfg.Cards.RemoveAll(c => string.Equals(CardMapConfig.NormalizeUid(c.Uid), uid, StringComparison.Ordinal));
        cfg.Cards.Add(new CardEntry { Uid = uid, Code = code.ToUpperInvariant(), Name = name });
        cfg.Save();
        Console.WriteLine($"Saved mapping: {uid} -> {code.ToUpperInvariant()}{(string.IsNullOrEmpty(name) ? "" : $" ({name})")}");
    }

    private static void RemoveCard(CardMapConfig cfg)
    {
        if (cfg.Cards.Count == 0)
        {
            Console.WriteLine("No mappings yet.");
            return;
        }
        PrintMap(cfg);
        Console.Write("UID to remove: ");
        string? uid = Console.ReadLine()?.Trim();
        if (string.IsNullOrEmpty(uid))
            return;
        int removed = cfg.Cards.RemoveAll(c => string.Equals(CardMapConfig.NormalizeUid(c.Uid), CardMapConfig.NormalizeUid(uid), StringComparison.Ordinal));
        if (removed == 0)
        {
            Console.WriteLine($"No mapping for UID {uid}.");
            return;
        }
        cfg.Save();
        Console.WriteLine("Removed.");
    }

    private static void EditSettings(CardMapConfig cfg)
    {
        Console.WriteLine($"API host     [{cfg.ApiHost}]: ");
        cfg.ApiHost = ReadOrKeep(Console.ReadLine(), cfg.ApiHost);

        Console.WriteLine($"API port     [{cfg.ApiPort}]: ");
        if (int.TryParse(Console.ReadLine(), out int port))
            cfg.ApiPort = port;

        Console.WriteLine($"API password [{(string.IsNullOrEmpty(cfg.ApiPassword) ? "<none>" : "****")}] (blank keeps current): ");
        string? pw = Console.ReadLine();
        if (!string.IsNullOrEmpty(pw))
            cfg.ApiPassword = pw;

        Console.WriteLine($"Reader       [{cfg.Reader}] (blank = auto): ");
        cfg.Reader = ReadOrKeep(Console.ReadLine(), cfg.Reader);

        Console.WriteLine($"Player       [{cfg.Player}] (0=P1, 1=P2): ");
        if (int.TryParse(Console.ReadLine(), out int player) && (player is 0 or 1))
            cfg.Player = player;

        Console.WriteLine($"Default code [{(string.IsNullOrEmpty(cfg.DefaultCode) ? "<none>" : cfg.DefaultCode)}] (16 hex or blank for none): ");
        string? def = Console.ReadLine();
        if (!string.IsNullOrEmpty(def) && CardMapConfig.IsValidCode(def))
            cfg.DefaultCode = def.ToUpperInvariant();

        cfg.Save();
        Console.WriteLine("Settings saved.");
    }

    private static void TestTap(CardMapConfig cfg)
    {
        string? reader = PickReader(cfg);
        if (reader is null)
        {
            Console.Error.WriteLine("no reader found");
            return;
        }
        Console.WriteLine($"Reader: {reader}");
        Console.WriteLine("Tap a card on the reader (30s timeout)...");
        string? uid = WaitForCard(reader, 30);
        if (uid is null)
        {
            Console.WriteLine("No card detected within 30s.");
            return;
        }
        Console.WriteLine($"UID: {uid}");
        var match = cfg.FindByUid(uid);
        Console.WriteLine(match is null ? "No mapping for this card yet." : $"Maps to: {match.Code} ({match.Name})");
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private static string? PickReader(CardMapConfig cfg)
    {
        var readers = WinSCard.ListReaders();
        if (readers.Count == 0)
            return null;

        if (!string.IsNullOrEmpty(cfg.Reader))
        {
            var exact = readers.FirstOrDefault(r => string.Equals(r, cfg.Reader, StringComparison.OrdinalIgnoreCase));
            if (exact is not null)
                return exact;
        }

        var acr = readers.FirstOrDefault(r => r.Contains("ACR122", StringComparison.OrdinalIgnoreCase));
        if (acr is not null)
            return acr;

        return readers.Count == 1 ? readers[0] : null;
    }

    private static string? WaitForCard(string reader, int seconds)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            string? uid = WinSCard.ReadUid(reader);
            if (uid is not null)
                return uid;
            Thread.Sleep(250);
        }
        return null;
    }

    private static string? WaitForCardOrInput(string reader, int seconds)
    {
        var deadline = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < deadline)
        {
            if (Console.KeyAvailable)
            {
                Console.ReadLine(); // consume typed line
                Console.Write("UID (or Enter to cancel): ");
                string? manual = Console.ReadLine()?.Trim();
                if (string.IsNullOrEmpty(manual))
                    return null;
                return CardMapConfig.NormalizeUid(manual);
            }
            string? uid = WinSCard.ReadUid(reader);
            if (uid is not null)
                return uid;
            Thread.Sleep(250);
        }
        return null;
    }

    private static void PrintMap(CardMapConfig cfg)
    {
        if (cfg.Cards.Count == 0)
        {
            Console.WriteLine("No card mappings yet. Use option 2 to assign one.");
            return;
        }
        Console.WriteLine($"{"Name",-20} {"UID",-16} Code");
        Console.WriteLine(new string('-', 60));
        foreach (var c in cfg.Cards)
            Console.WriteLine($"{c.Name,-20} {c.Uid,-16} {c.Code}");
        Console.WriteLine();
        Console.WriteLine($"Default code (unmapped cards): {(string.IsNullOrEmpty(cfg.DefaultCode) ? "<none>" : cfg.DefaultCode)}");
        Console.WriteLine($"API: {cfg.ApiHost}:{cfg.ApiPort} | Player: {(cfg.Player == 0 ? "P1" : "P2")} | Reader: {(string.IsNullOrEmpty(cfg.Reader) ? "<auto>" : cfg.Reader)}");
    }

    private static void ListReaders()
    {
        var readers = WinSCard.ListReaders();
        if (readers.Count == 0)
        {
            Console.WriteLine("No smart-card readers detected.");
            return;
        }
        Console.WriteLine("Detected readers:");
        foreach (var r in readers)
            Console.WriteLine($"  - {r}");
    }

    private static string ReadOrKeep(string? input, string current) =>
        string.IsNullOrWhiteSpace(input) ? current : input.Trim();

    private static string Now() => DateTime.Now.ToString("HH:mm:ss");

    private static void PrintHelp()
    {
        Console.WriteLine("""
            Usage:
              CardInBridge                  Run the interactive management menu
              CardInBridge --start          Run the bridge (tap to card-in)
              CardInBridge --menu           Run the interactive management menu
              CardInBridge --list           List detected card readers
              CardInBridge --scan           Read the UID of the card on the reader
              CardInBridge --map            Print current UID -> code mappings
              CardInBridge --add <uid> <code> [--name <label>]
              CardInBridge --remove <uid>
              CardInBridge --selftest [--code <16hex>]
              CardInBridge --help

            Runtime overrides (overwrite cardmap.json for the run):
              --host <host>  --port <port>  --password <pw>
              --reader <name>  --player <0|1>
            """);
    }

    private sealed class Options
    {
        public bool ShowHelp;
        public bool ListReaders;
        public bool Map;
        public List<string>? Add;
        public string? Remove;
        public bool Scan;
        public bool SelfTest;
        public bool Menu;
        public string? Code;
        public string? Name;
    }

    private static Options ParseOptions(string[] args, CardMapConfig cfg)
    {
        var o = new Options();
        for (int i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--help":
                case "-h":
                    o.ShowHelp = true;
                    break;
                case "--list":
                    o.ListReaders = true;
                    break;
                case "--map":
                    o.Map = true;
                    break;
                case "--add":
                    o.Add = new List<string>();
                    while (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                        o.Add.Add(args[++i]);
                    break;
                case "--remove":
                    if (i + 1 < args.Length) o.Remove = args[++i];
                    break;
                case "--scan":
                    o.Scan = true;
                    break;
                case "--selftest":
                    o.SelfTest = true;
                    break;
                case "--menu":
                    o.Menu = true;
                    break;
                case "--start":
                    o.Menu = false;
                    _startRequested = true;
                    break;
                case "--code":
                    if (i + 1 < args.Length) o.Code = args[++i];
                    break;
                case "--name":
                    if (i + 1 < args.Length) o.Name = args[++i];
                    break;
                case "--host":
                    if (i + 1 < args.Length) cfg.ApiHost = args[++i];
                    break;
                case "--port":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out int p)) cfg.ApiPort = p;
                    break;
                case "--password":
                    if (i + 1 < args.Length) cfg.ApiPassword = args[++i];
                    break;
                case "--reader":
                    if (i + 1 < args.Length) cfg.Reader = args[++i];
                    break;
                case "--player":
                    if (i + 1 < args.Length && int.TryParse(args[++i], out int pl)) cfg.Player = pl;
                    break;
            }
        }
        return o;
    }
}
