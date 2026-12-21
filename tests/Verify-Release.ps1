param([Parameter(Mandatory)][string]$Zip)
$ErrorActionPreference='Stop'
$archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Zip).Path)
try {
    $root='Meitou Combat Editor/'
    $files='Meitou Combat Editor.mod','MeitouCombatEditor.dll','meitou.json','README.txt'
    if($archive.Entries.Count -ne $files.Count){throw 'Unexpected file count'}
    foreach($name in $files){
        $entry=$archive.GetEntry($root+$name)
        if(!$entry -or !$entry.Length){throw "Missing or empty file $name"}
        $stream=$entry.Open()
        $buffer=[IO.MemoryStream]::new()
        try { $stream.CopyTo($buffer); $bytes=$buffer.ToArray() }
        finally { $stream.Dispose(); $buffer.Dispose() }
        if($name -eq 'meitou.json'){
            $manifest=[Text.Encoding]::UTF8.GetString($bytes)|ConvertFrom-Json
            if($manifest.id -ne 'Meitou.CombatStyles' -or $manifest.entry -ne 'CombatStyles.Mod' -or $manifest.assemblies[0] -ne 'MeitouCombatEditor.dll'){throw 'Unexpected mod identity'}
        }
        if($name.EndsWith('.dll') -and [BitConverter]::ToUInt16($bytes,0) -ne 0x5A4D){throw 'Invalid DLL header'}
        if($name.EndsWith('.mod') -and [BitConverter]::ToInt32($bytes,0) -ne 16){throw 'Unexpected mod format'}
    }
} finally { $archive.Dispose() }
