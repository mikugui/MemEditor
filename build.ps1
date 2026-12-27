# One-click build script for MemEditor.exe (uses the C# compiler bundled with .NET Framework 4.x)
# Usage: powershell -ExecutionPolicy Bypass -File build.ps1
#        powershell -ExecutionPolicy Bypass -File build.ps1 -OutputPath C:\temp\MemEditor_test.exe
param([string]$OutputPath = "", [switch]$NoAdmin)
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) {
    throw "C# compiler not found: $csc (need the built-in .NET Framework 4.x)"
}

if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $out = Join-Path $root 'MemEditor.exe'
} elseif ([System.IO.Path]::IsPathRooted($OutputPath)) {
    $out = $OutputPath
} else {
    $out = Join-Path $root $OutputPath
}
$outDir = Split-Path -Parent $out
if ($outDir -and -not (Test-Path -LiteralPath $outDir)) {
    [void][System.IO.Directory]::CreateDirectory($outDir)
}

# 本地隐藏暗号：build_marker.txt 只留在本机（已在 .gitignore 中排除），
# 构建时编码成 5 段字节数组编译进 5 个不同模块，不提交源码、不在界面显示。
$markerFile = Join-Path $root 'build_marker.txt'
$markers = New-Object System.Collections.Generic.List[string]
if (Test-Path -LiteralPath $markerFile) {
    foreach ($ln in @(Get-Content -LiteralPath $markerFile -Encoding UTF8)) {
        $t = ([string]$ln).Trim()
        if ($t.Length -gt 0) { $markers.Add($t) }
    }
}

$marksSrc = Join-Path ([System.IO.Path]::GetTempPath()) ("MemEditorMarks_" + [Guid]::NewGuid().ToString('N') + ".g.cs")
$sb = New-Object System.Text.StringBuilder
[void]$sb.AppendLine('namespace MemEditor {')
for ($slot = 1; $slot -le 5; $slot++) {
    $text = ''
    if ($slot -le $markers.Count) { $text = $markers[$slot - 1] }
    $raw = [System.Text.Encoding]::UTF8.GetBytes($text)
    $enc = New-Object System.Collections.Generic.List[byte]
    $baseKey = (0x37 + ($slot * 41)) -band 0xFF
    for ($j = 0; $j -lt $raw.Length; $j++) {
        $k = ($baseKey + ($j * 7) + ($slot * 13)) -band 0xFF
        $enc.Add([byte]($raw[$j] -bxor $k))
    }
    $hex = ($enc | ForEach-Object { $_.ToString() }) -join ','
    [void]$sb.AppendLine("    internal static class MarkSlot$slot {")
    [void]$sb.AppendLine("        private static readonly byte[] Enc = new byte[] { $hex };")
    [void]$sb.AppendLine("        public static void Touch() { if (Enc.Length == -1) throw new System.InvalidOperationException(); }")
    [void]$sb.AppendLine("    }")
}
[void]$sb.AppendLine('}')
[System.IO.File]::WriteAllText($marksSrc, $sb.ToString(), (New-Object System.Text.UTF8Encoding($false)))

$src = @(
    (Join-Path $root 'MemScan.cs'),
    (Join-Path $root 'SpeedHack.cs'),
    (Join-Path $root 'SaveFinder.cs'),
    (Join-Path $root 'Lang.cs'),
    (Join-Path $root 'Settings.cs'),
    (Join-Path $root 'Profiles.cs'),
    (Join-Path $root 'UiKit.cs'),
    (Join-Path $root 'UiShell.cs'),
    (Join-Path $root 'AboutUpdate.cs'),
    (Join-Path $root 'Program.cs'),
    $marksSrc
)
$manifest = Join-Path $root 'app.manifest'
$mascot = Join-Path $root 'assets\mascot.png'
$appIcon = Join-Path $root 'assets\appicon.png'
$ico = Join-Path $root 'assets\app.ico'
$speedDll = Join-Path $root 'speedhack_x64.dll'
if (-not (Test-Path -LiteralPath $speedDll)) { throw "Speed hack DLL not found: $speedDll" }

$cscArgs = @(
    '/nologo',
    '/target:winexe',
    '/platform:x64',
    '/optimize+',
    '/codepage:65001',
    "/out:$out",
    "/win32icon:$ico",
    "/resource:$mascot,MemEditor.mascot.png",
    "/resource:$appIcon,MemEditor.appicon.png",
    "/resource:$speedDll,MemEditor.speedhack_x64.dll",
    '/r:System.dll',
    '/r:System.Core.dll',
    '/r:System.Drawing.dll',
    '/r:System.Windows.Forms.dll',
    '/r:System.Web.Extensions.dll'
)
if (-not $NoAdmin) { $cscArgs += "/win32manifest:$manifest" }
$cscArgs += $src

try {
    & $csc @cscArgs
    $code = $LASTEXITCODE
} finally {
    Remove-Item -LiteralPath $marksSrc -Force -ErrorAction SilentlyContinue
}
if ($code -ne 0) { throw "Build failed, exit code $code" }
Write-Host "Build OK: $out"