using System;
using System.Linq;
using Mutagen.Bethesda.Skyrim;
using RecordSynthesisPatcher.Core;

namespace RecordSynthesisPatcher.Modules;

public sealed class SemanticSafetyModule : PatcherModule,
    IRecordModule<ICell, ICellGetter>, IRecordFinalizer<ICell, ICellGetter>,
    IRecordModule<IDialogResponses, IDialogResponsesGetter>, IRecordFinalizer<IDialogResponses, IDialogResponsesGetter>
{
    public override string Name => "Validate dialogue and diagnose coupled water settings";
    public override int Order => 1100;
    public void Process(RecordWorkItem<ICell, ICellGetter> item) { }
    public void Process(RecordWorkItem<IDialogResponses, IDialogResponsesGetter> item) { }

    public void FinalizeRecord(RecordWorkItem<IDialogResponses, IDialogResponsesGetter> item)
    {
        if (item.ExistingOverride is not { } output) return;
        bool HasResponse(IDialogResponsesGetter record) =>
            !record.ResponseData.FormKey.IsNull || record.Responses.Count > 0;
        // Intentionally empty winning INFOs are valid. Only reject loss introduced
        // by this run, regardless of whether the conservative policy is enabled.
        if (HasResponse(item.Winner) && !HasResponse(output))
            throw new InvalidOperationException($"Unsafe INFO output: {output.FormKey} lost both its shared-response link " +
                $"and local responses (winner {item.WinningPlugin}). RSP stopped before writing output.");
    }

    public void FinalizeRecord(RecordWorkItem<ICell, ICellGetter> item)
    {
        if (!item.Services.Settings.MergeSafety.WarnOnNovelWaterCombination || item.ExistingOverride is not { } output ||
            (output.MajorRecordFlagsRaw & 0x4000) != 0) return;
        var result = Water(output);
        if (result == Water(item.Winner)) return;
        if (item.Contexts.Any(c => (c.Record.MajorRecordFlagsRaw & 0x4000) == 0 && Water(c.Record) == result)) return;
        Console.WriteLine($"REVIEW CELL water: {output.FormKey} ({output.EditorID}), winner={item.WinningPlugin}; " +
            $"HasWater={result.HasWater}, height={result.Height}, water={result.Water}. " +
            "No full source record supplies this combination. Review water settings together; no automatic repair was made.");
    }

    private static (bool HasWater, float? Height, Mutagen.Bethesda.Plugins.FormKey Water) Water(ICellGetter cell) =>
        ((cell.Flags & Cell.Flag.HasWater) != 0, cell.WaterHeight, cell.Water.FormKey);
}
