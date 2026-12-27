# Measures how evenly MindSim's picture runs on this computer: the app walks by itself through all its views
# ("--frame-log 0 walk", see Gui/FrameWalk.cs) and writes down, station by station, how the picture ran.
# It only ever works in its own folder (-Work, below Release\ai-trial, which git ignores) and on a COPY of the
# collection; the real one under %LOCALAPPDATA%\MindSim is read, never written. Nothing is downloaded, and a
# MindSim that is already running is never closed: the step stops and says so.
# Steps, each by itself:  check | gen | big1 | big2 | model | fresh | fine-big | fine-fresh | old | pace
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\measure.ps1 -Step check
#   gen:   makes a kept world of 6000 lives and a book to go with it (made up by the app itself)
#   big1, big2: the walk through that world, without a model
#   model: the walk through a copy of the real collection, with the local AI as it is set there
#   fresh: the walk through a new world, as the app starts without the local AI
#   fine-big, fine-fresh: the same walks, and the log also says which part of the picture took how long
#   old:   half a minute of a new world with each exe in Release\Ideen, one after the other at the place of
#          Release\MindSim3D.exe (the graphics card may run at full speed only for that path); the exe that was
#          there is put back at the end
#   pace:  how many lines a minute the model writes, and how smooth the picture stays, with different words to the
#          engine: -Ways 'now=','threads=-t 4' -Seconds 100
#   -OneByOne: with any walk, every star, grain and line is handed to the graphics card by itself as it used
#          to be (MINDSIM_DRAW_ONE_BY_ONE=1), to compare both ways of drawing with the same exe
# While the app runs, the state of the graphics card is noted every two seconds (results\gpu-*.csv).
param(
    [string]$Step = 'check',
    [string]$Exe = 'C:\Development\MindSim\Release\MindSim3D.exe',
    [string]$Work = 'C:\Development\MindSim\Release\ai-trial\measure5',
    [switch]$OneByOne,
    [string[]]$Ways = @('now='),
    [int]$Seconds = 100,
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

# Messages go to the host, so that the function's only value is whether the run ended by itself.
function Run([string]$name, [string]$folder, [string[]]$arguments, [hashtable]$more, [int]$minutes, [string]$tag = '') {
    $busy = Running
    if ($busy -ne '') { Write-Host "STOP: already running: $busy. Nothing was measured and nothing was closed."; exit 2 }
    Write-Host "== $name$(if ($OneByOne) { ' (drawn one by one)' })"
    if ($OneByOne) { $more = $more.Clone(); $more['MINDSIM_DRAW_ONE_BY_ONE'] = '1'; if ($tag -ne '') { $tag = "$tag-one-by-one" } }
    Write-Host ("card before: " + (Card))
    $watch = $null
    $csv = Join-Path $out "gpu-$tag.csv"
    if ($tag -ne '' -and (Get-Command nvidia-smi -ErrorAction SilentlyContinue)) {
        $watch = Start-Process -FilePath 'nvidia-smi' -ArgumentList @('--query-gpu=timestamp,pstate,utilization.gpu,clocks.current.graphics,power.draw,temperature.gpu,memory.used', '--format=csv,noheader', '-l', '2') -RedirectStandardOutput $csv -WindowStyle Hidden -PassThru
    }
    $env:MINDSIM_AI_HOME = $folder
    foreach ($k in $more.Keys) { Set-Item -Path "env:$k" -Value $more[$k] }
    $started = Get-Date
    $p = $null
    try {
        $p = Start-Process -FilePath $Exe -ArgumentList $arguments -WorkingDirectory $here -PassThru
        $ended = $p.WaitForExit($minutes * 60000)
    }
    finally {
        foreach ($k in $more.Keys) { Remove-Item -Path "env:$k" }
        Remove-Item -Path env:MINDSIM_AI_HOME
        # Only what this script started itself is ever stopped: its own watch of the card, and its own run that did not end.
        # The watch is stopped here too when the app could not be started at all.
        if ($watch) { Stop-Process -Id $watch.Id -Force -ErrorAction SilentlyContinue }
    }
    if (-not $ended) {
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
        Write-Host "STOP: $name did not end within $minutes minutes. The run this script had started (process $($p.Id)) was ended."
        return $false
    }
    Write-Host ("ended after {0:0} s" -f ((Get-Date) - $started).TotalSeconds)
    if ($watch -and (Test-Path $csv)) {
        $rows = @(Get-Content $csv | Where-Object { $_ -match ',' })
        $states = ($rows | ForEach-Object { ($_ -split ',')[1].Trim() } | Group-Object | ForEach-Object { $_.Name + ' x' + $_.Count }) -join ', '
        $use = @($rows | ForEach-Object { [int](($_ -split ',')[2] -replace '[^0-9]', '') } | Sort-Object)
        if ($use.Count -gt 0) { Write-Host ("card while it ran: $states; in use {0} to {1} %, half of the time up to {2} %" -f $use[0], $use[-1], $use[[int]($use.Count / 2)]) }
        Write-Host "card every 20 s (time, state, in use, clock, power, heat, memory):"
        for ($i = 0; $i -lt $rows.Count; $i += 10) { Write-Host ("  " + $rows[$i]) }
    }
    return $true
}

function Result([string]$folder, [string]$name) {
    $frames = Join-Path $folder 'frames.txt'
    if (-not (Test-Path $frames)) { Write-Output "STOP: no frames.txt in $folder"; exit 4 }
    if ($OneByOne) { $name = "$name-one-by-one" }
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
    if (-not (Run 'making a book of 6000 lives' $big @('--book-test', 'universe', '6000', 'book-1.json') @{} 10)) { exit 3 }
    if (-not (Test-Path (Join-Path $here 'book-1.json'))) { Write-Output 'STOP: the book was not made'; exit 9 }
    if (-not (Run 'making a world of 6000 lives' $big @('--screenshot', 'gen.png', '900', 'ai-saved') @{ MINDSIM_PREVIEW_LIVES = '6000' } 5)) { exit 3 }
    Copy-Item (Join-Path $here 'book-1.json') (Join-Path $big 'collections\book-1.json') -Force
    Get-ChildItem (Join-Path $big 'collections') -File | ForEach-Object { "  {0}  {1}" -f $_.Name, $_.Length }
    exit 0
}

if ($Step -eq 'big1' -or $Step -eq 'big2') {
    if (-not (Test-Path (Join-Path $big 'collections\lives-1.jsonl'))) { Write-Output 'STOP: run step gen first'; exit 5 }
    if (-not (Run "walk through a world of 6000 lives, no model ($Step)" $big @('--frame-log', '0', 'walk') @{} 10 $Step)) { exit 3 }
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
    if (-not (Run 'walk through a copy of the real collection, with the model' $mine $arguments @{ MINDSIM_AI_MODEL = $model; MINDSIM_AI_ENGINE = $engine.FullName } 14 'model')) { exit 3 }
    Result $mine 'walk-model'
    $left = Running
    if ($left -ne '') { Write-Output "NOTE: still running afterwards: $left (not closed)" }
    exit 0
}

if ($Step -eq 'pace') {
    # How much the model writes a minute, and how smooth the picture stays, with different words to the engine.
    # Every run starts with the same copy of the real collection and shows the app as usual for -Seconds.
    if (-not (Test-Path $Real)) { Write-Output "STOP: no real collection at $Real"; exit 6 }
    $model = Join-Path $Real 'models\gemma-4-E4B-it-Q4_K_M.gguf'
    $engine = Get-ChildItem (Join-Path $Real 'engine') -Recurse -Filter 'llama-server.exe' -ErrorAction SilentlyContinue | Where-Object { $_.FullName -match 'vulkan' } | Select-Object -First 1
    if (-not (Test-Path $model) -or -not $engine) { Write-Output 'STOP: the larger model or the engine for the graphics card is not on this computer. Nothing is downloaded.'; exit 8 }
    foreach ($way in $Ways) {
        # "name=words to the engine", for example "threads=-t 4"
        $name, $words = $way -split '=', 2
        if (Test-Path $mine) { Remove-Item $mine -Recurse -Force }
        & robocopy $Real $mine /E /XD models engine /NFL /NDL /NJH /NJS /NP | Out-Null
        if ($LASTEXITCODE -ge 8) { Write-Output "STOP: copying the collection failed ($LASTEXITCODE)"; exit 7 }
        $more = @{ MINDSIM_AI_MODEL = $model; MINDSIM_AI_ENGINE = $engine.FullName; MINDSIM_AI_ENGINE_LOG = '1' }
        # "hands=1" among them: only one text at a time
        if ($words -match 'hands=(\d)') { $more['MINDSIM_AI_HANDS'] = $Matches[1]; $words = ($words -replace 'hands=\d', '').Trim() }
        if ($words) { $more['MINDSIM_AI_ENGINE_ARGS'] = $words }
        if (-not (Run "$name ($words)" $mine @('--frame-log', "$Seconds", 'ai', 'gpu') $more ([int]($Seconds / 60) + 3) "pace-$name")) { exit 3 }
        $frames = Join-Path $mine 'frames.txt'
        if (-not (Test-Path $frames)) { Write-Output "no frames.txt for $name"; continue }
        Copy-Item $frames (Join-Path $out "pace-$name.txt") -Force
        if (Test-Path (Join-Path $mine 'engine.log')) { Copy-Item (Join-Path $mine 'engine.log') (Join-Path $out "pace-$name-engine.log") -Force }
        Write-Output "---- $name ----"
        Get-Content $frames | Where-Object { $_ -match 'prompt \d+ tokens' -or $_ -like 'MindSim *' -or $_ -like 'all pictures:*' -or $_ -like 'while it*' -or $_ -like 'the hitches spent*' -or $_ -like 'local AI *' }
        # What it wrote: the lines the copy has and the real collection has not.
        $kept = @{}
        foreach ($file in Get-ChildItem (Join-Path $Real 'collections') -Filter 'collection-*.json') {
            $was = Get-Content $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
            foreach ($kind in $was.events.PSObject.Properties) { foreach ($row in $kind.Value) { $kept[[string]$row[0]] = 1 } }
        }
        $new = 0
        foreach ($file in Get-ChildItem (Join-Path $mine 'collections') -Filter 'collection-*.json') {
            $now = Get-Content $file.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
            foreach ($kind in $now.events.PSObject.Properties) {
                foreach ($row in $kind.Value) { if (-not $kept.ContainsKey([string]$row[0])) { $new++; if ($new -le 45) { Write-Output "   $($kind.Name): $($row[0]) | $($row[1])" } } }
            }
        }
        Write-Output "   $new new lines of events"
        Get-Content (Join-Path $out "pace-$name-engine.log") -ErrorAction SilentlyContinue | Where-Object { $_ -match 'offloaded|buffer size|checkpoint|re-processing' } | Select-Object -First 14
    }
    exit 0
}

$fresh = Join-Path $here 'fresh'

if ($Step -eq 'fresh' -or $Step -eq 'fine-fresh' -or $Step -eq 'fine-big') {
    $arguments = @('--frame-log', '0', 'walk')
    if ($Step -ne 'fresh') { $arguments += 'fine' }
    $folder = $big
    if ($Step -eq 'fine-big') {
        if (-not (Test-Path (Join-Path $big 'collections\lives-1.jsonl'))) { Write-Output 'STOP: run step gen first'; exit 5 }
    } else {
        if (Test-Path $fresh) { Remove-Item $fresh -Recurse -Force }
        New-Item -ItemType Directory -Force $fresh | Out-Null
        $folder = $fresh
    }
    if (-not (Run "walk ($Step)" $folder $arguments @{} 10 $Step)) { exit 3 }
    Result $folder "walk-$Step"
    exit 0
}

if ($Step -eq 'old') {
    $busy = Running
    if ($busy -ne '') { Write-Output "STOP: already running: $busy. Nothing was measured and nothing was closed."; exit 2 }
    $kept = Join-Path $here 'MindSim3D-current.exe'
    Copy-Item $Exe $kept -Force
    $builds = @(Get-ChildItem (Join-Path (Split-Path -Parent $Exe) 'Ideen') -Filter '*.exe' | Sort-Object Name) + @(Get-Item $kept)
    try {
        foreach ($build in $builds) {
            Copy-Item $build.FullName $Exe -Force
            if (Test-Path $fresh) { Remove-Item $fresh -Recurse -Force }
            New-Item -ItemType Directory -Force $fresh | Out-Null
            $tag = 'old-' + $build.BaseName
            if (Run ("{0} ({1} bytes)" -f $build.Name, $build.Length) $fresh @('--frame-log', '30') @{} 2 $tag) {
                $frames = Join-Path $fresh 'frames.txt'
                if (Test-Path $frames) {
                    Copy-Item $frames (Join-Path $out "$tag.txt") -Force
                    Get-Content $frames | Where-Object { $_ -like 'MindSim *' -or $_ -like 'all pictures:*' -or $_ -like 'while it was not writing:*' -or $_ -like 'the hitches spent*' }
                } else { Write-Output 'no frames.txt' }
            }
        }
    } finally {
        Copy-Item $kept $Exe -Force
        $f = Get-Item $Exe
        Write-Output ("put back: {0} is {1} bytes again" -f $Exe, $f.Length)
    }
    exit 0
}

Write-Output "unknown step $Step"
exit 1
