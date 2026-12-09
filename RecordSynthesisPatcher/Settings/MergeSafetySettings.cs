using System.Collections.Generic;

namespace RecordSynthesisPatcher.Settings;

// Applied after field registration, so existing saved Merge=true settings also
// receive the conservative defaults. These are field policies, not record exceptions.
public sealed class MergeSafetySettings
{
    public bool PreserveWinningNpcAppearance = true;
    public bool PreserveWinningArmorArmature = true;
    public bool PreserveWinningOutfit = true;
    public bool PreserveWinningRecipeIngredients = true;
    public bool PreserveWinningDialogueResponses = true;
    public bool WarnOnNovelWaterCombination = true;

    // Explicit authority for any registered field, even when it equals origin.
    // Exact registry field names; no plugin or FormID matching.
    public List<string> ResolvedFields = new();

    // Naming conventions, not a claim that every keyword is exclusive. The
    // winner's ENTIRE family is retained, including deliberate multi-material sets.
    // Remove a prefix to opt that family back into ordinary branch merging.
    public List<string> WinningKeywordFamilyPrefixes = new() { "ArmorMaterial", "WeapMaterial" };
}
