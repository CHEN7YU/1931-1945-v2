[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$OutputDirectory,

    [ValidateSet('Capture', 'Player')]
    [string]$Mode = 'Capture'
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$project = Split-Path $PSScriptRoot -Parent
$unity = 'C:\Program Files\Unity 6000.3.29f1\Editor\Unity.exe'
$output = [System.IO.Path]::GetFullPath($OutputDirectory)

if (-not (Test-Path -LiteralPath $unity -PathType Leaf)) {
    throw "Unity Editor not found: $unity"
}
if ((Test-Path -LiteralPath $output) -and -not (Test-Path -LiteralPath $output -PathType Container)) {
    throw "The output path is not a directory: $output"
}
if ((Test-Path -LiteralPath $output) -and @(Get-ChildItem -LiteralPath $output -Force).Count -ne 0) {
    throw "Use a new or empty output directory: $output"
}

if ($Mode -eq 'Capture') {
    $ffmpeg = (Get-Command ffmpeg -ErrorAction Stop).Source
    $ffprobe = (Get-Command ffprobe -ErrorAction Stop).Source
    if (-not (Test-Path -LiteralPath 'C:\Windows\Fonts\msyh.ttc' -PathType Leaf)) {
        throw 'The Windows Microsoft YaHei font is required to label the captured video.'
    }
    $overlay = Join-Path $PSScriptRoot 'CaptureOverlay.ffscript'
    if (-not (Test-Path -LiteralPath $overlay -PathType Leaf)) {
        throw "The capture overlay is missing: $overlay"
    }
}

New-Item -ItemType Directory -Path $output -Force | Out-Null
$log = Join-Path $output 'unity.log'
$captureDirectory = Join-Path $output 'frames'
$playerPath = Join-Path $output 'player\MotionPilot.exe'
$previousCapture = [Environment]::GetEnvironmentVariable('MOTION_PILOT_OUTPUT', 'Process')
$previousPlayer = [Environment]::GetEnvironmentVariable('MOTION_PILOT_PLAYER_OUTPUT', 'Process')

try {
    if ($Mode -eq 'Capture') {
        $method = 'MotionPilotBuilder.BuildAndCapture'
        [Environment]::SetEnvironmentVariable('MOTION_PILOT_OUTPUT', $captureDirectory, 'Process')
        [Environment]::SetEnvironmentVariable('MOTION_PILOT_PLAYER_OUTPUT', $null, 'Process')
    }
    else {
        $method = 'MotionPilotBuilder.BuildStandalone'
        [Environment]::SetEnvironmentVariable('MOTION_PILOT_OUTPUT', $null, 'Process')
        [Environment]::SetEnvironmentVariable('MOTION_PILOT_PLAYER_OUTPUT', $playerPath, 'Process')
    }

    $arguments = @(
        '-batchmode', '-projectPath', ('"' + $project + '"'),
        '-executeMethod', $method, '-logFile', ('"' + $log + '"'), '-force-d3d11'
    )
    $process = Start-Process -FilePath $unity -ArgumentList $arguments -PassThru -Wait
    if ($process.ExitCode -ne 0) {
        throw "Unity exited with code $($process.ExitCode). See $log"
    }
}
finally {
    [Environment]::SetEnvironmentVariable('MOTION_PILOT_OUTPUT', $previousCapture, 'Process')
    [Environment]::SetEnvironmentVariable('MOTION_PILOT_PLAYER_OUTPUT', $previousPlayer, 'Process')
}

if ($Mode -eq 'Player') {
    if (-not (Test-Path -LiteralPath $playerPath -PathType Leaf)) {
        throw "Unity reported success but the player is missing: $playerPath"
    }
    Write-Output "Standalone player built: $playerPath"
    return
}

$evidencePath = Join-Path $captureDirectory 'state-evidence.csv'
if (-not (Test-Path -LiteralPath $evidencePath -PathType Leaf)) {
    throw "Unity reported success but the capture evidence is missing: $evidencePath"
}
$evidence = @(Import-Csv -LiteralPath $evidencePath)
if ($evidence.Count -ne 1950 -or @($evidence | Where-Object { $_.rifle_active -ne 'True' }).Count -ne 0) {
    throw 'The capture does not contain 1950 frames with the rifle active.'
}
$discreteTransition = @($evidence | Where-Object {
    [double]$_.time -ge 50 -and [double]$_.time -lt 55 -and $_.locomotion_profile -eq 'discrete'
})
$speedBlendTransition = @($evidence | Where-Object {
    [double]$_.time -ge 55 -and [double]$_.time -lt 60 -and $_.locomotion_profile -eq 'speed_blend'
})
$phaseAlignedTransition = @($evidence | Where-Object {
    [double]$_.time -ge 60 -and [double]$_.time -lt 65 -and $_.locomotion_profile -eq 'phase_aligned'
})
if ($discreteTransition.Count -ne 150 -or $speedBlendTransition.Count -ne 150 -or
    $phaseAlignedTransition.Count -ne 150 -or
    @($speedBlendTransition + $phaseAlignedTransition |
        Where-Object { [string]::IsNullOrWhiteSpace($_.current_speed) }).Count -ne 0) {
    throw 'The matched discrete, speed-driven, and phase-aligned locomotion transition evidence is incomplete.'
}
foreach ($view in @('front', 'side')) {
    for ($index = 0; $index -lt 1950; $index++) {
        $path = Join-Path (Join-Path $captureDirectory $view) ('{0:D4}.png' -f $index)
        if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
            throw "A captured frame is missing: $path"
        }
    }
}

