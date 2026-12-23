using Kmila.Frontend;
using Kmila.Shared.Services.Vcd;
using Kmila.TestKit.Cases;
using Kmila.TestKit.Runners;

namespace SimulatorBench.Tools;

/// <summary>
/// The hierarchy Kmila describes and dumps against the header of the reference simulator's VCD (v3.3.2 B, C; a permanent
/// detector), for each case of the bench (its <c>results/&lt;lang&gt;/golden.vcd</c>, written by <c>run</c>) and each fixture
/// (its <c>expected.vcd</c>):
/// <list type="bullet">
/// <item>the IR (B): the scopes of the elaborated testbench and, in each, its objects in order (<see cref="Interpreter.Ir.IrPlace"/>,
/// the <c>inout</c> formals of <see cref="Interpreter.Ir.IrScopeNode.Aliases"/>);</item>
/// <item>the VCD Kmila writes (C): the same scopes and, in each, every variable with its type, width and name with its range
/// (<c>reg 4 s[3:0]</c>), in order.</item>
/// </list>
/// The reference's empty scopes of library packages (<c>standard</c>, <c>textio</c>…) are left out, and so is what it marks
/// «not handled» (enumerations, records, arrays of composites: Kmila dumps them, the reference does not); identifiers are
/// not compared (an <c>inout</c> formal is its actual's in Kmila's dump, a column of its own in GHDL's).
/// </summary>
public static class VcdHeader
{
    /// <summary>Runs the comparison; with <paramref name="check"/> the exit code is 1 when anything differs.</summary>
    public static async Task<int> RunAsync(string benchRoot, string fixturesRoot, string? only, bool check)
    {
        var items = CaseLoader.LoadAll(Path.Combine(benchRoot, "Cases")).Select(c => (c, Golden: (Func<CaseVariant, string>)(v => Path.Combine(CaseRunner.ResultsDir(c.Dir, v.Language), "golden.vcd"))))
            .Concat(CaseLoader.FindAll(fixturesRoot).Select(c => (c, Golden: (Func<CaseVariant, string>)(v => Path.Combine(v.Dir, "expected.vcd")))));
        var kmila = new InProcessKmilaRunner();
        int compared = 0, differing = 0, missing = 0;
        foreach (var (c, goldenOf) in items)
        {
            foreach (var language in c.Variants.Languages)
            {
                var v = c.Variants.For(language)!;
                string key = $"{Path.GetFileName(c.Dir)}@{language.Id}";
                if (only != null && !key.Contains(only, StringComparison.OrdinalIgnoreCase)) continue;
                string golden = goldenOf(v);
                if (!File.Exists(golden)) { missing++; continue; }
                compared++;
                string goldenText = File.ReadAllText(golden);
                var problems = CompareIr(v, goldenText);
                var response = await kmila.SimulateAsync(CaseSimulation.Read(v.SourcePaths), CaseSimulation.Request(c.Spec, v));
                if (string.IsNullOrEmpty(response.Vcd))
                    problems.Add($"Kmila wrote no VCD: {response.Error ?? "(no error given)"}");
                else
                    problems.AddRange(CompareWritten(response.Vcd, goldenText).Select(p => $"written VCD: {p}"));
                if (problems.Count == 0) continue;
                differing++;
                Console.WriteLine($"  {key}:");
                foreach (var p in problems) Console.WriteLine($"    {p}");
            }
        }
        Console.WriteLine($"[vcdheader] {compared} compared, {differing} with differences{(missing > 0 ? $", {missing} without a golden (run the bench first)" : "")}");
        return check && differing > 0 ? 1 : 0;
    }

    /// <summary>What differs between the IR's hierarchy of <paramref name="v"/> and the header of <paramref name="goldenText"/>.</summary>
    private static List<string> CompareIr(CaseVariant v, string goldenText)
    {
        DesignResult design;
        try
        {
            design = Frontends.ForSources(v.SourcePaths).LoadDesign(new DesignRequest
            {
                Files = v.SourcePaths, Entry = v.Top, EntryIsExplicit = true, Elaborate = true,
            });
            design.ThrowIfFailed();
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            return [$"the design does not load: {e.GetType().Name}: {e.Message.Split('\n')[0]}"];
        }
        var ir = design.Ir!;
        var names = ir.Names;
        var notHandled = NotHandled(goldenText, names.Comparer);
        var expected = Header(VcdReader.Parse(goldenText), notHandled, d => StripRange(d.Name));

        // Kmila: the ports and signals of the elaborated top by place and order, and the scopes' aliases (inout formals).
        var objects = new Dictionary<string, List<(int Order, string Leaf)>>(names.Comparer);
        Scopes(ir.ScopeTree, "", objects);
        foreach (var s in ir.Ports.Concat(ir.Signals).Where(s => s.Kind is Interpreter.Ir.IrObjectKind.Port or Interpreter.Ir.IrObjectKind.Signal && s.Place is not null))
            objects[s.Place!.PathText].Add((s.Place.Order, s.Place.Leaf));
        var actual = new Dictionary<string, List<string>>(names.Comparer);
        foreach (var (path, list) in objects)
            actual[path] = [.. list.Where(o => !notHandled.Contains(path + "/" + o.Leaf))
                .OrderBy(o => o.Order).ThenBy(o => o.Leaf, StringComparer.Ordinal).Select(o => o.Leaf)];
        return Differences(expected, actual, names.Comparer, "IR");
    }

