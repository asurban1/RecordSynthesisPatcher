using System;
using System.Collections.Generic;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Records;
using RecordSynthesisPatcher.Core;

namespace RecordSynthesisPatcher.Modules;

// Reconciles collection presence decisions keyed by FormKey. Additions and
// removals are treated symmetrically; the highest-priority plugin that
// explicitly changed a key relative to its parent branch decides its state.
public sealed class MergerModule : PatcherModule, IMergingActionModule
{
    private readonly Dictionary<string, FieldTotals> _totalsByField =
        new(StringComparer.Ordinal);

    public override string Name => "Merge configured record collections";
    public override int Order => 200;

    public void Process<TRecord, TGetter, TEntry>(
        RecordWorkItem<TRecord, TGetter> item,
        MergeField<TRecord, TGetter, TEntry> field)
        where TRecord : class, IMajorRecord, TGetter
        where TGetter : class, IMajorRecordGetter
    {
        MergeChanges<TEntry>? changes = CollectChanges(item, field);
        if (changes is null)
            return;

        TRecord patchRecord = item.GetOrAddOverride();
        field.Clear(patchRecord);

        // Rebuild from the winner so its order and entry payloads remain
        // authoritative, excluding only explicit removal decisions.
        if (field.Read(item.Winner) is { } winningEntries)
        {
            Dictionary<object, int>? occurrences = field.PreserveMultiplicity
                ? new Dictionary<object, int>()
                : null;

            foreach (TEntry entry in winningEntries)
            {
                object? key = field.GetKey(entry);
                if (!field.IsValidKey(key))
                {
                    field.Add(patchRecord, entry);
                    continue;
                }
                object resolutionKey = GetResolutionKey(key!, occurrences);
                if (!changes.Removals.Contains(resolutionKey))
                    field.Add(patchRecord, changes.Replacements.TryGetValue(resolutionKey, out TEntry? replacement)
                        ? replacement : entry);
            }
        }

        // Independent additions follow winner entries in descending plugin
        // priority, retaining their order inside each source plugin.
        foreach (Addition<TEntry> addition in changes.Additions)
            field.Add(patchRecord, addition.Entry);

        if (!_totalsByField.TryGetValue(field.Name, out FieldTotals? totals))
        {
            totals = new FieldTotals();
            _totalsByField.Add(field.Name, totals);
        }

        totals.UpdatedRecords++;
        totals.AddedEntries += changes.Additions.Count;
        totals.RemovedEntries += changes.Removals.Count;
        totals.UpdatedQuantities += changes.Replacements.Count;

        LogChanges(
            item, field.Name,
            changes.Additions.Count, changes.Removals.Count, changes.Replacements.Count);
    }

    public override void Complete(PatcherServices services)
    {
        if (_totalsByField.Count == 0)
            Console.WriteLine("Merging: no collection changes were needed.");

        foreach (var entry in _totalsByField)
        {
            Console.WriteLine(
                $"{entry.Key}: {entry.Value.UpdatedRecords:N0} records updated, " +
                $"{entry.Value.AddedEntries:N0} entries added, " +
                $"{entry.Value.RemovedEntries:N0} entries removed, " +
                $"{entry.Value.UpdatedQuantities:N0} quantities updated.");
        }
    }

