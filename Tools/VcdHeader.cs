using Kmila.Frontend;
using Kmila.Shared.Services.Vcd;
using Kmila.TestKit.Cases;

namespace SimulatorBench.Tools;

/// <summary>
/// The hierarchy the IR describes against the header of the reference simulator's VCD (v3.3.2 B, a permanent detector):
/// for each case of the bench (its <c>results/&lt;lang&gt;/golden.vcd</c>, written by <c>run</c>) and each fixture (its
/// <c>expected.vcd</c>), the scopes of the elaborated testbench and, in each, its objects in order (<see cref="Interpreter.Ir.IrPlace"/>)
/// must be those of the golden. The reference's empty scopes of library packages (<c>standard</c>, <c>textio</c>…) and what
/// it marks «not handled» are left out; objects the reference never dumps (constants, generics) are not compared.
/// </summary>
public static class VcdHeader
{
    /// <summary>Runs the comparison; with <paramref name="check"/> the exit code is 1 when anything differs.</summary>
    public static int Run(string benchRoot, string fixturesRoot, string? only, bool check)
    {
        var items = CaseLoader.LoadAll(Path.Combine(benchRoot, "Cases")).Select(c => (c, Golden: (Func<CaseVariant, string>)(v => Path.Combine(CaseRunner.ResultsDir(c.Dir, v.Language), "golden.vcd"))))
            .Concat(CaseLoader.FindAll(fixturesRoot).Select(c => (c, Golden: (Func<CaseVariant, string>)(v => Path.Combine(v.Dir, "expected.vcd")))));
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
                var problems = Compare(v, File.ReadAllText(golden));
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
    private static List<string> Compare(CaseVariant v, string goldenText)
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

        // The reference: the scopes below its module (the outermost scope with a variable), each with its names in order.
        var doc = VcdReader.Parse(goldenText);
        var notHandled = NotHandled(goldenText, names.Comparer);
        var expected = new Dictionary<string, List<string>>(names.Comparer);
        foreach (var scope in doc.Scopes.Where(s => s.Count >= 1 && names.Same(s[0], doc.Module)))
            expected.TryAdd(string.Join('.', scope.Skip(1)), []);
        foreach (var d in doc.Declarations.Where(d => d.Scope.Count >= 1 && names.Same(d.Scope[0], doc.Module)))
            expected[string.Join('.', d.Scope.Skip(1))].Add(StripRange(d.Name));

        // Kmila: the ports and signals of the elaborated top by place and order, and the scopes' aliases (inout formals).
        var objects = new Dictionary<string, List<(int Order, string Leaf)>>(names.Comparer);
        Scopes(ir.ScopeTree, "", objects);
        foreach (var s in ir.Ports.Concat(ir.Signals).Where(s => s.Kind is Interpreter.Ir.IrObjectKind.Port or Interpreter.Ir.IrObjectKind.Signal && s.Place is not null))
            objects[s.Place!.PathText].Add((s.Place.Order, s.Place.Leaf));
        var actual = new Dictionary<string, List<string>>(names.Comparer);
        foreach (var (path, list) in objects)
            actual[path] = [.. list.Where(o => !notHandled.Contains(path + "/" + o.Leaf))
                .OrderBy(o => o.Order).ThenBy(o => o.Leaf, StringComparer.Ordinal).Select(o => o.Leaf)];

        var problems = new List<string>();
        foreach (var path in expected.Keys.Except(actual.Keys, names.Comparer))
            problems.Add($"scope '{Shown(path)}' is in the golden, not in the IR (golden: {string.Join(", ", expected[path])})");
        foreach (var path in actual.Keys.Except(expected.Keys, names.Comparer))
            problems.Add($"scope '{Shown(path)}' is in the IR, not in the golden (IR: {string.Join(", ", actual[path])})");
        foreach (var path in expected.Keys.Intersect(actual.Keys, names.Comparer))
            if (!expected[path].SequenceEqual(actual[path], names.Comparer))
                problems.Add($"scope '{Shown(path)}': golden [{string.Join(", ", expected[path])}], IR [{string.Join(", ", actual[path])}]");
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
    private static HashSet<string> NotHandled(string vcd, StringComparer comparer)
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
