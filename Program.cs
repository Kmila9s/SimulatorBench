using System.Text.Json;
using Kmila.Shared.Services;
using Kmila.TestKit;
using Kmila.TestKit.Cases;
using Kmila.TestKit.Reference;
using Kmila.TestKit.Runners;
using SimulatorBench.Tools;

namespace SimulatorBench;

/// <summary>Kmila vs GHDL accuracy harness (commands and flags: <see cref="PrintHelp"/>).</summary>
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        string api  = ArgOrEnv(args, "--api", "KMILA_API", "http://127.0.0.1:5298");
        // Bearer token for hosts started with KMILA_LOCAL_API_TOKEN (empty: none).
        string token = ArgOrEnv(args, "--token", "KMILA_TOKEN", "");
        string root = ArgOrEnv(args, "--root", "BENCH_ROOT", DefaultRoot());
        string? only = ArgValue(args, "--only");
        string conceptsRoot = ArgOrEnv(args, "--concepts-root", "CONCEPTS_ROOT", SharedContentPaths.Find("Concepts") ?? "");
        bool keep      = HasFlag(args, "--keep");
        bool roundtrip = HasFlag(args, "--roundtrip");
        bool http = HasFlag(args, "--http");

        if (args.Length == 0 || args[0] is "help" or "--help" or "-h")
        {
            PrintHelp();
            return 0;
        }

        return args[0] switch
        {
            "verify"          => await VerifyAsync(api, token),
            "run"             => await RunAsync(api, root, only, keep, roundtrip, http, token),
            "hash"            => Hash(root, ArgValue(args, "--check"), ArgValue(args, "--write")),
            "trace"           => await TraceAsync(ArgValue(args, "--cases") ?? Path.Combine(root, "Cases"), ArgValue(args, "--check"), ArgValue(args, "--write"), ArgValue(args, "--dump"), only,
                                     ParallelismOf(ArgValue(args, "--parallel"))),
            "list"            => ListCases(root),
            "fixtures"        => await RegenerateFixturesAsync(ArgValue(args, "--fixtures") ?? Path.Combine(root, "..", "Tests", "Unit", "Kmila.Shared.Tests", "Fixtures", "Cases")),
            "audit-concepts"  => AuditConcepts(conceptsRoot, only),
            "audit-synth"     => AuditSynth(root, only),
            "shape"           => ShapeSnapshot.Run(root, only, ArgValue(args, "--check"), ArgValue(args, "--write"),
                                     ArgValue(args, "--dump"), ArgValue(args, "--explained"), ArgValue(args, "--summary"), ArgValue(args, "--skip"), ArgValue(args, "--baseline-dump")),
            "vcdheader"       => await VcdHeader.RunAsync(root, ArgValue(args, "--fixtures") ?? Path.Combine(root, "..", "Tests", "Unit", "Kmila.Shared.Tests", "Fixtures", "Cases"),
                                     only, HasFlag(args, "--check")),
            "irdump"          => IrDump.Run(root, only, ArgValue(args, "--check"), ArgValue(args, "--write"), ArgValue(args, "--dump"), ArgValue(args, "--baseline-dump")),
            "ffcheck"         => await GhdlFlipFlopOracle.RunAsync(HasFlag(args, "--fixtures") ? ShapeSnapshot.SynthesisFixtures(root) : ShapeSnapshot.Corpus(root),
                                     only, ArgValue(args, "--out"), HasFlag(args, "--strict")),
            "lutcheck"        => await LutOracle.RunAsync(HasFlag(args, "--fixtures") ? ShapeSnapshot.SynthesisFixtures(root) : ShapeSnapshot.Corpus(root).Concat(ShapeSnapshot.Retained(root)),
                                     only, ArgValue(args, "--out"), ArgValue(args, "--from"),
                                     double.TryParse(ArgValue(args, "--tolerance"), System.Globalization.CultureInfo.InvariantCulture, out var lutTol) ? lutTol : 0.5,
                                     HasFlag(args, "--strict"),
                                     int.TryParse(ArgValue(args, "--timeout"), out var lutTimeout) ? lutTimeout : LutOracle.DefaultTimeoutSeconds,
                                     HasFlag(args, "--why"), ArgValue(args, "--ratchet"), ArgValue(args, "--detail")),
            "perf" when PerfProbe.NeedsUntieredChild(HasFlag(args, "--tiered")) => await PerfProbe.RunUntieredAsync(args),
            "perf"            => await PerfProbe.RunAsync(ArgValue(args, "--cases") ?? Path.Combine(root, "Cases"), only,
                                     int.TryParse(ArgValue(args, "--repeat"), out var rep) ? rep : 5, ArgValue(args, "--out"), ArgValue(args, "--check"),
                                     double.TryParse(ArgValue(args, "--tolerance"), System.Globalization.CultureInfo.InvariantCulture, out var tol) ? tol : 0.10),
            "report"          => ReportAccuracy(root),
            _                 => Unknown(args[0]),
        };
    }

    private static int AuditConcepts(string conceptsRoot, string? onlyLang)
    {
        Console.WriteLine($"[audit-concepts] concepts-root={conceptsRoot}");
        if (onlyLang != null) Console.WriteLine($"[audit-concepts] only lang={onlyLang}");

        var report = ConceptAuditor.Run(conceptsRoot, onlyLang, Console.WriteLine);
        var outPath = Path.Combine(conceptsRoot, "audit-report.json");
        File.WriteAllText(outPath, JsonSerializer.Serialize(report, Reporter.Indented));

        Console.WriteLine();
        Console.WriteLine($"[audit-concepts] checks={report.Total}  flagged={report.Flagged}");
        if (report.FlaggedByKind.Count > 0)
            Console.WriteLine("[audit-concepts] by kind: "
                + string.Join(", ", report.FlaggedByKind.Select(kv => $"{kv.Key}={kv.Value}")));
        if (report.FlaggedByLang.Count > 0)
            Console.WriteLine("[audit-concepts] by lang: "
                + string.Join(", ", report.FlaggedByLang.Select(kv => $"{kv.Key}={kv.Value}")));
        Console.WriteLine($"[audit-concepts] wrote {outPath}");
        return report.Flagged == 0 ? 0 : 1;
    }

    private static int AuditSynth(string benchRoot, string? only)
    {
        Console.WriteLine($"[audit-synth] bench-root={benchRoot}");
        if (only != null) Console.WriteLine($"[audit-synth] only={only}");

        SynthAuditor.AuditReport report;
        try
        {
            report = SynthAuditor.Run(benchRoot, only, Console.WriteLine);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[audit-synth] failed: {ex.Message}");
            return 2;
        }

        var outPath = Path.Combine(benchRoot, "audit-synth.json");
        File.WriteAllText(outPath, JsonSerializer.Serialize(report, Reporter.Indented));

        Console.WriteLine();
        Console.WriteLine($"[audit-synth] cases={report.TotalCases}  withFindings={report.CasesWithFindings}  " +
                          $"diagnostics={report.Total}  flagged={report.Flagged}");
        if (report.BySeverity.Count > 0)
            Console.WriteLine("[audit-synth] by severity: "
                + string.Join(", ", report.BySeverity.Select(kv => $"{kv.Key}={kv.Value}")));
        if (report.ByKind.Count > 0)
            Console.WriteLine("[audit-synth] by kind: "
                + string.Join(", ", report.ByKind.Select(kv => $"{kv.Key}={kv.Value}")));
        Console.WriteLine($"[audit-synth] wrote {outPath}");
        return report.Flagged == 0 ? 0 : 1;
    }

    private static int ReportAccuracy(string root)
    {
        var jsonPath = Path.Combine(root, "report.json");
        if (!File.Exists(jsonPath))
        {
            Console.Error.WriteLine($"[report] {jsonPath} not found — run `SimulatorBench run` first");
            return 2;
        }
        var results = JsonSerializer.Deserialize<List<Reporter.CaseResult>>(File.ReadAllText(jsonPath))!;
        var outPath = Path.Combine(root, "REPORT_simulator_accuracy.md");
        Reporter.WriteMarkdownAccuracy(outPath, results, jsonPath);
        Console.WriteLine($"[report] wrote {outPath}  ({results.Count} cases)");
        return 0;
    }

    /// <summary>
    /// SHA-256 of each Kmila VCD of the last <c>run</c>, without its <c>$date</c> block,
    /// keyed by <c>case/lang</c>. <c>--check</c> compares with a baseline file,
    /// <c>--write</c> creates one (only for a NEW dated baseline folder).
    /// </summary>
    private static int Hash(string root, string? check, string? write)
    {
        var current = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var c in CaseLoader.LoadAll(Path.Combine(root, "Cases")))
            foreach (var lang in c.Variants.Languages)
            {
                var vcd = Path.Combine(CaseRunner.ResultsDir(c.Dir, lang), "kmila.vcd");
                if (!File.Exists(vcd)) continue;
                current[$"{c.Spec.Id}/{lang.Id}"] = GoldenHashes.Of(File.ReadAllText(vcd));
            }
        return CheckOrWrite("hash", current, check, write);
    }

    /// <summary>Writes <paramref name="current"/> (case → hash) to a new file, checks it against one, or prints it.</summary>
    private static int CheckOrWrite(string tag, Dictionary<string, string> current, string? check, string? write)
    {
        string text = GoldenHashes.Format(current);
        if (write != null)
        {
            if (File.Exists(write)) { Console.Error.WriteLine($"[{tag}] {write} exists — a baseline is never overwritten"); return 2; }
            File.WriteAllText(write, text);
            Console.WriteLine($"[{tag}] wrote {current.Count} hashes to {write}");
            return 0;
        }
        if (check == null) { Console.Write(text); return 0; }
        var problems = GoldenHashes.Compare(GoldenHashes.Parse(File.ReadAllText(check)), current);
        foreach (var p in problems) Console.WriteLine($"  {p}");
        Console.WriteLine(problems.Count == 0
            ? $"[{tag}] {current.Count}/{current.Count} identical to {check}"
            : $"[{tag}] {problems.Count} difference(s) against {check}");
        return problems.Count == 0 ? 0 : 1;
    }

    /// <summary>
    /// SHA-256 of each case's full Kmila history (delta cycles included, <see cref="ExecutionTrace"/>),
    /// written to or checked against a file: the characterisation that an engine change leaves
    /// the order of execution within each time step as it was, not only the settled VCD. With
    /// <paramref name="parallelism"/> above 1 the cases run at once (v3.2.7 C7d): checked against
    /// the serial hashes, it proves that runs in parallel give what each gives alone.
    /// </summary>
    private static async Task<int> TraceAsync(string casesRoot, string? check, string? write, string? dump, string? only, int parallelism)
    {
        var kmila = new InProcessKmilaRunner();
        var current = new System.Collections.Concurrent.ConcurrentDictionary<string, string>(StringComparer.Ordinal);
        if (dump != null) Directory.CreateDirectory(dump);
        var runs = CaseLoader.FindAll(casesRoot)
            .Where(c => c.Spec.SkipReason == null && (only == null || c.Spec.Id.Contains(only, StringComparison.OrdinalIgnoreCase)))
            .SelectMany(c => c.Variants.Languages.Select(lang => (Case: c, Language: lang)))
            .ToList();
        if (parallelism > 1) Console.WriteLine($"[trace] {runs.Count} run(s), {parallelism} at a time");
        await Parallel.ForEachAsync(runs, new ParallelOptions { MaxDegreeOfParallelism = parallelism }, async (r, _) =>
        {
            var v = r.Case.Variants.For(r.Language)!;
            var run = await kmila.RunAsync(CaseSimulation.Read(v.SourcePaths), CaseSimulation.Request(r.Case.Spec, v));
            string trace = ExecutionTrace.Of(run);
            current[$"{r.Case.Spec.Id}/{r.Language.Id}"] = GoldenHashes.Of(trace);
            // The full text, to diff a changed hash against another build's dump.
            if (dump != null) File.WriteAllText(Path.Combine(dump, $"{r.Case.Spec.Id}.{r.Language.Id}.trace.txt"), trace);
        });
        return CheckOrWrite("trace", new Dictionary<string, string>(current, StringComparer.Ordinal), check, write);
    }

    /// <summary>The runs at a time <c>--parallel</c> asks for: 1 without it, the processor count for <c>--parallel 0</c>.</summary>
    private static int ParallelismOf(string? value) => value switch
    {
        null => 1,
        _ when int.TryParse(value, out int n) && n >= 0 => n == 0 ? Environment.ProcessorCount : n,
        _ => throw new ArgumentException($"--parallel takes a number of runs at a time (0 = one per processor), got \"{value}\""),
    };

    private static async Task<int> VerifyAsync(string api, string? token)
    {
        Console.WriteLine($"[verify] api={api}");
        using var client = new KmilaApiClient(api, token: token);
        bool kOk = await client.HealthAsync();
        Console.WriteLine($"  Kmila API:      {(kOk ? "OK" : "UNREACHABLE")}");

        bool gOk = true;
        foreach (var reference in ReferenceSimulators.Registered)
        {
            var (installed, version) = await reference.VersionAsync();
            gOk &= installed;
            Console.WriteLine($"  {reference.Language.DisplayName + " reference:",-16}{(installed ? "OK — " + version : "MISSING (run Setup/install-deps.sh)")}");
        }

        // Tier 5.2 Phase B rev 2 — drift check between the host's live
        // OpenAPI output and the committed wwwroot/openapi/v1.json snapshot.
        // Both hosts (Kmila.Web via MapOpenApi, MAUI via bundled asset)
        // ship this file; the shim + external tooling read from it. If it
        // diverges from the live spec, docs go stale silently. The check
        // only runs when the API is reachable AND the snapshot file is
        // present — either missing → skipped, no failure.
        var docDrift = "SKIPPED";
        if (kOk)
        {
            var snapshotPath = DefaultOpenApiSnapshot();
            if (File.Exists(snapshotPath))
            {
                var live = await client.GetOpenApiJsonAsync();
                if (live == null)
                {
                    docDrift = "SKIPPED (host does not serve /openapi/v1.json)";
                }
                else
                {
                    var snap = File.ReadAllText(snapshotPath);
                    // Normalize the `servers` array before comparing —
                    // MapOpenApi fills it from the request Host header, so
                    // the same spec looks different when hit via localhost
                    // vs 127.0.0.1. Real surface drift lives in `paths` and
                    // `components`, not in this reflection of the caller.
                    if (string.Equals(NormalizeOpenApi(live), NormalizeOpenApi(snap), StringComparison.Ordinal))
                    {
                        docDrift = "OK — snapshot matches live";
                    }
                    else
                    {
                        docDrift = "DRIFT — regenerate with:\n"
                                 + $"                    curl {api.TrimEnd('/')}/openapi/v1.json \\\n"
                                 + $"                      > {snapshotPath}";
                    }
                }
            }
        }
        Console.WriteLine($"  OpenAPI snap:   {docDrift}");

        // Drift is a soft failure — return non-zero so CI catches it, but
        // don't gate the base kOk/gOk pass. Users can rerun `verify` after
        // regenerating.
        bool driftClean = docDrift.StartsWith("OK") || docDrift.StartsWith("SKIPPED");
        return (kOk && gOk && driftClean) ? 0 : 1;
    }

    private static string NormalizeOpenApi(string json)
    {
        try
        {
            var node = System.Text.Json.Nodes.JsonNode.Parse(json);
            // Strip the `servers` array — it reflects the caller's host,
            // not the API surface.
            if (node is System.Text.Json.Nodes.JsonObject obj)
            {
                obj.Remove("servers");
            }
            return node?.ToJsonString()
                ?? json;
        }
        catch (System.Text.Json.JsonException)
        {
            // Not JSON: compared as written (the comparison then shows the difference).
            return json;
        }
    }

    private static string DefaultOpenApiSnapshot() => SharedContentPaths.Find(Path.Combine("openapi", "v1.json")) ?? "";

    private static int ListCases(string root)
    {
        var dir = Path.Combine(root, "Cases");
        if (!Directory.Exists(dir)) { Console.WriteLine("(no Cases/ dir)"); return 0; }
        foreach (var c in CaseLoader.LoadAll(dir))
            Console.WriteLine($"  {c.Spec.Id,-32}  [{string.Join(",", c.Variants.Languages.Select(l => l.Id))}]  {c.Spec.Title}"
                + (c.Spec.SkipReason != null ? "  [SKIP: " + c.Spec.SkipReason + "]" : ""));
        return 0;
    }

    private static async Task<int> RunAsync(string api, string root, string? only, bool keep, bool roundtrip, bool http, string? token)
    {
        Console.WriteLine($"[run] Kmila on the reference sources, verbatim (each author's testbench)"
            + $", {(http ? "over HTTP at " + api : "in process")}{(roundtrip ? ", through the block editor" : "")}");
        using var client = http ? new KmilaApiClient(api, token: token) : null;
        if (client != null && !await client.HealthAsync())
        {
            Console.Error.WriteLine($"[run] Kmila API unreachable at {api}");
            return 2;
        }
        IKmilaRunner kmila = client != null ? new HttpKmilaRunner(client, keep) : new InProcessKmilaRunner(keep);
        var runner = new CaseRunner(kmila, roundtrip);

        var casesDir = Path.Combine(root, "Cases");
        if (!Directory.Exists(casesDir)) { Console.Error.WriteLine($"[run] no Cases/ at {casesDir}"); return 2; }
        var results = new List<Reporter.CaseResult>();
        foreach (var c in CaseLoader.LoadAll(casesDir))
            if (only == null || c.Spec.Id.Contains(only, StringComparison.OrdinalIgnoreCase))
                results.Add(await runner.RunAsync(c));

        // Failures are ratcheted by known-gaps.json (variant failures only: a missing
        // variant or disagreeing goldens always fail).
        var (violations, reasons) = KnownGaps.Apply(KnownGaps.Load(Path.Combine(root, KnownGapsFile)),
            results.Where(r => !r.Skipped).SelectMany(r => r.Variants.Select(v => (r.Id, v.Language, v.Pass))));
        foreach (var r in results) r.KnownGap = reasons.GetValueOrDefault(r.Id);
        bool ok = violations.Count == 0 && results.All(r => r.Skipped || r.Pass
            || (r.KnownGap != null && r.MissingVariants.Count == 0 && r.GoldensAgree));

        Reporter.WriteConsoleSummary(results);
        string reportPath = Path.Combine(root, "report.json");
        Reporter.WriteJson(reportPath, results);
        Console.WriteLine($"[run] wrote {reportPath}");
        foreach (var v in violations) Console.WriteLine($"  ✗ {v}");
        Console.WriteLine(!ok ? "[run] FAILED" : "[run] ratchet OK: every failure is a listed known gap");
        return ok ? 0 : 1;
    }

    private const string KnownGapsFile = "known-gaps.json";

    /// <summary>
    /// Regenerates the committed goldens of the unit-test fixture cases
    /// (<c>variants/&lt;lang&gt;/expected.vcd</c>) with each language's reference simulator,
    /// so the xUnit fixtures compare Kmila against a reference without needing one installed.
    /// </summary>
    private static async Task<int> RegenerateFixturesAsync(string fixturesRoot)
    {
        int written = 0, failed = 0;
        foreach (var c in CaseLoader.FindAll(fixturesRoot))
        {
            foreach (var lang in c.Variants.Languages)
            {
                var v = c.Variants.For(lang)!;
                var reference = ReferenceSimulators.For(lang);
                var run = reference is null ? null : await reference.RunAsync(CaseSimulation.Reference(c.Spec, v));
                var (golden, problem) = run is null ? (null, $"no reference simulator for {lang.DisplayName}") : CaseSimulation.Golden(c.Spec, run);
                if (golden is null)
                {
                    failed++;
                    Console.Error.WriteLine($"  ✗ {c.Spec.Id} [{lang.Id}]: {problem}");
                    continue;
                }
                File.WriteAllText(v.ExpectedVcdPath, golden);
                written++;
                Console.WriteLine($"  ✓ {c.Spec.Id} [{lang.Id}]");
            }
        }
        Console.WriteLine($"[fixtures] {written} golden(s) written under {fixturesRoot}, {failed} failed");
        return failed == 0 ? 0 : 1;
    }

    private static string DefaultRoot()
    {
        // Resolves relative to the bench .csproj location at run-time. Walk
        // up from the assembly until we find a SimulatorBench.csproj sibling.
        var dir = AppContext.BaseDirectory;
        for (int i = 0; i < 8 && dir != null; i++)
        {
            if (File.Exists(Path.Combine(dir, "SimulatorBench.csproj"))) return dir;
            dir = Path.GetDirectoryName(dir);
        }
        return Environment.CurrentDirectory;
    }

    private static string ArgOrEnv(string[] args, string flag, string envName, string fallback)
    {
        var v = ArgValue(args, flag);
        if (!string.IsNullOrEmpty(v)) return v;
        var e = Environment.GetEnvironmentVariable(envName);
        return string.IsNullOrEmpty(e) ? fallback : e;
    }

    private static string? ArgValue(string[] args, string flag)
    {
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == flag) return args[i + 1];
        return null;
    }

    private static bool HasFlag(string[] args, string flag) => args.Contains(flag);

    private static int Unknown(string cmd) { Console.Error.WriteLine($"unknown command: {cmd}"); PrintHelp(); return 64; }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            SimulatorBench — Kmila vs GHDL accuracy harness

            Usage:
              dotnet run --project SimulatorBench -- verify [--api URL]
              dotnet run --project SimulatorBench -- list
              dotnet run --project SimulatorBench -- fixtures [--fixtures PATH]
              dotnet run --project SimulatorBench -- run    [--http] [--api URL] [--only ID] [--keep] [--roundtrip]
              dotnet run --project SimulatorBench -- hash   [--check FILE] [--write FILE]
              dotnet run --project SimulatorBench -- audit-concepts [--concepts-root PATH] [--only LANG]
              dotnet run --project SimulatorBench -- audit-synth    [--root PATH] [--only ID]
              dotnet run --project SimulatorBench -- shape  [--only KEY] [--check FILE --explained FILE] [--write FILE] [--dump DIR] [--summary FILE] [--skip FILE] [--baseline-dump DIR]
              dotnet run --project SimulatorBench -- ffcheck [--fixtures] [--only KEY] [--out FILE] [--strict]
              dotnet run --project SimulatorBench -- lutcheck [--fixtures] [--only KEY] [--out FILE] [--from FILE] [--tolerance 0.5] [--strict] [--timeout 300] [--why] [--ratchet FILE] [--detail FILE]
              dotnet run --project SimulatorBench -- trace [--cases DIR] [--only ID] [--check FILE | --write FILE] [--dump DIR] [--parallel N]
                                  (--dump: each case's history as text, to diff a changed hash; --parallel: N runs at a time, 0 = one per processor)
              dotnet run --project SimulatorBench -- irdump [--only KEY] [--check FILE] [--write FILE] [--dump DIR] [--baseline-dump DIR]
              dotnet run --project SimulatorBench -- perf [--cases DIR] [--only ID] [--repeat 5] [--out FILE] [--check FILE] [--tolerance 0.10] [--tiered]
                                  (time with tiered compilation off unless --tiered: comparable between stages)
              dotnet run --project SimulatorBench -- report

            Flags:
              --api URL           Kmila Web API base. Default $KMILA_API or http://127.0.0.1:5298
              --token TOKEN       Bearer token for a host with KMILA_LOCAL_API_TOKEN. Default $KMILA_TOKEN
              --root PATH         Bench root (Cases/ tree). Default $BENCH_ROOT or the project's own directory
              --http              Run Kmila through a host's /api/v1 instead of in this process
              --concepts-root PATH  Concepts corpus root. Default $CONCEPTS_ROOT or the checkout's
                                  App/Kmila/Kmila.Shared/wwwroot/Concepts/
              --only ID           Run only cases/exercises whose id contains the substring
              --cases PATH        trace: the case tree to run (default: the bench's Cases/; the
                                  xUnit fixtures live in Tests/Unit/Kmila.Shared.Tests/Fixtures/Cases)
              --keep              Keep sandbox projects after the run (default: delete)
              --roundtrip         Push each case's sources through the block editor
                                  (VhdlBlockBuilder + VhdlBlockEmitter) first: a FAIL means
                                  the round trip altered simulation semantics.

            irdump:
              The public IR of every design of the shape corpus and the synthesis fixtures
              (signals, processes, sensitivity, statements, expression trees, instances,
              subprograms) as canonical text, hashed per design: an IR refactor that keeps
              what the IR describes gives 0 differences (v3.3.1).

            shape:
              The shape of every design outside simulation — synthesized netlist (canonical:
              independent of cell/net numbering and order), synthesis diagnostics, resource
              estimate, control-flow diagram — over the bench cases, the practice solutions, the
              CLI golden designs and Interpreter/vhdl_projects, hashed per section. --check fails
              on a difference not listed in the --explained file (key<TAB>stage<TAB>category<TAB>reason),
              on a listed key that no longer differs, and on any REG (regression) entry.
              --dump writes each section's text; --summary a TSV row per entity; --skip lists designs
              not synthesized (key<TAB>reason; e.g. one whose synthesis exhausts memory), each kept
              as a 'skipped' section so that lifting the skip is a difference to explain;
              --baseline-dump DIR (a --dump of the baseline run) prints, for each unexplained
              difference, the lines the section lost and gained.

            ffcheck:
              Register bits per entity (with its sub-instances): Kmila's estimate against
              `ghdl synth --out=raw`. --fixtures checks the synthesis fixtures of Kmila.Engine.Tests
              instead of the whole corpus; --strict fails on any difference (use both in run-all.sh).

            lutcheck:
              4-input LUTs per entity (with its sub-instances) of the corpus and of lut-retained/ (the
              v3.2.7 L retained designs, keys retained/<category>/<design>): Kmila's estimate (LutMapper) against
              yosys `synth_ice40` (SB_LUT4) on `ghdl synth --out=verilog`. yosys is a CI-only oracle
              (ci-templates .yosys), never part of Kmila; locally, --from FILE compares with a table
              the CI wrote (--out). Within tolerance: |kmila - yosys| <= max(4, tolerance x yosys);
              --strict fails on any design outside it. yosys maps one design per core; each gives up
              after --timeout seconds (n/a in the table, with the reason). --why adds where Kmila's LUTs
              come from (logic, inverters, carry, arithmetic, memory) to every row and outside line;
              with --from, rows of the table no entity matches are listed. --ratchet FILE (a baseline
              oracle-lut.tsv) fails when yosys's count of a design differs from the baseline's (the
              toolchain changed: write a new baseline) or more designs are outside than there (each
              design newly outside is listed). --detail FILE (where yosys maps, not with --from) writes
              the cells of each design's mapping by type (key, cell, count: SB_LUT4, SB_CARRY, SB_DFF*,
              SB_RAM40_4K, SB_MAC16…), to read a LUT difference against what yosys used instead.

            run:
              Cases/<id>/case.json (DUT ports, timing) + variants/<lang>/variant.json
              (reference/ sources, testbench top, DUT entity). Each variant runs the reference
              simulator and Kmila on the same testbench, verbatim, and compares every signal of
              the testbench strictly; a case passes when every supported language has a variant,
              each matches its golden and the goldens agree. Failures must be listed in
              known-gaps.json (the list only shrinks). Outputs: results/<lang>/.

            hash:
              SHA-256 of every results/<lang>/kmila.vcd without its $date block.
              --check FILE compares with a baseline (Tests/baseline/<date>/bench-kmila-vcd.sha256);
              --write FILE creates one and refuses to overwrite an existing file.
              Practice solutions, starters and the GHDL oracle are checked by PracticeValidator.

            audit-concepts:
              Walks Concepts/manifest.json + Concepts/{lang}/**. Reports three
              defect classes across all 7 UI languages:
                - manifest string still prefixed with ⚠ (placeholder marker)
                - lesson missing per-lang body .md
                - Player-lesson timeline note dict missing any lang key
              Filesystem-only; no Kmila API required. Writes audit-report.json
              next to the concepts manifest. Exit code non-zero when flagged>0.

            Setup:
              Setup/install-deps.sh   — installs ghdl + gtkwave via Homebrew
            """);
    }
}