    /// <summary>
    /// What differs between the header Kmila wrote (<paramref name="kmilaText"/>) and the reference's: scopes, and in each the
    /// variables as <c>type width name[range]</c>, in order.
    /// </summary>
    private static List<string> CompareWritten(string kmilaText, string goldenText)
    {
        var comparer = Interpreter.Ir.IrNames.CaseInsensitive.Comparer;
        var notHandled = NotHandled(goldenText, comparer);
        static string Var(VcdDeclaration d) => $"{d.Type} {d.Width} {d.Name}";
        var expected = Header(VcdReader.Parse(goldenText), notHandled, Var);
        var actual = Header(VcdReader.Parse(kmilaText), notHandled, Var);
        return Differences(expected, actual, comparer, "Kmila");
    }

    /// <summary>
    /// The scopes of <paramref name="doc"/> below its module (also empty ones), each with its variables in order as
    /// <paramref name="describe"/> writes them. A variable the reference marks «not handled», and a scope named after one (a
    /// record Kmila dumps as a scope of its fields), are left out.
    /// </summary>
    private static Dictionary<string, List<string>> Header(VcdDocument doc, HashSet<string> notHandled, Func<VcdDeclaration, string> describe)
    {
        var comparer = notHandled.Comparer;
        bool Hidden(IReadOnlyList<string> below)
        {
            for (int i = 0; i < below.Count; i++)
                if (notHandled.Contains(string.Join('.', below.Take(i)) + "/" + below[i])) return true;
            return false;
        }
        var header = new Dictionary<string, List<string>>(comparer);
        foreach (var scope in doc.Scopes.Where(s => s.Count >= 1 && comparer.Equals(s[0], doc.Module)))
            if (!Hidden([.. scope.Skip(1)])) header.TryAdd(string.Join('.', scope.Skip(1)), []);
        foreach (var d in doc.Declarations.Where(d => d.Scope.Count >= 1 && comparer.Equals(d.Scope[0], doc.Module)))
        {
            var below = d.Scope.Skip(1).ToList();
            string path = string.Join('.', below);
            if (Hidden(below) || notHandled.Contains(path + "/" + StripRange(d.Name))) continue;
            header[path].Add(describe(d));
        }
        return header;
    }

    /// <summary>The differences between the reference's scopes and Kmila's (<paramref name="what"/> names Kmila's side).</summary>
    private static List<string> Differences(Dictionary<string, List<string>> expected, Dictionary<string, List<string>> actual,
        IEqualityComparer<string> comparer, string what)
    {
        var problems = new List<string>();
        foreach (var path in expected.Keys.Except(actual.Keys, comparer))
            problems.Add($"scope '{Shown(path)}' is in the golden, not in the {what} (golden: {string.Join(", ", expected[path])})");
        foreach (var path in actual.Keys.Except(expected.Keys, comparer))
            problems.Add($"scope '{Shown(path)}' is in the {what}, not in the golden ({what}: {string.Join(", ", actual[path])})");
        foreach (var path in expected.Keys.Intersect(actual.Keys, comparer))
            if (!expected[path].SequenceEqual(actual[path], comparer))
                problems.Add($"scope '{Shown(path)}': golden [{string.Join(", ", expected[path])}], {what} [{string.Join(", ", actual[path])}]");
        return problems;
    }

    private static void Scopes(Interpreter.Ir.IrScopeNode node, string path, Dictionary<string, List<(int, string)>> into)
    {
        if (!into.TryGetValue(path, out var list)) into[path] = list = [];
        list.AddRange(node.Aliases.Select(a => (a.Order, a.Leaf)));
        foreach (var child in node.Children)
            Scopes(child, path.Length == 0 ? child.Segment!.Display : $"{path}.{child.Segment!.Display}", into);
    }

    private static string Shown(string path) => path.Length == 0 ? "(top)" : path;

    private static string StripRange(string name) => name.IndexOf('[') is int i and > 0 ? name[..i] : name;

    /// <summary>The objects the reference marks «not handled» (<c>$comment x is not handled $end</c>), as <c>path/leaf</c> below its module.</summary>
    private static HashSet<string> NotHandled(string vcd, IEqualityComparer<string> comparer)
    {
        var found = new HashSet<string>(comparer);   // "path/leaf"
        var scopes = new List<string>();
        foreach (var raw in vcd.Split('\n'))
        {
            var line = raw.Trim();
            if (line.StartsWith("$enddefinitions", StringComparison.Ordinal)) break;
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f is ["$scope", _, var name, ..]) scopes.Add(name);
            else if (f is ["$upscope", ..] && scopes.Count > 0) scopes.RemoveAt(scopes.Count - 1);
            else if (f is ["$comment", var obj, "is", "not", "handled", ..] && scopes.Count >= 1)
                found.Add(string.Join('.', scopes.Skip(1)) + "/" + obj);
        }
        return found;
    }
}
