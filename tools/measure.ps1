# Measures how evenly MindSim's picture runs on this computer: the app walks by itself through all its views
# ("--frame-log 0 walk", see Gui/FrameWalk.cs) and writes down, station by station, how the picture ran.
# It only ever works in its own folder (-Work, below Release\ai-trial, which git ignores) and on a COPY of the
# collection; the real one under %LOCALAPPDATA%\MindSim is read, never written. Nothing is downloaded, and a
# MindSim that is already running is never closed: the step stops and says so.
# Steps, each by itself:  check | gen | big1 | big2 | model
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\measure.ps1 -Step check
#   gen:   makes a kept world of 6000 lives and a book to go with it (made up by the app itself)
#   big1, big2: the walk through that world, without a model
#   model: the walk through a copy of the real collection, with the local AI as it is set there
param(
    [string]$Step = 'check',
    [string]$Exe = 'C:\Development\MindSim\Release\MindSim3D.exe',
    [string]$Work = 'C:\Development\MindSim\Release\ai-trial\measure5',
    [string]$Real = (Join-Path $env:LOCALAPPDATA 'MindSim\LocalAI')
)
$ErrorActionPreference = 'Stop'
$here = $Work
$out = Join-Path $here 'results'
New-Item -ItemType Directory -Force $out | Out-Null

function Running {
    $p = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.Name -eq 'MindSim3D' -or $_.Name -eq 'llama-server' })
    if ($p.Count -gt 0) { return (($p | ForEach-Object { $_.Name + ' (' + $_.Id + ')' }) -join ', ') }
    return ''
}

function Card {
    $smi = Get-Command nvidia-smi -ErrorAction SilentlyContinue
    if ($smi) { return ((& nvidia-smi --query-gpu=name,utilization.gpu,memory.used,memory.total,pstate --format=csv,noheader) -join ' | ') }
    return 'nvidia-smi not found'
}

function Run([string]$name, [string]$folder, [string[]]$arguments, [hashtable]$more, [int]$minutes) {
    $busy = Running
    if ($busy -ne '') { Write-Output "STOP: already running: $busy. Nothing was measured and nothing was closed."; exit 2 }
    Write-Output "== $name"
    Write-Output ("card before: " + (Card))
    $env:MINDSIM_AI_HOME = $folder
    foreach ($k in $more.Keys) { Set-Item -Path "env:$k" -Value $more[$k] }
    $started = Get-Date
    $p = Start-Process -FilePath $Exe -ArgumentList $arguments -WorkingDirectory $here -PassThru
    $ended = $p.WaitForExit($minutes * 60000)
    foreach ($k in $more.Keys) { Remove-Item -Path "env:$k" }
    Remove-Item -Path env:MINDSIM_AI_HOME
    if (-not $ended) { Write-Output "STOP: $name did not end within $minutes minutes. It was left running (process $($p.Id)), nothing was closed."; exit 3 }
    Write-Output ("ended after {0:0} s" -f ((Get-Date) - $started).TotalSeconds)
    Write-Output ("card after: " + (Card))
}

function Result([string]$folder, [string]$name) {
    $frames = Join-Path $folder 'frames.txt'
    if (-not (Test-Path $frames)) { Write-Output "STOP: no frames.txt in $folder"; exit 4 }
    $kept = Join-Path $out "$name.txt"
    Copy-Item $frames $kept -Force
    # The whole log stays in the results folder. Printed here: its frame, the 25 longest hitches, and the summary.
    $lines = @(Get-Content $kept)
    $hitch = '^\s*\d+\.\d\s+\d+\.\d\s'
    $summary = 0
    for ($i = 0; $i -lt $lines.Count; $i++) { if ($lines[$i] -like 'in fixed measures*') { $summary = $i; break } }
    $hitches = @($lines | Where-Object { $_ -match $hitch })
    Write-Output "---- $name.txt: $($lines.Count) lines, $($hitches.Count) hitches ----"
    $lines | Select-Object -First $summary | Where-Object { $_ -notmatch $hitch }
    Write-Output "-- the longest hitches (when, ms, computing / drawing / showing):"
    $hitches | Sort-Object { [double](($_.Trim() -split '\s+')[1]) } -Descending | Select-Object -First 25
    $lines | Select-Object -Skip $summary
    Write-Output "---- end of $name.txt ----"
}

$big = Join-Path $here 'big'
$mine = Join-Path $here 'mine'

