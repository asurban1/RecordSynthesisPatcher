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
using Newtonsoft.Json;

int assertions = 0;
void Check(bool ok, string name) { if (!ok) throw new Exception(name); assertions++; Console.WriteLine("PASS: " + name); }
var defaults = JsonConvert.DeserializeObject<PatcherSettings>("{\"NPC_\":{\"HeadPartsMerge\":true},\"MergeSafety\":{\"PreserveWinningNpcAppearance\":true,\"ResolvedFields\":[\"NPC_.HeadParts\"]}}")!;
var bindings = FieldRegistry.CreateBindings(defaults, new IPatcherModule[] { new RecordSynthesisPatcher.Modules.MergerModule() }).ToArray();
Check(bindings.Any(b => b.FieldName == "NPC_.HeadParts"), "obsolete safety settings cannot veto enabled field");

var mods = Enumerable.Range(0, 3).Select(i => new SkyrimMod(ModKey.FromNameAndExtension($"Safety{i}.esp"), SkyrimRelease.SkyrimSE)).ToArray();
for (int i = 1; i < mods.Length; i++) mods[i].ModHeader.MasterReferences.Add(new MasterReference { Master = mods[0].ModKey });
var a = mods[0].MiscItems.AddNew().FormKey;
var b = mods[0].MiscItems.AddNew().FormKey;
var headA = mods[0].HeadParts.AddNew().FormKey;
var headB = mods[0].HeadParts.AddNew().FormKey;
var addonA = mods[0].ArmorAddons.AddNew().FormKey;
var addonB = mods[0].ArmorAddons.AddNew().FormKey;
var materialA = mods[0].Keywords.AddNew(); materialA.EditorID = "WeapMaterialTestA";
var materialB = mods[0].Keywords.AddNew(); materialB.EditorID = "WeapMaterialTestB";
var materialC = mods[0].Keywords.AddNew(); materialC.EditorID = "WeapMaterialTestC";
var independent = mods[0].Keywords.AddNew(); independent.EditorID = "IndependentTestKeyword";
var npc = mods[0].Npcs.AddNew(); npc.EditorID = "OriginNpc"; npc.HeadParts.Add(new FormLink<IHeadPartGetter>(headA));
var armor = mods[0].Armors.AddNew(); armor.EditorID = "OriginArmor"; armor.Armature.Add(new FormLink<IArmorAddonGetter>(addonA));
armor.BodyTemplate = new BodyTemplate { FirstPersonFlags = BipedObjectFlag.Body };
var recipe = mods[0].ConstructibleObjects.AddNew(); recipe.EditorID = "OriginRecipe";
var outfit = mods[0].Outfits.AddNew(); outfit.EditorID = "OriginOutfit"; outfit.Items = new(); outfit.Items.Add(new FormLink<IOutfitTargetGetter>(a));
var weapon = mods[0].Weapons.AddNew(); weapon.EditorID = "OriginWeapon"; weapon.Keywords = new();
weapon.Keywords.Add(new FormLink<IKeywordGetter>(materialA.FormKey));
var topic = mods[0].DialogTopics.AddNew();
var sharedKey = mods[0].MiscItems.AddNew().FormKey;
var infoKey = mods[0].MiscItems.AddNew().FormKey;
mods[0].MiscItems.Remove(sharedKey); mods[0].MiscItems.Remove(infoKey);
var shared = new DialogResponses(sharedKey, SkyrimRelease.SkyrimSE); topic.Responses.Add(shared);
var info = new DialogResponses(infoKey, SkyrimRelease.SkyrimSE) { EditorID = "OriginInfo" }; info.ResponseData.SetTo(sharedKey); topic.Responses.Add(info);
for (int i = 1; i < mods.Length; i++)
{
    var n = npc.DeepCopy(); n.EditorID = i == 1 ? "ChangedNpc" : npc.EditorID;
    if (i == 1) { n.HeadParts.Clear(); n.HeadParts.Add(new FormLink<IHeadPartGetter>(headB)); n.Configuration.Flags |= NpcConfiguration.Flag.Female; }
    mods[i].Npcs.Add(n);
    var ar = armor.DeepCopy(); ar.EditorID = i == 1 ? "ChangedArmor" : armor.EditorID;
    if (i == 1) { ar.Armature.Clear(); ar.Armature.Add(new FormLink<IArmorAddonGetter>(addonB)); ar.BodyTemplate!.FirstPersonFlags = BipedObjectFlag.Hands; }
    mods[i].Armors.Add(ar);
    var r = recipe.DeepCopy(); r.EditorID = i == 1 ? "ChangedRecipe" : recipe.EditorID; r.Items = new();
    var entry = new ContainerEntry(); entry.Item.Item.SetTo(i == 1 ? a : b); entry.Item.Count = i + 1; r.Items.Add(entry); mods[i].ConstructibleObjects.Add(r);
    var o = outfit.DeepCopy(); o.EditorID = i == 1 ? "ChangedOutfit" : outfit.EditorID;
    if (i == 1) { o.Items!.Clear(); o.Items.Add(new FormLink<IOutfitTargetGetter>(b)); } mods[i].Outfits.Add(o);
    var w = weapon.DeepCopy(); w.EditorID = i == 1 ? "ChangedWeapon" : weapon.EditorID;
    if (i == 1) { w.Keywords!.Add(new FormLink<IKeywordGetter>(independent.FormKey)); w.Keywords.Add(new FormLink<IKeywordGetter>(materialC.FormKey)); }
    else { w.Keywords!.Clear(); w.Keywords.Add(new FormLink<IKeywordGetter>(materialB.FormKey)); }
    mods[i].Weapons.Add(w);
    var t = topic.DeepCopy(); t.Responses.Clear(); var inf = info.DeepCopy(); inf.EditorID = i == 1 ? "ChangedInfo" : info.EditorID;
    if (i == 1) inf.ResponseData.SetTo(FormKey.Null); t.Responses.Add(inf); mods[i].DialogTopics.Add(t);
}
var settings = new PatcherSettings();
settings.NPC_.HeadPartsMerge = settings.NPC_.EditorID = settings.NPC_.ConfigurationFlagsMerge = true;
settings.ARMO.ArmatureMerge = settings.ARMO.EditorID = settings.ARMO.BipedBodyTemplateFirstPersonFlagsMerge = true;
settings.COBJ.ItemsMerge = settings.COBJ.EditorID = true;
settings.OTFT.ItemsMerge = settings.OTFT.EditorID = true;
settings.WEAP.KeywordsMerge = settings.WEAP.EditorID = true;
settings.INFO.EditorID = true;
var enabled = Run(mods, settings);
Check(enabled.Npcs.Single().HeadParts.Single().FormKey == headB, "checked head-part merge works");
Check(enabled.Npcs.Single().Configuration.Flags.HasFlag(NpcConfiguration.Flag.Female), "checked NPC flags include Female");
Check(enabled.Armors.Single().Armature.Single().FormKey == addonB, "checked armature merge works");
Check(enabled.Armors.Single().BodyTemplate!.FirstPersonFlags == BipedObjectFlag.Hands, "checked body-slot merge works");
Check(enabled.Outfits.Single().Items!.Single().FormKey == b, "checked outfit merge works");
Check(enabled.ConstructibleObjects.Single().Items!.Count == 2, "checked recipe merge works");
settings.NPC_.HeadPartsMerge = settings.NPC_.ConfigurationFlagsMerge = false;
settings.ARMO.ArmatureMerge = settings.ARMO.BipedBodyTemplateFirstPersonFlagsMerge = false;
settings.COBJ.ItemsMerge = settings.OTFT.ItemsMerge = false;
var output = Run(mods, settings);
Check(output.Npcs.Single().HeadParts.Single().FormKey == headA, "NPC head-part restoration not undone");
Check(!output.Npcs.Single().Configuration.Flags.HasFlag(NpcConfiguration.Flag.Female), "NPC sex stays with winning appearance");
Check(output.Armors.Single().Armature.Single().FormKey == addonA, "armor armature retained as complete choice");
Check(output.Armors.Single().BodyTemplate!.FirstPersonFlags == BipedObjectFlag.Body, "armor slots stay with armature");
Check(output.ConstructibleObjects.Single().Items!.Single().Item.Item.FormKey == b && output.ConstructibleObjects.Single().Items!.Single().Item.Count == 3, "recipe ingredients not combined, quantity retained");
Check(output.Outfits.Single().Items!.Single().FormKey == a, "outfit restoration not undone");
var keywords = output.Weapons.Single().Keywords!.Select(k => k.FormKey).ToHashSet();
Check(keywords.SetEquals(new[] { materialB.FormKey, independent.FormKey }), "winner material plus independent keyword");
Check(output.EnumerateMajorRecords<IDialogResponsesGetter>().Single().ResponseData.FormKey == sharedKey, "restored shared response survives older removal");
string directory = Path.Combine(Path.GetTempPath(), "RSP-Safety-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(directory);
string path = Path.Combine(directory, "SafetyOutput.esp");
try
{
    output.WriteToBinary(path);
    using var reread = SkyrimMod.CreateFromBinaryOverlay(path, SkyrimRelease.SkyrimSE);
    Check(reread.Npcs.Single().HeadParts.Single().FormKey == headA, "binary head parts preserved");
    Check(reread.EnumerateMajorRecords<IDialogResponsesGetter>().Single().ResponseData.FormKey == sharedKey, "binary shared response preserved");
    Check(reread.ConstructibleObjects.Single().Items!.Count == 1, "binary recipe remains single choice");
}
finally { File.Delete(path); Directory.Delete(directory); }

settings.INFO.ResponseData = true;
bool lostResponseRejected = false;
try { Run(mods, settings); }
catch (Exception ex) { lostResponseRejected = ex.ToString().Contains("Unsafe INFO output"); }
Check(lostResponseRejected, "enabled response forwarding still checked for loss of last response");
// Forwarding remains available when local responses provide a response path.
mods[2].DialogTopics.Single().Responses.Single().Responses.Add(new DialogResponse());
Check(Run(mods, settings).EnumerateMajorRecords<IDialogResponsesGetter>().Single().ResponseData.FormKey.IsNull, "checked response forwarding works when local response remains");
mods[2].DialogTopics.Single().Responses.Single().Responses.Clear();
settings.INFO.ResponseData = false;
var winningInfo = mods[2].DialogTopics.Single().Responses.Single();
winningInfo.ResponseData.SetTo(FormKey.Null);
Check(Run(mods, settings).EnumerateMajorRecords<IDialogResponsesGetter>().Single().ResponseData.FormKey.IsNull, "intentional empty winning INFO retained");
winningInfo.ResponseData.SetTo(sharedKey);

// Unchecking a field, not a separate authority layer, preserves the winner.
settings.NPC_.EditorID = false;
var resolved = Run(mods, settings);
Check(resolved.Npcs.Count == 0, "unchecked fields produce no NPC override");

// A winner may intentionally carry multiple material keywords: retain both.
mods[2].Weapons.Single().Keywords!.Add(new FormLink<IKeywordGetter>(materialA.FormKey));
var multi = Run(mods, settings);
Check(multi.Weapons.Single().Keywords!.Count == 3, "intentional multiple materials retained");
settings.MergeSafety.WinningKeywordFamilyPrefixes.Clear();
Check(Run(mods, settings).Weapons.Single().Keywords!.Any(k => k.FormKey == materialC.FormKey), "keyword family exception restores legacy material merging");

// Two valid independent inputs may produce an invalid combined list.
var list = mods[0].LeveledItems.AddNew(); list.Entries = new();
for (int m = 1; m < 3; m++)
{
    var copy = list.DeepCopy();
    for (int i = 0; i < 128; i++)
    {
        var e = new LeveledItemEntry { Data = new LeveledItemEntryData { Level = (short)(i + m * 128), Count = 1 } };
        e.Data.Reference.SetTo(a); copy.Entries!.Add(e);
    }
    mods[m].LeveledItems.Add(copy);
}
settings.LVLI.EntriesMerge = true;
string skipLog = "";
var skipped = Run(mods, settings, log => skipLog = log);
Check(skipped.LeveledItems.Count == 0, "overflow merge creates no override");
Check(skipLog.Contains("SKIPPED overflow merge:") && skipLog.Contains(list.FormKey.ToString()) &&
    skipLog.Contains("merged=256") && skipLog.Contains("winningEntries=128"), "skipped FormID and counts logged without verbose mode");
list.EditorID = "OriginalList";
mods[1].LeveledItems.Single().EditorID = "ForwardedList";
mods[2].LeveledItems.Single().EditorID = "OriginalList";
settings.LVLI.EditorID = true;
var otherFields = Run(mods, settings);
Check(otherFields.LeveledItems.Single().EditorID == "ForwardedList" &&
    otherFields.LeveledItems.Single().Entries!.Count == 128, "overflow preserves winning entries and unrelated field edits");
Check(otherFields.LeveledItems.Single().Entries!.Select(e => e.Data!.Level).SequenceEqual(
    mods[2].LeveledItems.Single().Entries!.Select(e => e.Data!.Level)), "winning entry order and data unchanged");
// Exactly 255 still merges; the guard must not reject the boundary.
mods[1].LeveledItems.Single().Entries!.RemoveAt(0);
var boundary = Run(mods, settings, log => skipLog = log);
Check(boundary.LeveledItems.Single().Entries!.Count == 255 && !skipLog.Contains("SKIPPED overflow merge:"), "255-entry merged list is allowed");
// A separate small list still merges during a run with an overflowing list.
var small = mods[0].LeveledItems.AddNew(); small.Entries = new();
var smallSource = small.DeepCopy(); smallSource.Entries!.Add(mods[1].LeveledItems.First().Entries![0].DeepCopy());
mods[1].LeveledItems.Add(smallSource); mods[2].LeveledItems.Add(small.DeepCopy());
mods[1].LeveledItems.First().Entries!.Add(mods[1].LeveledItems.First().Entries![0].DeepCopy());
var mixed = Run(mods, settings);
Check(mixed.LeveledItems.Single(l => l.FormKey == small.FormKey).Entries!.Count == 1 &&
    mixed.LeveledItems.Single(l => l.FormKey == list.FormKey).Entries!.Count == 128, "overflow does not stop other lists merging");
settings.LVLI.EntriesMerge = false;

foreach (int size in new[] { 0, 255, 256, 296, 325 })
foreach (string kind in new[] { "LVLI", "LVLN", "LVSP" })
{
    var mod = new SkyrimMod(ModKey.FromNameAndExtension("Capacity.esp"), SkyrimRelease.SkyrimSE);
    if (kind == "LVLI") { var l = mod.LeveledItems.AddNew(); l.Entries = new(); for (int i = 0; i < size; i++) l.Entries.Add(new LeveledItemEntry()); }
    if (kind == "LVLN") { var l = mod.LeveledNpcs.AddNew(); l.Entries = new(); for (int i = 0; i < size; i++) l.Entries.Add(new LeveledNpcEntry()); }
    if (kind == "LVSP") { var l = mod.LeveledSpells.AddNew(); l.Entries = new(); for (int i = 0; i < size; i++) l.Entries.Add(new LeveledSpellEntry()); }
    bool rejected = false;
    try { LeveledListOutputValidator.Validate(mod); } catch (InvalidOperationException ex) { rejected = ex.Message.Contains(size.ToString()); }
    Check(rejected == (size > 255), $"{kind} capacity {size}");
}
Console.WriteLine($"Passed {assertions} merge-safety assertions.");

static SkyrimMod Run(SkyrimMod[] mods, PatcherSettings settings, Action<string>? captureLog = null)
{
    using var cache = mods.Cast<ISkyrimModGetter>().ToImmutableLinkCache();
#pragma warning disable CS0618
    var type = typeof(SynthesisState<ISkyrimMod, ISkyrimModGetter>);
#pragma warning restore CS0618
    var state = (IPatcherState<ISkyrimMod, ISkyrimModGetter>)RuntimeHelpers.GetUninitializedObject(type);
    type.GetField("<LinkCache>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(state, cache);
    var output = new SkyrimMod(ModKey.FromNameAndExtension("SafetyOutput.esp"), SkyrimRelease.SkyrimSE);
    var console = Console.Out;
    using var log = new StringWriter();
    try { Console.SetOut(log); new PatcherEngine(state, output, settings).Run(); }
    finally { Console.SetOut(console); captureLog?.Invoke(log.ToString()); }
    return output;
}
