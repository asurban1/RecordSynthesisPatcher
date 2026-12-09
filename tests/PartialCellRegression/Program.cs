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

// Bit 14 is the CELL Partial Form header flag, not a record identifier.
const int partial = 0x4000;
var interior = Cell.Flag.IsInteriorCell;
var publicArea = Cell.Flag.PublicArea;
var water = Cell.Flag.HasWater;
Run("partial removal ignored", [interior|publicArea, 0, interior|publicArea], [null, 0, null], [0,partial,0], [[],[0],[0]], interior|publicArea, null);
Run("partial water addition ignored", [interior|publicArea, interior|water, interior|publicArea], [null,0,null], [0,partial,0], [[],[0],[0]], interior|publicArea, null);
Run("full removal still applies", [interior|publicArea, interior, interior|publicArea], [null,null,null], [0,0,0], [[],[0],[0]], interior, null);
Run("full water edit survives partial interloper", [interior,interior|water,0,interior], [null,25,0,null], [0,0,partial,0], [[],[0],[0],[0]], interior|water,25);
Run("partial ancestor cannot cancel full edit", [interior,interior|water,0,interior], [null,25,0,null], [0,0,partial,0], [[],[0],[1],[0]], interior|water,25);
Run("full descendant reversal respected across partial", [interior,interior|water,0,interior], [null,25,0,null], [0,0,partial,0], [[],[0],[1],[2]], interior,null);
Run("partial winning cell not populated", [interior,interior|water,0], [null,25,null], [0,0,partial], [[],[0],[0]], 0,null);
Run("partial origin excluded", [0,interior|publicArea,interior|publicArea], [0,null,null], [partial,0,0], [[],[0],[0]], interior|publicArea,null);
Run("novel water combination warns", [interior,interior|water,interior,interior], [null,null,0,null], [0,0,0,0], [[],[0],[0],[0]], interior|water,0, true);
Run("source supplied water combination does not warn", [interior,interior|water,interior], [null,0,null], [0,0,0], [[],[0],[0]], interior|water,0, false);
Run("partial record cannot justify novel water combination", [interior,interior|water,interior,interior|water,interior], [null,null,0,0,null], [0,0,0,partial,0], [[],[0],[0],[0],[0]], interior|water,0, true);
Console.WriteLine("Passed 11 Partial CELL/water regression cases.");

static void Run(string name, Cell.Flag[] flags, float?[] heights, int[] headers, int[][] parents, Cell.Flag expectedFlags, float? expectedHeight, bool? expectedWarning = null)
{
    var mods=flags.Select((_,i)=>new SkyrimMod(ModKey.FromNameAndExtension($"Test{i}.esp"),SkyrimRelease.SkyrimSE)).ToArray();
    var key=mods[0].MiscItems.AddNew().FormKey;
    mods[0].MiscItems.Clear(); // Reserve a generated key without a duplicate record.
    for(int i=0;i<mods.Length;i++)
    {
        foreach(int p in parents[i]) mods[i].ModHeader.MasterReferences.Add(new MasterReference{Master=mods[p].ModKey});
        var cell=new Cell(key,SkyrimRelease.SkyrimSE){Flags=flags[i],WaterHeight=heights[i],MajorRecordFlagsRaw=headers[i]};
        var block=new CellBlock{BlockNumber=0,GroupType=GroupTypeEnum.InteriorCellBlock};
        var sub=new CellSubBlock{BlockNumber=0,GroupType=GroupTypeEnum.InteriorCellSubBlock};
        sub.Cells.Add(cell);block.SubBlocks.Add(sub);mods[i].Cells.Add(block);
    }
    using var cache=mods.Cast<ISkyrimModGetter>().ToImmutableLinkCache();
#pragma warning disable CS0618
    var type=typeof(SynthesisState<ISkyrimMod,ISkyrimModGetter>);
#pragma warning restore CS0618
    var state=(IPatcherState<ISkyrimMod,ISkyrimModGetter>)RuntimeHelpers.GetUninitializedObject(type);
    type.GetField("<LinkCache>k__BackingField",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(state,cache);
    var settings=new PatcherSettings();settings.CELL.FlagsMerge=true;settings.CELL.WaterHeight=true;
    var output=new SkyrimMod(ModKey.FromNameAndExtension("PartialCellOutput.esp"),SkyrimRelease.SkyrimSE);
    var writer=Console.Out;
    using var log = new StringWriter();
    try { Console.SetOut(log);new PatcherEngine(state,output,settings).Run(); }
    finally { Console.SetOut(writer); }
    var result=output.EnumerateMajorRecords<ICellGetter>().SingleOrDefault() ?? mods[^1].EnumerateMajorRecords<ICellGetter>().Single();
    if(result.Flags!=expectedFlags || result.WaterHeight!=expectedHeight)
        throw new Exception($"{name}: got {result.Flags}, {result.WaterHeight}; expected {expectedFlags}, {expectedHeight}");
    if (expectedWarning is { } warn && log.ToString().Contains("REVIEW CELL water:") != warn)
        throw new Exception($"{name}: incorrect water diagnostic");
    Console.WriteLine($"PASS: {name}");
}
