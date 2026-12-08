using System.Reflection;
using System.Runtime.CompilerServices;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Synthesis;
using RecordSynthesisPatcher.Core;
using RecordSynthesisPatcher.Settings;

// Synthetic record IDs are allocated by Mutagen. No game/mod records needed.
var cases = new (string Name, string?[] Contents, int[][] Parents, string Expected)[]
{
    ("sole replacement", ["A", "B"], [[], [0]], "B"),
    ("agreed replacements", ["A", "B", "B"], [[], [0], [0]], "B"),
    ("independent replacement and addition", ["A", "B", "A,C"], [[], [0], [0]], "B,C"),
    ("replacement wins last", ["A", "A,C", "B"], [[], [0], [0]], "B,C"),
    ("three independent additions", ["", "B", "C", "D"], [[], [0], [0], [0]], "B,C,D"),
    ("removal beats unchanged winner", ["A", "", "A"], [[], [0], [0]], ""),
    ("descendant removes addition", ["", "B", "", "C"], [[], [0], [1], [0]], "C"),
    ("indirect master removal", ["", "B", null, "", "C"], [[], [0], [1], [2], [0]], "C"),
    ("independent addition survives other branch removal", ["", "B", "", "B,C"], [[], [0], [1], [0]], "B,C"),
    ("duplicate removal and independent extra", ["A,A", "A", "A,A,B"], [[], [0], [0]], "A,B"),
    ("duplicate additions not multiplied", ["", "B,B", "B,B,C"], [[], [0], [0]], "B,B,C"),
    ("quantity edit retained with independent addition", ["A", "A:3", "A,B"], [[], [0], [0]], "A:3,B"),
    ("later removal beats quantity edit", ["A", "A:3", "B"], [[], [0], [0]], "B"),
    ("later quantity edit beats independent removal", ["A", "", "A:3,B"], [[], [0], [0]], "A:3,B"),
    ("agreed reordered duplicate quantities", ["A", "B:2,B:3", "B:3,B:2"], [[], [0], [0]], "B:2,B:3"),
    ("descendant restoration to baseline", ["A", "", "A"], [[], [0], [1]], "A"),
};
foreach (var test in cases)
{
    Run(test.Name, test.Contents, test.Parents, test.Expected);
    Console.WriteLine($"PASS: {test.Name}");
}
Console.WriteLine($"Passed {cases.Length} container graph regression cases (including binary roundtrips).");

static void Run(string name, string?[] contents, int[][] parents, string expected)
{
    var mods = contents.Select((_, i) => new SkyrimMod(
        ModKey.FromNameAndExtension(i == 0 ? "Origin.esm" : $"Branch{i}.esp"), SkyrimRelease.SkyrimSE)).ToArray();
    var identities = new[] { "A", "B", "C", "D" }.ToDictionary(label => label, _ => mods[0].MiscItems.AddNew().FormKey);
    var container = mods[0].Containers.AddNew();
    for (int i = 0; i < mods.Length; i++)
    {
        foreach (int parent in parents[i])
            mods[i].ModHeader.MasterReferences.Add(new MasterReference { Master = mods[parent].ModKey });
        if (contents[i] is not { } inventory)
            continue; // Plugin participates in ancestry without overriding the container.
        var record = i == 0 ? container : new Container(container.FormKey, SkyrimRelease.SkyrimSE);
        if (i != 0) mods[i].Containers.Add(record);
        record.Items = new();
        foreach (string token in inventory.Split(',', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = token.Split(':');
            var entry = new ContainerEntry();
            entry.Item.Item.SetTo(identities[parts[0]]);
            entry.Item.Count = parts.Length == 1 ? 1 : int.Parse(parts[1]);
            record.Items.Add(entry);
        }
    }
    using var cache = mods.Cast<ISkyrimModGetter>().ToImmutableLinkCache();
    // Minimal state: the engine uses LinkCache. Avoid requiring a real game install.
#pragma warning disable CS0618
    var type = typeof(SynthesisState<ISkyrimMod, ISkyrimModGetter>);
#pragma warning restore CS0618
    var state = (IPatcherState<ISkyrimMod, ISkyrimModGetter>)RuntimeHelpers.GetUninitializedObject(type);
    type.GetField("<LinkCache>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(state, cache);
    var settings = new PatcherSettings();
    settings.CONT.ItemsMerge = true;
    var output = new SkyrimMod(ModKey.FromNameAndExtension("Regression.esp"), SkyrimRelease.SkyrimSE);
    var console = Console.Out;
    try
    {
        Console.SetOut(TextWriter.Null);
        new PatcherEngine(state, output, settings).Run();
    }
    finally { Console.SetOut(console); }
    var winner = mods.Last(mod => mod.Containers.Count != 0).Containers.Single();
    Verify(output.Containers.FirstOrDefault() ?? winner);
    string directory = Path.Combine(Path.GetTempPath(), "RSP-ContainerRegression-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(directory);
    string path = Path.Combine(directory, "Regression.esp");
    try
    {
        output.WriteToBinary(path);
        using var reread = SkyrimMod.CreateFromBinaryOverlay(path, SkyrimRelease.SkyrimSE);
        Verify(reread.Containers.FirstOrDefault() ?? (IContainerGetter)winner);
    }
    finally
    {
        File.Delete(path);
        Directory.Delete(directory);
    }
    void Verify(IContainerGetter record)
    {
        var actual = (record.Items ?? []).Select(entry =>
        {
            string label = identities.Single(pair => pair.Value == entry.Item.Item.FormKey).Key;
            return entry.Item.Count == 1 ? label : $"{label}:{entry.Item.Count}";
        }).Order(StringComparer.Ordinal);
        var wanted = expected.Split(',', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal);
        if (!actual.SequenceEqual(wanted))
            throw new Exception($"{name}: expected [{string.Join(',', wanted)}], got [{string.Join(',', actual)}]");
    }
}
