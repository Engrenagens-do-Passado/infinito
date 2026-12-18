# Infinito opening checks

The opening check follows the base campaign’s lighthouse entry. It keeps add-on content separate and verifies package tables after any supported outer compression layer has been read.

## Build and run the synthetic tests

Use the .NET 9 SDK and a sibling checkout of [Demake Harness](https://github.com/Engrenagens-do-Passado/demake-harness). Run the commands from the game project's root in PowerShell. Set `$work` to a fresh private directory outside both repositories. In Sweet Storage environments, use the absolute path returned by your lease. The tests do not need a game installation.

~~~powershell
$project = (Get-Location).Path
$env:TEMP = $env:TMP = $env:TMPDIR = $work
$env:DOTNET_PROCESSOR_COUNT = '1'
dotnet build "tools/OpeningDiagnostics/OpeningDiagnostics.csproj" -c Release -m:1 --disable-build-servers --artifacts-path "$work/sdk"
$tool = "$work/sdk/bin/OpeningDiagnostics/release/OpeningDiagnostics.dll"
dotnet $tool --self-test "$work/synthetic"
~~~

For a different checkout layout, add `"-p:Ue3HarnessRoot=$harnessRoot"` to the build and use that checkout's CLI project below. The project references the shared C# library in `helengine.demake.unreal3`.

## Check a local installation

~~~powershell
dotnet build ../demake-harness/src/Ue3Harness/Ue3Harness.csproj -c Release -m:1 --disable-build-servers --artifacts-path "$work/shared"
$harness = "$work/shared/bin/Ue3Harness/release/ue3-harness.dll"
dotnet $harness steam --app 8870
~~~

Set `$installation` to the absolute installation directory from the manifest. Check that the download is complete. Use a new output path for every run. A table scan with exit code 2 has gaps. Review the inventory before running the game-specific checks.

~~~powershell
dotnet $harness acervo --modo tabelas --raiz $project --alvos "$project/settings/source.json" --destino "$work/tables"
$inventory = "$work/tables/bioshock-infinite.files.jsonl"
dotnet $tool $installation $inventory "$project/settings/opening-selection.json" "$work/opening.json"
dotnet $tool --summary "$work/opening.json"
~~~

## Reading the results

The selection covers `Master_P`, `XEntry_p`, `S_Light*` and `S_TWN_P`. The report keeps base and add-on content separate and records configuration lines and hashes. A configured load map alone cannot establish execution.

For each selected `.xxx` source, the check verifies the size and prefix hash against the inventory, calculates a full source hash, and uses the shared `PackageChunks.UnwrapLzo` implementation. It requires little-endian 727/75. It records unwrapped and expanded hashes, assembly hash, object ranges, classes, signed IDs and possible root-import matches. New or unselected files, external texture caches and audio banks need separate checks.

The default `propertyStart` is `null`. An explicitly supplied offset makes `PropertyPackage.ReadTagged` a diagnostic probe. It cannot establish a class layout by itself. Native tails and opaque arrays are identified by hash or length.

Exit code 0 indicates passing synthetic checks, 1 invalid input, read or integrity failure, 2 incomplete event coverage and 3 no matching base packages. Tests cover 727/75, outer LZO recovery and truncation, version checks, ancestry cycles, changed inputs, absence and DLC separation.

Keep personal reports, game files, inputs, recordings and build artifacts out of Git.
