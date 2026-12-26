# Only uses the stand-in loader and the out/package fixture.
$ErrorActionPreference="Stop"
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$root=Join-Path (Split-Path $PSScriptRoot) "out\package"
Set-Location $root
$exe="$root\mods\JHDynamicControls\Controls.exe"
if(!(Test-Path "$root\vodka-test.exe") -or (Test-Path "$root\vodka.exe")){throw "Test host required"}
function Get-TestViewer { Get-Process -Name Controls -ErrorAction SilentlyContinue |Where-Object {$_.Path -eq $exe}|Select-Object -First 1 }
if(Get-TestViewer){throw "A test viewer is still open"}
function Assert-Viewer([string]$pattern){
    $watch=[Diagnostics.Stopwatch]::StartNew()
    do{
        Start-Sleep -Milliseconds 120
        $viewer=Get-TestViewer
        if($viewer -and $viewer.MainWindowHandle -ne [IntPtr]::Zero -and $viewer.MainWindowTitle -eq 'JH Dynamic Controls'){
            try {
            $win=[Windows.Automation.AutomationElement]::FromHandle($viewer.MainWindowHandle)
            $all=($win.FindAll([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.Condition]::TrueCondition)|ForEach-Object {$_.Current.Name}) -join '|'
            if($all -cmatch $pattern){ "PASS  $pattern ($($watch.ElapsedMilliseconds) ms)";return }
            } catch [System.Windows.Automation.ElementNotAvailableException] {continue}
        }
    }while($watch.ElapsedMilliseconds -lt 24000)
    throw "Missing $pattern. $all"
}
function Write-Route([string]$name){
    $writer.WriteLine("[stderr] $([DateTime]::UtcNow.ToString('o'))  INFO larp_hle::native_actions: keyboard controls: active pad sources seat=$name sprint_or_handbrake=6 jump=7 crouch_or_horn=10 reload=5")
    $writer.Flush()
}
function Stop-TestViewer{
    $viewer=Get-TestViewer
    if($viewer){
        if(!$viewer.CloseMainWindow() -or !$viewer.WaitForExit(10000)){
            if(!$viewer.HasExited -and $viewer.Path -eq $exe){$viewer.Kill()}
            Write-Warning "Test viewer failed to close"
        }
    }
}
function Start-TestHost { Start-Process "$root\vodka-test.exe" -WorkingDirectory $root -PassThru -WindowStyle Hidden }
New-Item -ItemType Directory -Force -Path logs,test-profile |Out-Null
New-Item -ItemType File -Force -Path jh-test.flag,vodka-portable.txt|Out-Null
@{paths=@{bindings="$root\sample.ini"}}|ConvertTo-Json|Set-Content launcher-config.json
@{X=-1820;Y=510;Width=785;Height=500;Pin=$false;Mode="Automatic";Layer="Follow events";Pad="DualSense";ListView=$true}|ConvertTo-Json|Set-Content test-profile\settings.json
$before=$env:LARP_MNK_BINDINGS
$env:LARP_MNK_BINDINGS="$root\sample.ini"
$raw="A=Shift,Enter`nAutoPadLayout=1`nHorn=LCtrl`nMoveUp=W`nMoveDown=S`nX=Space`nB=Mouse3`nLS=Ctrl"
$raw|Set-Content sample.ini
$writer=[IO.StreamWriter]::new([IO.FileStream]::new("$root\logs\launcher.log",[IO.FileMode]::Create,[IO.FileAccess]::Write,[IO.FileShare]::ReadWrite))
try{
    $process=Start-TestHost
    Assert-Viewer '●  Connected.*DualSense'
    Write-Route "Driver"
    Assert-Viewer 'Horn\|LCtrl.*Driving'
    ($raw.Replace('LCtrl','Num9'))|Set-Content sample.ini
    Assert-Viewer 'Horn\|Num9'
    Write-Route "None"
    Assert-Viewer 'On foot'
    $crash=Get-TestViewer
    $crash.Kill();$crash.WaitForExit()
    if($process.HasExited){throw "Host exited with companion"}
    Start-Process $exe -WindowStyle Hidden
    Assert-Viewer '●  Connected.*On foot'
    Write-Route "BoatDriver"
    Assert-Viewer 'Boat jump'
    $process.Kill();$process.WaitForExit()
    Assert-Viewer 'Disconnected.*Boat jump'
    $process=Start-TestHost
    Assert-Viewer '●  Connected.*Reference'
    Stop-TestViewer
    if($process.HasExited){throw "Host exited when window closed"}
    "PASS  host survives companion closure"
    $process.Kill();$process.WaitForExit()
    $reset=[Threading.EventWaitHandle]::new($false,[Threading.EventResetMode]::AutoReset,"Local\JH.DC.TestReset")
    Copy-Item -LiteralPath "$root\vodka-test.exe" -Destination "$root\..\stock-host.exe" -Force
    try{
        Copy-Item -LiteralPath "$root\..\host-ht.exe" -Destination "$root\vodka-test.exe" -Force
        @{Pin=$false;Mode="Driving";Pad="DualSense";ListView=$true;HalfThrottle=$true;HalfKey=80;HalfPercent=50}|ConvertTo-Json|Set-Content test-profile\settings.json
        $process=Start-TestHost
        Assert-Viewer 'Connected.*W \+ P.*Active.*R2  50%'
        $reset.Reset()|Out-Null
        @($raw,'LookUp=P')|Set-Content sample.ini
        Assert-Viewer 'P is assigned to LookUp'
        if(!$reset.WaitOne(2000)){throw "Conflict did not revoke runtime lease"}
        $raw|Set-Content sample.ini
        Assert-Viewer 'Active.*R2  50%'
        $reset.Reset()|Out-Null
        Stop-TestViewer
        if(!$reset.WaitOne(2000)){throw "Disconnect did not revoke runtime lease"}
        "PASS  standard direction, rebind and reset"
        @($raw,'RightStickMouse=RAlt')|Set-Content sample.ini
        @{Pin=$false;Mode="Driving";Pad="DualSense";HalfThrottle=$true;HalfKey=164;HalfPercent=50;FullThrottleModifier=$true}|ConvertTo-Json|Set-Content test-profile\settings.json
        Start-Process $exe -WindowStyle Hidden
        Assert-Viewer 'Connected.*50%.*W \+ LAlt.*100%.*Car ready.*R2  100%'
        Stop-TestViewer
        $bad=[IO.Pipes.NamedPipeClientStream]::new(".","JH.DC.1.$($process.Id)",[IO.Pipes.PipeDirection]::InOut)
        try{
            $bad.Connect(1800)
            if($bad.ReadByte() -ne -1){throw "Untrusted process accepted"}
        }finally{$bad.Dispose()}
        "PASS  wrong process rejected"
    }finally{
        $reset.Dispose()
        if($process -and !$process.HasExited){$process.Kill();$process.WaitForExit()}
        Stop-TestViewer
        Copy-Item -LiteralPath "$root\..\stock-host.exe" -Destination "$root\vodka-test.exe" -Force
    }
} finally {
    $writer.Dispose()
    $env:LARP_MNK_BINDINGS=$before
    if($process -and !$process.HasExited){$process.Kill();$process.WaitForExit()}
    Stop-TestViewer
}
