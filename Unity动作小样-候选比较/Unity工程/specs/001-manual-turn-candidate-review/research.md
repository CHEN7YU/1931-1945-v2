# Research: Manual Turn-Candidate Review

## Findings

- The Spec Kit workspace's `Assets/MotionPilot` project already has a live keyboard pilot, a two-view full-body/side presentation, an on-screen control HUD, and a deterministic Editor recorder. Its current turn behavior is fixed-rate rotation.
- The separate `SP-RapidHybrid` experiment contains the hybrid turn behavior, additional turn states, and locally derived proxy-corrected turn clips. Its live controls and non-turn movement states are close to the base pilot, but the implementations are not identical.
- Both projects target Unity `6000.3.29f1`. The existing source and license documentation must remain alongside any copied or derived turn assets.
- The active PowerShell policy prevented running the Spec Kit template-resolution script. The core plan template was inspected directly. No project extension configuration or existing feature directories were present.

## Decisions

### Use one selectable review build

- **Decision**: Add both turn candidates to the existing isolated pilot and make the active candidate selectable in the same standalone build.
- **Rationale**: A shared scene, actor, weapon, non-turn locomotion, and controls reduce comparison friction and make the test sequence easier to repeat.
- **Alternatives considered**: Keep separate executables. This avoids merging the experiments but requires relaunching and makes identical setup harder to verify.

### Preserve candidate-specific turn assets and label them

- **Decision**: Keep each candidate's turn handling and required turn clips explicit; document which turn clips and handling belong to each candidate.
- **Rationale**: The original in-place candidate uses same-author in-place turn clips and fixed 90°/s stationary rotation, whereas the hybrid uses corrected root-motion clips. The previous combined build mistakenly omitted the in-place candidate's turn animation and is not the intended comparison.
- **Alternatives considered**: Force both candidates to use one set of turn clips. That changes the existing candidate and could confound the behavior being reviewed.

### Separate automated checks from human acceptance

- **Decision**: Use the existing deterministic Editor recorder for state/input/render checks, then require a separate live keyboard review by the user.
- **Rationale**: Scripts can verify input transitions and state labels, but cannot establish motion naturalness, foot contact, weapon pose, or user acceptance.
- **Alternatives considered**: Treat a rendered scripted clip as acceptance. Rejected because it does not demonstrate real keyboard handling or subjective motion quality.

## Outstanding Risks

- The two isolated projects may have small controller or asset differences beyond the turn clips. The implementation must compare the relevant controller states and record remaining differences before claiming a controlled A/B comparison.
- Focus-loss input neutralization is currently guarded by application focus, but the post-focus regain behavior needs a manual check for stale held keys.
