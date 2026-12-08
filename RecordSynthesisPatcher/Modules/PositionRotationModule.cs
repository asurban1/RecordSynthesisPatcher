using System;
using System.Collections.Generic;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;
using Noggog;
using RecordSynthesisPatcher.Core;

namespace RecordSynthesisPatcher.Modules;

// Placement forwarding has four independent decision units. X and Y are one
// atomic pair for Position and Rotation; each Z value resolves independently.
// A unit is recoverable only while the winning value still equals the record
// origin. The highest-priority surviving branch decision supplies the unit.
public sealed class PositionRotationModule : PatcherModule,
    IRecordModule<IPlacedObject, IPlacedObjectGetter>,
    IRecordModule<IPlacedNpc, IPlacedNpcGetter>
{
    // Match visible placement precision at the winner gate only. Rotations
    // are stored in radians but displayed in degrees. Never round output or
    // source decisions: even a tiny authored correction must remain eligible.
    private static bool EqualDisplayed(float left, float right, bool rotation) =>
        left.Equals(right) ||
        (float.IsFinite(left) && float.IsFinite(right) &&
         DisplayValue(left, rotation) == DisplayValue(right, rotation));

    private static double DisplayValue(float value, bool rotation)
    {
        if (!rotation)
            return Math.Round((double)value, 6, MidpointRounding.ToEven);

        double degrees = ((double)value * (180d / Math.PI)) % 360d;
        if (degrees < 0d)
            degrees += 360d;
        // Rounding just below a full turn can produce 360.0000. Treat it
        // as zero too, without changing the source value written to the patch.
        return Math.Round(degrees, 4, MidpointRounding.ToEven) % 360d;
    }

    private sealed class DisplayAxisComparer(bool rotation) : IEqualityComparer<float?>
    {
        public static readonly DisplayAxisComparer Position = new(false);
        public static readonly DisplayAxisComparer Rotation = new(true);
        public bool Equals(float? left, float? right) =>
            left.HasValue && right.HasValue
                ? EqualDisplayed(left.Value, right.Value, rotation)
                : left.HasValue == right.HasValue;
        public int GetHashCode(float? value) => 0;
    }

    private sealed class DisplayPairComparer(bool rotation) : IEqualityComparer<AxisPair?>
    {
        public static readonly DisplayPairComparer Position = new(false);
        public static readonly DisplayPairComparer Rotation = new(true);
        public bool Equals(AxisPair? left, AxisPair? right) =>
            left.HasValue && right.HasValue
                ? EqualDisplayed(left.Value.X, right.Value.X, rotation) &&
                  EqualDisplayed(left.Value.Y, right.Value.Y, rotation)
                : left.HasValue == right.HasValue;
        public int GetHashCode(AxisPair? value) => 0;
    }

    private int _refrUpdated;
    private int _achrUpdated;
    private int _positionComponents;
    private int _rotationComponents;

    public override string Name =>
        "Forward lost REFR / ACHR position and rotation edits";

    public override int Order => 300;

    public void Process(RecordWorkItem<IPlacedObject, IPlacedObjectGetter> item)
    {
        var settings = item.Services.Settings.REFR;
        if (!settings.Position && !settings.Rotation)
            return;

        ProcessPlaced(
            item,
            isActor: false,
            forwardPosition: settings.Position,
            forwardRotation: settings.Rotation);
    }

    public void Process(RecordWorkItem<IPlacedNpc, IPlacedNpcGetter> item)
    {
        var settings = item.Services.Settings.ACHR;
        if (!settings.Position && !settings.Rotation)
            return;

        ProcessPlaced(
            item,
            isActor: true,
            forwardPosition: settings.Position,
            forwardRotation: settings.Rotation);
    }

    public override void Complete(PatcherServices services)
    {
        Console.WriteLine(
            $"Placement: {_refrUpdated:N0} REFR and {_achrUpdated:N0} ACHR " +
            "records updated.");
        Console.WriteLine(
            $"  Position components forwarded: {_positionComponents:N0}; " +
            $"rotation components forwarded: {_rotationComponents:N0}.");
    }

    private void ProcessPlaced<TRecord, TGetter>(
        RecordWorkItem<TRecord, TGetter> item,
        bool isActor,
        bool forwardPosition,
        bool forwardRotation)
        where TRecord : class, IMajorRecord, TGetter, IPlaced
        where TGetter : class, IMajorRecordGetter, IPlacedGetter
    {
        if (item.Contexts.Count < 3 ||
            item.Winner.Placement is null ||
            item.Original.Placement is null)
        {
            return;
        }

        PairResolution positionPair = forwardPosition
            ? ResolvePair(item, PlacementPair.Position)
            : default;
        AxisResolution positionZ = forwardPosition
            ? ResolveAxis(item, PlacementAxis.PositionZ)
            : default;
        PairResolution rotationPair = forwardRotation
            ? ResolvePair(item, PlacementPair.Rotation)
            : default;
        AxisResolution rotationZ = forwardRotation
            ? ResolveAxis(item, PlacementAxis.RotationZ)
            : default;

        bool hasUpdate =
            positionPair.Status == PlacementResolutionStatus.Selected ||
            positionZ.Status == PlacementResolutionStatus.Selected ||
            rotationPair.Status == PlacementResolutionStatus.Selected ||
            rotationZ.Status == PlacementResolutionStatus.Selected;

        if (item.Services.VerboseRecordLogging &&
            (hasUpdate ||
             positionPair.Status == PlacementResolutionStatus.WinnerIsNonDefault ||
             positionZ.Status == PlacementResolutionStatus.WinnerIsNonDefault ||
             rotationPair.Status == PlacementResolutionStatus.WinnerIsNonDefault ||
             rotationZ.Status == PlacementResolutionStatus.WinnerIsNonDefault))
        {
            LogDecision(
                item,
                isActor,
                positionPair,
                positionZ,
                rotationPair,
                rotationZ);
        }

        if (!hasUpdate)
            return;

        IPlacement? patchPlacement = item.GetOrAddOverride().Placement;
        if (patchPlacement is null)
            return;

        if (positionPair.Status == PlacementResolutionStatus.Selected ||
            positionZ.Status == PlacementResolutionStatus.Selected)
        {
            P3Float existing = patchPlacement.Position;
            patchPlacement.Position = new P3Float(
                positionPair.Status == PlacementResolutionStatus.Selected
                    ? positionPair.Value.X
                    : existing.X,
                positionPair.Status == PlacementResolutionStatus.Selected
                    ? positionPair.Value.Y
                    : existing.Y,
                positionZ.Status == PlacementResolutionStatus.Selected
                    ? positionZ.Value
                    : existing.Z);

            _positionComponents +=
                (positionPair.Status == PlacementResolutionStatus.Selected ? 2 : 0) +
                (positionZ.Status == PlacementResolutionStatus.Selected ? 1 : 0);
        }

        if (rotationPair.Status == PlacementResolutionStatus.Selected ||
            rotationZ.Status == PlacementResolutionStatus.Selected)
        {
            P3Float existing = patchPlacement.Rotation;
            patchPlacement.Rotation = new P3Float(
                rotationPair.Status == PlacementResolutionStatus.Selected
                    ? rotationPair.Value.X
                    : existing.X,
                rotationPair.Status == PlacementResolutionStatus.Selected
                    ? rotationPair.Value.Y
                    : existing.Y,
                rotationZ.Status == PlacementResolutionStatus.Selected
                    ? rotationZ.Value
                    : existing.Z);

            _rotationComponents +=
                (rotationPair.Status == PlacementResolutionStatus.Selected ? 2 : 0) +
                (rotationZ.Status == PlacementResolutionStatus.Selected ? 1 : 0);
        }

        if (isActor)
            _achrUpdated++;
        else
            _refrUpdated++;
    }

    private static PairResolution ResolvePair<TRecord, TGetter>(
        RecordWorkItem<TRecord, TGetter> item,
        PlacementPair pair)
        where TRecord : class, IMajorRecord, TGetter, IPlaced
        where TGetter : class, IMajorRecordGetter, IPlacedGetter
    {
        PlacementValueResolution<AxisPair?> resolution = ResolveBranchValue<TRecord, TGetter, AxisPair?>(
            item,
            record => record.Placement is { } placement
                ? GetPair(placement, pair)
                : null,
            pair == PlacementPair.Rotation
                ? DisplayPairComparer.Rotation
                : DisplayPairComparer.Position);

        return resolution.Status == PlacementResolutionStatus.Selected &&
            resolution.Value.HasValue
                ? new PairResolution(
                    resolution.Status,
                    resolution.Value.Value,
                    resolution.SourceIndex)
                : new PairResolution(
                    resolution.Status,
                    default,
                    resolution.SourceIndex);
    }

    private static AxisResolution ResolveAxis<TRecord, TGetter>(
        RecordWorkItem<TRecord, TGetter> item,
        PlacementAxis axis)
        where TRecord : class, IMajorRecord, TGetter, IPlaced
        where TGetter : class, IMajorRecordGetter, IPlacedGetter
    {
        PlacementValueResolution<float?> resolution = ResolveBranchValue<TRecord, TGetter, float?>(
            item,
            record => record.Placement is { } placement
                ? GetAxis(placement, axis)
                : null,
            axis == PlacementAxis.RotationZ
                ? DisplayAxisComparer.Rotation
                : DisplayAxisComparer.Position);

        return resolution.Status == PlacementResolutionStatus.Selected &&
            resolution.Value.HasValue
                ? new AxisResolution(
                    resolution.Status,
                    resolution.Value.Value,
                    resolution.SourceIndex)
                : new AxisResolution(
                    resolution.Status,
                    default,
                    resolution.SourceIndex);
    }

    private static PlacementValueResolution<TValue> ResolveBranchValue<
        TRecord, TGetter, TValue>(
        RecordWorkItem<TRecord, TGetter> item,
        Func<TGetter, TValue> read,
        IEqualityComparer<TValue> comparer)
        where TRecord : class, IMajorRecord, TGetter
        where TGetter : class, IMajorRecordGetter
    {
        PluginOverrideGraph graph = item.GetGraph();
        TValue rootValue = read(item.GetRecord(graph.Root.ModKey));
        TValue winnerValue = read(item.Winner);
        if (!comparer.Equals(winnerValue, rootValue))
        {
            return new PlacementValueResolution<TValue>(
                PlacementResolutionStatus.WinnerIsNonDefault,
                winnerValue,
                0);
        }

        // Display precision opens the winner gate only. Source decisions remain
        // exact, including sub-display changes. If the winner carries
        // baseline noise, normalize that same value (including inherited copies)
        // to the origin for branch analysis so it cannot outrank real edits.
        // Do not normalize other near-origin source values.
        IEqualityComparer<TValue> exact = EqualityComparer<TValue>.Default;
        bool normalizeWinner = !exact.Equals(winnerValue, rootValue);
        BranchValueResolution<TValue> resolution = BranchValueResolver.Resolve(
            item,
            plugin =>
            {
                TValue value = read(item.GetRecord(plugin));
                return normalizeWinner && exact.Equals(value, winnerValue)
                    ? rootValue
                    : value;
            },
            exact);

        return resolution.Status == BranchValueResolutionStatus.Selected
            ? new PlacementValueResolution<TValue>(
                PlacementResolutionStatus.Selected,
                resolution.Value,
                resolution.SourceIndex)
            : new PlacementValueResolution<TValue>(
                PlacementResolutionStatus.NoSurvivingBranchValue,
                winnerValue,
                resolution.SourceIndex);
    }

    private static AxisPair GetPair(
        IPlacementGetter placement,
        PlacementPair pair)
    {
        P3Float value = pair == PlacementPair.Position
            ? placement.Position
            : placement.Rotation;

        return new AxisPair(value.X, value.Y);
    }

    private static float GetAxis(
        IPlacementGetter placement,
        PlacementAxis axis) => axis switch
        {
            PlacementAxis.PositionZ => placement.Position.Z,
            PlacementAxis.RotationZ => placement.Rotation.Z,
            _ => throw new ArgumentOutOfRangeException(nameof(axis)),
        };

    private static void LogDecision<TRecord, TGetter>(
        RecordWorkItem<TRecord, TGetter> item,
        bool isActor,
        PairResolution positionPair,
        AxisResolution positionZ,
        PairResolution rotationPair,
        AxisResolution rotationZ)
        where TRecord : class, IMajorRecord, TGetter
        where TGetter : class, IMajorRecordGetter
    {
        string signature = isActor ? "ACHR" : "REFR";
        Console.WriteLine(
            $"{signature} placement decision: {item.Winner.FormKey} " +
            $"winner={item.WinningPlugin}");

        LogUnit(item, "Position X/Y", positionPair.Status,
            positionPair.SourceIndex);
        LogUnit(item, "Position Z", positionZ.Status,
            positionZ.SourceIndex);

        LogUnit(item, "Rotation X/Y", rotationPair.Status,
            rotationPair.SourceIndex);
        LogUnit(item, "Rotation Z", rotationZ.Status,
            rotationZ.SourceIndex);
    }

    private static void LogUnit<TRecord, TGetter>(
        RecordWorkItem<TRecord, TGetter> item,
        string name,
        PlacementResolutionStatus status,
        int sourceIndex)
        where TRecord : class, IMajorRecord, TGetter
        where TGetter : class, IMajorRecordGetter
    {
        string source = sourceIndex >= 0
            ? item.Contexts[sourceIndex].ModKey.ToString()
            : "none";
        Console.WriteLine($"  {name}: {status}; source={source}.");
    }

    private enum PlacementAxis
    {
        PositionZ,
        RotationZ,
    }

    private enum PlacementPair
    {
        Position,
        Rotation,
    }

    private readonly record struct AxisPair(float X, float Y);

    private enum PlacementResolutionStatus
    {
        NoSurvivingBranchValue,
        WinnerIsNonDefault,
        Selected,
    }

    private readonly record struct PlacementValueResolution<TValue>(
        PlacementResolutionStatus Status,
        TValue Value,
        int SourceIndex);

    private readonly record struct PairResolution(
        PlacementResolutionStatus Status,
        AxisPair Value,
        int SourceIndex);

    private readonly record struct AxisResolution(
        PlacementResolutionStatus Status,
        float Value,
        int SourceIndex);
}
