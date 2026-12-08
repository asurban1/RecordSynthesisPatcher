# Container merge regression checks

Run from the repository root:

```powershell
dotnet run --project tests/ContainerMergeRegression/ContainerMergeRegression.csproj
```

These synthetic tests require no game installation or user plugins. Record IDs
are allocated by Mutagen. Each case runs the patcher engine, checks the effective
winning container, writes the patch to a temporary plugin, and checks it again
after reading the binary. Temporary files are removed after each roundtrip.

Coverage includes independent additions and replacements, explicit removals,
descendant cancellation, indirect masters without a record override, quantity
conflicts, duplicate counts, agreed inventories, and restoration to baseline.
The minimal Synthesis state uses reflection to supply the test link cache; that
test setup may need adjustment when upgrading Synthesis.
