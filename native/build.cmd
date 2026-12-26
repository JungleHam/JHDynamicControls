@echo off
setlocal
cd /d "%~dp0.."
for /f "usebackq tokens=*" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "vs=%%i"
call "%vs%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
if not exist out\package\mods mkdir out\package\mods
cl /nologo /O2 /MT /W4 /wd4351 /guard:cf /LD native\mod.cpp /Foout\mod.obj /link /OUT:out\package\mods\JHDynamicControls.dll /DYNAMICBASE /NXCOMPAT /guard:cf || exit /b 1
cl /nologo /O2 /MT tests\host.cpp /Foout\host.obj /link /OUT:out\package\vodka-test.exe || exit /b 1
cl /nologo /O2 /MT /DTEST_THROTTLE tests\host.cpp /Foout\host-ht.obj /link /OUT:out\host-ht.exe || exit /b 1
