using System.Text.Json;
using Kmila.Frontend;
using Kmila.Shared.Services;
using Kmila.TestKit;
using Kmila.TestKit.Cases;
using Kmila.TestKit.Shape;

namespace SimulatorBench.Tools;

/// <summary>
/// The shape of every design of the corpus outside simulation — synthesized netlist, synthesis
/// diagnostics, resource estimate, control-flow diagram (<see cref="DesignShape"/>) — hashed per
/// section (v3.2.4 characterisation). <c>--check</c> compares against a baseline; every
/// difference must be listed in the explained file (<c>key\tstage\tcategory\treason</c>) and
/// every listed key must differ: a ratchet, like <c>known-gaps.json</c>.
/// </summary>
public static class ShapeSnapshot
{
    /// <summary>One design of the corpus: its key, its sources and its top (null: the first with a body).</summary>
    public sealed record Item(string Key, IReadOnlyList<string> Files, string? Entry);

    /// <summary>
    /// The corpus: the bench cases (each variant's sources, the author's DUT as top; <see cref="VariantKey"/>), the
    /// practice solutions, the CLI golden designs and the <c>Interpreter/vhdl_projects</c> files (every supported language's sources).
    /// </summary>
    public static IEnumerable<Item> Corpus(string benchRoot)
    {
        string repo = Path.GetFullPath(Path.Combine(benchRoot, ".."));
        foreach (var c in CaseLoader.FindAll(Path.Combine(benchRoot, "Cases")))
            foreach (var language in c.Variants.Languages.OrderBy(l => l.Id, StringComparer.Ordinal))
                if (c.Variants.For(language) is { } v)
                    yield return new Item(VariantKey.Of($"bench/{c.Spec.Id}", language), v.SourcePaths, v.Entity);

        if (SharedContentPaths.Find("Practice") is { } practice)
            foreach (var (id, language, folder, solution) in PracticeSolutions(Path.Combine(practice, "manifest.json")))
                yield return new Item(VariantKey.Of($"practice/{id}", language), [Path.Combine(practice, folder, solution)], null);

        foreach (var f in VariantKey.Sources(Path.Combine(repo, "Tests", "baseline", "cli-designs")))
            yield return new Item($"cli/{Path.GetFileNameWithoutExtension(f)}", [f], null);

        string projects = Path.Combine(repo, "Interpreter", "vhdl_projects");
        foreach (var f in VariantKey.Sources(projects, SearchOption.AllDirectories))
            yield return new Item($"projects/{Path.GetRelativePath(projects, f).Replace('\\', '/')}", [f], null);
    }

    /// <summary>
    /// The retained designs of the LUT residue (v3.2.7 L1, <c>lut-retained/&lt;category&gt;/</c>, see its ORIGEN.md):
    /// textbook designs per primitive, plus a counterexample each, frozen before any rule was written. Only
    /// <c>lutcheck</c> reads them (<c>retained/…</c> keys), so <c>shape</c> does not change. A file is one design; a folder
    /// is one design of several files (hierarchy), whose top is the entity no other file instantiates.
    /// </summary>
    public static IEnumerable<Item> Retained(string benchRoot)
    {
        string root = Path.Combine(benchRoot, "lut-retained");
        if (!Directory.Exists(root)) yield break;
        foreach (var category in Directory.EnumerateDirectories(root).Order(StringComparer.Ordinal))
        {
            string name = Path.GetFileName(category);
            foreach (var f in VariantKey.Sources(category))
                yield return new Item($"retained/{name}/{Path.GetFileNameWithoutExtension(f)}", [f], null);
            foreach (var d in Directory.EnumerateDirectories(category).Order(StringComparer.Ordinal))
            {
                string[] files = [.. VariantKey.Sources(d)];
                yield return new Item($"retained/{name}/{Path.GetFileName(d)}", files, RetainedTop(d, files));
            }
        }
    }

