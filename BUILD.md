# SkinwalkersCompat 2.4.1

Use the .NET 8 SDK, a locally installed copy of Lethal Company V81 and BepInEx 5.4.2100. Set `GameDir` to the folder containing the game executable and `BepInExCoreDir` to the BepInEx core directory. These external dependencies are not bundled.

```powershell
dotnet build OptimizedSkinwalkers.csproj -c Release "-p:GameDir=$GameDir" "-p:BepInExCoreDir=$BepInExCoreDir"
dotnet run --project tests/Smoke.csproj -c Release "-p:GameDir=$GameDir" "-p:BepInExCoreDir=$BepInExCoreDir"
```

The output is `bin/Release/netstandard2.1/ALAN_TEAM.SkinwalkersCompat.dll`. Use `pack-thunderstore.ps1` with the same paths to build the runtime archive (`dist/SkinwalkersCompat-2.4.1.zip`). Keep `LICENSE`, `NOTICE.md`, and `README.md` with the binary. Verify the versioned source download and the notices in the extracted package before distribution. Never include voice files or player logs.
