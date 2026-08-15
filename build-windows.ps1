$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$Compiler = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$Source = Join-Path $Root "ClaudeScienceBYOK-Control.cs"
$Icon = Join-Path $Root "ClaudeScienceBYOK.ico"
$Output = Join-Path $Root "ClaudeScienceBYOK.exe"

if (!(Test-Path -LiteralPath $Compiler)) {
    throw "C# compiler not found: $Compiler"
}

& $Compiler `
    /nologo `
    /codepage:65001 `
    /target:winexe `
    /platform:anycpu `
    /win32icon:$Icon `
    /reference:System.Windows.Forms.dll `
    /reference:System.Drawing.dll `
    /reference:System.Web.Extensions.dll `
    /out:$Output `
    $Source

if ($LASTEXITCODE -ne 0) {
    throw "C# compiler failed with exit code $LASTEXITCODE"
}

Write-Host "Built $Output"
