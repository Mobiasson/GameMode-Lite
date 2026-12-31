# Builds GameModeLite.exe with the compiler that ships with Windows. Nothing to install.
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /target:winexe `
    /out:"$PSScriptRoot\GameModeLite.exe" /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    /win32icon:"$PSScriptRoot\GameModeLite.ico" /win32manifest:"$PSScriptRoot\app.manifest" `
    /resource:"$PSScriptRoot\GameModeLite.ico",icon.ico "$PSScriptRoot\GameModeLite.cs"
