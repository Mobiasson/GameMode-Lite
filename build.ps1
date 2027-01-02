# Builds GameModeLite.exe with the compiler that ships with Windows. Nothing to install.
# Paths are relative because the compiler misreads /resource when the folder name has a space.
Push-Location $PSScriptRoot
try {
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /target:winexe `
        /out:GameModeLite.exe /r:System.Management.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll `
        /win32icon:GameModeLite.ico /win32manifest:app.manifest '/resource:GameModeLite.ico,icon.ico' GameModeLite.cs
} finally { Pop-Location }
