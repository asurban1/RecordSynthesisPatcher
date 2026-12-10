# Record Synthesis Patcher

Record Synthesis Patcher is a configurable conflict-resolution patcher for Skyrim Special Edition and Anniversary Edition. It lets you choose individual record fields to forward or merge, then creates a patch based on your current load order.

The patcher is designed for users who want precise control without maintaining the same conflict resolutions manually in xEdit after every load-order change.

## Minimum requirements

- Windows 10 or Windows 11, 64-bit
- Skyrim Special Edition or Anniversary Edition
- [Synthesis](https://mutagen-modding.github.io/Synthesis/) 0.36.5 or newer
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), x64
- An internet connection for the initial Git download and build

Visual Studio is **not** required. Synthesis downloads and compiles the patcher from Git.

## Installation

1. Install and open Synthesis.
2. Select or create a Skyrim Special Edition pipeline.
3. Add a patcher from a Git repository.
4. Enter this repository URL:

   `https://github.com/asurban1/RecordSynthesisPatcher`

5. Select the `main` branch if Synthesis asks for a branch.
6. Open the patcher's settings and enable the fields you want it to process.
7. Run the Synthesis pipeline after your load order is finalized.

No manual download, Visual Studio project setup, or compilation is necessary.

## What it does

- Forwards a selected field only when the winning override carries the
  inherited/original value while a different value still survives on an
  independent conflict branch.
- Merges supported collections such as keywords, leveled entries, linked references, and region data.
- Handles supported record flags bit by bit so additions and removals can both be preserved.
- Preserves the winning CELL's structural interior/exterior flag instead of merging it.
- Treats blank and null values as real values instead of assuming they are defaults.
- Respects intentional changes and removals made by descendant plugins.
- Registers compatible fields across every supported record type that exposes them.

### FormID blacklist

**General → FormID Blacklist** is an empty-by-default text list. Enter full
eight-digit hexadecimal FormIDs as shown in xEdit, without plugin names:

```text
000D9F89
0003FFFE
FE03C8A6
```

Add one ID per list entry; pasted whitespace/newline-separated IDs also work.
Upper/lowercase and an optional `0x` prefix are accepted. Duplicate IDs are
processed once. Invalid IDs (including null and dynamic `FF` IDs) and unmatched
IDs generate warnings rather than blocking unrelated records.

IDs are resolved against **this run's input load order**, with separate full
and light-plugin indexes. If the input order differs from xEdit's loaded order,
or you reorder plugins, an ID can identify a different record. Check the
`BLACKLIST matched` lines: they show the supplied full ID, resolved origin
plugin/record, and EditorID. `SKIPPED blacklist` logs actual processing skips;
neither message requires verbose logging.

Matching records bypass all RSP field actions and record finalizers. Other
records still process, including records that reference a blacklisted record.
The blacklist does not delete or undo records supplied by an earlier patcher or
seed plugin, and does not bypass final output validation. Parent records may
still be copied as structural context when patching their children. The list
is separate for each RSP configuration (for example INNER and OUTER).

### Field settings and additional safeguards

The original field checkboxes control forwarding and merging. There are no
`PreserveWinning...` overrides or `ResolvedFields` vetoes. Obsolete values for
those removed settings in saved JSON are ignored; enabled field options work
again. RSP does not automatically uncheck any saved options.

To preserve the winning source's complete choices, uncheck these options:

- NPC_: **Head Parts — Merge**. Also review appearance forwarding (hair color,
  head texture, texture lighting, race, weight, worn armor, template) and
  Configuration Flags/Template Flags merging if preserving an appearance set.
- ARMO: **Armature — Merge**. Also review body-slot/type, race, and template
  armor options if keeping them coherent with that armature list.
- OTFT: **Items — Merge** to avoid combining replacement outfits.
- COBJ: **Items — Merge** to avoid combining alternative recipe ingredients.
- INFO: **Response Data** to retain the winning shared-response link.

These features remain available when checked. Containers still merge independent
additions and respect branch removals and quantities. RSP does not select or
generate FaceGen assets; meshes/textures must match the chosen NPC appearance.

Dialogue validation remains active: if RSP removes a winning INFO's last response
path (both the shared-response link and local responses are absent afterward),
it stops before writing output. Intentionally empty winning INFOs remain valid.
Response Data forwarding is still allowed when a local response remains.

**MergeSafety** retains the additional keyword-family and water-warning settings:

`WinningKeywordFamilyPrefixes` defaults to the naming conventions `ArmorMaterial`
and `WeapMaterial`. Keywords matching these configurable, case-insensitive
prefixes retain the winner's entire family; unrelated keywords still merge.
This includes preserving multiple materials deliberately present in the winner.
Remove a prefix to allow ordinary merging for that family, or add a convention
used by other mods. Unresolved keywords and keywords outside these conventions
are not classified automatically. There are no record IDs or plugin-name rules.

