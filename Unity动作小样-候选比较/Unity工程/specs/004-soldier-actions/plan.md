# Implementation Plan: Isolated Soldier Action Extensions

**Spec**: [spec.md](spec.md)

## Summary

Identify genuinely suitable and permitted animation assets for the four remaining actions. For the clarified recovery requirements, prioritize coherent armed sequences: single-knee aim/fire to standing and locomotion, and forward-facing prone aim/fire to standing and locomotion. Import and validate only the best-supported candidate, then add a narrow input-driven slice to the isolated motion pilot and verify the actual Humanoid clip in Unity before proceeding to the next action.

## Design Decisions

- Keep the requested actions distinct: bayonet attack, dedicated sprint, prone rifle-fire-to-locomotion and single-knee rifle-fire-to-locomotion.
- Prefer compatible rifle-specific posture, firing and rise clips from the same rig or action set. An ordinary crouch, floor-facing prone pose or unarmed rise is not a completed substitute; retain previous screens only as diagnostics.
- Represent each firing chain with explicit aim/hold, fire, rise and locomotion states. Reuse the existing firing pilot and accepted walk/run blend rather than adding ballistics or a new locomotion system.
- Evaluate the standing-to-movement handoff as part of the full-body action, with separate walking and running demonstrations. A temporary idle blend can be an internal transition but is not the final demonstrated outcome.
- Match hand release, body support and rifle control to the rise motion instead of masking the entire sequence with a fixed standing hold. Verify the lifted, forward-facing head in prone aiming without extreme neck compensation.
- Check full-body motion, source skeleton/avatar compatibility, clip boundaries, weapon interaction, and licensing before implementation.
- Reuse a clip only when its pose and intent match the requested action; do not relabel an unarmed strike, ordinary run, or static pose.
- Preserve the accepted grenade and rifle pilots and all earlier standalone builds.
- In the isolated flat-floor kneel pilot, reuse a full `BakeMesh` destination and vertex list, apply only a temporary visual `Rig` offset, and restore it before the next animation update or when disabled. Keep cameras and character physics outside the rig, reject unsupported floors explicitly, and leave the sparse estimator and fixed-idle/timing diagnostics out of gameplay.
- Build an existing pilot scene with `MotionPilotBuilder.BuildSavedSceneStandalone`; `BuildStandalone` intentionally rebuilds it and is not appropriate when preserving the user's current scene edits.
- When a viable source is not available, document the evidence and blocker rather than creating a misleading fallback.

## Validation

For each action that can proceed: run the existing input checks, capture the Unity Animator state and clip, inspect multiple camera angles and transitions, then build to a fresh standalone output directory. For each firing chain, capture aim/fire followed by a rise into walking and a rise into running, with the head, rifle, supporting knee, feet and hands visible across the sequence. Scripted capture remains distinct from user acceptance.
