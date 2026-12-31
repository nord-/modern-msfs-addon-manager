# UI hook

Checks the running app without mouse, keyboard or an unlocked desktop. A development tool; it is not shipped.

`StartupHook.cs` is loaded into the app with `DOTNET_STARTUP_HOOKS` and answers commands about WPF focus and keys. `ui-hook.ps1` starts the app with it and adds menu selection (UI Automation), the World Map page (DevTools protocol, needs Node) and screenshots (`PrintWindow`).

```powershell
. .\tools\ui-hook\ui-hook.ps1
Start-HookedApp -DataDir C:\Temp\ui-hook-data
try {
    Select-Page 'World Map'
    Send-Hook 'focus WebView2CompositionControl'
    Invoke-Page "document.querySelector('button.ring').click()"
    Send-Hook 'state'        # focused=... name=... dialog=... logical=... win32OnWindow=...
    Send-Hook 'tab'
    Send-Hook 'key Escape'
    Save-Shot C:\Temp\map.png
}
finally { Stop-HookedApp }
```

`Start-HookedApp` returns when the start-up scan is over (`-TimeoutSeconds`, 180 by default).

`Send-Hook` takes `ready`, `state`, `focus <TypeName>`, `tab`, `shifttab`, `key <Key>`, `open-card [text]` (the first card on the page, or the first whose title holds the text), `count <TypeName>` (loaded elements of that type), `scroll <TypeName> [offset]` (scrolls the first ScrollViewer inside that control, or says where it is), `render <file>` (a PNG drawn by WPF itself, for a locked screen where `Save-Shot` gives white; the map page is not in it), `drop <TypeName> <file>` (a file dropped on that control) and `flight <file>` (shows the SimBrief answer in the file, such as `flight.json`, without calling SimBrief).

The data folder has its own `userdata.db`, but Community is the real one: do not turn a switch on or off, or press "Turn on" in the flight panel, "Enable all" or "Disable all". So is the GSX folder: do not drop a GSX profile.
