using System;
using System.Linq;
using RecordSynthesisPatcher.Settings;

namespace RecordSynthesisPatcher.Core;

public static class MergeSafetyPolicy
{
    public static bool PreserveWinner(string field, MergeSafetySettings settings)
    {
        if (settings.ResolvedFields.Any(f => string.Equals(f, field, StringComparison.OrdinalIgnoreCase)))
            return true;
        if (settings.PreserveWinningNpcAppearance && field is
            "NPC_.HeadParts" or "NPC_.HairColor" or "NPC_.HeadTexture" or
            "NPC_.TextureLighting" or "NPC_.Race" or "NPC_.Weight" or "NPC_.WornArmor" or "NPC_.Template")
            return true;
        if (settings.PreserveWinningArmorArmature &&
            (field is "ARMO.Armature" or "ARMO.Race" or "ARMO.TemplateArmor" ||
             field.StartsWith("ARMO.BipedBodyTemplate.", StringComparison.Ordinal)))
            return true;
        return (settings.PreserveWinningOutfit && field == "OTFT.Items") ||
               (settings.PreserveWinningRecipeIngredients && field == "COBJ.Items") ||
               (settings.PreserveWinningDialogueResponses && field == "INFO.ResponseData");
    }
}
