$ErrorActionPreference="Stop"
Set-Location $PSScriptRoot
& .\native\build.cmd
if($LASTEXITCODE){throw "MSVC build failed"}
dotnet publish Controls.csproj -c Release --self-contained true -p:RuntimeFrameworkVersion=8.0.25 -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:EnableCompressionInSingleFile=true -o out\package\mods\JHDynamicControls
if($LASTEXITCODE){throw "Companion build failed"}
