using System.Reflection;
using System.Runtime.CompilerServices;
using Mutagen.Bethesda;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Mutagen.Bethesda.Synthesis;
using Newtonsoft.Json;
using RecordSynthesisPatcher.Core;
using RecordSynthesisPatcher.Settings;

int passed = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception(name); passed++; Console.WriteLine("PASS: " + name); }
var mods = Enumerable.Range(0, 6).Select(i => new SkyrimMod(ModKey.FromNameAndExtension($"Test{i}.esp"), SkyrimRelease.SkyrimSE)).ToArray();
mods[1].ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Small;
mods[3].ModHeader.Flags |= SkyrimModHeader.HeaderFlag.Small;
var records = mods.Take(4).Select(m => m.Containers.AddNew()).ToArray();
for (int i = 0; i < 4; i++)
{
    records[i].EditorID = "Original" + i;
    for (int j = 4; j < 6; j++)
    {
        mods[j].ModHeader.MasterReferences.Add(new MasterReference { Master = mods[i].ModKey });
        var copy = records[i].DeepCopy();
        if (j == 4)
        {
            copy.EditorID = "Changed" + i;
            copy.Items = new();
            var entry = new ContainerEntry(); entry.Item.Count = 2;
            entry.Item.Item.SetTo(mods[i].MiscItems.AddNew().FormKey); copy.Items.Add(entry);
        }
        mods[j].Containers.Add(copy);
    }
}
uint[] ids = [records[0].FormKey.ID, 0xFE000000u | records[1].FormKey.ID,
    0x01000000u | records[2].FormKey.ID, 0xFE001000u | records[3].FormKey.ID];
var settings = new PatcherSettings(); settings.CONT.ItemsMerge = settings.CONT.EditorID = true;
var baseline = Run(mods, settings, out _);
Check(baseline.Containers.Count == 4, "empty blacklist preserves normal processing");
settings.General.FormIdBlacklist = [ids[2].ToString("X8"), " 0x" + ids[3].ToString("x8") + "\n" + ids[2].ToString("X8")];
var blocked = Run(mods, settings, out string log);
Check(blocked.Containers.Count == 2, "only selected full and light records skipped");
Check(!blocked.Containers.Any(c => c.FormKey == records[2].FormKey), "full index ignores interleaved light plugins");
Check(!blocked.Containers.Any(c => c.FormKey == records[3].FormKey), "FE index uses separate light-plugin order");
Check(blocked.Containers.All(c => c.EditorID!.StartsWith("Changed") && c.Items!.Single().Item.Count == 2), "unlisted records still forward and merge");
Check(log.Split("BLACKLIST matched").Length - 1 == 2, "duplicates resolved and logged once");
Check(log.Contains("FormID=" + ids[3].ToString("X8")) && log.Contains(records[3].FormKey.ToString()), "match log includes full ID and resolved identity");
Check(log.Split("SKIPPED blacklist:").Length - 1 == 2, "skip logging does not require verbose mode");

// Full IDs intentionally follow the current order, not a saved plugin identity.
var reordered = new[] { mods[2], mods[3], mods[0], mods[1], mods[4], mods[5] };
var moved = Run(reordered, settings, out _);
Check(moved.Containers.All(c => c.FormKey != records[0].FormKey && c.FormKey != records[1].FormKey), "changed load order changes full ID targets");

settings.General.FormIdBlacklist = ["bad", "00000000", "FF000800", "GG000800", "000008000", "FD000800", "FEFFF800", "000FFFFF"];
var invalid = Run(mods, settings, out log);
Check(invalid.Containers.Count == 4, "invalid and unmatched entries do not block unrelated records");
Check(log.Split("WARNING blacklist invalid").Length - 1 == 5, "invalid syntax null and dynamic IDs warned");
Check(log.Split("WARNING blacklist unmatched").Length - 1 == 3, "missing full/light index and missing record warned");

settings.General.FormIdBlacklist = ids.Select(id => id.ToString("X8")).ToList();
var seed = new SkyrimMod(ModKey.FromNameAndExtension("BlacklistOutput.esp"), SkyrimRelease.SkyrimSE);
var seeded = records[2].DeepCopy(); seeded.EditorID = "EarlierPatcher"; seed.Containers.Add(seeded);
var retained = Run(mods, settings, out _, seed);
Check(retained.Containers.Single().EditorID == "EarlierPatcher", "blacklist does not delete or alter seeded record");
var roundtrip = JsonConvert.DeserializeObject<PatcherSettings>(JsonConvert.SerializeObject(settings))!;
Check(roundtrip.General.FormIdBlacklist.SequenceEqual(settings.General.FormIdBlacklist), "text list settings serialize and reload");
Check(JsonConvert.DeserializeObject<PatcherSettings>("{}")!.General.FormIdBlacklist.Count == 0, "older settings default to empty blacklist");
Console.WriteLine($"Passed {passed} blacklist assertions.");

static SkyrimMod Run(SkyrimMod[] mods, PatcherSettings settings, out string log, SkyrimMod? output = null)
{
    using var cache = mods.Cast<ISkyrimModGetter>().ToImmutableLinkCache();
#pragma warning disable CS0618
    var type = typeof(SynthesisState<ISkyrimMod, ISkyrimModGetter>);
#pragma warning restore CS0618
    var state = (IPatcherState<ISkyrimMod, ISkyrimModGetter>)RuntimeHelpers.GetUninitializedObject(type);
    type.GetField("<LinkCache>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(state, cache);
    output ??= new SkyrimMod(ModKey.FromNameAndExtension("BlacklistOutput.esp"), SkyrimRelease.SkyrimSE);
    var console = Console.Out;
    using var writer = new StringWriter();
    try { Console.SetOut(writer); new PatcherEngine(state, output, settings).Run(); }
    finally { Console.SetOut(console); log = writer.ToString(); }
    return output;
}
