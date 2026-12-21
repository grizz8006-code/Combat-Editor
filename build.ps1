#Requires -Version 7.5
param([Parameter(Mandatory)][string]$MeitouDir)
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath $MeitouDir).Path
foreach($file in 'MeitouClient.dll','Meitou.Data.dll','Meitou.Core.dll','0Harmony.dll','Meitou.Simulation.dll'){
    if(!(Test-Path -LiteralPath (Join-Path $game $file))){throw "Missing $file in MeitouDir"}
}
$name='Meitou Combat Editor'
$version=(Get-Content "$PSScriptRoot/package/meitou.json" -Raw | ConvertFrom-Json).version
$out=Join-Path $PSScriptRoot "dist/$(New-Guid)"
$dir=Join-Path $out $name
New-Item -ItemType Directory -Force $dir | Out-Null
$src=Get-ChildItem "$PSScriptRoot/src" -Filter '*.cs' -File | ForEach-Object FullName
$refs=@(Get-ChildItem "$PSHOME\ref" -Filter '*.dll'|ForEach-Object FullName)+@("$game\MeitouClient.dll","$game\Meitou.Data.dll","$game\Meitou.Core.dll","$game\0Harmony.dll","$game\Meitou.Simulation.dll")
$tmp=Join-Path $out "compiler-output.dll"
Add-Type -Path $src -ReferencedAssemblies $refs -CompilerOptions "/nowarn:1701,0414","/define:STYLES" -OutputAssembly $tmp
$h=[Reflection.Assembly]::LoadFrom("$game\0Harmony.dll")
$rp=[Activator]::CreateInstance($h.GetType('Mono.Cecil.ReaderParameters'),$true)
$resolver=[Activator]::CreateInstance($h.GetType('Mono.Cecil.DefaultAssemblyResolver'),$true)
foreach($d in $game,$PSHOME){$resolver.AddSearchDirectory($d)}
$rp.AssemblyResolver=$resolver
$lib=$h.GetType('Mono.Cecil.ModuleDefinition').GetMethod('ReadModule',[type[]]@([string],$rp.GetType())).Invoke($null,@([string]$tmp,$rp))
$lib.Assembly.Name.Name="MeitouCombatEditor";$lib.Name="MeitouCombatEditor.dll";$lib.Write("$dir\MeitouCombatEditor.dll")
Copy-Item "$PSScriptRoot/package/README.txt","$PSScriptRoot/package/meitou.json" -Destination $dir
$bw=[IO.BinaryWriter]::new([IO.File]::Create("$dir\$name.mod"))
$bw.Write([int]16);$bw.Write([int]2)
foreach($str in "Meitou Combat Editor","Per-character melee attack selection and presets. Alt+F7. Load last.","",""){$bw.Write([int]$str.Length);$bw.Write([Text.Encoding]::ASCII.GetBytes($str))}
$bw.Write([int]0);$bw.Write([int]0);$bw.Dispose()
$zip=Join-Path $out "Meitou_Combat_Editor_v${version}_Full.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($dir,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
& "$PSScriptRoot/tests/Verify-Release.ps1" -Zip $zip
Write-Host "Release created at $zip"