LVLI, LVLN, and LVSP entry merges are staged before changing the output. If the
result would exceed 255 entries, RSP skips that record's **entries merge** and
keeps the winning entries intact. Other fields and other lists still process.
Each skip always logs `SKIPPED overflow merge`, the FormID with origin plugin,
EditorID, proposed count, winning count, and winning plugin, even without verbose
logging. No entries are truncated and no sublists are generated.

Every emitted/seeded leveled list is also checked before output is written.
Already oversized winning/seeded output still aborts with record identities and
counts: skipping a merge cannot repair an invalid source list. This validates
output, not every untouched input plugin. A failed
run does not remove older output files: do not mistake those for a successful
new patch.

`WarnOnNovelWaterCombination` reports synthesized CELL water flag/height/type
combinations absent from all full source versions. Partial Forms cannot justify
a combination. These are review warnings, not proof of an error, and are not
automatically repaired.

Regression checks:

```powershell
dotnet run --project tests/MergeSafetyRegression/MergeSafetyRegression.csproj
dotnet run --project tests/ContainerMergeRegression/ContainerMergeRegression.csproj
dotnet run --project tests/PartialCellRegression/PartialCellRegression.csproj
dotnet run --project tests/BlacklistRegression/BlacklistRegression.csproj
```

### Ordinary forwarding behavior

Forwarding is deliberately narrow: it repairs a field that was reset to its
inherited baseline by the winning record. For example, if one plugin changes a
field from the original value and a later, independent plugin wins the record
while retaining the original value for that field, RSP forwards the surviving
change. If the winning plugin supplies its own changed value, RSP leaves that
winning value in place.

In this description, *default* means the value inherited from the record's
origin or parent branch. It does not mean a C# data-type default. A blank,
`null`, zero, `false`, or other apparently empty value remains meaningful when
a plugin deliberately changed the field to that value.

Fields are organized alphabetically by record type and field name. Merge
options are marked with **— [ MERGE ]** in the settings.

REFR map markers expose separate **Map Marker Name**, **Map Marker Type**, and
**Map Marker Flags — [ MERGE ]** options. Name and type follow the usual forwarding
rules independently; map flags merge bit by bit. Changing one marker field does
not replace the other marker fields. All three options are disabled by default.

WEAP Critical Data provides independent forwarding options for **Damage**,
**% Mult**, **On Death**, and **Effect**. Zero damage, a false On Death value,
and a null effect are meaningful changes. Each option preserves the other
critical-data members and is disabled by default.

WEAP Game Data provides independent forwarding options for **Value**, **Weight**,
and **Damage** (base weapon damage, not Critical Data damage). Each field follows
the usual forwarding rules, including meaningful zero values, while preserving
changed winning values in the other fields. All three options default to off.

## Configuration

NPC_ DNAM (Player Skills) supports all 18 Skill Values and all 18 Skill Offsets
through two options, each resolving every skill independently. These complement
the existing Health, Magicka, Stamina, Far Away Model Distance, and Geared Up
Weapons options. Zero is a meaningful source edit; changed winning skills are
preserved. Skill Values and Skill Offsets default to off. Unused DNAM bytes and
unselected fields remain unchanged. Archery corresponds to xEdit's Marksman,
and Speech corresponds to Speechcraft.

CONT Items, NPC_ Items, and COBJ recipe Items merge quantities as well as
presence. Repeated copies of an item are matched by occurrence order within
each plugin; each occurrence's quantity resolves through the branch rules.
A quantity change replaces that occurrence's count rather than adding the old
and new quantities together. Separate duplicate occurrences remain separate.
Quantity replacements retain the winning entry's other data and list position;
new entries copy their source data. These use the existing Items Merge options.

CELL scalar forwarding and flag merging exclude overrides marked Partial Form
from their decision graph. Omitted partial-record data cannot act as a flag
removal or contribute values such as zero water height. Full overrides retain
normal branch rules, including ancestry through excluded partial overrides.
If the winning CELL itself is partial, these actions skip it rather than
populate missing data. This does not remove partial records from input plugins
or change placed-reference processing. Run the synthetic regression checks with
`dotnet run --project tests/PartialCellRegression/PartialCellRegression.csproj`.

CONT Items first checks whether all overrides agree on their contents, ignoring
list order but comparing item identities, quantities, and duplicate counts.
When they agree (including a sole override), the winning contents are retained:
replaced or removed original items are not restored. This applies to every
container without hardcoded record or plugin identities.

When override inventories disagree, CONT Items resolves each item occurrence
through the plugin master graph. Removing an inherited item is a removal
decision; merely lacking another independent plugin's addition is not.
Surviving additions from independent branches are combined, but removed original
items and additions subsequently removed by their own descendants are not
unconditionally restored. Conflicting removal/quantity decisions follow the
existing branch priority rules, using the plugin that actually made the change.
Duplicate occurrences and their quantities remain independently tracked; shared
copies are not summed across plugins. NPC_ and COBJ behavior is unchanged.

