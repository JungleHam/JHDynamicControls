$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$version=([xml](Get-Content Controls.csproj -Raw)).Project.PropertyGroup.Version
$runtime="$PSScriptRoot\out\package\mods"
$release="$PSScriptRoot\release"
New-Item -ItemType Directory -Path $release -Force|Out-Null
$zip="$release\JHDynamicControls-$version-win64.zip"
$source="$release\JHDynamicControls-$version-source.zip"
$entries=[ordered]@{
 'mods/JHDynamicControls.dll'="$runtime\JHDynamicControls.dll"
 'mods/JHDynamicControls/Controls.exe'="$runtime\JHDynamicControls\Controls.exe"
 'mods/JHDynamicControls/README.md'="$PSScriptRoot\README.md"
 'mods/JHDynamicControls/LICENSE'="$PSScriptRoot\LICENSE"
}
foreach($f in Get-ChildItem -LiteralPath "$runtime\JHDynamicControls\assets" -File){$entries["mods/JHDynamicControls/assets/$($f.Name)"]=$f.FullName}
foreach($f in Get-ChildItem -LiteralPath "$PSScriptRoot\docs" -File){$entries["mods/JHDynamicControls/docs/$($f.Name)"]=$f.FullName}
$fs=[IO.File]::Open($zip,[IO.FileMode]::Create)
$z=[IO.Compression.ZipArchive]::new($fs,[IO.Compression.ZipArchiveMode]::Create)
try{
 foreach($name in $entries.Keys){[void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z,$entries[$name],$name,[IO.Compression.CompressionLevel]::Fastest)}
}finally{$z.Dispose();$fs.Dispose()}
$z=[IO.Compression.ZipFile]::OpenRead($zip)
try{
 if($z.Entries.Count-ne $entries.Count){throw 'ZIP count mismatch'}
 foreach($e in $z.Entries){
   $stream=$e.Open()
   try{if((Get-FileHash -InputStream $stream).Hash-ne (Get-FileHash -LiteralPath $entries[$e.FullName]).Hash){throw "ZIP mismatch: $($e.FullName)"}}
   finally{$stream.Dispose()}
 }
}finally{$z.Dispose()}
# The source bundle is the exact tracked checkout; refuse to package edits.
if(git status --porcelain){throw 'Commit source changes before packaging'}
git archive --format=zip --output="$source" HEAD
if($LASTEXITCODE){throw 'Source archive failed'}
@($zip,$source)|ForEach-Object{"$((Get-FileHash -LiteralPath $_).Hash.ToLowerInvariant())  $(Split-Path $_ -Leaf)"}|Set-Content -LiteralPath "$release\SHA256SUMS.txt" -Encoding ascii
Get-Content "$release\SHA256SUMS.txt"