    /// <summary>
    /// The top of a multi-file retained design, read by Kmila's own analysis (v3.2.8 S2; before, a regex): the entity
    /// with a body that no unit of the folder instantiates. It must be declared in the file named after it, the file
    /// the load parses (<see cref="DesignRequest.Entry"/>); the others' units are found in the library.
    /// </summary>
    /// <exception cref="InvalidDataException">Not exactly one such top, or a file that does not analyse: the folder must be fixed.</exception>
    private static string RetainedTop(string folder, IReadOnlyList<string> files)
    {
        var analysed = Frontends.ForSources(files).AnalyzeEach(files);
        if (analysed.FirstOrDefault(a => a.Unit.Error is not null) is { Unit.Error: { } error } broken)
            throw new InvalidDataException($"{folder}: {Path.GetFileName(broken.File)} does not analyse ({error.Message}), so its top cannot be told", error);
        var names = HdlLanguages.NamesOf(files.Select(HdlLanguages.FromPath).OfType<HdlLanguage>());   // G45
        var instantiated = analysed
            .SelectMany(a => a.Unit.Units.Where(u => u.HasBody).SelectMany(u => u.Design.Instances))
            .Select(i => i.Unit).ToHashSet(names.Comparer);
        var tops = analysed
            .SelectMany(a => a.Unit.Units.Where(u => u.HasBody && !instantiated.Contains(u.Name)).Select(u => (a.File, u.Name)))
            // An entity a file's parse also lists (its body is in a companion) counts once, at its own file when there is one.
            .OrderBy(t => names.Same(Path.GetFileNameWithoutExtension(t.File), t.Name) ? 0 : 1)
            .DistinctBy(t => t.Name, names.Comparer).ToList();
        if (tops is [var top] && names.Same(Path.GetFileNameWithoutExtension(top.File), top.Name))
            return top.Name;
        throw new InvalidDataException(tops.Count == 1
            ? $"{folder}: the top \"{tops[0].Name}\" is declared in {Path.GetFileName(tops[0].File)}; it must be in a file named after it ({tops[0].Name}{Path.GetExtension(tops[0].File)}), the file the load parses"
            : $"{folder}: a multi-file retained design needs exactly one top — an entity with a body that no unit of the folder " +
              $"instantiates; found {(tops.Count == 0 ? "none" : string.Join(", ", tops.Select(t => $"{t.Name} ({Path.GetFileName(t.File)})")))} " +
              $"among {string.Join(", ", files.Select(Path.GetFileName))}");
    }

    /// <summary>
    /// The synthesis fixtures (<c>Tests/Unit/Kmila.Engine.Tests/Fixtures/Synthesis</c>, each accepted by
    /// GHDL): small designs whose register count Kmila and <c>ghdl synth</c> must agree on exactly.
    /// </summary>
    public static IEnumerable<Item> SynthesisFixtures(string benchRoot)
    {
        string dir = Path.GetFullPath(Path.Combine(benchRoot, "..", "Tests", "Unit", "Kmila.Engine.Tests", "Fixtures", "Synthesis"));
        if (!Directory.Exists(dir))
            throw new DirectoryNotFoundException($"the synthesis fixtures are not at {dir} (Tests must be a sibling of SimulatorBench)");
        foreach (var f in VariantKey.Sources(dir))
            yield return new Item($"fixtures/{Path.GetFileNameWithoutExtension(f)}", [f], null);
    }

