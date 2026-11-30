# Isolated grenade animation pilot

## Goal

Extend the existing isolated rifle pilot with the same author's left-handed grenade throw animation. This is an animation-only slice for user review, not a working grenade or production integration.

## Acceptance

- Press G while standing still with the rifle lowered to play `HumanM@ThrowGrenade01_L`, then return to the lowered rifle pose.
- Reject throw requests during movement, aiming, another action, or a transition; do not queue them.
- Preserve the existing walking, turning, aiming, firing and reloading behavior.
- Scripted evidence records the throw clip and return to rest; a separate human review remains required for visual quality and weapon handling.

## Boundaries

No grenade prop, projectile, blast, damage, ammunition or gameplay implementation. Do not change production code or distribute the source animation separately. The available package has no verified bayonet, dedicated sprint, prone-to-stand or crouch-to-stand clip; those remain separate, pending suitable assets and review.
