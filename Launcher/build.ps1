# Builds dist\Builder.exe.
# Requires a compiled GZDoom in ..\gzdoom-master\build\Release (or pass -EngineDir).
param([string]$EngineDir = "$PSScriptRoot\..\gzdoom-master\build\Release")
$ErrorActionPreference = 'Stop'
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$obj = "$PSScriptRoot\obj"; $dist = "$PSScriptRoot\dist"; $assets = "$PSScriptRoot\assets"
New-Item -ItemType Directory -Force $obj, $dist | Out-Null
Add-Type -AssemblyName System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem

if (-not (Test-Path "$EngineDir\gzdoom.exe")) { throw "gzdoom.exe not found in $EngineDir" }

# 0. Icons: multi-size .ico (PNG-compressed entries) from a square PNG.
function New-Icon([string]$png, [string]$ico) {
  $src = [System.Drawing.Image]::FromFile($png)
  try {
    $sizes = 256, 128, 64, 48, 32, 24, 16
    $blobs = foreach ($s in $sizes) {
      $bmp = New-Object System.Drawing.Bitmap $s, $s
      $g = [System.Drawing.Graphics]::FromImage($bmp)
      $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
      $g.DrawImage($src, 0, 0, $s, $s); $g.Dispose()
      $ms = New-Object System.IO.MemoryStream
      $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
      , $ms.ToArray()
    }
    $out = New-Object System.IO.MemoryStream
    $bw = New-Object System.IO.BinaryWriter $out
    $bw.Write([uint16]0); $bw.Write([uint16]1); $bw.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
      $s = $sizes[$i]; $d = if ($s -ge 256) { 0 } else { $s }
      $bw.Write([byte]$d); $bw.Write([byte]$d); $bw.Write([byte]0); $bw.Write([byte]0)
      $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]$blobs[$i].Length); $bw.Write([uint32]$offset)
      $offset += $blobs[$i].Length
    }
    foreach ($b in $blobs) { $bw.Write($b) }
    [System.IO.File]::WriteAllBytes($ico, $out.ToArray())
  } finally { $src.Dispose() }
}
foreach ($n in 'pb', 'builder') {
  if (-not (Test-Path "$assets\$n.ico") -or (Get-Item "$assets\$n.png").LastWriteTime -gt (Get-Item "$assets\$n.ico").LastWriteTime) {
    New-Icon "$assets\$n.png" "$assets\$n.ico"
  }
}

function New-Zip([string]$dir, [string]$zipPath, [string[]]$skipExt) {
  if (Test-Path $zipPath) { Remove-Item $zipPath }
  $root = (Resolve-Path $dir).Path.TrimEnd('\')
  $zip = [System.IO.Compression.ZipFile]::Open($zipPath, 'Create')
  try {
    Get-ChildItem $root -Recurse -File | Where-Object { $_.Extension -notin $skipExt } | ForEach-Object {
      $rel = $_.FullName.Substring($root.Length + 1).Replace('\', '/')
      [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $_.FullName, $rel, 'Optimal') | Out-Null
    }
  } finally { $zip.Dispose() }
}

# 1. Pack the engine (everything except debug/link leftovers) and the in-game menu mod.
New-Zip $EngineDir "$obj\engine.zip" @('.pdb', '.lib', '.exp', '.ilk', '.ini')
New-Zip "$PSScriptRoot\pbmenu" "$obj\pbmenu.pk3" @()

# Per-game main menu logo: assets\logos\<game id>.png -> logo_<id>.pk3 (graphics/PBLGLOGO.png).
$logoRes = foreach ($lg in Get-ChildItem "$assets\logos\*.png") {
  $stage = "$obj\logo_stage\$($lg.BaseName)"
  if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
  New-Item -ItemType Directory -Force "$stage\graphics" | Out-Null
  Copy-Item $lg.FullName "$stage\graphics\PBLGLOGO.png"
  New-Zip $stage "$obj\logo_$($lg.BaseName).pk3" @()
  "/resource:$obj\logo_$($lg.BaseName).pk3,logo_$($lg.BaseName).pk3"
}

# 2. Launcher stub (pb icon, game artwork embedded) -> embedded into the builder.
New-Zip "$assets\font" "$obj\font.zip" @()
$art = Get-ChildItem "$assets\art_*.png", "$assets\snd_*.wav" | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/win32icon:$assets\pb.ico" `
  "/out:$obj\stub.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll `
  /r:System.IO.Compression.dll "/resource:$obj\font.zip,font.zip" @art "$PSScriptRoot\src\Stub.cs" `
  "$PSScriptRoot\src\InstallForm.cs" "$PSScriptRoot\src\WadTools.cs"
if ($LASTEXITCODE) { throw "stub compile failed" }

# 3. Builder (builder icon) with stub + engine + menu pk3 embedded.
& $csc /nologo /target:winexe /optimize+ /platform:anycpu "/win32icon:$assets\builder.ico" `
  "/out:$dist\Builder.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll `
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  "/resource:$obj\stub.exe,stub.exe" "/resource:$obj\engine.zip,engine.zip" "/resource:$obj\pbmenu.pk3,pbmenu.pk3" @logoRes `
  "$PSScriptRoot\src\Builder.cs" "$PSScriptRoot\src\WadTools.cs"
if ($LASTEXITCODE) { throw "builder compile failed" }
Write-Host "Built $dist\Builder.exe"
