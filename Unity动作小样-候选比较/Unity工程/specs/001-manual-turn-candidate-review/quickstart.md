# Quickstart: Manual Turn-Candidate Review

## Prerequisites

- Open the isolated Spec Kit Unity project in Unity `6000.3.29f1`.
- Use the standalone review build produced from this project, not the production game.
- Keep the candidate source and license notes with the project.

## Controls

- `W` / `Up`: move forward
- `S` / `Down`: move backward
- Hold `Shift`: run
- `A` / `D` or `Left` / `Right`: turn
- `1`: same-author in-place turn animations with 90°/s stationary rotation
- `2`: corrected root-motion turn animations with hybrid rotation
- `Esc`: exit the standalone build

These are experimental pilot controls, not the production game's final key mapping.
When moving, both candidates turn at 120°/s. Switching candidates resets the pose.

## Live Review

1. Start the build and confirm the HUD shows the active candidate, controls, movement state, and focus state.
2. Select candidate `1`. Play the following sequence with the physical keyboard: walk forward, run forward, walk backward, run backward, turn left, turn right, quickly reverse direction, release movement keys, and turn while walking.
3. Select candidate `2`. Repeat the same sequence from the reset start position.
4. Move focus to another window while holding a movement key. Confirm the character stops; return focus and confirm there is no stale movement.
5. Watch both full-body and side views. Separately judge motion naturalness, foot sliding, rifle pose, and responsiveness.
   Pay particular attention to the first step immediately after releasing a stationary turn.
6. Record one outcome per candidate:

| Candidate | Live keyboard tested? | Naturalness / rifle pose / responsiveness notes | Decision |
|---|---|---|---|
| Fixed-rate in-place | | | Accept / Reject / Defer |
| Hybrid | | | Accept / Reject / Defer |

## Automated Evidence

The Editor recorder may generate scripted input, state records, and video. Label these as automated playback. They support repeatability checks but are not evidence of live keyboard control or subjective motion acceptance.
The transition-focused capture repeats the same right-turn-to-forward-walk and left-turn-to-forward-walk inputs for each candidate. Foot-joint positions and Animator transition flags are diagnostic samples only; they do not prove foot contact or absence of sliding.

## Expected Result

Both candidates use the same armed character and non-turn locomotion in the same scene. Their turn handling and turn clips are explicitly identified. No production-game asset or controller is changed.
