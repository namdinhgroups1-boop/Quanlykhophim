param([string]$InstallDir = (Join-Path $PSScriptRoot 'tools\ffmpeg'))
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$InstallDir = [IO.Path]::GetFullPath($InstallDir)
function Test-Ffmpeg([string]$Directory) {
    $ff = Join-Path $Directory 'bin\ffmpeg.exe'
    $probe = Join-Path $Directory 'bin\ffprobe.exe'
    if (!(Test-Path -LiteralPath $ff -PathType Leaf) -or !(Test-Path -LiteralPath $probe -PathType Leaf)) { throw 'Missing ffmpeg.exe or ffprobe.exe.' }
    $version = (& $ff -version | Out-String)
    if ($LASTEXITCODE -ne 0 -or $version -notmatch '--enable-gpl' -or $version -match '--enable-nonfree') { throw 'Expected redistributable GPL build.' }
    $encoders = (& $ff -hide_banner -encoders | Out-String)
    if ($LASTEXITCODE -ne 0) { throw 'Cannot list encoders.' }
    foreach ($enc in @('libx264','libx265','h264_nvenc','hevc_nvenc','h264_qsv','hevc_qsv','h264_amf','hevc_amf')) {
        if ($encoders -notmatch ('(?m)^\s*V\S*\s+' + [regex]::Escape($enc) + '\s')) { throw "Encoder missing: $enc" }
    }
    & $probe -version | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'ffprobe cannot start.' }
    Write-Host ($version.Split("`n")[0])
}
if (Test-Path -LiteralPath $InstallDir) {
    Test-Ffmpeg $InstallDir
    Write-Host 'FFmpeg already installed. No files overwritten.'
    exit 0
}
$parent = Split-Path -Parent $InstallDir
New-Item -ItemType Directory -Force -Path $parent | Out-Null
$work = Join-Path $parent ('.ffmpeg-install-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
try {
    $url = 'https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-full.7z'
    $archive = Join-Path $work 'ffmpeg-full.7z'
    $shaFile = Join-Path $work 'ffmpeg-full.sha256'
    Write-Host 'Downloading GPL full Windows x64 directly from Gyan.dev...'
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing -Uri ($url + '.sha256') -OutFile $shaFile
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $archive
    $expected = [regex]::Match((Get-Content -LiteralPath $shaFile -Raw),'(?i)\b[0-9a-f]{64}\b').Value
    if (!$expected -or (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash -ne $expected) { throw 'SHA256 mismatch. Nothing installed.' }
    $unpack = Join-Path $work 'unpack'
    New-Item -ItemType Directory -Path $unpack | Out-Null
    # Native Windows tar can lose Unicode characters in absolute arguments.
    # Use ASCII relative arguments from the working directory instead.
    $seven = Join-Path $env:ProgramFiles '7-Zip\7z.exe'
    if (!(Test-Path -LiteralPath $seven -PathType Leaf)) {
        $sevenCmd = Get-Command 7z.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($sevenCmd) { $seven = $sevenCmd.Source }
    }
    Push-Location -LiteralPath $work
    try {
        if (Test-Path -LiteralPath $seven -PathType Leaf) {
            & $seven x 'ffmpeg-full.7z' '-ounpack' -y | Out-Null
        } else {
            $tar = Get-Command tar.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
            if (!$tar) { throw 'Install 7-Zip and retry.' }
            & $tar.Source -xf 'ffmpeg-full.7z' -C 'unpack'
        }
        if ($LASTEXITCODE -ne 0) { throw 'Extraction failed. Install 64-bit 7-Zip or move the app to an ASCII-only path and retry.' }
    } finally {
        Pop-Location
    }
    $candidates = @(Get-ChildItem -LiteralPath $unpack -Directory | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'bin\ffmpeg.exe') })
    if ($candidates.Count -ne 1) { throw 'Unexpected archive structure.' }
    Test-Ffmpeg $candidates[0].FullName
    # Keep upstream license and documentation alongside its binaries. No repackaging of FFmpeg.
    @("Source of this download: $url", "SHA256: $expected", 'FFmpeg sources: https://ffmpeg.org/download.html#source', 'Build provider: https://www.gyan.dev/ffmpeg/builds/') | Set-Content -LiteralPath (Join-Path $candidates[0].FullName 'KPM-download-info.txt') -Encoding UTF8
    if (Test-Path -LiteralPath $InstallDir) { throw 'Destination appeared; not overwriting.' }
    Move-Item -LiteralPath $candidates[0].FullName -Destination $InstallDir
    Write-Host "FFmpeg ready: $InstallDir"
} finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
