# Building Combat Editor

Use Windows and PowerShell 7.5 or later with the PowerShell reference assemblies installed. The tested build used PowerShell 7.7.0 and Meitou 0.42.0 reference assemblies. No packages are downloaded.

The Meitou version directory must contain MeitouClient.dll, Meitou.Data.dll, Meitou.Core.dll, Meitou.Simulation.dll and 0Harmony.dll. The build uses the Mono.Cecil types bundled with Harmony. Keep these dependencies local.

From the repository root in PowerShell, run the following commands.

~~~powershell
$client = Read-Host "Path to the Meitou version folder containing MeitouClient.dll"
pwsh -NoProfile -File ./build.ps1 -MeitouDir $client
~~~

Each build creates a fresh subfolder of dist. The printed ZIP path is the player download. The separate compiler-output.dll is intermediate. Run builds in a fresh PowerShell process to avoid assembly conflicts.

## Source map

- Mod.cs registers the window and shortcut, filters attacks, manages presets and applies range overrides to the attack selector.
- Preview.cs samples animation tracks, chooses static poses and controls playback.
- Model.cs loads equipment and projects the posed meshes.
- Pointer.cs handles mouse events. The build defines STYLES to include preview rotation.
- Layout.cs and Skin.cs handle the Meitou window and controls.
- package holds the runtime manifest and player instructions. The build generates the empty Kenshi mod header.

## Testing

The build automatically runs tests/Verify-Release.ps1 to check archive contents, manifest identity and file signatures. To check another build, pass its archive path to that script with -Zip.

For in-game checks, use a backed-up test save. Verify Alt + F7, portrait switching, both mouse buttons, preview playback and equipped guards. Block every attack on one fighter and check that another fighter is unaffected. Try a range adjustment and cancel. Save a global edit, restart and verify it before using Reset and Save for All to restore the original. Check styles.json survives the restart.
