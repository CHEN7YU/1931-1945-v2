# Quickstart: Rifle Aim, Fire, and Reload Pilot

## Prerequisites

- Unity `6000.3.29f1` installed at the path expected by `Tools/RunPilot.ps1`.
- The isolated pilot project and its locally installed source assets.
- PowerShell, .NET 8 SDK, FFmpeg, and FFprobe for the scripted capture.

## Automated Checks

From `Unity动作小样-候选比较\Unity工程`:

```powershell
dotnet run --project Tools\MotionPilotInputChecks\MotionPilotInputChecks.csproj
.\Tools\RunPilot.ps1 -OutputDirectory 'C:\repo\shanhe v2\Unity动作小样-步枪动作链-脚本对照'
```

Use a new or empty output directory. The capture must contain 1,200 frames per view at 30 fps, keep the rifle enabled, and record both movement and combat state/clip evidence.

Build a separate interactive pilot:

```powershell
.\Tools\RunPilot.ps1 -Mode Player -OutputDirectory 'C:\repo\shanhe v2\Unity动作小样-步枪动作链-可玩版'
```

## Controls

- `W` / `Up`: walk forward; `S` / `Down`: walk backward.
- Hold `Shift`: run. Release movement keys to stop.
- `A` / `D` or arrow keys: turn.
- `1` / `2`: switch turn candidate; switching resets the pose.
- Hold the right mouse button: aim.
- Left-click while stably aiming: play one shot.
- `R`: reload.
- `Esc`: exit the standalone build.

## Live Review

1. Use the standalone build, not the production game.
2. Try aim, one shot, reload, release aim, and aim while walking. Repeat after switching each turn candidate.
3. Judge rifle grip, upper/lower-body continuity, transitions, and input responsiveness in live operation.
4. Record the human review separately. Automated capture and state CSV do not establish naturalness or user acceptance.

This pilot has no ammunition, projectile, hit detection, muzzle effect, first-person sight, or grenade.