    /// <summary>Each exercise's id, and the language, folder and solution file of each of its variants, read from the practice manifest.</summary>
    private static IEnumerable<(string Id, HdlLanguage Language, string Folder, string Solution)> PracticeSolutions(string manifest)
    {
        var found = new List<(string, HdlLanguage, string, string)>();
        void Walk(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Object)
            {
                if (e.TryGetProperty("id", out var id) && e.TryGetProperty("folder", out var folder)
                    && e.TryGetProperty("variants", out var variants) && variants.ValueKind == JsonValueKind.Object)
                {
                    foreach (var variant in variants.EnumerateObject().OrderBy(v => v.Name, StringComparer.Ordinal))
                        if (HdlRegistry.Default.FromId(variant.Name) is { } language && variant.Value.TryGetProperty("solution", out var sol))
                            found.Add((id.GetString()!, language, folder.GetString()!, sol.GetString()!));
                    return;
                }
                foreach (var p in e.EnumerateObject()) Walk(p.Value);
            }
            else if (e.ValueKind == JsonValueKind.Array)
                foreach (var x in e.EnumerateArray()) Walk(x);
        }
        using var doc = JsonDocument.Parse(File.ReadAllText(manifest));
        Walk(doc.RootElement);
        return found;
    }

    /// <summary>Runs the snapshot: prints, writes, dumps or checks it (see the type's summary).</summary>
    public static int Run(string benchRoot, string? only, string? check, string? write, string? dump, string? explained, string? summaryOut, string? skip,
        string? baselineDump)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        // Designs not synthesized (key → why), each recorded as a section: removing one later
        // shows as a difference to explain.
        var skipped = skip != null ? Explained(skip) : new Dictionary<string, string>();
        var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var summary = new List<string> { DesignShape.SummaryHeader };
        var sw = System.Diagnostics.Stopwatch.StartNew();
        int items = 0;
        foreach (var item in Corpus(benchRoot))
        {
            if (only != null && !item.Key.Contains(only, StringComparison.OrdinalIgnoreCase)) continue;
            items++;
            DesignShape.Shape shape;
            if (skipped.TryGetValue(item.Key, out var why))
                shape = new DesignShape.Shape(new Dictionary<string, string> { [$"{item.Key}/skipped"] = why + "\n" }, []);
            else try
            {
                var design = Frontends.ForSources(item.Files).LoadDesign(new DesignRequest
                {
                    Files = item.Files, Entry = item.Entry, EntryIsExplicit = item.Entry is not null,
                });
                design.ThrowIfFailed();
                shape = DesignShape.Of(item.Key, design);
            }
            catch (Exception e)
            {
                var text = $"error: {e.GetType().Name}: {e.Message.Split('\n')[0].Trim()}\n";
                shape = new DesignShape.Shape(new Dictionary<string, string> { [$"{item.Key}/load"] = text }, []);
            }
            foreach (var (key, text) in shape.Sections)
            {
                hashes[key] = GoldenHashes.Of(text);
                texts[key] = text;
                if (dump != null)
                {
                    var path = Path.Combine(dump, key.Replace(':', '_') + ".txt");
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, text);
                }
            }
            summary.AddRange(shape.Summary);
        }
        Console.WriteLine($"[shape] {items} designs, {hashes.Count} sections in {sw.Elapsed.TotalSeconds:0.0} s");
        if (summaryOut != null) File.WriteAllLines(summaryOut, summary);

        if (write != null)
        {
            if (File.Exists(write)) { Console.Error.WriteLine($"[shape] {write} exists — a baseline is never overwritten"); return 2; }
            File.WriteAllText(write, GoldenHashes.Format(hashes));
            Console.WriteLine($"[shape] wrote {hashes.Count} hashes to {write}");
            return 0;
        }
        if (check == null) return 0;

        var baseline = GoldenHashes.Parse(File.ReadAllText(check));
        var differing = new SortedSet<string>(GoldenHashes.DifferingKeys(baseline, hashes)
            .Where(key => only == null || key.Contains(only, StringComparison.OrdinalIgnoreCase)), StringComparer.Ordinal);

        var reasons = explained != null && File.Exists(explained) ? Explained(explained) : new Dictionary<string, string>();
        var unexplained = differing.Where(k => !reasons.ContainsKey(k)).ToList();
        var stale = reasons.Keys.Where(k => !differing.Contains(k) && (only == null || k.Contains(only, StringComparison.OrdinalIgnoreCase))).ToList();
        // A regression is never an accepted difference: it is fixed before the commit.
        var regressions = differing.Where(k => reasons.TryGetValue(k, out var r) && r.Split('\t').ElementAtOrDefault(1) == "REG").ToList();
        foreach (var k in unexplained)
        {
            Console.WriteLine($"  unexplained: {k} ({Change(baseline, hashes, k)})");
            Console.Write(Diff(baselineDump, k, texts.GetValueOrDefault(k)));
        }
        foreach (var k in stale) Console.WriteLine($"  explained but identical: {k} — remove it from {explained}");
        foreach (var k in regressions) Console.WriteLine($"  regression: {k} — {reasons[k]}");
        Console.WriteLine($"[shape] {differing.Count} difference(s) against {check}: {differing.Count - unexplained.Count} explained, " +
            $"{unexplained.Count} unexplained, {stale.Count} stale, {regressions.Count} regression(s)");
        return unexplained.Count == 0 && stale.Count == 0 && regressions.Count == 0 ? 0 : 1;
    }

    /// <summary>How a section changed: added, removed, or which hashes.</summary>
    private static string Change(IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after, string key) =>
        !before.ContainsKey(key) ? "new section" : !after.ContainsKey(key) ? "section gone" : $"{before[key][..12]} → {after[key][..12]}";

    /// <summary>
    /// The lines a section lost (-) and gained (+) against its text in <paramref name="baselineDump"/>
    /// (a <c>--dump</c> of the baseline run), at most 20 of each; a hint to dump it when there is none.
    /// </summary>
    private static string Diff(string? baselineDump, string key, string? now)
    {
        string? path = baselineDump is null ? null : Path.Combine(baselineDump, key.Replace(':', '_') + ".txt");
        if (path is null || !File.Exists(path))
            return "      (pass --baseline-dump DIR with a --dump of the baseline run to see the lines that changed)\n";
        var old = File.ReadAllLines(path);
        var cur = (now ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries);
        var gone = old.Except(cur).ToList();
        var added = cur.Except(old).ToList();
        var sb = new System.Text.StringBuilder();
        foreach (var l in gone.Take(20)) sb.Append("      - ").Append(l).Append('\n');
        if (gone.Count > 20) sb.Append($"      - … {gone.Count - 20} more\n");
        foreach (var l in added.Take(20)) sb.Append("      + ").Append(l).Append('\n');
        if (added.Count > 20) sb.Append($"      + … {added.Count - 20} more\n");
        return sb.ToString();
    }

    /// <summary>A <c>key\t…</c> file (explained differences, skipped designs): key → the rest of the line; # starts a comment.</summary>
    private static Dictionary<string, string> Explained(string path) =>
        File.ReadAllLines(path)
            .Where(l => l.Length > 0 && !l.StartsWith('#'))
            .Select(l => l.Split('\t', 2))
            .ToDictionary(p => p[0], p => p.Length > 1 ? p[1] : "", StringComparer.Ordinal);
}
