@echo off
rem Builds the smallest self-contained crow.exe with Native AOT.
rem Usage: publish.bat [win-x64|win-arm64]   (default win-x64)
rem Output: ..\publish\<rid>\crow.exe
rem Native AOT needs the "Desktop development with C++" workload in Visual Studio;
rem without it a trimmed single-file exe is built instead.
setlocal
cd /d "%~dp0"

set "RID=%~1"
if "%RID%"=="" set "RID=win-x64"
set "OUT=..\publish\%RID%"

set "VSWHERE=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe"
set "VCTOOLS="
if exist "%VSWHERE%" for /f "usebackq delims=" %%i in (`"%VSWHERE%" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set "VCTOOLS=%%i"

if exist "%OUT%" rmdir /s /q "%OUT%"

if not defined VCTOOLS (
    rem Native AOT needs the C++ linker. Without it, fall back to a trimmed,
    rem compressed single-file exe: bigger and slower to start, but it builds anywhere.
    echo C++ build tools not found, so building a trimmed single-file exe instead of Native AOT.
    echo For the smallest exe, install the "Desktop development with C++" workload in Visual Studio.
    dotnet publish Crow\Crow.csproj -c Release -r %RID% -o "%OUT%" ^
        --self-contained true ^
        -p:PublishSingleFile=true ^
        -p:PublishTrimmed=true ^
        -p:EnableCompressionInSingleFile=true ^
        -p:DebugType=none ^
        -p:StackTraceSupport=false ^
        -p:DebuggerSupport=false ^
        -p:EventSourceSupport=false ^
        -p:MetadataUpdaterSupport=false
    if errorlevel 1 exit /b 1
    goto :done
)

rem Size settings:
rem   OptimizationPreference=Size       favour size over speed
rem   StackTraceSupport=false           no method names in stack traces
rem   DebuggerSupport, EventSource...   drop runtime features a CLI never uses
rem   IlcFoldIdenticalMethodBodies      merge identical compiled methods
rem   DebugType=none                    no .pdb next to the exe
rem Left out on purpose: UseSystemResourceKeys, which shrinks further but turns
rem framework error messages (access denied, path not found) into bare keys.
dotnet publish Crow\Crow.csproj -c Release -r %RID% -o "%OUT%" ^
    -p:PublishAot=true ^
    -p:OptimizationPreference=Size ^
    -p:StripSymbols=true ^
    -p:DebugType=none ^
    -p:StackTraceSupport=false ^
    -p:DebuggerSupport=false ^
    -p:EventSourceSupport=false ^
    -p:MetadataUpdaterSupport=false ^
    -p:IlcFoldIdenticalMethodBodies=true
if errorlevel 1 exit /b 1

:done
for %%f in ("%OUT%\crow.exe") do echo Built %%~ff (%%~zf bytes)
endlocal
