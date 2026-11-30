# Implementation Plan: Isolated Soldier Action Extensions

**Spec**: [spec.md](spec.md)

## Summary

Identify genuinely suitable and permitted animation assets for the four remaining actions. Import and validate only the best-supported candidate, then add a narrow input-driven slice to the isolated motion pilot and verify the actual Humanoid clip in Unity before proceeding to the next action.

## Design Decisions

- Keep the requested actions distinct: bayonet attack, dedicated sprint, prone-to-standing and crouch-to-standing.
- Check full-body motion, source skeleton/avatar compatibility, clip boundaries, weapon interaction, and licensing before implementation.
- Reuse a clip only when its pose and intent match the requested action; do not relabel an unarmed strike, ordinary run, or static pose.
- Preserve the accepted grenade and rifle pilots and all earlier standalone builds.
- When a viable source is not available, document the evidence and blocker rather than creating a misleading fallback.

## Validation

For each action that can proceed: run the existing input checks, capture the Unity Animator state and clip, inspect multiple camera angles and transitions, then build to a fresh standalone output directory. Scripted capture remains distinct from user acceptance.
