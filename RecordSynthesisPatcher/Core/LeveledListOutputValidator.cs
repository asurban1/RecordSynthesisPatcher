using System;
using System.Collections.Generic;
using Mutagen.Bethesda.Plugins.Records;
using Mutagen.Bethesda.Skyrim;

namespace RecordSynthesisPatcher.Core;

public static class LeveledListOutputValidator
{
    public static void Validate(ISkyrimModGetter patch)
    {
        var errors = new List<string>();
        foreach (var record in patch.EnumerateMajorRecords())
        {
            int count = record switch
            {
                ILeveledItemGetter list => list.Entries?.Count ?? 0,
                ILeveledNpcGetter list => list.Entries?.Count ?? 0,
                ILeveledSpellGetter list => list.Entries?.Count ?? 0,
                _ => 0
            };
            if (count > byte.MaxValue)
                errors.Add($"{record.FormKey} ({record.EditorID ?? "no EditorID"}): {count} entries");
        }
        if (errors.Count > 0)
            throw new InvalidOperationException("Unsafe leveled-list output (maximum 255 entries):\n" +
                string.Join("\n", errors) + "\nRSP stopped before writing output. No entries were truncated. " +
                "Resolve the source/merged lists or disable their merging; seeded lists are checked too. " +
                "Existing output files are stale and have not been validated by this run.");
    }
}
