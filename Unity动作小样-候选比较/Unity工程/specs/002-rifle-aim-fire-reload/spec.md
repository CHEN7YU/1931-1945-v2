# Feature Specification: Isolated Rifle Aim, Fire, and Reload Pilot

**Feature Branch**: `002-rifle-aim-fire-reload`

**Created**: 2026-11-30

**Status**: Draft

**Input**: User approved continuing the isolated Unity motion pilot after the walking prototype.

## User Scenarios & Testing

### User Story 1 - Review a rifle action chain (Priority: P1)

As a reviewer, I can aim, fire one shot, reload, and resume movement in the isolated armed-character pilot so I can judge whether the source animations and transitions are worth further work.

**Why this priority**: These are the next observable rifle actions after the walking and turning slice; they can be reviewed without introducing combat gameplay.

**Independent Test**: In the standalone pilot, hold the right mouse button, left-click once, press R, and move while aiming. Confirm the corresponding upper-body clips play, movement continues, and releasing aim returns to the lowered rifle pose.

**Acceptance Scenarios**:

1. **Given** the rifle is lowered, **When** the reviewer holds the right mouse button, **Then** the source aiming animation plays over the existing locomotion.
2. **Given** the character is stably aiming, **When** the reviewer clicks the left mouse button once, **Then** one shot animation plays and returns to aiming.
3. **Given** the character is aiming or has the rifle lowered, **When** the reviewer presses R, **Then** the reload animation plays and returns to aiming before the rifle is lowered on aim release.
4. **Given** aiming is held while moving, **When** the character walks, **Then** the movement layer remains active beneath the upper-body action layer.
5. **Given** the character is not aiming, **When** fire is requested, **Then** no shot animation is triggered and the HUD explains the rejected input.

### Edge Cases

- Fire pressed during an aim or action transition is rejected with a clear HUD message rather than queued.
- Focus loss clears aim and prevents stale combat input from persisting.
- Switching turn candidates resets the character to the pilot start pose and the lowered rifle state.
- Missing combat states or animation clips fail explicitly during scene construction or pilot startup.

## Requirements

### Functional Requirements

- **FR-001**: The pilot MUST remain isolated from the production game and use the existing armed character, rifle, and locomotion.
- **FR-002**: Holding the right mouse button MUST request the rifle aiming animation; releasing it MUST return to the lowered pose after any active action completes.
- **FR-003**: A left click MUST trigger one shot only while the aiming state is stable; invalid requests MUST not queue.
- **FR-004**: Pressing R MUST trigger the reload animation and return to aiming while aim remains held.
- **FR-005**: The combat layer MUST use the author's existing upper-body mask so locomotion can continue beneath rifle actions.
- **FR-006**: The HUD and quickstart MUST distinguish this animation pilot from gameplay; it has no ammunition simulation, projectile, hit detection, muzzle effect, first-person sight, or grenade.
- **FR-007**: Scripted capture MUST record the active combat state and clip, while clearly remaining labeled as automated evidence rather than human acceptance.
- **FR-008**: The pilot MUST preserve source-asset attribution and licensing notes and MUST NOT modify production-game assets or controllers.

## Success Criteria

- **SC-001**: Unity `6000.3.29f1` rebuilds the isolated scene without compilation errors.
- **SC-002**: Automated evidence for both turn candidates contains aiming, shooting, reloading, aimed walking, and return-to-lowered states using the expected source clips.
- **SC-003**: A shot requested without aim is rejected and does not trigger a shot state.
- **SC-004**: The standalone pilot builds and exposes the documented controls.
- **SC-005**: The user can judge naturalness and responsiveness in a separate live-play review; scripted playback alone does not satisfy this criterion.

## Assumptions

- The existing Kevin Iglesias rifle aim, aim-shot, and reload clips are the intended animation sources for this isolated prototype.
- The new combat layer reuses the source controller's `Shoots Upper Body` AvatarMask.
- Final key bindings and production combat behavior are not decided by this experiment.
