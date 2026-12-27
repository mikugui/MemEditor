# Rebuild speedhack_x64.dll from speedhack/speedhack.c using the portable Zig compiler (zig cc)
# If the compiler is missing, it is downloaded automatically from the Tsinghua PyPI mirror (ziglang wheel).
# Usage: powershell -ExecutionPolicy Bypass -File build_dll.ps1
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root 'speedhack\speedhack.c'
$out  = Join-Path $root 'speedhack_x64.dll'

function Find-Zig {
    $candidates = @()
    if ($env:ZIG) { $candidates += $env:ZIG }
    $tools = Join-Path $env:LOCALAPPDATA 'MemEditorTools'
    if (Test-Path $tools) {
        $candidates += (Get-ChildItem -Path $tools -Recurse -Filter zig.exe -ErrorAction SilentlyContinue | ForEach-Object { $_.FullName })
    }
    $cmd = Get-Command zig -ErrorAction SilentlyContinue
    if ($cmd) { $candidates += $cmd.Source }
    foreach ($c in $candidates) { if ($c -and (Test-Path -LiteralPath $c)) { return $c } }
    return $null
}

$zig = Find-Zig
if (-not $zig) {
    Write-Host 'zig not found, downloading portable ziglang from pypi.tuna.tsinghua.edu.cn ...'
    $ProgressPreference = 'SilentlyContinue'
    $tools = Join-Path $env:LOCALAPPDATA 'MemEditorTools'
    New-Item -ItemType Directory -Force -Path $tools | Out-Null
    $index = Invoke-WebRequest -Uri 'https://pypi.tuna.tsinghua.edu.cn/simple/ziglang/' -UseBasicParsing -TimeoutSec 30
    $href = [regex]::Matches($index.Content, 'href="([^"]*ziglang-0\.14\.1-[^"]+win_amd64\.whl[^"]*)"') | ForEach-Object { $_.Groups[1].Value } | Select-Object -First 1
    if (-not $href) { throw 'ziglang wheel not found on the mirror' }
    $url = ([System.Uri]::new([System.Uri]::new('https://pypi.tuna.tsinghua.edu.cn/simple/ziglang/'), ($href -split '#')[0])).AbsoluteUri
    $zip = Join-Path $tools 'ziglang-0.14.1-win_amd64.zip'
    curl.exe -L -s -S -m 600 -o $zip $url
    if ($LASTEXITCODE -ne 0) { throw 'download failed' }
    $dst = Join-Path $tools 'zig-0.14.1'
    if (Test-Path $dst) { Remove-Item -Recurse -Force $dst }
    Expand-Archive -LiteralPath $zip -DestinationPath $dst -Force
    $zig = (Get-ChildItem -Path $dst -Recurse -Filter zig.exe | Select-Object -First 1).FullName
}

Write-Host "zig: $zig"
Push-Location (Join-Path $root 'speedhack')
try {
    & $zig cc -target x86_64-windows-gnu -shared -O2 -o $out $src -lkernel32 -lwinmm
    if ($LASTEXITCODE -ne 0) { throw "zig cc failed, exit code $LASTEXITCODE" }
} finally { Pop-Location }
Write-Host "Build OK: $out"