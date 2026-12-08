using System;
using System.Collections.Generic;
using System.Linq;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using RecordSynthesisPatcher.Core;

namespace RecordSynthesisPatcher.Modules;

// Run after all scalar/placement/flag actions, including REFR's flag finalizer,
// but before persistent-cell relocation. Never assemble suppression across mods.
public sealed class PlacedSuppressionModule : PatcherModule,
    IRecordModule<IPlacedObject, IPlacedObjectGetter>,
    IRecordFinalizer<IPlacedObject, IPlacedObjectGetter>,
    IRecordModule<IPlacedNpc, IPlacedNpcGetter>,
    IRecordFinalizer<IPlacedNpc, IPlacedNpcGetter>
{
    private const int Disabled = 0x800;
    private static readonly FormKey Player = new(ModKey.FromNameAndExtension("Skyrim.esm"), 0x14);
    public override string Name => "Keep placed suppression packages atomic";
    public override int Order => 900;
    public void Process(RecordWorkItem<IPlacedObject, IPlacedObjectGetter> item) { }
    public void Process(RecordWorkItem<IPlacedNpc, IPlacedNpcGetter> item) { }
    public void FinalizeRecord(RecordWorkItem<IPlacedObject, IPlacedObjectGetter> item)
    {
        var s = item.Services.Settings.REFR;
        Apply(item, s.Position, s.FlagsMerge, s.EnableParent);
    }
    public void FinalizeRecord(RecordWorkItem<IPlacedNpc, IPlacedNpcGetter> item)
    {
        var s = item.Services.Settings.ACHR;
        Apply(item, s.Position, s.MajorFlagsMerge, s.EnableParent);
    }

    private readonly record struct State(float? Z, bool Disabled, FormKey Parent, EnableParent.Flag Flags);
    private static State Read<T>(T record) where T : IMajorRecordGetter, IPlacedGetter =>
        new(record.Placement?.Position.Z, (record.MajorRecordFlagsRaw & Disabled) != 0,
            record.EnableParent?.Reference.FormKey ?? FormKey.Null,
            record.EnableParent?.Flags ?? 0);
    private static bool OppositePlayer(State value) => value.Parent == Player &&
        (value.Flags & EnableParent.Flag.SetEnableStateToOppositeOfParent) != 0;
    private static bool Complete(State value) => value.Z == -30000f && value.Disabled && OppositePlayer(value);

    private static void Apply<TRecord, TGetter>(RecordWorkItem<TRecord, TGetter> item,
        bool position, bool flags, bool parent)
        where TRecord : class, IMajorRecord, TGetter, IPlaced
        where TGetter : class, IMajorRecordGetter, IPlacedGetter
    {
        if (!(position || flags || parent) || item.Contexts.Count < 2)
            return;
        State winner = Read(item.Winner);
        State origin = Read(item.Original);
        bool guarded = item.Contexts.Any(c =>
        {
            State value = Read(c.Record);
            return value.Z == -30000f || OppositePlayer(value) || value.Disabled != origin.Disabled;
        });
        if (!guarded)
            return;

        // Default to preserving the winner's entire package, including an
        // incomplete package already authored there. Disabled options never
        // cause another option to silently write their fields.
        TGetter selected = item.Winner;
        if (position && flags && parent && winner.Equals(origin))
        {
            var resolution = BranchValueResolver.Resolve(item.GetResolutionTopology(),
                plugin => Read(item.GetRecord(plugin)), EqualityComparer<State>.Default);
            if (resolution.Status == BranchValueResolutionStatus.Selected && Complete(resolution.Value))
                selected = item.Contexts[resolution.SourceIndex].Record;
        }

        TRecord? patch = item.ExistingOverride;
        if (patch is null && ReferenceEquals(selected, item.Winner))
            return;
        patch ??= item.GetOrAddOverride();
        State desired = Read(selected);
        if (position && patch.Placement is { } placement && desired.Z is { } z)
            placement.Position = new P3Float(placement.Position.X, placement.Position.Y, z);
        if (flags)
            patch.MajorRecordFlagsRaw = (patch.MajorRecordFlagsRaw & ~Disabled) |
                (desired.Disabled ? Disabled : 0);
        if (parent)
            patch.EnableParent = selected.EnableParent?.DeepCopy();
        if (item.Services.VerboseRecordLogging)
            Console.WriteLine($"Suppression package: {item.Winner.FormKey}; " +
                (ReferenceEquals(selected, item.Winner) ? "preserved winner (no complete eligible package)." : "forwarded complete source package."));
    }
}