$front = Join-Path $captureDirectory 'front\%04d.png'
$side = Join-Path $captureDirectory 'side\%04d.png'
$video = Join-Path $output 'soldier-actions-scripted.mp4'
$filter = [System.IO.File]::ReadAllText($overlay, [System.Text.Encoding]::UTF8)
Push-Location 'C:\Windows\Fonts'
try {
    & $ffmpeg -hide_banner -loglevel error -framerate 30 -start_number 0 -i $front `
        -framerate 30 -start_number 0 -i $side -filter_complex $filter -map '[v]' `
        -frames:v 1950 -c:v libx264 -crf 18 -movflags +faststart $video
    if ($LASTEXITCODE -ne 0) {
        throw "FFmpeg encoding failed with exit code $LASTEXITCODE."
    }
}
finally {
    Pop-Location
}

$probeText = & $ffprobe -v error -select_streams v:0 -count_frames `
    -show_entries stream=width,height,nb_read_frames,avg_frame_rate -of json $video
if ($LASTEXITCODE -ne 0) {
    throw "FFprobe failed with exit code $LASTEXITCODE."
}
$streams = @(($probeText -join "`n" | ConvertFrom-Json).streams)
if ($streams.Count -ne 1 -or $streams[0].width -ne 1680 -or $streams[0].height -ne 720 -or
    [int]$streams[0].nb_read_frames -ne 1950 -or $streams[0].avg_frame_rate -ne '30/1') {
    throw 'The video dimensions, frame count, or frame rate are not as expected.'
}
& $ffmpeg -hide_banner -loglevel error -i $video -f null -
if ($LASTEXITCODE -ne 0) {
    throw "The generated video could not be decoded: $video"
}
$comparisonVideo = Join-Path $output 'walk-run-phase-ab-review.mp4'
& $ffmpeg -hide_banner -loglevel error -ss 55 -i $video -t 10 -frames:v 300 `
    -c:v libx264 -crf 18 -movflags +faststart $comparisonVideo
if ($LASTEXITCODE -ne 0) {
    throw "FFmpeg could not create the phase-alignment comparison: $comparisonVideo"
}
$comparisonProbeText = & $ffprobe -v error -select_streams v:0 -count_frames `
    -show_entries stream=width,height,nb_read_frames,avg_frame_rate -of json $comparisonVideo
if ($LASTEXITCODE -ne 0) {
    throw "FFprobe failed to inspect the phase-alignment comparison: $comparisonVideo"
}
$comparisonStreams = @(($comparisonProbeText -join "`n" | ConvertFrom-Json).streams)
if ($comparisonStreams.Count -ne 1 -or $comparisonStreams[0].width -ne 1680 -or
    $comparisonStreams[0].height -ne 720 -or [int]$comparisonStreams[0].nb_read_frames -ne 300 -or
    $comparisonStreams[0].avg_frame_rate -ne '30/1') {
    throw 'The phase-alignment comparison dimensions, frame count, or frame rate are not as expected.'
}
& $ffmpeg -hide_banner -loglevel error -i $comparisonVideo -f null -
if ($LASTEXITCODE -ne 0) {
    throw "The phase-alignment comparison could not be decoded: $comparisonVideo"
}
Write-Output "Scripted capture verified: $video"
Write-Output "Phase-alignment comparison verified: $comparisonVideo"
