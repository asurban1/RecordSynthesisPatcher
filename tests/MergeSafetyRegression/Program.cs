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
var defaults = JsonConvert.DeserializeObject<PatcherSettings>("{\"NPC_\":{\"HeadPartsMerge\":true}}")!;
Check(defaults.MergeSafety.PreserveWinningNpcAppearance, "old settings receive safety defaults");
foreach (var field in new[] { "NPC_.HeadParts", "NPC_.HairColor", "NPC_.HeadTexture", "NPC_.Race", "NPC_.Weight", "ARMO.Armature", "ARMO.BipedBodyTemplate.FirstPersonFlags", "OTFT.Items", "COBJ.Items", "INFO.ResponseData" })
    Check(MergeSafetyPolicy.PreserveWinner(field, defaults.MergeSafety), "winning authority: " + field);
Check(!MergeSafetyPolicy.PreserveWinner("CONT.Items", defaults.MergeSafety), "containers retain merging");
defaults.MergeSafety.ResolvedFields.Add("CELL.WaterHeight");
Check(MergeSafetyPolicy.PreserveWinner("CELL.WaterHeight", defaults.MergeSafety), "explicit resolved-field authority");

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
settings.INFO.ResponseData = settings.INFO.EditorID = true;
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

settings.MergeSafety.PreserveWinningDialogueResponses = false;
bool lostResponseRejected = false;
try { Run(mods, settings); }
catch (Exception ex) { lostResponseRejected = ex.ToString().Contains("Unsafe INFO output"); }
Check(lostResponseRejected, "newly response-less dialogue rejected even in legacy mode");
settings.MergeSafety.PreserveWinningDialogueResponses = true;
var winningInfo = mods[2].DialogTopics.Single().Responses.Single();
winningInfo.ResponseData.SetTo(FormKey.Null);
Check(Run(mods, settings).EnumerateMajorRecords<IDialogResponsesGetter>().Single().ResponseData.FormKey.IsNull, "intentional empty winning INFO retained");
winningInfo.ResponseData.SetTo(sharedKey);

// Explicit authority applies even to original-valued fields, without knowing a plugin name.
settings.MergeSafety.ResolvedFields.Add("NPC_.EditorID");
var resolved = Run(mods, settings);
Check(resolved.Npcs.Count == 0, "resolved field cannot be overwritten by older branch");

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
bool overflowRejected = false;
try { Run(mods, settings); }
catch (Exception ex) { overflowRejected = ex.ToString().Contains("256 entries"); }
Check(overflowRejected, "engine rejects overflow created by merging valid lists");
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

static SkyrimMod Run(SkyrimMod[] mods, PatcherSettings settings)
{
    using var cache = mods.Cast<ISkyrimModGetter>().ToImmutableLinkCache();
#pragma warning disable CS0618
    var type = typeof(SynthesisState<ISkyrimMod, ISkyrimModGetter>);
#pragma warning restore CS0618
    var state = (IPatcherState<ISkyrimMod, ISkyrimModGetter>)RuntimeHelpers.GetUninitializedObject(type);
    type.GetField("<LinkCache>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(state, cache);
    var output = new SkyrimMod(ModKey.FromNameAndExtension("SafetyOutput.esp"), SkyrimRelease.SkyrimSE);
    var console = Console.Out;
    try { Console.SetOut(TextWriter.Null); new PatcherEngine(state, output, settings).Run(); }
    finally { Console.SetOut(console); }
    return output;
}
