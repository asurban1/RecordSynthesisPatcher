using System;
using System.Collections.Generic;
using Mutagen.Bethesda.Skyrim;
using RecordSynthesisPatcher.Settings;

namespace RecordSynthesisPatcher.Core;

public static partial class FieldRegistry
{
    private static void RegisterFlagMerging(
        ICollection<IFieldBinding> bindings,
        PatcherSettings settings,
        IReadOnlyList<IFlagMergingActionModule> mergers)
    {
        AddFlagMerge<ICell, ICellGetter>(
            bindings,
            settings.CELL.FlagsMerge,
            "CELL.Flags",
            record => (ulong)record.Flags,
            (record, value) => record.Flags = (Cell.Flag)value,
            // Interior/exterior is structural, not an independent mergeable
            // flag. Preserve the winner's classification and CELL hierarchy.
            // Merging an older removal here can turn a valid interior winner
            // into an exterior-flagged record inside an interior CELL group.
            EnumMask<Cell.Flag>() & ~(ulong)Cell.Flag.IsInteriorCell,
            mergers);

        AddFlagMerge<INpc, INpcGetter>(
            bindings,
            settings.NPC_.ConfigurationFlagsMerge,
            "NPC_.Configuration.Flags",
            record => (ulong)record.Configuration.Flags,
            (record, value) =>
                record.Configuration.Flags = (NpcConfiguration.Flag)value,
            settings.MergeSafety.PreserveWinningNpcAppearance
                ? EnumMask<NpcConfiguration.Flag>() & ~(ulong)NpcConfiguration.Flag.Female
                : EnumMask<NpcConfiguration.Flag>(),
            mergers);

        AddFlagMerge<INpc, INpcGetter>(
            bindings, settings.NPC_.ConfigurationTemplateFlagsMerge,
            "NPC_.Configuration.TemplateFlags",
            record => (ulong)record.Configuration.TemplateFlags,
            (record, value) => record.Configuration.TemplateFlags = (NpcConfiguration.TemplateFlag)value,
            settings.MergeSafety.PreserveWinningNpcAppearance
                ? EnumMask<NpcConfiguration.TemplateFlag>() & ~(ulong)NpcConfiguration.TemplateFlag.Traits
                : EnumMask<NpcConfiguration.TemplateFlag>(), mergers);

        RegisterBipedBodyTemplateFlags(bindings, settings, mergers);
    }

    private static ulong EnumMask<TEnum>() where TEnum : struct, Enum
    {
        ulong mask = 0;
        foreach (TEnum value in Enum.GetValues<TEnum>())
            mask |= Convert.ToUInt64(value);
        return mask;
    }
}
