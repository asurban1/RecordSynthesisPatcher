using System.Collections.Generic;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Skyrim;
using RecordSynthesisPatcher.Settings;

namespace RecordSynthesisPatcher.Core;

public static partial class FieldRegistry
{
    private static void RegisterNpcAiData(
        ICollection<IFieldBinding> bindings, PatcherSettings settings,
        IReadOnlyList<IForwardingActionModule> forwarders)
    {
        AddForward<INpc, INpcGetter, Aggression>(
            bindings, settings.NPC_.AIDataAggression, "NPC_.AIData.Aggression",
            r => r.AIData.Aggression, (r, value) => r.AIData.Aggression = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, bool>(
            bindings, settings.NPC_.AIDataAggroRadiusBehavior, "NPC_.AIData.AggroRadiusBehavior",
            r => r.AIData.AggroRadiusBehavior, (r, value) => r.AIData.AggroRadiusBehavior = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, Assistance>(
            bindings, settings.NPC_.AIDataAssistance, "NPC_.AIData.Assistance",
            r => r.AIData.Assistance, (r, value) => r.AIData.Assistance = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, uint>(
            bindings, settings.NPC_.AIDataAttack, "NPC_.AIData.Attack",
            r => r.AIData.Attack, (r, value) => r.AIData.Attack = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, Confidence>(
            bindings, settings.NPC_.AIDataConfidence, "NPC_.AIData.Confidence",
            r => r.AIData.Confidence, (r, value) => r.AIData.Confidence = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, byte>(
            bindings, settings.NPC_.AIDataEnergyLevel, "NPC_.AIData.EnergyLevel",
            r => r.AIData.EnergyLevel, (r, value) => r.AIData.EnergyLevel = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, Mood>(
            bindings, settings.NPC_.AIDataMood, "NPC_.AIData.Mood",
            r => r.AIData.Mood, (r, value) => r.AIData.Mood = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, Responsibility>(
            bindings, settings.NPC_.AIDataMorality, "NPC_.AIData.Responsibility",
            r => r.AIData.Responsibility, (r, value) => r.AIData.Responsibility = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, uint>(
            bindings, settings.NPC_.AIDataWarn, "NPC_.AIData.Warn",
            r => r.AIData.Warn, (r, value) => r.AIData.Warn = value,
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, uint>(
            bindings, settings.NPC_.AIDataWarnOrAttack, "NPC_.AIData.WarnOrAttack",
            r => r.AIData.WarnOrAttack, (r, value) => r.AIData.WarnOrAttack = value,
            _ => false, forwarders);

        if (!settings.NPC_.InheritsSoundsFrom)
            return;

        // CSCR and explicit sound lists are alternative representations.
        // Do not replace an explicit winning list or interpret one as a clear.
        var field = new ForwardField<INpc, INpcGetter, NpcSoundInheritance>(
            "NPC_.InheritsSoundsFrom",
            r => new NpcSoundInheritance(r.Sound is INpcSoundTypesGetter,
                (r.Sound as INpcInheritSoundGetter)?.InheritsSoundsFrom.FormKey ?? FormKey.Null),
            (r, value) =>
            {
                var sound = new NpcInheritSound();
                sound.InheritsSoundsFrom.SetTo(value.Reference);
                r.Sound = sound;
            },
            _ => false, null, value => !value.HasExplicitSounds);
        foreach (var forwarder in forwarders)
        {
            bindings.Add(new FieldBinding<INpc, INpcGetter>(
                forwarder, field.Name, item =>
                {
                    if (item.Winner.Sound is not INpcSoundTypesGetter)
                        forwarder.Process(item, field);
                }));
        }
    }

    private readonly record struct NpcSoundInheritance(bool HasExplicitSounds, FormKey Reference);
}
