# Isolated soldier action extensions

## Goal

Continue the isolated Unity motion pilot with four user-requested actions: a bayonet attack, a dedicated sprint, prone-to-standing, and crouch-to-standing. Each action must use an identifiable animation or a clearly documented, reviewable transition; similar names or static poses are not evidence that an action exists.

## Acceptance

- Each action is implemented as an independent, input-driven pilot slice, with explicit start, completion and return states.
- The dedicated sprint uses a distinct sprint motion, not merely a higher speed applied to the existing run clip.
- Prone-to-standing and crouch-to-standing visibly traverse a suitable transition; a crouch idle pose alone is insufficient.
- The bayonet action visibly uses a compatible rifle/bayonet pose; unrelated knife or unarmed strikes do not qualify.
- Candidate assets are compatible with the pilot Humanoid avatar and have recorded provenance and terms permitting the intended use.
- Automated playback records the actual source clip/state; the user reviews the isolated pilot before production integration.

## Boundaries

Keep all changes inside the isolated pilot. No production character/gameplay integration, damage, hit detection, or distribution of restricted third-party source files. If an action lacks a suitable licensed asset, record the blocker and do not mislabel a substitute.
