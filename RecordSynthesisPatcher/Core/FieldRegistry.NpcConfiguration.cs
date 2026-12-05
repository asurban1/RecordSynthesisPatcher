using System;
using System.Collections.Generic;
using Mutagen.Bethesda.Skyrim;
using RecordSynthesisPatcher.Settings;

namespace RecordSynthesisPatcher.Core;

public static partial class FieldRegistry
{
    private static void RegisterNpcConfiguration(
        ICollection<IFieldBinding> bindings, PatcherSettings settings,
        IReadOnlyList<IForwardingActionModule> forwarders)
    {
        AddForward<INpc, INpcGetter, short>(
            bindings, settings.NPC_.ConfigurationBleedoutOverride, "NPC_.Configuration.BleedoutOverride",
            r => r.Configuration.BleedoutOverride, (r, value) => r.Configuration.BleedoutOverride = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, short>(
            bindings, settings.NPC_.ConfigurationCalcMaxLevel, "NPC_.Configuration.CalcMaxLevel",
            r => r.Configuration.CalcMaxLevel, (r, value) => r.Configuration.CalcMaxLevel = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, short>(
            bindings, settings.NPC_.ConfigurationCalcMinLevel, "NPC_.Configuration.CalcMinLevel",
            r => r.Configuration.CalcMinLevel, (r, value) => r.Configuration.CalcMinLevel = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, short>(
            bindings, settings.NPC_.ConfigurationDispositionBase, "NPC_.Configuration.DispositionBase",
            r => r.Configuration.DispositionBase, (r, value) => r.Configuration.DispositionBase = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, short>(
            bindings, settings.NPC_.ConfigurationHealthOffset, "NPC_.Configuration.HealthOffset",
            r => r.Configuration.HealthOffset, (r, value) => r.Configuration.HealthOffset = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, short>(
            bindings, settings.NPC_.ConfigurationMagickaOffset, "NPC_.Configuration.MagickaOffset",
            r => r.Configuration.MagickaOffset, (r, value) => r.Configuration.MagickaOffset = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, short>(
            bindings, settings.NPC_.ConfigurationSpeedMultiplier, "NPC_.Configuration.SpeedMultiplier",
            r => r.Configuration.SpeedMultiplier, (r, value) => r.Configuration.SpeedMultiplier = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, short>(
            bindings, settings.NPC_.ConfigurationStaminaOffset, "NPC_.Configuration.StaminaOffset",
            r => r.Configuration.StaminaOffset, (r, value) => r.Configuration.StaminaOffset = value,
            _ => false, forwarders);

        // The level's type carries the PC-level-multiplier mode. Copy both
        // together, without replacing any other ACBS members.
        AddForward<INpc, INpcGetter, IANpcLevelGetter>(
            bindings, settings.NPC_.ConfigurationLevel, "NPC_.Configuration.Level",
            r => r.Configuration.Level,
            (r, value) => r.Configuration.Level = value switch
            {
                INpcLevelGetter fixedLevel => new NpcLevel { Level = fixedLevel.Level },
                IPcLevelMultGetter scaled => new PcLevelMult { LevelMult = scaled.LevelMult },
                _ => throw new InvalidOperationException("Unsupported NPC level representation.")
            },
            _ => false, forwarders, NpcConfigurationLevelComparer.Instance);
    }
}

internal sealed class NpcConfigurationLevelComparer : IEqualityComparer<IANpcLevelGetter>
{
    public static readonly NpcConfigurationLevelComparer Instance = new();

    public bool Equals(IANpcLevelGetter? left, IANpcLevelGetter? right) => (left, right) switch
    {
        (INpcLevelGetter a, INpcLevelGetter b) => a.Level == b.Level,
        (IPcLevelMultGetter a, IPcLevelMultGetter b) => a.LevelMult.Equals(b.LevelMult),
        _ => ReferenceEquals(left, right)
    };

    public int GetHashCode(IANpcLevelGetter value) => value switch
    {
        INpcLevelGetter fixedLevel => HashCode.Combine(0, fixedLevel.Level),
        IPcLevelMultGetter scaled => HashCode.Combine(1, scaled.LevelMult),
        _ => 0
    };
}
