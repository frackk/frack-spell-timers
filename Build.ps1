$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$speechRoot = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL\System.Speech'
$speech = Get-ChildItem -LiteralPath $speechRoot -Filter System.Speech.dll -File -Recurse | Select-Object -First 1
$bin = Join-Path $PSScriptRoot 'bin'
$null = New-Item -ItemType Directory -Path $bin -Force
$executable = Join-Path $bin 'FrackSpellTimers.exe'
$sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' -File | Select-Object -ExpandProperty FullName

& $compiler /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 "/out:$executable" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.IO.Compression.dll /reference:System.IO.Compression.FileSystem.dll /reference:System.Runtime.Serialization.dll "/reference:$($speech.FullName)" $sources
if ($LASTEXITCODE -ne 0) { throw 'No se pudo compilar Frack''s Spell Timers.' }

$media = Join-Path $PSScriptRoot 'Media'
if (Test-Path -LiteralPath $media -PathType Container) {
    Copy-Item -LiteralPath $media -Destination $bin -Recurse -Force
}

if ($args -contains '-Check') {
    $report = Join-Path $bin 'verificacion.txt'
    $process = Start-Process -FilePath $executable -ArgumentList @('--check', ('"' + $report + '"')) -WindowStyle Hidden -PassThru -Wait
    Get-Content -LiteralPath $report -Encoding UTF8
    if ($process.ExitCode -ne 0) { throw 'Falló la verificación de Frack''s Spell Timers.' }
}
Get-Item -LiteralPath $executable