    private static MergeChanges<TEntry>? CollectChanges<TRecord, TGetter, TEntry>(
        RecordWorkItem<TRecord, TGetter> item,
        MergeField<TRecord, TGetter, TEntry> field)
        where TRecord : class, IMajorRecord, TGetter
        where TGetter : class, IMajorRecordGetter
    {
        // Branch reconciliation needs three versions. A sole container override
        // is handled by the agreement check below, not unioned with its origin.
        if (item.Contexts.Count < (field.UnionContents ? 2 : 3))
            return null;

        var entriesByPlugin = new Dictionary<ModKey, EntryMap<TEntry>>();
        var allKeys = new HashSet<object>();

        foreach (var context in item.Contexts)
        {
            var map = new Dictionary<object, OrderedEntry<TEntry>>();
            Dictionary<object, int>? occurrences = field.PreserveMultiplicity
                ? new Dictionary<object, int>()
                : null;

            if (field.Read(context.Record) is { } entries)
            {
                for (int index = 0; index < entries.Count; index++)
                {
                    TEntry entry = entries[index];
                    object? key = field.GetKey(entry);
                    if (!field.IsValidKey(key))
                        continue;

                    object resolutionKey = GetResolutionKey(
                        key!, occurrences);

                    // Ordinary collections retain their historical presence
                    // behavior. Multiplicity-aware fields assign each repeated
                    // base key its own occurrence so additions and removals can
                    // be resolved independently.
                    map.TryAdd(
                        resolutionKey,
                        new OrderedEntry<TEntry>(entry, index));
                    allKeys.Add(resolutionKey);
                }
            }

            entriesByPlugin.Add(context.ModKey, new EntryMap<TEntry>(map));
        }

        // If every override agrees, there is no inventory disagreement to
        // reconcile. Preserve the winner, including deliberate substitutions
        // and removals, rather than resurrecting the origin's old contents.
        // Compare multisets: ordering is irrelevant, quantities and duplicate
        // counts are not. This rule is independent of record/plugin identity.
        if (field.UnionContents)
        {
            var winningContents = Contents(entriesByPlugin[item.WinningPlugin]);
            bool agreed = true;
            for (int index = 1; index < item.Contexts.Count - 1; index++)
            {
                var contents = Contents(entriesByPlugin[item.Contexts[index].ModKey]);
                if (contents.Count != winningContents.Count)
                {
                    agreed = false;
                    break;
                }
                foreach (var entry in contents)
                {
                    if (!winningContents.TryGetValue(entry.Key, out int count) || count != entry.Value)
                    {
                        agreed = false;
                        break;
                    }
                }
                if (!agreed)
                    break;
            }
            if (agreed)
                return null;
        }

        Dictionary<(object Key, int Quantity), int> Contents(EntryMap<TEntry> map)
        {
            var contents = new Dictionary<(object Key, int Quantity), int>();
            foreach (var entry in map.Entries.Values)
            {
                var key = (field.GetKey(entry.Entry)!, field.GetQuantity?.Invoke(entry.Entry) ?? 0);
                contents.TryGetValue(key, out int count);
                contents[key] = count + 1;
            }
            return contents;
        }

        var removals = new HashSet<object>();
        var additions = new List<Addition<TEntry>>();
        var replacements = new Dictionary<object, TEntry>();

        foreach (object key in allKeys)
        {
            BranchValueResolution<EntryState> resolution =
                BranchValueResolver.Resolve(
                    item.GetResolutionTopology(),
                    plugin => entriesByPlugin[plugin].Entries.TryGetValue(key, out var entry)
                        ? new EntryState(true, field.GetQuantity?.Invoke(entry.Entry) ?? 0)
                        : default,
                    EqualityComparer<EntryState>.Default,
                    field.UnionContents ? state => state.Present : null);

            // Container contents are additive across all overrides, including
            // the origin. Absence never removes an occurrence. Keep quantity
            // decisions where available; otherwise recover the highest-priority
            // copy of the occurrence, retaining its complete entry payload.
            if (field.UnionContents &&
                !entriesByPlugin[item.WinningPlugin].Entries.ContainsKey(key) &&
                resolution.Status != BranchValueResolutionStatus.Selected)
            {
                for (int index = 0; index < item.Contexts.Count; index++)
                {
                    if (!entriesByPlugin[item.Contexts[index].ModKey].Entries.TryGetValue(key, out var present))
                        continue;
                    resolution = new BranchValueResolution<EntryState>(
                        BranchValueResolutionStatus.Selected,
                        new EntryState(true, field.GetQuantity?.Invoke(present.Entry) ?? 0),
                        index, index);
                    break;
                }
            }

            if (resolution.Status != BranchValueResolutionStatus.Selected)
                continue;

            if (resolution.Value.Present)
            {
                ModKey sourcePlugin =
                    item.Contexts[resolution.SourceIndex].ModKey;
                if (!entriesByPlugin[sourcePlugin].Entries.TryGetValue(
                        key, out OrderedEntry<TEntry>? sourceEntry))
                {
                    continue;
                }

                if (field.WithQuantity is not null &&
                    entriesByPlugin[item.WinningPlugin].Entries.TryGetValue(key, out var winningEntry))
                {
                    // Update count only; preserve the winning occurrence's
                    // ownership/extra data and position in the list.
                    replacements[key] = field.WithQuantity(winningEntry.Entry, resolution.Value.Quantity);
                    continue;
                }

                additions.Add(new Addition<TEntry>(
                    sourceEntry.Entry,
                    resolution.SourceIndex,
                    sourceEntry.Order));
            }
            else
            {
                removals.Add(key);
            }
        }

        if (additions.Count == 0 && removals.Count == 0 && replacements.Count == 0)
            return null;

        additions.Sort(static (left, right) =>
        {
            int priority = left.SourceIndex.CompareTo(right.SourceIndex);
            return priority != 0
                ? priority
                : left.SourceOrder.CompareTo(right.SourceOrder);
        });

        return new MergeChanges<TEntry>(additions, removals, replacements);
    }

    private static object GetResolutionKey(
        object baseKey,
        Dictionary<object, int>? occurrences)
    {
        if (occurrences is null)
            return baseKey;

        occurrences.TryGetValue(baseKey, out int occurrence);
        occurrences[baseKey] = occurrence + 1;
        return new EntryOccurrenceKey(baseKey, occurrence);
    }

    private static void LogChanges<TRecord, TGetter>(
        RecordWorkItem<TRecord, TGetter> item,
        string field,
        int additions,
        int removals,
        int quantities)
        where TRecord : class, IMajorRecord, TGetter
        where TGetter : class, IMajorRecordGetter
    {
        if (!item.Services.VerboseRecordLogging)
            return;

        Console.WriteLine(
            $"{field}: {item.Winner.FormKey} " +
            $"winner={item.WinningPlugin} " +
            $"added={additions:N0} removed={removals:N0} quantities={quantities:N0}");
    }

    private sealed record EntryMap<TEntry>(
        Dictionary<object, OrderedEntry<TEntry>> Entries);

    private sealed record OrderedEntry<TEntry>(TEntry Entry, int Order);

    private readonly record struct EntryOccurrenceKey(
        object BaseKey,
        int Occurrence);

    private sealed record Addition<TEntry>(
        TEntry Entry,
        int SourceIndex,
        int SourceOrder);

    private sealed record MergeChanges<TEntry>(
        List<Addition<TEntry>> Additions,
        HashSet<object> Removals,
        Dictionary<object, TEntry> Replacements);

    private readonly record struct EntryState(bool Present, int Quantity);

    private sealed class FieldTotals
    {
        public int UpdatedRecords { get; set; }
        public int AddedEntries { get; set; }
        public int RemovedEntries { get; set; }
        public int UpdatedQuantities { get; set; }
    }
}
