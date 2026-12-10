using System.Collections.Generic;

namespace RecordSynthesisPatcher.Settings;

// Additional checks and selective keyword handling. Ordinary field switches
// remain the sole control for enabling forwarding and collection merging.
public sealed class MergeSafetySettings
{
    public bool WarnOnNovelWaterCombination = true;

    // Naming conventions, not a claim that every keyword is exclusive. The
    // winner's ENTIRE family is retained, including deliberate multi-material sets.
    // Remove a prefix to opt that family back into ordinary branch merging.
    public List<string> WinningKeywordFamilyPrefixes = new() { "ArmorMaterial", "WeapMaterial" };
}