LVLI entry merging preserves duplicate occurrences, including extra copies
added by independent plugins. Shared copies are not summed across plugins:
each occurrence is resolved through the existing branch rules. Winning order
and entry data are retained, surviving extra occurrences are appended, and
descendant removals remain respected. This uses the existing Entries Merge
option; LVLN and LVSP behavior is unchanged.

REFR/ACHR winner eligibility compares positions rounded to six decimal places
and rotations converted from radians to degrees, normalized to [0, 360), and
rounded to four decimal places. Rounded 360 degrees compares equal to zero.
This display-precision comparison replaces the previous rotation
tolerance and exact position gate. Source changes are compared exactly, so
even tiny edits can forward. For branch analysis, a noisy original-valued winner and
identical inherited copies are treated as the origin; other source values are
not rounded or discarded. Selected source values are copied unchanged.
Position X/Y resolve together and position Z independently; rotation X/Y
resolve together and rotation Z independently. Rounding is comparison-only.

REFR/ACHR suppression is atomic for the methods actually used by a source:
Position Z exactly -30000 is one method; Initially Disabled together with an
opposite-of-player Enable Parent is another. A source using both must forward
both together or neither. A source using only one does not require the other.
For a nonsuppressed winner, parent-based suppression is eligible when the winning
Enable Parent reference and flags match the original. Placement changes and an
Initially Disabled flag edit do not veto that functional suppression decision.
The complete source package forwards, including its -30000 Z when present;
X/Y and rotation retain their normal results. A changed winning Enable Parent
blocks the package. Parent-based decisions follow enable-parent ancestry, so a
descendant reversal is still respected even if it also changes placement.
Standalone -30000 suppression retains normal six-decimal Z-versus-original
eligibility. Every participating setting must be enabled; disabled settings
never cause a partial package to forward.
Existing winning suppression methods are preserved. Only actual package fields
are guarded after normal forwarding; lone disabled flags and nonpackage enable
parents retain normal behavior. X/Y, rotation, and unrelated flags are unaffected.

NPC_ AIDT AI Data supports independent forwarding of Aggression, Confidence,
Energy Level, Morality, Mood, Assistance, Aggro Radius Behavior, Warn,
Warn Or Attack, and Attack. NPC_ CSCR Inherits Sounds From forwards the NPC
sound-inheritance reference, including meaningful clears, but preserves explicit
winning sound lists and never uses explicit sound lists as inheritance-clearing
candidates. All eleven options default to off.

NPC_ DNAM Player Skills supports independent forwarding of Health, Magicka,
Stamina, Far Away Model Distance, and Geared Up Weapons. These are separate
from the ACBS offsets. Skill Values, Skill Offsets, unused data, and other
winning DNAM members are preserved. Meaningful zero values can forward, and
all five options default to off.

NPC_ ACBS Configuration supports independent forwarding of Magicka Offset,
Stamina Offset, Health Offset, Level, Calc Min Level, Calc Max Level, Speed
Multiplier, Disposition Base (unused), and Bleedout Override. Level forwards
its fixed-level or player-level-multiplier mode and value together. Other ACBS
members and unrelated winning NPC edits are preserved. Zero and negative
values remain meaningful. Configuration Template Flags merge bit by bit,
alongside the existing Configuration Flags merge option. All new options are
disabled by default.

CELL flag merging excludes **Is Interior Cell**: this bit describes the record's
structural placement and is preserved from the winner. Other supported CELL
flags still merge normally. RSP checks all output interior CELL groups before
writing and stops with the affected FormKey if a CELL is missing this bit.
This also checks cells inherited from a preceding patcher. Regenerate older RSP
outputs after updating; the check does not repair existing plugins or validate
Synthesis's subsequent splitting/postprocessing.

**WRLD → World Map Data** forwards the complete MNAM block: usable dimensions,
northwest/southeast cell coordinates, and camera minimum height, maximum height,
and initial pitch. These values stay together from one source. Forwarding occurs
only when the winning block matches the original; a changed winning block is
preserved. The WRLD rule excluding blank/null forwarding candidates still applies.
This option is disabled by default and is separate from World Map Cell Offset
and World Map Offset Scale.

All fields are disabled by default. Enable only the fields you want the patcher to evaluate.

The patcher is deliberately configurable rather than automatic: different load orders can require different conflict-resolution choices. Review the generated patch in xEdit when adding new field groups or making major changes to your load order.

## Output and master splitting

Synthesis determines the output plugin name from the pipeline group containing the patcher.

If the patch would exceed the normal master limit, enable Synthesis's automatic splitting option. Current Synthesis releases will then divide the output into multiple plugins when necessary.
