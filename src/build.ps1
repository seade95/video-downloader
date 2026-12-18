# Build the Windows desktop app (requires the .NET Framework 4.x compiler that ships with Windows)
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$src = Join-Path $PSScriptRoot "VideoDownloader.cs"
$web = Join-Path $PSScriptRoot "..\web\index.html"
$ico = Join-Path $PSScriptRoot "app.ico"
$dist = Join-Path $PSScriptRoot "..\dist"
$out = Join-Path $dist "VideoDownloader.exe"
New-Item -ItemType Directory -Force $dist | Out-Null

# csc cannot overwrite a running exe
Get-Process VideoDownloader -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

$iconArg = @()
if (Test-Path $ico) { $iconArg = @("/win32icon:$ico") }

& $csc /nologo /target:winexe @iconArg /out:$out /resource:"$web",index.html `
    /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll $src

if ($LASTEXITCODE -eq 0) { "Build OK -> $out" } else { "Build FAILED (exit $LASTEXITCODE)"; exit 1 }
