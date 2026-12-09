using System;
using System.Collections.Generic;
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
    [Flags]
    private enum Parts { None = 0, Z = 1, Pair = 2 }
    private static Parts Package(State value) =>
        (value.Z == -30000f ? Parts.Z : Parts.None) |
        (value.Disabled && OppositePlayer(value) ? Parts.Pair : Parts.None);
    private static State Project(State value, Parts parts) => new(
        parts.HasFlag(Parts.Z) ? value.Z : null,
        parts.HasFlag(Parts.Pair) && value.Disabled,
        parts.HasFlag(Parts.Pair) ? value.Parent : FormKey.Null,
        parts.HasFlag(Parts.Pair) ? value.Flags : 0);
    private static bool SamePosition(float? left, float? right) => left == right ||
        left is { } l && right is { } r && float.IsFinite(l) && float.IsFinite(r) &&
        Math.Round((double)l, 6, MidpointRounding.ToEven) == Math.Round((double)r, 6, MidpointRounding.ToEven);

    private static void Apply<TRecord, TGetter>(RecordWorkItem<TRecord, TGetter> item,
        bool position, bool flags, bool parent)
        where TRecord : class, IMajorRecord, TGetter, IPlaced
        where TGetter : class, IMajorRecordGetter, IPlacedGetter
    {
        if (!(position || flags || parent) || item.Contexts.Count < 2)
            return;
        State winner = Read(item.Winner);
        State origin = Read(item.Original);
        Parts guarded = Parts.None;
        foreach (var context in item.Contexts)
            guarded |= Package(Read(context.Record));
        if (guarded == Parts.None)
            return;

        // Undo independent forwarding only for actual suppression participants.
        // Ordinary disabled flags/enable parents remain under their usual rules.
        TGetter selected = item.Winner;
        Parts selectedParts = Parts.None;
        int selectedIndex = int.MaxValue;
        if (Package(winner) == Parts.None)
        {
            foreach (Parts parts in new[] { Parts.Z, Parts.Pair, Parts.Z | Parts.Pair })
            {
                bool parentBased = parts.HasFlag(Parts.Pair);
                if (parts.HasFlag(Parts.Z) && (!position ||
                    !parentBased && !SamePosition(winner.Z, origin.Z)))
                    continue;
                if (parentBased && (!flags || !parent ||
                    winner.Parent != origin.Parent || winner.Flags != origin.Flags))
                    continue;

                // Parent-based suppression is a functional decision. Resolve
                // its enable-parent history, not incidental placement/flag
                // edits. Copy the entire actual source package only afterward.
                // Standalone Z suppression keeps normal placement eligibility.
                State Decision(State value) => parentBased
                    ? new State(null, false, value.Parent, value.Flags)
                    : Project(value, parts);
                State projectedWinner = Decision(winner);
                State projectedOrigin = Decision(origin);
                var resolution = BranchValueResolver.Resolve(item.GetResolutionTopology(),
                    plugin =>
                    {
                        State value = Decision(Read(item.GetRecord(plugin)));
                        // Treat exact copies of the display-equivalent winner
                        // as baseline, just as normal placement forwarding does.
                        return value == projectedWinner ? projectedOrigin : value;
                    }, EqualityComparer<State>.Default);
                if (resolution.Status != BranchValueResolutionStatus.Selected)
                    continue;
                TGetter source = item.Contexts[resolution.SourceIndex].Record;
                // Never extract one method from a source that uses both.
                if (Package(Read(source)) != parts || resolution.SourceIndex >= selectedIndex)
                    continue;
                selected = source;
                selectedParts = parts;
                selectedIndex = resolution.SourceIndex;
            }
        }

        TRecord? patch = item.ExistingOverride;
        if (patch is null && ReferenceEquals(selected, item.Winner))
            return;
        patch ??= item.GetOrAddOverride();
        State desired = Read(selected);
        State desiredZ = selectedParts.HasFlag(Parts.Z) ? desired : winner;
        State desiredPair = selectedParts.HasFlag(Parts.Pair) ? desired : winner;
        if (position && guarded.HasFlag(Parts.Z) && patch.Placement is { } placement && desiredZ.Z is { } z)
            placement.Position = new P3Float(placement.Position.X, placement.Position.Y, z);
        if (flags && guarded.HasFlag(Parts.Pair))
            patch.MajorRecordFlagsRaw = (patch.MajorRecordFlagsRaw & ~Disabled) |
                (desiredPair.Disabled ? Disabled : 0);
        if (parent && guarded.HasFlag(Parts.Pair))
            patch.EnableParent = (selectedParts.HasFlag(Parts.Pair) ? selected : item.Winner).EnableParent?.DeepCopy();
        if (item.Services.VerboseRecordLogging)
            Console.WriteLine($"Suppression package: {item.Winner.FormKey}; " +
                (ReferenceEquals(selected, item.Winner) ? "preserved winner (no eligible package)." : $"forwarded source package ({selectedParts})."));
    }
}
