# PowerShell 7. Uses a verified predecessor snapshot outside the install.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Root,
    [Parameter(Mandatory)][string]$Backup,
    [string]$Candidate,
    [switch]$Rollback
)
$ErrorActionPreference='Stop'
$Root=(Resolve-Path -LiteralPath $Root).Path
$Backup=(Resolve-Path -LiteralPath $Backup).Path
if($Root -eq $Backup -or $Backup.StartsWith($Root+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Use a backup outside the installation"}
if(Get-Process -Name vodka,Controls -ErrorAction SilentlyContinue | Where-Object {$_.Path -in "$Root\vodka.exe","$Root\mods\JHDynamicControls\Controls.exe"}){throw "Close this game and companion first"}
$files=@('mods\JHDynamicControls.dll','mods\JHDynamicControls\Controls.exe','mods\JHDynamicControls\README.md',
    'mods\JHDynamicControls\docs\Compatibility.md','mods\JHDynamicControls\docs\Integration.md',
    'mods\JHDynamicControls\docs\Development.md','mods\JHDynamicControls\docs\Routing-results.txt','mods\JHDynamicControls\docs\Integration-results.txt','vodka.exe')
function Read-Manifest([string]$path){
    $values=@{}
    foreach($line in Get-Content -LiteralPath $path){
        if($line -notmatch '^([0-9a-f]{64})  (.+)$'){throw "Invalid checksum in $path"}
        $values[$Matches[2].Replace('/','\')]=$Matches[1]
    }
    foreach($file in $files){if(!$values[$file]){throw "Missing hash for $file"}}
    return $values
}
function Assert-Digest([string]$path,[string]$hash){
    if((Get-FileHash -LiteralPath $path).Hash -ne $hash){throw "Unexpected file at $path"}
}
$old=Read-Manifest "$Backup\SHA256SUMS.txt"
if($old['vodka.exe'] -notin @('286FD48DE30C2EE1638CFD88CF37002E3E44A0B69317090CFB2F46845283426D','20C47835C0D18A2818FD28186974BF3C389B5660DBC8D18D67E7355E74FE006D')){throw 'Expected verified stock 0.9.2 or 0.3.0'}
if($Rollback){
    $Candidate=$Backup
    $expected=Read-Manifest "$Backup\installed-0.3.1.txt"
    $new=$old
}else{
    $Candidate=(Resolve-Path -LiteralPath $Candidate).Path
    $expected=$old
    $new=Read-Manifest "$Candidate\installed-0.3.1.txt"
}
foreach($file in $files){
    Assert-Digest "$Backup\$file" $old[$file]
    Assert-Digest "$Root\$file" $expected[$file]
    Assert-Digest "$Candidate\$file" $new[$file]
}
if(!$Rollback){Copy-Item -LiteralPath "$Candidate\installed-0.3.1.txt" -Destination $Backup}
# File.Replace swaps on the same volume. Keep the outgoing version for
# recovery until the entire transaction has passed its postflight checks.
$id=[Guid]::NewGuid().ToString('N')
$done=[Collections.Generic.Stack[string]]::new()
try{
    foreach($file in $files){
        $dst="$Root\$file"
        Copy-Item -LiteralPath "$Candidate\$file" -Destination "$dst.$id.new"
        Assert-Digest "$dst.$id.new" $new[$file]
    }
    foreach($file in $files){
        $dst="$Root\$file"
        Assert-Digest $dst $expected[$file]
        [IO.File]::Replace("$dst.$id.new",$dst,"$dst.$id.prior")
        $done.Push($dst)
        Assert-Digest $dst $new[$file]
    }
}catch{
    while($done.Count){
        $dst=$done.Pop()
        [IO.File]::Replace("$dst.$id.prior",$dst,"$dst.$id.failed")
    }
    throw
}finally{
    foreach($file in $files){
        $temp="$Root\$file.$id.new"
        if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp}
    }
}
foreach($dst in $done){Remove-Item -LiteralPath "$dst.$id.prior"}
"Verified $($done.Count) replacements. Backup retained in $Backup"

