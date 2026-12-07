# LookupTableEditor

[chttIE/LookupTableEditor](https://github.com/chttIE/LookupTableEditor) is a maintained fork of [Nutson2/LookupTableEditor](https://github.com/Nutson2/LookupTableEditor), a Revit add-in for editing family lookup tables. This version keeps the original author attribution and license while updating the editor interface and editing workflow.

## What changed

- Modernized the WPF editor with a denser, clearer table layout and updated controls.
- Added spreadsheet-style delimited text paste, including quoted cells and multiline fields, with UTF-8 and Windows-1251 input support.
- Improved validation and editing behavior for formulas, decimal values, empty rows, and table updates.

## Builds and compatibility

Release binaries in this local preparation are built for Revit 2019 and Revit 2022. The project retains configurations for other Revit versions, but those configurations are not verified for this derived version. Revit 2019 uses the checked-in 2020 legacy parameter mapping resource. Its native package excludes the 2019 Toolkit and Extensions assets because those DLLs reference Revit API 20. The compiled add-in references Revit API 19, but startup and behavior in a running Revit 2019 session still need runtime verification.

Revit 2019 requires .NET Framework 4.7.2 or later. Revit 2022 requires the .NET Framework runtime supplied by Revit 2022.

## Install a binary package

1. Close Revit.
2. Download the ZIP for your Revit version and, in Windows file Properties, select **Unblock** before extracting if Windows marks the download as blocked.
3. Extract the ZIP contents into `%APPDATA%\Autodesk\Revit\Addins\2019` or `%APPDATA%\Autodesk\Revit\Addins\2022`, as appropriate. Keep the included `LookupTableEditor.addin` at that directory's root and the `LookupTableEditor` folder beside it.
4. Check for an existing `LookupTableEditor.addin` using the same AddInId (`99E4F16B-5CA9-4185-9FBB-0B95B5752AC9`) and remove or replace the duplicate to avoid loading two copies.
5. Start Revit. The add-in is not installed automatically by these packages.

## Build and checks

The release configurations were rebuilt locally with deployment and publishing disabled:

```powershell
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" LookupTableEditor\LookupTableEditor.csproj /restore /t:Rebuild /p:Configuration="Release R19" /p:DeployRevitAddin=false /p:PublishRevitAddin=false
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" LookupTableEditor\LookupTableEditor.csproj /restore /t:Rebuild /p:Configuration="Release R22" /p:DeployRevitAddin=false /p:PublishRevitAddin=false
```

Pure checks passed with:

```powershell
dotnet run --project tests/PureChecks/PureChecks.csproj
```

The checks cover text parsing and encoding, paste validation and mutation safety, and formula formatting. Actual Revit 2019 startup, real family transactions, and complete interactive workflows were not verified because Revit 2019 was unavailable in the preparation environment. A loose WPF fixture was used only for visual review.

## Source and license

The companion source ZIP contains the project source, tests, build files, resources, this README, and the original `LICENSE`. Distribute the corresponding source with the binary under the terms of that license. The maintained fork includes the changes described above.

Original demonstration: https://youtu.be/Cm-N_ig4mTM
