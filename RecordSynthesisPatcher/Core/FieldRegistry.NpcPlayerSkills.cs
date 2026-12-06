using System;
using System.Collections.Generic;
using Mutagen.Bethesda.Skyrim;
using RecordSynthesisPatcher.Settings;

namespace RecordSynthesisPatcher.Core;

public static partial class FieldRegistry
{
    private static void RegisterNpcPlayerSkills(
        ICollection<IFieldBinding> bindings, PatcherSettings settings,
        IReadOnlyList<IForwardingActionModule> forwarders)
    {
        // Resolve every skill separately, not the dictionary as a single value.
        // Preserve unused data and all other winning members of the block.
        foreach (Skill skill in Enum.GetValues<Skill>())
        {
            AddForward<INpc, INpcGetter, byte>(
                bindings, settings.NPC_.PlayerSkillsSkillValues,
                $"NPC_.PlayerSkills.SkillValues.{skill}",
                r => r.PlayerSkills?.SkillValues.TryGetValue(skill, out byte value) == true ? value : (byte)0,
                (r, value) =>
                {
                    r.PlayerSkills ??= new PlayerSkills();
                    r.PlayerSkills.SkillValues[skill] = value;
                },
                _ => false, forwarders);

            AddForward<INpc, INpcGetter, byte>(
                bindings, settings.NPC_.PlayerSkillsSkillOffsets,
                $"NPC_.PlayerSkills.SkillOffsets.{skill}",
                r => r.PlayerSkills?.SkillOffsets.TryGetValue(skill, out byte value) == true ? value : (byte)0,
                (r, value) =>
                {
                    r.PlayerSkills ??= new PlayerSkills();
                    r.PlayerSkills.SkillOffsets[skill] = value;
                },
                _ => false, forwarders);
        }

        AddForward<INpc, INpcGetter, float>(
            bindings, settings.NPC_.PlayerSkillsFarAwayModelDistance, "NPC_.PlayerSkills.FarAwayModelDistance",
            r => r.PlayerSkills?.FarAwayModelDistance ?? 0f,
            (r, value) =>
            {
                r.PlayerSkills ??= new PlayerSkills();
                r.PlayerSkills.FarAwayModelDistance = value;
            },
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, byte>(
            bindings, settings.NPC_.PlayerSkillsGearedUpWeapons, "NPC_.PlayerSkills.GearedUpWeapons",
            r => r.PlayerSkills?.GearedUpWeapons ?? 0,
            (r, value) =>
            {
                r.PlayerSkills ??= new PlayerSkills();
                r.PlayerSkills.GearedUpWeapons = value;
            },
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, ushort>(
            bindings, settings.NPC_.PlayerSkillsHealth, "NPC_.PlayerSkills.Health",
            r => r.PlayerSkills?.Health ?? 0,
            (r, value) =>
            {
                r.PlayerSkills ??= new PlayerSkills();
                r.PlayerSkills.Health = value;
            },
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, ushort>(
            bindings, settings.NPC_.PlayerSkillsMagicka, "NPC_.PlayerSkills.Magicka",
            r => r.PlayerSkills?.Magicka ?? 0,
            (r, value) =>
            {
                r.PlayerSkills ??= new PlayerSkills();
                r.PlayerSkills.Magicka = value;
            },
            _ => false, forwarders);

        AddForward<INpc, INpcGetter, ushort>(
            bindings, settings.NPC_.PlayerSkillsStamina, "NPC_.PlayerSkills.Stamina",
            r => r.PlayerSkills?.Stamina ?? 0,
            (r, value) =>
            {
                r.PlayerSkills ??= new PlayerSkills();
                r.PlayerSkills.Stamina = value;
            },
            _ => false, forwarders);

    }
}
