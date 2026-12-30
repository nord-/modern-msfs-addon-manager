# Drives the running app without mouse, keyboard or an unlocked desktop. Dot-source it; see README.md.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class UiHookWin {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  public struct RECT { public int L, T, R, B; }
}
"@
[void][UiHookWin]::SetProcessDPIAware()
$UiHookRoot = Resolve-Path "$PSScriptRoot\..\.."
$UiHookPort = 9229

# Builds the app and the hook and starts the app with the hook loaded. The data folder is required, so the real userdata.db is never used.
function Start-HookedApp([Parameter(Mandatory)][string]$DataDir, [int]$TimeoutSeconds = 180) {
    if (Get-Process AddonManager.App -ErrorAction Ignore) { throw 'The app is already running; only one instance runs per user.' }
    dotnet build "$UiHookRoot\src\AddonManager.App" -v q --nologo | Out-Host
    if ($LASTEXITCODE) { throw 'The app did not build.' }
    dotnet build "$UiHookRoot\tools\ui-hook\UiHook.csproj" -v q --nologo | Out-Host
    if ($LASTEXITCODE) { throw 'The hook did not build.' }

    $script:UiHookDir = (New-Item -ItemType Directory -Force "$env:TEMP\ui-hook-$PID").FullName
    Remove-Item "$UiHookDir\*"
    $env:DOTNET_STARTUP_HOOKS = "$UiHookRoot\tools\ui-hook\bin\Debug\net11.0-windows\UiHook.dll"
    $env:UI_HOOK_DIR = $UiHookDir
    $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=$UiHookPort"
    try {
        # Asked for, since bin\Debug may also hold the output of an older target framework.
        $exe = [IO.Path]::ChangeExtension((dotnet msbuild "$UiHookRoot\src\AddonManager.App" -getProperty:TargetPath), '.exe')
        $script:UiHookApp = Start-Process $exe -ArgumentList '--data-dir', "`"$DataDir`"" -PassThru
    }
    finally {
        Remove-Item Env:DOTNET_STARTUP_HOOKS, Env:UI_HOOK_DIR, Env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
    }
    Wait-HookedApp $TimeoutSeconds
}

# Returns as soon as the start-up scan is over.
function Wait-HookedApp([int]$TimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if ($UiHookApp.HasExited) { throw 'The app closed while starting.' }
        # No answer yet, or no window yet, only means it is still starting.
        try { if ((Send-Hook 'ready').Trim() -eq 'True') { Start-Sleep 1; return } } catch { }
        Start-Sleep -Milliseconds 200
    }
    Stop-HookedApp
    throw "The app was not ready within $TimeoutSeconds seconds."
}

function Stop-HookedApp { Stop-Process -Id $UiHookApp.Id; $UiHookApp.WaitForExit() }

# state | focus <TypeName> | tab | shifttab | key <Key> | open-card | drop <TypeName> <file> | flight <file>
function Send-Hook([Parameter(Mandatory)][string]$Command) {
    Remove-Item "$UiHookDir\answer.txt" -ErrorAction Ignore
    Set-Content "$UiHookDir\command.txt" $Command
    $deadline = (Get-Date).AddSeconds(10)
    while (-not (Test-Path "$UiHookDir\answer.txt")) {
        if ((Get-Date) -gt $deadline) { throw "No answer to '$Command'; is the app running?" }
        Start-Sleep -Milliseconds 100
    }
    Get-Content "$UiHookDir\answer.txt" -Raw
}

function Get-HookedElement([Parameter(Mandatory)][string]$Name) {
    $UiHookApp.Refresh()
    [Windows.Automation.AutomationElement]::FromHandle($UiHookApp.MainWindowHandle).FindFirst('Descendants',
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Name))
}

# A menu entry, e.g. 'Scenery' or 'World Map'.
function Select-Page([Parameter(Mandatory)][string]$Name) {
    (Get-HookedElement $Name).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    # Only the map page has to load; the others are drawn at once.
    Start-Sleep $(if ($Name -eq 'World Map') { 5 } else { 1 })
}

# Evaluates JavaScript in the World Map page; needs Node.
function Invoke-Page([Parameter(Mandatory)][string]$Expression) { node "$UiHookRoot\tools\ui-hook\cdp.js" $UiHookPort $Expression }

function Save-Shot([Parameter(Mandatory)][string]$Path) {
    $UiHookApp.Refresh()
    $r = New-Object UiHookWin+RECT
    [void][UiHookWin]::GetWindowRect($UiHookApp.MainWindowHandle, [ref]$r)
    $bitmap = [Drawing.Bitmap]::new($r.R - $r.L, $r.B - $r.T)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $dc = $graphics.GetHdc()
    [void][UiHookWin]::PrintWindow($UiHookApp.MainWindowHandle, $dc, 2)
    $graphics.ReleaseHdc($dc)
    $bitmap.Save($Path)
    $graphics.Dispose()
    $bitmap.Dispose()
}
