param(
    [Parameter(Mandatory)] [string]$ShortcutPath,
    [Parameter(Mandatory)] [ValidateSet("Start", "Taskbar")] [string]$PinKind
)

$ErrorActionPreference = "SilentlyContinue"

if (-not (Test-Path -LiteralPath $ShortcutPath)) {
    exit 0
}

$folderPath = Split-Path -LiteralPath $ShortcutPath -Parent
$fileName = Split-Path -LiteralPath $ShortcutPath -Leaf
$shell = New-Object -ComObject Shell.Application
$folder = $shell.Namespace($folderPath)
if (-not $folder) {
    exit 0
}

$item = $folder.ParseName($fileName)
if (-not $item) {
    exit 0
}

$patterns = if ($PinKind -eq "Taskbar") {
    @("Pin to taskbar", "Taskbar")
}
else {
    @("Pin to Start", "Pin to Start menu", "Start")
}

foreach ($verb in $item.Verbs()) {
    $name = ($verb.Name -replace "&", "").Trim()
    if ($name -match "Unpin") {
        continue
    }

    foreach ($pattern in $patterns) {
        if ($name -like "*$pattern*") {
            $verb.DoIt()
            Start-Sleep -Milliseconds 300
            exit 0
        }
    }
}

exit 0