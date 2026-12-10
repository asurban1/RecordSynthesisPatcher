using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Mutagen.Bethesda.Plugins;
using Mutagen.Bethesda.Plugins.Cache;
using Mutagen.Bethesda.Skyrim;

namespace RecordSynthesisPatcher.Core;

// Full runtime IDs use separate full/light plugin indexes, not the master's
// local serialization index. Resolve once to stable keys for the engine gate.
public sealed class FormIdBlacklist
{
    private readonly Dictionary<FormKey, uint> _matches = new();
    private readonly HashSet<FormKey> _loggedSkips = new();

    public FormIdBlacklist(IEnumerable<string>? entries, ILinkCache<ISkyrimMod, ISkyrimModGetter> cache)
    {
        var tokens = (entries ?? Array.Empty<string>())
            .SelectMany(entry => (entry ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToArray();
        if (tokens.Length == 0) return;

        var full = cache.ListedOrder.Where(mod => !mod.IsSmallMaster).Select(mod => mod.ModKey).ToArray();
        var light = cache.ListedOrder.Where(mod => mod.IsSmallMaster).Select(mod => mod.ModKey).ToArray();
        if (full.Length > 254 || light.Length > 4096)
            throw new InvalidOperationException("Cannot resolve FormID blacklist: input load order exceeds Skyrim's full/light plugin index capacity.");

        Console.WriteLine("FormID blacklist: resolving against this run's input load order. Recheck IDs after load-order changes.");
        var seen = new HashSet<uint>();
        foreach (string token in tokens)
        {
            string hex = token.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? token[2..] : token;
            if (hex.Length != 8 || !uint.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out uint id) ||
                id == 0 || (id >> 24) == 0xFF)
            {
                Console.WriteLine($"WARNING blacklist invalid entry '{token}': expected eight hexadecimal digits for a plugin record (not a dynamic FF ID).");
                continue;
            }
            if (!seen.Add(id)) continue;
            bool small = (id >> 24) == 0xFE;
            uint index = small ? (id >> 12) & 0xFFF : id >> 24;
            var plugins = small ? light : full;
            if (index >= plugins.Length)
            {
                Console.WriteLine($"WARNING blacklist unmatched FormID={id:X8}: plugin index is not loaded.");
                continue;
            }
            var key = new FormKey(plugins[index], id & (small ? 0xFFFu : 0xFFFFFFu));
            if (!cache.TryResolve<ISkyrimMajorRecordGetter>(key, out var record))
            {
                Console.WriteLine($"WARNING blacklist unmatched FormID={id:X8}: {key} is not in the input records.");
                continue;
            }
            _matches.Add(key, id);
            Console.WriteLine($"BLACKLIST matched FormID={id:X8} record={key} EditorID={record.EditorID ?? "<none>"}. RSP processing disabled for this record.");
        }
    }

    public bool ShouldSkip(FormKey key)
    {
        if (!_matches.TryGetValue(key, out uint id)) return false;
        if (_loggedSkips.Add(key))
            Console.WriteLine($"SKIPPED blacklist: FormID={id:X8} record={key}; all RSP actions and finalizers skipped.");
        return true;
    }
}
