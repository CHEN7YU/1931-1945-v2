# Isolated soldier action extensions

## Goal

Continue the isolated Unity motion pilot with four user-requested actions: a bayonet attack, a dedicated sprint, a prone rifle-fire-to-locomotion sequence, and a single-knee rifle-fire-to-locomotion sequence. Each action must use an identifiable animation or a clearly documented, reviewable transition; similar names or static poses are not evidence that an action exists.

## Clarified firing sequences (2026-11-30)

- Kneeling: one knee rests on the ground while the opposite foot is planted; aim and fire the rifle, then rise and transition into either walking or running. The user explicitly confirmed single-knee kneeling, not a one-legged deep squat. An ordinary two-foot crouch is not a substitute.
- Prone: lie on the front of the body with the head lifted and face, gaze and rifle directed toward the forward target; aim and fire, then rise and transition into either walking or running. A face-down floor-facing pose or an unarmed recovery alone is not a substitute.
- These are complete armed action chains, not isolated get-up clips. Prior ordinary-crouch and unarmed-recovery screens remain historical diagnostics, not implementations of the clarified requirements.

## Single-knee variations (2026-12-01)

- Preserve the single-knee version shown in the walk/run comparison. The user likes it but finds its descent labored; add a second, more agile-looking variation rather than replacing it.
- The new variation must be reviewed as coordinated full-body motion, including weight transfer, planted support, rifle control and the rise into walking or running; increasing playback speed alone is not evidence that it looks more agile.
- Select between the two variations randomly once when a single-knee action begins, and keep that choice for its aim, shot and rise. Use an even choice in the isolated pilot until another distribution is requested.
- The user found the first alternative too slow and asked that its pace reflect the wartime setting. For the next isolated experiment, target a low, aimed pose within 0.7 seconds of starting, followed by a short settling interval before the firing animation. This is a game-animation target, not a claim about historical combat or a universal human reaction time.

## Acceptance

- Each action is implemented as an independent, input-driven pilot slice, with explicit start, completion and return states.
- The dedicated sprint uses a distinct sprint motion, not merely a higher speed applied to the existing run clip.
- Both firing sequences visibly include a stable aiming pose, the existing pilot's firing animation, a suitable full-body rise, and a continuous handoff into the accepted locomotion candidate. Demonstrate walking and running exits separately; returning only to standing idle is insufficient.
- Kneeling shooting preserves the single grounded knee and opposite planted foot. Prone shooting keeps the head and rifle aimed forward rather than burying the face in the floor; support and aiming must not be manufactured through extreme neck or ankle rotations.
- Stable firing has a coherent rifle grip and shoulder relationship. During the rise, any release of a support hand must be deliberate and compatible with body support and weapon control; do not force a standing two-arm hold over the whole get-up.
- Review the whole chain for weight transfer, knee/foot/hand support, foot sliding, weapon/body/ground intersections, collision/root ownership and the rise-to-movement transition. Bone heights or minimum mesh clearances alone do not establish contact or naturalness.
- The bayonet action visibly uses a compatible rifle/bayonet pose; unrelated knife or unarmed strikes do not qualify.
- Candidate assets are compatible with the pilot Humanoid avatar and have recorded provenance and terms permitting the intended use.
- Automated playback records the actual source clip/state; the user reviews the isolated pilot before production integration.
- Both knee variations remain available in the isolated pilot. Repeated action starts can select either variation; a choice cannot change during one action. The original variation remains unchanged, and the new one is subject to visual review.

## Boundaries

Keep all changes inside the isolated pilot. No production character/gameplay integration, damage, hit detection, or distribution of restricted third-party source files. If an action lacks a suitable licensed asset, record the blocker and do not mislabel a substitute.
