# Infinito

**Infinito** is an independent Helengine demake project for *BioShock Infinite*. The first milestone is to identify and verify the opening ten minutes against a recording of the Windows version.

**Current status** — source analysis. The opening check follows the base campaign’s lighthouse entry. It keeps add-on content separate and verifies package tables after any supported outer compression layer has been read. The project has no playable release or disc image yet.

## Check your local installation

Use the original PC files from your own installation. The current reference is Steam app `8870`. The opening data uses Unreal Engine 3 package revision `727/75`. Individual packages can use different layouts.

Install the .NET 9 SDK and clone [Demake Harness](https://github.com/Engrenagens-do-Passado/demake-harness) next to this repository. Run the following from this project's root in PowerShell.

~~~powershell
dotnet run --project ../demake-harness/src/Ue3Harness/Ue3Harness.csproj -c Release -- steam --app 8870
~~~

The command reads local Steam manifests and reports the installation path and download state. It does not start the game or sign in to a Steam account.

[Run the opening checks and synthetic tests](tools/OpeningDiagnostics/README.md)

## How the project is organized

- **Infinito** owns its game-specific checks, project files and build outputs.
- **Demake Harness** provides the shared C# readers and the optional Windows input recorder.
- **Helengine** is the destination for the imported scene. Platform-specific reductions belong in the engine after import.

Future builds and disc images will be produced separately for each game. Keep game files, converted assets, executable files, recordings, input logs and generated images outside Git.