if ($Step -eq 'check') {
    $busy = Running
    if ($busy -eq '') { Write-Output 'running: neither MindSim3D nor llama-server' } else { Write-Output "running: $busy" }
    Write-Output ("card: " + (Card))
    $f = Get-Item $Exe
    Write-Output ("exe: {0} bytes, {1}" -f $f.Length, $f.LastWriteTime)
    if (Test-Path $Real) {
        Write-Output "settings of the real collection:"
        Get-Content (Join-Path $Real 'settings.json')
        Write-Output "files of the real collection (name, bytes):"
        Get-ChildItem (Join-Path $Real 'collections') -File | ForEach-Object { "  {0}  {1}" -f $_.Name, $_.Length }
        Write-Output "models and engines:"
        Get-ChildItem (Join-Path $Real 'models') -File -ErrorAction SilentlyContinue | ForEach-Object { "  {0}  {1}" -f $_.Name, $_.Length }
        Get-ChildItem (Join-Path $Real 'engine') -Recurse -Filter 'llama-server.exe' -ErrorAction SilentlyContinue | ForEach-Object { "  " + $_.FullName }
    } else { Write-Output "no real collection at $Real" }
    exit 0
}

if ($Step -eq 'gen') {
    # A kept world of 6000 lives, made up by the app itself (copies of the lives of a short run).
    if (Test-Path $big) { Remove-Item $big -Recurse -Force }
    New-Item -ItemType Directory -Force (Join-Path $big 'collections') | Out-Null
    Set-Content -Path (Join-Path $big 'settings.json') -Value '{"enabled":true,"collection":1}' -Encoding ASCII
    Run 'making a book of 6000 lives' $big @('--book-test', 'universe', '6000', 'book-1.json') @{} 10
    if (-not (Test-Path (Join-Path $here 'book-1.json'))) { Write-Output 'STOP: the book was not made'; exit 9 }
    Run 'making a world of 6000 lives' $big @('--screenshot', 'gen.png', '900', 'ai-saved') @{ MINDSIM_PREVIEW_LIVES = '6000' } 5
    Copy-Item (Join-Path $here 'book-1.json') (Join-Path $big 'collections\book-1.json') -Force
    Get-ChildItem (Join-Path $big 'collections') -File | ForEach-Object { "  {0}  {1}" -f $_.Name, $_.Length }
    exit 0
}

if ($Step -eq 'big1' -or $Step -eq 'big2') {
    if (-not (Test-Path (Join-Path $big 'collections\lives-1.jsonl'))) { Write-Output 'STOP: run step gen first'; exit 5 }
    Run "walk through a world of 6000 lives, no model ($Step)" $big @('--frame-log', '0', 'walk') @{} 10
    Result $big "walk-$Step"
    exit 0
}

if ($Step -eq 'model') {
    if (-not (Test-Path $Real)) { Write-Output "STOP: no real collection at $Real"; exit 6 }
    if (Test-Path $mine) { Remove-Item $mine -Recurse -Force }
    # A copy of the collection without the models and the engine (they are used where they are, read only).
    & robocopy $Real $mine /E /XD models engine /NFL /NDL /NJH /NJS /NP | Out-Null
    if ($LASTEXITCODE -ge 8) { Write-Output "STOP: copying the collection failed ($LASTEXITCODE)"; exit 7 }
    $settingsFile = Join-Path $mine 'settings.json'
    $settings = Get-Content $settingsFile -Raw | ConvertFrom-Json
    $file = 'gemma-4-E2B-it-Q4_K_M.gguf'
    if ($settings.model -eq 'gemma-4-e4b') { $file = 'gemma-4-E4B-it-Q4_K_M.gguf' }
    $model = Join-Path $Real "models\$file"
    $engines = @(Get-ChildItem (Join-Path $Real 'engine') -Recurse -Filter 'llama-server.exe' -ErrorAction SilentlyContinue)
    if ($settings.gpu) { $engine = $engines | Where-Object { $_.FullName -match 'vulkan' } | Select-Object -First 1 }
    else { $engine = $engines | Where-Object { $_.FullName -notmatch 'vulkan' } | Select-Object -First 1 }
    if (-not (Test-Path $model) -or -not $engine) { Write-Output "STOP: model $file or its engine is not on this computer. Nothing is downloaded."; exit 8 }
    $arguments = @('--frame-log', '0', 'walk')
    if (-not $settings.enabled) { Write-Output 'the local AI is switched off in the real settings: for this run it is switched on at 100 % on the graphics card'; $arguments += @('ai', 'gpu') }
    Write-Output ("model {0}, engine {1}, share {2}, graphics card {3}" -f $file, $engine.FullName, $settings.share, $settings.gpu)
    Run 'walk through a copy of the real collection, with the model' $mine $arguments @{ MINDSIM_AI_MODEL = $model; MINDSIM_AI_ENGINE = $engine.FullName } 14
    Result $mine 'walk-model'
    $left = Running
    if ($left -ne '') { Write-Output "NOTE: still running afterwards: $left (not closed)" }
    exit 0
}

Write-Output "unknown step $Step"
exit 1
