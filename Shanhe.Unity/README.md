# Shanhe warehouse visual prototype

Unity 6.3 LTS `6000.3.29f1`, URP. This is a three-soldier control-handoff
prototype with a playable defense drill, not a finished campaign or a recreation
of all v3 rules.
There are no paid assets, cloud dependencies or external runtime services.
The HUD keeps its 16:9 layout centered across window aspect ratios.

### Nanjing 1937: Shangxinhe evacuation

Open **南京 1937 · 上新河撤离** from `Assets/Scenes/ShanheReview.unity` or the
Windows review launcher. Start outside Zhonghua Gate while 60 civilians walk
across Yuhua Bridge toward the city. The assault starts once every member of
that wave has crossed or died, or after at most 30 seconds; the opening wait
does not use up the 180-second defense. Hold the inner gate against 20
continuous seconds of enemy-only occupation. Withdraw through Shuixi Gate or
enter the dock approach at ground height to start the separate 180-second dock
defense. The dock can still fall after the embark order. Walk across the
gangway onto the ferry and press **F** to depart; the result follows physical
departure. The ferry also pauses when the game loses focus; **Enter** resumes it.

The five infantry encounters no longer stop just because the player is far
away. The gate and dock sections remain phase-specific, and ground combat
pauses during withdrawal and once the player boards. **Left mouse** fires, **right mouse** aims,
**R** reloads, **WASD** moves and **Shift** sprints. Click **开始守卫**, press
**Enter**, or just move with **WASD** to start. Mouse capture is only needed
for mouse look and firing; if it is lost, click the game to capture again
without firing. After **Esc** or switching away, press **Enter** or click
**继续** to resume.
At Zhonghua Gate the player and 32 AI defenders deploy in three sections;
eight 11-person opposing infantry sections enter from the south bank once
the opening assault starts. Initial entries and wiped-section replacements
share a three-second interval after successful entry and at most one attempt
per rendered frame. Replacements wait at least 17 simulation seconds; a blocked
rally retries without using the success cooldown. During withdrawal,
gate attackers proceed to reachable regroup posts and remain on the field
until the dock phase begins.

The Chinese sections field a SIG M1920 (花機關), a ZB-26 and a mortar; the
Japanese sections field two Type 11 light machine guns and two grenade
dischargers. Engineers and marksmen occupy their original slots but still use
ordinary rifle behavior. Shangxinhe still uses one 11-soldier preview section
per faction; the other three encounters remain small rifle patrols.

Before deploying, use **1–4** or the on-screen buttons to choose a rifle,
SMG, light machine gun, or mortar operator. Hold **left mouse** to fire an
automatic weapon; each has its own magazine and reload timing. The mortar
operator carries a rifle and a separate, limited supply of mortar rounds.
In combat, press **2** on a mortar operator to take out the tube. Stop on
flat ground and **left-click** to set it up; once ready, adjust the heading
and distance with the mouse (50–250), then **left-click** to fire. **1** switches
back to the primary weapon without refilling either weapon. Use **B** beside a
solid ledge to brace the primary weapon or release it; movement also releases
the brace. Support rounds take time to reach their target; walls can intercept
them and shield units from blast damage.

Player and friendly AI fire cannot damage civilians; hostile fire and
support impacts can hit them when not blocked by cover. A civilian reaching
the north bank is not the same as entering the city or crossing the Yangtze.
The Xinjiekou register is optional
and no longer gates departure. **F** also operates dwelling doors. **M**
opens the north-up city map, **Esc** pauses, **F5** restarts, and **F1** returns to the
launcher. Being defeated or falling out of the walkable area offers a return to
the last district checkpoint, restoring health and ammunition and resetting the
firefights.

The map uses the 497 parcels, 20 streets, and 35 fixtures extracted from the
published v1.46 `nanjing-city-layout.js` into `Assets/Resources/NanjingCityLayout.json`; gate,
wall, waterfront and berth positions follow the supplied battlefield, layout
and campaign files. The source layout is converted to Unity's camera axes so
Shuixi Gate is northwest of Zhonghua Gate and the old city is on the Yangtze's
east/southeast side. At Xinjiekou, the recessed storefronts, stepped commercial
facades, and enterable tea and rice shops are period-inspired, not reconstructions
of individual businesses. The Sun Yat-sen statue was moved to the square in
[1942](https://dag.nanjing.gov.cn/gzdt/202503/t20250321_5101367.html) and is not
part of the 1937 scene. Both ramparts and the west-wall breach can be explored.
Fire and smoke rise through the broken upper wall and roof of the Xinjiekou rice
shop and the collapsed shelter at Shangxinhe. A broken bridge railing, ruined
street fronts, and wind-driven low smoke carry the damage between landmarks.
Rubble and fire stay beside the evacuation corridor, clear of the register and
ferry approaches. These effects do not damage the player.
This is an offline stage-based combat chapter, **not** a complete copy of v1.46.
The other 120 civilians, waiting queues, five functional boats, civilian and AI
embarkation, the 120-second shore cutoff, squad handoff, friendly reserves,
fixed emplacements, grenades, demolition equipment, vehicles, and full building
interiors have not been ported. Only one player ferry currently departs.

### Three-versus-three prototype

The source project has an offline street skirmish entry: one player and two AI
teammates face three AI opponents. Eliminate the opposing team to win; if both
teams are eliminated together or 180 seconds pass, the round is a draw. Casualty
handoffs and grenades already in flight resolve before the result.

Use WASD and the mouse to move and look, left mouse to shoot, right mouse to aim,
Ctrl to crouch, Shift+W to sprint, R to reload and G to throw a grenade. Each
soldier has two grenades; Y switches to another surviving teammate. Grenades have
a three-second fuse and damage falls with distance; solid cover blocks the blast,
and explosions can hurt the thrower and teammates. The AI currently uses rifles,
not grenades. F5 starts a fresh round. This is local single-player with AI, not
online multiplayer. Older Windows builds predate this mode; create a new build
to include it.

**Current visual status:** the first-person arms have not passed visual
acceptance. `HandRefinementPreview` corrects discrete kinematic faults, but its
procedural sleeve proportions and loading deformation remain prototypes.
The replacement work now evaluates a paired first-person arm rig and authored
weapon animations, rather than treat contact/angle checks as finished art.

The launcher now uses the existing skinned soldiers and service rifle in its
warehouse sandbox and defense drill as well as street combat. The warehouse
environment and rules remain unchanged. Subsequent 3v3 character work adds a
skinned leather shoulder strap with stitching and buckle, adjusts the uniform
shade and sleeves, and closes a rear neck gap on both teams. An Azure OpenAI
concept image informed the strap and color; it is not included in the game or
treated as historical evidence. The cartridge pouches and their details now
follow the tunic's waist skinning during movement. AOAI-generated cloth and
leather studies are processed as tileable albedo and normal maps for the
existing skinned uniform and equipment materials. These are incremental
prototype surfaces, not finished character art: faces, clothing shape,
first-person sleeves and animations remain rough.

Two officer uniform studies, `NraOfficer` and `OpposingOfficer`, reuse the
existing humanoid skeleton and hands. They have peaked caps, tailored
four-pocket tunics, tall skinned boots, officer belts and shoulder straps,
white gloves, and provisional insignia. Regenerate them via **Shanhe > Prepare
officer uniform studies** after changing the source riflemen. They remain
third-person preview prefabs, not assigned to squads or the first-person view.
`NraInfantryStudy` and `OpposingInfantryStudy` similarly add fitted infantry
clothing, short boots with laces, field bags and a canvas pack with separate
shoulder webbing. The wrapped lower legs follow a tapered calf and ankle rather
than a circular tube. The two NRA studies taper the thighs into the knees
without changing the puttees or boot fit. The NRA infantry study has a worn
graphite M35 shell with mottled wear and head clearance. A shallow, arched front
peak blends into the shell, then drops ahead of the ear into a shortened rear skirt.
Its canvas-covered canteen has a separate cap and sits opposite the satchel.
The NRA officer cap has a forward-raised crown with gathered cloth at the sides
and back, diagonal cloth folds above the cap badge, a front band seam, an arched
black visor and a separate satin-leather strap. Both NRA studies have a sewn navy sleeve badge
with a pale border and sun embroidery. The infantry sun sits midway up the front
of the helmet shell; both headwear suns use brighter preview-only paint sized to
the concept's hat and helmet proportions. The officer's square chest badge sits just above the
wearer's left breast pocket, clear of the shoulder strap. The previews use folded collars
with separate piped edges and embroidered tabs, shaped garment folds, and
distinct wear textures on cloth and leather. A separate polish mask gives
boots, belts and leather pouches different highlights without brightening
their base color. The two NRA previews also use a separate portrait atlas with
less yellow skin and different reflectance for eyes, lips and cheeks. The study
head also relaxes the upper eyelids and continues the nape into the collar
without a separate neck sleeve. Use **Shanhe > Prepare four
uniform studies** to regenerate all four. These previews do not replace the
gameplay riflemen and are not historical reconstructions.
Keep the [original AI uniform concepts](../ArtReferences/UniformStudies/uniform-concept.png)
and the [AI-generated NRA headwear turnaround](../ArtReferences/UniformStudies/ai-headwear-turnaround.png)
as visual references. The side and rear views are AI interpretations, not historical sources.

The three friendly 3v3 soldiers use Kevin Iglesias' original humanoid skeleton,
animator layers and spine proxy. Their visible appearance is transferred at
runtime from `Assets\Resources\Characters\NraRifleman AOAI projection.prefab`.
The projection applies edited front/back references to the existing uniform,
trouser and leg-wrap meshes, blends part of the face into the licensed
Rocketbox head map, and uses a separate helmet texture. It is not a complete
AI-generated 3D character. The low-carry right hand and elbow are adjusted;
the existing project poses and procedural grip fitting supplement the original
rig for crouching, crawling and combat. In the opt-in Human1 trial, friendlies
instead keep Human1's own skeleton and bind poses while playing that Humanoid
controller. The three opposing 3v3 soldiers now use the same complete animation
path on their own original skeletons, instead of mixing the previous separate
torso and leg locomotion layers. They retain their opposing faces, uniforms,
equipment and unmodified mesh bind poses; their shoe surfaces provide native
rig ground contacts. Visible rifle fitting, AI muzzle positions and fallen
visuals follow the replacement rig for both teams. The first-person arms and
other modes retain their previous appearance and animation path.
The rifle remains a
Zhongzheng-style placeholder, with a base mesh approximately 1.11 m long
and a slightly larger world model, not an accurate
Hanyang 88 model. In street combat, the first-person bolt cycle shifts the
rifle inward, keeping the muzzle near its ready height and the operating hand
visible before returning to the ready pose. First-person shots leave a faint
puff after the flash, followed by the hand reaching for the bolt and the
spent casing exiting later in the stroke. When aim is held, the rifle returns
to the sight line as the bolt closes, without dropping to the low ready pose
or pulling the background out to hip-fire zoom. The operating hand reaches
in close to the handle with a turned palm and partly curved fingers, follows
the closing bolt, then finishes a short hand-only settle after the sight line
has recovered. During reload, a more diagonal view of the receiver separates
the thumb and cartridge stack from the rest of the hand.
The first-person report, continuous bolt slide, and bolt and clip cues are
synthesized in-game; no reference audio is shipped. Reload cues use dry
contact bursts and short friction sounds rather than pitched ringing.
The street-combat viewmodel uses a tighter first-person-only camera,
with a fuller fore-end and sleeves. Its bolt handle has a longer stem with a
broad root that tapers toward the unchanged knob. The hand follows the knob as
it moves. Its overlay camera moves in during
aiming, separates the front sight blade from the rear notch and cuts back the
visible stock. The first-person receiver uses a shorter, tapered tang and
rounded rails; the transverse bolt detail has a rounded end and a shallow
curve rather than a flat face. During reload the hand passes over the receiver,
then stays in frame and turns as the clip enters from underneath. A dark strip
crosses the middle of the brass cases. A cartridge-only reflection follows the
curved metal without changing the level lighting. The fingers curl along the
outside of the stack, and the skinned thumb stays above its top edge as it
presses. The exposed rounds tip slightly in sequence under pressure before
settling back into alignment. The close-up hand material adds palm creases and
soft skin highlights without changing the world soldier's material. After the
press, the hand sweeps sideways and the empty clip turns and drops behind the
receiver. It clears the bottom of the view as the fingers open, then the hand arcs
around the bolt knob on its way back to the grip. Rounded satin steel
shoulders carry the highlight along the receiver; brighter brass and a lightly
burnished walnut finish help separate the mechanism and clip from wood and
sleeves. Both rifles have a broader stock and receiver; only the third-person
model is uniformly scaled to read larger beside the soldier. The first-person changes leave the
sight line, obstruction checks, 0.65-second firing lock and reload durations intact.
The optional Human1 model, textures and Unity import metadata stay local; see
`Assets\Art\Characters\Human1Trial\README.txt` for setup. The default 3v3
appearance does not require the Human1 files.
The projection contains painted
lighting and perspective; its seams, hands and prone contacts are still
experimental and are not finished character art or historical evidence.

The local Kevin source and generated assets are not included in the repository.
To prepare them on another machine:

1. Obtain the author's **Human Soldier Animations FREE** Unity package from
   https://kevdev.itch.io/human-soldier-animations-free. Import or extract it
   into a separate staging project, not directly into this project.
2. Restore the matching FBX files into
   `Assets\Art\Animations\KevinSoldierFree`, keeping the `.meta` files already
   in this repository. Copy the remaining author assets and their original
   `.meta` files into `Assets\Kevin Iglesias\Human Animations`, preserving
   their package paths. Skip author entries whose GUID already exists under
   `Assets`; duplicating GUIDs can break both the source rig and animations.
   The author's `SoldierRifleM` prefab, controller, masks, scripts and their
   dependencies must be present. Keep these licensed files local.
3. Add a local assembly definition named `KevinPilot` under
   `Assets\Kevin Iglesias` for the author scripts. In the Unity Editor, select
   **Shanhe > Create AOAI projection candidate** if the projection prefab is
   missing, then **Shanhe > Prepare Kevin 3v3 rig**. Preparation creates an
   ignored local controller and prefab; it validates existing output instead
   of overwriting it and reports incomplete or missing assets.

**Shanhe > Select AOAI projection candidate** only selects the source prefab.
**Shanhe > Build offline review** prepares the Kevin rig before building;
the prepared-build entry point requires it to have been prepared already.
See `Assets\Art\Animations\KevinSoldierFree\SOURCE_LICENSE.txt` and
`ThirdPartyNotices.txt` for the author's redistribution restrictions.

The separate Kevin 3v3 preview is
`Builds\KevinRig3v3-20261207\Shanhe.exe`. Keep its complete folder and notices
together. The build and editor-driven 3v3 checks completed, but the standalone
player has not been manually played and the character art and prone contacts
have not passed visual acceptance.

The older Windows build with the earlier projection-only appearance is
`Builds\AoaiProjection3v3-20261207\Shanhe.exe`; keep the complete folder and
its notices together. It was built successfully but not manually played.
The older `Builds\CharacterDetail3v3-20261206\Shanhe.exe` and earlier builds
are unchanged.
The release player was started headlessly, but a full human-controlled match has
not yet been verified.

### Gait and carry preview (2026-11-26)

`Builds\GaitCarryPreview\Shanhe.exe` is a separate preview retaining the
first-person arm adjustments. It calibrates the standing walk/run blend,
orients the moving third-person rifle farther forward and smooths abrupt stops;
the original rifle dimensions are unchanged. Existing builds are preserved.

A native-window automated click entered the street encounter, which advanced
for about 52 seconds with AI kills. Human keyboard/mouse play, audio and a
complete human-controlled session remain unverified. A same-route scripted
comparison shows less positional snapping at stops but a larger peak rotation;
near-ground sole drift also remains. Prone/standing transitions still jump,
and the sleeves, soldier motion and uniforms are not visually finished. Reload
is procedural, not a paired historical stripper-clip animation.

### Arm alignment preview (2026-11-26)

`Builds\ArmAlignmentPreview\Shanhe.exe` is a separate preview of the street
prototype. It anchors the first-person shoulders and elbow hints to the camera,
adjusts the hip-fire rifle position and support hand, and smooths the trigger
finger's return during reload. It keeps the original rifle dimensions. The
previous builds are unchanged.

An automated click opened the native street scene; human keyboard/mouse play,
audio and a full session have not been verified. The reload is still procedural,
not a paired historical stripper-clip animation, and the sleeve, hand motion,
soldier gait and uniforms still need visual improvement. A same-source soldier
pose was evaluated but not integrated because its hands and rifle did not fit.

### Morning development preview (2026-11-26)

`Builds\MorningDevelopmentPreview\Shanhe.exe` is a new, non-final build of
the current street prototype. It includes the staggered soldier gait and helmet
fit changes; the historical paired bolt and stripper-clip actions remain studies,
not playable animations. The executable opened to its menu, but a background
click did not open the street entry, so native controls, audio and a complete
playthrough remain unverified. First-person framing and sleeves are not accepted.
Third-party notices are included in the build. The prepared-build entry point
refuses an existing output directory to avoid overwriting earlier previews.

Source changes after this build reduce torso-driven head sway for standing
third-person characters on the move and blend the correction out as they aim.
They also add Kevin Iglesias' free soldier walk/run clips on a synchronized
legs-and-foot-IK layer, while retaining the existing rifle-carry upper body,
head and navigation. The source clips are royalty-free for commercial games,
not CC0; obtain them from the author rather than redistributing their FBX files.
See `Assets\Art\Animations\KevinSoldierFree\SOURCE_LICENSE.txt` and
`ThirdPartyNotices.txt`. These changes are not in `MorningDevelopmentPreview`.
Natural gait, weight transfer and uniform geometry remain open visual work.
Later source revisions add eight-direction leg animation and a separately
weighted matching torso for forward movement. The torso weight fades away when
travel turns sideways or backward to avoid twisting the character toward the
travel direction. The arms still use the existing rifle pose and grip solver;
this is not a complete authored rifle locomotion set. These revisions are not
included in the existing preview builds.

### Gait development preview (2026-11-26)

`Builds\GaitDevelopmentPreview\Shanhe.exe` includes the head-stability and
reused-leg changes in a separate build directory. A later automated click in the
native window entered the street encounter, which advanced for about 30 seconds
and displayed squad kill notifications. Human keyboard/mouse play, audio and a
full session remain unverified. The earlier preview is preserved.
The `StreetReloadKeepsReusedSquadLegsMoving` PlayMode test checks the procedural
first-person reload while unpaused squad navigation uses the reused leg clips;
set `SHANHE_RIFLE_REVIEW_PATH` to record it. It stages a spent round without
firing a projectile; this is scripted motion evidence, not a keyboard
playthrough or an accepted reload.

### Frozen twelve-hour review (2026-11-26)

Run `Builds\Final12HourReview\Shanhe.exe` with its whole build folder and choose
the first street-combat entry. `Builds\Final12HourReview.zip` contains the same
complete folder and licenses. An extracted copy started and reached the street
via an automated click. In another native-window observation, AI teammates
finished all three waves in 77.3 seconds while the player did not move or fire;
all 12 enemies were defeated and all three squad members survived. Automated Z
and Escape inputs did not yield confirmed changes; human controls, audio and a
human-controlled full session remain unverified. Prior builds are untouched. This is a
work-in-progress prototype: the historically paired bolt/stripper-clip
animations, natural arms and polished uniforms are not finished or integrated.
Another background automation attempt did not confirm Escape in the settings
panel, firing in the street or the return-to-menu button. Its cause is unknown;
this is not evidence that physical keyboard and mouse controls fail.
After the freeze, a source-project PlayMode test completed three defense-drill
waves using synthetic keyboard/mouse events and direct input reads, including
ten shots and two reloads. This is not a native-window or street playthrough.
A separate full street Update-loop attempt could not complete because the
unfocused batch editor did not lock the cursor and the game automatically
paused; it does not establish whether physical input works or fails.
For a longer unpaused squad navigation capture, run the
`RefinedStreetSquadKeepsItsSourcePhasesDuringLiveNavigation` PlayMode test
with `SHANHE_RIFLE_REVIEW_PATH`, `SHANHE_GAIT_SIDE_REVIEW=1` and
`SHANHE_GAIT_LONG_REVIEW=1`. It records 300 frames of scripted hold, follow and
hold orders, not a human playthrough or proof of natural, slip-free movement.

### Paired first-person animation candidate

The CC BY 4.0 Cransh AK-74m sample, including DJMaesen's arms and
creationwasteland's rifle, is imported with official glTFast 6.21.0.
`Characters/PairedFirstPersonCandidate` contains the original rig, a native
Generic Avatar, four copied authored clips and a persistent Mecanim controller.
`PairedFirstPersonMotion` samples those clips without the old procedural grip solver.
The PlayMode `PairedFirstPersonTests` fixture places it in the actual street camera;
set `SHANHE_RIFLE_REVIEW_PATH` to a capture directory and
`SHANHE_CAPTURE_PAIRED_MOTION=1` to capture the complete original reload.
Set `SHANHE_PAIRED_LIVE_STREET=1` for explicitly stepped, unpaused NPC movement.
The default isolated capture pauses the background and is not soldier-motion evidence.

The original 4K albedo, normal and metallic/roughness maps are present.
The import required Unity's Image Conversion and Unity Web Request Texture modules.
The optional `KHR_materials_specular` extension remains unsupported and is reported.
Original licenses, fixed distribution revision and author links are retained in
`Assets/Art/FirstPerson/CranshAk74/SOURCE_LICENSE.txt`.
See the [original combined asset](https://sketchfab.com/3d-models/fps-ak-74m-animations-94be8385c402474cacd39bc096c6ca14)
and [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).

**This is a modern evaluation asset, not a historical weapon replacement.**
It demonstrates better source sleeve/glove topology and authored motion,
but reload framing, military clothing, bolt-action/stripper-clip adaptation and
gameplay integration remain unfinished. The normal street entry still uses the
previous viewmodel. No new standalone executable has been built for this candidate.

`Characters/PairedBoltFirstPersonCandidate` separately evaluates a CC BY 4.0
modified distribution of Cransh's paired sniper animation rig. The distributor
replaced the original Oleg Anufriev rifle with DJMaesen's separately credited
sniper and reduced maps to 1K. Credits, modification history, pinned revision and
download hash are in `Assets/Art/FirstPerson/CranshBolt/SOURCE_LICENSE.txt`.
The retained scene camera no longer matches the reposed meshes; the evaluation
uses their normalized glTF view origin instead. The second PlayMode test checks
real operating-hand, twist and bolt motion, plus weapon visibility, and captures
the complete authored firing/bolt cycle. This is not a historical stripper-clip
reload, an accepted final viewmodel, or normal gameplay integration.

The historical-registration PlayMode fixture retains the paired arms and places
the existing service rifle against the rendered trigger reference. It follows
the verified `Body_057` carrier's position/rotation without inheriting its scale.
The arms mesh is on `Object_9`; renderer selection uses its actual mesh identity.
The captured three-second idle preserves rifle dimensions and unpaused NPC
movement. This registration explicitly rejects non-idle actions: historical
bolt/stripper-clip contacts, military sleeves and normal gameplay are not adapted.
It is a registration study, not an accepted grip or historical animation set.
The study also measures the posed wrist/metacarpal skin against the actual stock
triangles. A measured 8.6 mm rigid registration correction reduces the initial
left-palm gap and right-palm penetration without changing authored arm poses.
The original prototype clearance bounds remain; these are not full anatomical
acceptance. A test-only source-recoil override verifies per-pose rigid following
without enabling historical firing or using the modern magazine reload.
`ServiceRifleAction.RefreshAuthoredCycle` can drive the existing 75-degree,
100-mm mechanism from explicit authored fractions without consuming ammo or
advancing the clock. It rejects stale open poses after cancellation and does
not implement reloads. Source-phase hand-surface measurements still show gaps
and penetration; the registered viewmodel remains idle-only. The original
1.6667-second clip also differs from the unchanged 0.65-second gameplay cycle,
so correct contact and playback timing are still required before integration.

`CorrectOperatingContact` now provides a bounded, explicitly invoked spatial
study on the original independent wrist-control hierarchy. It reuses the
soldier two-bone math, preserves segment lengths and the chest-side anchor,
and allows at most 30 mm wrist correction and 8 degrees of shoulder-link
rotation. Both minimum folded reach and maximum extension are checked.
Seventeen source-bolt-active samples measured a maximum 1.6 mm surface gap,
2.6 mm sphere penetration, 26.7 mm wrist offset and 1.62-degree shoulder turn.
Invalid targets are rejected without altering the pose; authored resampling
removes corrections. This retains the 3 mm prototype clearance bound, not
full grip, torque-transfer or collision acceptance. Authored hand orientation
and finger posing are retained, so rotational adaptation is still unfinished.

Set `SHANHE_CAPTURE_CORRECTED_BOLT=1` for all 51 indexed source-cycle captures,
including approach, bolt operation and recovery.
The fixture freezes the evaluated bones and advances a frame before capture
so GPU skinning reflects the correction, then restores the animator even if
capture fails. Every captured mechanism pose follows the source fractions,
not the old clock outside the contact window. The closed reference comes
from the firing clip's first frame, after checking its agreement with idle;
this avoids mistaking tiny inter-clip translation differences for an open
bolt after the cycle completes. Its explicit 310 mm foreground
trial keeps all selected operating-hand vertices within the perspective
frustum across the 17 samples, while preserving the camera origin.
However, upper-arm cut edges and operating-arm occlusion remain visible:
this is not accepted framing. `RegisterHistoricalRifle` defaults to zero
foreground displacement; the trial is opt-in, without bone or mesh scaling.
The 51-pose sequence has been encoded at 30 fps as an unfinished contact
study. It is not live gameplay or moving-soldier evidence. Reviewed approach
and recovery frames still expose the disconnected sleeve ends and heavy
occlusion. Measured nearest operating-hand skin depth is 274.0 mm, versus
405.6 mm for the foremost upper-arm joint across active poses; joint depth
does not locate the sleeve boundary or justify solving this with a larger
near plane.
The normal entry, gameplay clock, copied source clips and downloaded GLB
remain unchanged; historical public sampling still rejects non-idle actions.

The bolt candidate now persists a single-sided copy of its arm material.
This follows the distributor's [documented sleeve-interior treatment](https://github.com/birkmann/zugriff/blob/4d0802ca1f826b073c0235d775681bbbca1e265f/game/src/viewmodel.rs):
the original double-sided material rendered sleeve interiors when the
camera entered them. Back-face culling reduces that artifact without
editing geometry or importing the distributor's game code. It does not
fix the remaining cut-edge framing, military clothing or action adaptation.

### Reused soldier rifle jogging

The shared Chinese/opposing soldier controller now has a synchronized, masked
`Rifle upper body` layer using KayKit's CC0 `Running_HoldingRifle` torso/arms.
The base layer retains the Rocketbox root, head and timing. A later synchronized
leg-and-foot-IK layer replaces directional walk/run legs with the Kevin Iglesias
clips described above. A separate torso layer uses that gait when moving forward
and fades out for sideways or backward travel. A full-body KayKit replacement was rejected because its
retargeted stride and flight height did not match the existing movement.
`NraCombatAnimationAssets.PrepareRifleLocomotion` updates only this controller
and its mask, without regenerating first-person geometry. Normal street actors
use it, but the existing grip solver remains: tactical transitions and final
soldier animation/art acceptance are still unfinished.

Normal street actors now derive an independent loop phase from their stable
names without consuming combat RNG. Only walking/jogging, crouching and
crawling loops use this offset; one-shot actions and paused poses keep their
existing behavior. The default phase remains zero for study/first-person
consumers. The same-tick regression reproduced identical leg poses before
this change and now measures different leg poses in all three stances.

The live street review records 90 unpaused frames at 30fps, with each of two
followers travelling over 6m. Its fixed-position camera tracks the pair;
this is scripted navigation, not a keyboard playthrough or combat showcase.
Grip checks refresh the normal late pose after navigation and transport wrist
targets in rifle-local coordinates; they do not prove finger/skin contact.
The hidden donor skin is now fitted against both actual helmet shells,
including their side skirts rather than only a crown-height cutoff.
`NraSoldierAssets.PrepareHelmetFit` updates the existing shared head mesh only;
source FBX files, exposed lower skin, normals, UVs and facial rig are retained.
Idle/aimed skin clearance and eye/sight alignment are checked separately.
The inspected close-up street frame no longer shows the protruding hair
patch. Clothing detail and tactical motion still need refinement;
independent gait timing is not final soldier visual acceptance.

## Unified offline review

The new source entry `Assets/Scenes/ShanheReview.unity` joins the squad sandbox,
defense drill, separate rifleman study and street study without launching
another program. Its Chinese menu uses the already bundled OFL Noto font.
**F1** or **F1 返回主菜单** returns to the menu and discards the current encounter.
The first menu entry opens the offline 3v3 street skirmish. The launcher
sandbox and defense drill now reuse the street's skinned character prototypes.
There is no save-game persistence between entries. Existing standalone review
folders remain unchanged.

When a controlled rifleman is shown in a third-person review camera, holding
aim raises the rifle to the shoulder and aligns it with the player's view.
The barrel follows the raise and release without swinging above the aim
line. A standing sprint leans the body forward, tucks the rifle with both
hands, and matches stride cadence to actual travel above jogging speed.
The controlled third-person sprint keeps narrow steps from crossing without
pushing every landing outward. Each supporting sole follows the street
collider and holds briefly while the boot rolls from heel to toe. The hips
adjust to keep the supporting knee from locking, then ease back up through
push-off. Pelvic sideways travel, tilt and twist are reduced over the existing
foot lanes so recovery does not throw the whole body to one side. The correction
uses the thigh span, not assumed local bone Euler axes, and preserves each boot's
heading and contact target. The lifted leg keeps its authored timing and fore-aft swing;
only excessive inward travel is eased outward while well above the other foot.
The sole plant blends in promptly to reduce forward slip just after touchdown.
Chest twist stays subdued,
and the pose unwinds as the player brakes without changing speed or acceleration.
Controlled slow walking checks the rigidly skinned soles against the ground,
adjusts pelvis height and shifts the torso toward the supporting foot without
changing movement speed. A brisk forward walk keeps the authored walking
cycle instead of mixing in the jog, and retimes its cadence to travel.
These adjustments blend out when stopping, aiming,
crouching or sprinting. They do not lock the feet horizontally or replace the
authored gait or its transitions.

For 60 Hz sprint diagnostics, set `SHANHE_SPRINT_DIAGNOSTICS_PATH` to an absolute
CSV path and run `StreetControlledSprintKeepsSeparateFootLanesAndClosesTheStride`.
The export uses meters and character-relative right/forward/up axes. Contact is
minimum sampled sole clearance at or below 24 mm; an empty contact/gap means no
sole vertex was sampled within 18 cm of the actor base with a ground hit.
The separate `.sole.csv` uses the same vertex index over consecutive frames within
20 mm of the collider and reports signed horizontal velocity in m/s. The
`.plant.csv` records the support before grounding, anchor transitions, input and
output targets, blend weight, selected sole-section pivot and its rotation
compensation. The pivot index is within that section, not a skinned-mesh vertex ID.
Keeping aim held after an aimed shot preserves that pose through the bolt
cycle. The tracer and flash start at the visible muzzle and follow the brief
rifle and shoulder recoil. Hip fire remains available; this changes neither
first-person handling nor the hit ray.

### First-person hand correction (2026-11-25)

Run `Builds\HandRefinementPreview\Shanhe.exe`, choose the first entry
**精细人物街区实战（预览）**, and press **R** to reload or right mouse to aim.
Keep the complete 179-file folder. Earlier builds, including the 18:27
`RefinementSprintPreview`, are preserved and do not contain this correction.

The original licensed hand rig now resolves wrist direction and reach together
without reversing the loading hand or changing bone lengths. A stable hand-back
reference keeps the thumb within its actual cartridge contact range. The
first-person trigger finger blends back to its grip instead of switching
abruptly at half action weight; third-person finger behavior is unchanged.
The actual rifle now enters and leaves its loading pose with the existing
arm-reach curve, rather than teleporting at completion. Weapon timing,
ammunition, physical muzzle and pause behavior are unchanged.

The complete 3.8-second loading stroke was captured as 115 actual Unity GPU
frames and a silent 30fps video, including pickup, pressing, withdrawal and
return. The focused 44-case group passed before the final rifle-transition
change; the actual first-person motion case and 12 relevant cases passed after
final asset generation. This build has not had a new native keyboard, audio or
complete human playthrough. Cuffs, historically complete loading and natural
death motion still require refinement.

Final `Shanhe.Runtime.dll` SHA-256:
`3ECFA0C5DAA8103ABD87CDA6CE6CF7E2F3C2B5270A20AA550C39CD67D4FDB072`.
Session deliverables: `hand-refinement-final-reload.mp4`,
`hand-refinement-source.zip` (selected source/assets, not a full project),
`hand-refinement-preview.zip` (complete standalone), and
`hand-refinement-delivery-manifest.json` (per-file/archive verification).

### Earlier refinement sprint preview (2026-11-25 18:27)

Run `Builds\RefinementSprintPreview\Shanhe.exe` and choose
**精细人物街区实战（预览）**. Keep the entire 179-file folder with its notices.
This is a new non-development build; all earlier preview folders are preserved.

The street encounter now uses refined skinned riflemen on both sides. The
opposing prototype reuses the licensed human, garment meshes and free movement
clips, with separate khaki materials, a Type 90-inspired helmet and small star.
It removes the friendly national insignia, collar tabs and German-style helmet
vents without recoloring shared friendly assets. This is not a finished
historical Japanese soldier: the shared human, clothing cut, boots, strap and
service rifle remain provisional. This older build's sandbox/drill still use
their geometric placeholders.

The rifle stock reuses verified CC0 Poly Haven `fine_grained_wood` scans by
Rob Tuytel. Loading now has a vertical cartridge stack and downward feed,
bounded articulation of the original thumb, and an empty clip that follows the
hand out of the receiver before bolt closure. These are adaptations of the
existing rifle and licensed rig, not a downloaded finished WWII FPS framework.
Weapon timing, ammunition, physical muzzle and pause rules are unchanged.
Upper trouser weights now follow the pelvis rather than tearing away during
crouching. Standing shoulder/cheek fitting uses the actual clothing and visible
eye landmark, with original neck/head lengths and bounded rotation.

The full focused 44-case character/launcher/physical-fire group passed; all 23
relevant cases passed again after final asset generation and the menu/pause
scope-text update. Actual GPU views include both factions, standing/crouching/
prone loading, first-person thumb contact and empty-clip withdrawal. The final
native menu and street entry with its hands/HUD were cold-opened; losing focus
automatically paused the encounter. Only the owned preview window was closed.
This is not native physical-keyboard, audio or complete human-playthrough
coverage. Refined deaths still use the previous frozen-pose fall; dedicated
first-person cuffs/fingers, natural death clips and historically complete
uniforms/loading remain unfinished.

Final `Shanhe.Runtime.dll` SHA-256:
`562B1208CDC8CD5648A3F264635CF688A1D5BC71916F22D95779C0473464C877`.
Session deliverables are `renewed-refinement-preview.zip` (complete standalone)
and `renewed-refinement-source.zip` (selected current source/assets, **not** a
complete Unity project backup). Per-entry verification and archive hashes are
recorded in `renewed-refinement-delivery-manifest.json`.

### Earlier combat actions preview (2026-11-25 16:45)

Run the final 16:45 build at `Builds\CombatActionsPreview\Shanhe.exe` and choose
**精细人物街区实战（预览）**. Keep the entire folder, including its license
notices; the earlier `RefinedCombatPreview`, `Candidate` and `Review` remain
separate. This is a refinement prototype, not a finished historical mission.

The three friendly riflemen now support standing, crouching and prone movement
in the actual encounter. Crouch idle reuses MIT Rocketbox; crouch movement and
crawl reuse the free CC0 KayKit Character Animations 1.1 export, retargeted to
the existing Humanoid. Navigation still owns displacement. **Ctrl** toggles
crouch, **Z** prone, **R** reload, right mouse iron sights, **Esc** pause and
**F1** menu.

First-person hands and sleeves reuse the original licensed skin, clothing and
articulated rig. A fixed-FOV URP overlay keeps the viewmodel independent of
world zoom. The existing rifle has a separate moving bolt; the operating hand,
bolt and visible loading accessories follow the actual weapon timers, including
pause and reload cancellation on death. No extra ammunition or faster action
timings are granted. Loading accessories and their adaptation are prototype
work, not a downloaded finished WWII stripper-clip animation.

Known limitations: close-up cuffs/fingers still need dedicated first-person
art refinement; enemies remain geometric; refined deaths retain the previous
frozen-pose fall. Both free death takes were evaluated but rejected because
retargeted torsos floated above the floor; that experiment is not included.
Actual editor/GPU action views and a native menu/street entry were observed.
Native physical-keyboard, audio and a complete human playthrough remain
unverified.

The full standalone folder contains 179 files. Its `Shanhe.Runtime.dll`
SHA-256 is
`A7E1F8C74412F00402FD2464771C2BE628275A8798EA1D007FCD543EE31BD3F7`.
The 16:46 native check confirmed the relocated player status strip no longer
covers the hands. Prior previews were preserved.

### Earlier refined street-combat preview (2026-11-25 15:16)

Run `Builds\RefinedCombatPreview\Shanhe.exe` and select the first menu entry,
**精细人物街区实战（预览）**. Keep the entire folder and bundled license notices.
This separate non-development build does not overwrite `Candidate` or `Review`.
For this project, prefer existing/free reusable assets before custom work;
the preview reuses the already licensed MIT Rocketbox humanoid and locomotion,
existing skinned period clothing, detailed service rifle and accepted street.
No paid framework, new package, login or asset upload was needed.

The three friendly combat actors now use those refined models and speed-driven
idle/walk/run animation, with navigation as the sole movement authority.
Existing shoulder/hand fitting drives the visible rifle; physical AI shots
originate at its actual muzzle and wait for shouldering. Pausing reapplies the
hand pose without advancing animation, avoiding the floating-rifle integration
bug found in the initial GPU review. The street has its own collider-derived
NavMesh, wave approaches and depot objective. Initial deployment is centered
in the loading entrance so the timber columns do not invalidate follow slots.
First-person iron sights, ammunition, damage, death/handoff, clean restart and
return to the original sandbox are connected.

Scope is deliberately incomplete: standing only; crouch/prone, full reload and
death clips, refined enemy art and first-person arms remain pending. A refined
casualty retains its frozen skinned pose and detached rifle, not a finished death
animation or ragdoll. Enemy combat art remains geometric. Graybox-only fixed
showcase cameras are unavailable in this mode. This is not a finished historical
mission, a balance claim or proof of a complete player-driven street victory.

Editor checks include actual movement and bone motion, paused hand contact,
an unopposed attacker physically reaching the depot, first-person physical kills,
normal AI shots, handoff and scene cleanup. All32 preserved character-study
checks passed again;53 distinct focused cases have passing evidence across
the latest integration groups, not a full-project regression run.
Actual GPU views of the refined actors, carry/aim and first-person sights were
inspected. The final executable was cold-launched; its five-entry Chinese menu
and new street encounter opened, with both followers guarding rather than
reporting unreachable formation slots. This is native UI observation, not
physical-keyboard, audio or human-playthrough coverage.

**Shanhe > Build offline review** prepares all four scenes and writes
`Builds\Review\Shanhe.exe` with `BuildOptions.None`. Keep the complete folder
and its license notices together. The unified candidate has been built and
its four entries and menu-return buttons reviewed in the actual executable.
It also includes the latest stationary-turn support and finite-distance
braking refinements below; older standalone executables remain unchanged.
The global return button scales with window height rather than remaining
tiny on a high-resolution display. Integration review is ongoing.

**Previous protected candidate (2026-11-25 14:10):**
`Builds\Candidate\Shanhe.exe` contains the headroom-feedback and last-seen
memory follow-ups, final spread-ray safety and long-range rifle rules below,
plus F6 shoulder/lower and adaptive hand-detail cameras in the separate study,
contextual infantry X orders, physical rifle accuracy and autonomous
single-leaf door passage, discoverable frame interaction and motion cues,
and bounded AI carry/turn follow-ups described below.
All168 rendered checks have passing evidence:136 gameplay/launcher/street
cases completed in seven bounded groups on Nov25 at14:09, and32 unchanged
preserved-character checks (the latter rerun on Nov24 at22:09).
All46 core checks passed again at22:01.
Study input was exercised through the editor Input System,
not native physical keys; shared-camera GPU captures do not include IMGUI.
It is a complete non-development offline build, not a TestRunner player.
Native review of the 20:44 package covered the menu, study buttons and six
viewpoints, shoulder/lower and walk/jog transitions, street entry and return,
and an actual 39.4-second squad-loss result with zero enemy casualties.
These are bounded observations, not physical-keyboard or performance coverage.
The 21:01 package also reached an actual 180-second timeout with two enemy
casualties and one friendly survivor; its result scene-view button worked.
The 21:10 package was cold-launched; 21:39 was not native-launched.
The 21:51 package has now cold-launched and reached an actual52.0-second
unassisted squad-loss result with zero enemy casualties. After the final
handoff, scene viewing opened successfully with no surviving controlled actor.
Its revised footer, next viewpoint, return to the still-paused result and
global menu return were visually exercised; this candidate was then closed
normally. Physical keyboard input, door prompt appearance and actual audibility
remain unreviewed. A synthetic Escape had no effect and is not hardware evidence.
The23:24 build was cold-launched: sandbox entry, its paused instructions,
menu return and normal exit were observed. No door closeup or physical input
coverage was obtained. The morning door-navigation build has not been native-launched;
the earlier combat-result observations belong to21:51, not a new human playthrough.
The09:10 compact-casualty build was cold-launched and its Chinese four-entry
menu was observed. A background click on the defense entry produced no visible
transition; no gameplay or physical-key coverage was obtained. Its own window
was closed through the native close control and confirmed absent afterward.
The09:41 incoming-direction build has not been native-launched.
The10:31 stair-support build was cold-launched at10:51. The sandbox's paused
instructions opened, then its defense button started a real unassisted encounter.
The native result reported63.9 seconds, three enemy casualties and zero friendly
survivors. After handoff finished, scene viewing and its next viewpoint worked;
fallen geometric soldiers remained visible by the warehouse. Returning kept
the result and66.8-second simulation display unchanged, then the global menu
return and ordinary exit worked. Its own window31854784 was confirmed absent.
This is native UI and unattended combat observation, not a human playthrough,
physical-key input, audibility review or native verification of stair poses.
The13:50 contextual-hint build has not been native-launched; those observations
belong to the10:31 build, not a new playthrough.
The14:10 build was cold-launched and its five paused scene viewpoints were
visually traversed, including the new door closeup and wrap back to courtyard.
The closeup visibly frames the open leaf, jambs, lintel and passage without
the adjacent masonry blocking the shot. During return navigation Computer Use
reported user input; re-observation showed an active defense preparation.
Automation stopped manipulating that window and did not close it. This does
not establish who started the encounter or physical-key input coverage.
Door operation prompts, actual audibility and the X hint's native appearance
remain unreviewed.
The F1 launcher check additionally tracks the actual fallen-body and detached
rifle roots through a scene unload, verifies no soldiers remain in the menu,
and reopens a healthy, fully loaded six-actor sandbox. All seven launcher cases
passed at13:22; this extends existing checks without changing the executable.
A separate door fixture first confirms a live occupant physically stops a
nearly open leaf. After direct-damage casualty and normal visual refresh, the
leaf completes opening and a surviving AI actually reaches the other side
without panel overlap; the fallen body remains visible. Three focused door
cases passed at13:25. This is a scoped damage fixture, not a native combat
playthrough or a newly implemented door behavior.
The older `Builds\Review` 15:14 fallback is not overwritten.
Keep each executable with its own complete folder and license notices.

Braking interruptions now cover repeated route replacement, pause/resume,
manual control cycling and casualty selection. The real NavMesh reproduced
0.533m of neutral drift after taking control during braking: clearing the
path did not clear its velocity. Control changes now explicitly clear that
velocity as well as the pending route. These are editor integration checks,
including a damage-triggered casualty fixture, not a new native playthrough.

After a real four-corner detour, temporarily guarding and then resuming the
same destination used to turn back toward the already passed first corner.
Braking now distinguishes an unsubmitted replacement path from the agent's
live remaining route; resuming does not resubmit the obsolete full path.
The interrupted actor resumes forward and reaches the original destination.
The physical door route also survives withdrawing an opening
order, pausing, and then crossing both ways after a player close and its grace.
Two Unity cached-path submission warnings occurred during carving in that
focused run; normal repathing recovered and both destinations were reached.
The cached native paths still exposed PathComplete after carving invalidated
them. Pending paths are now recalculated after waiting, with door clearance
rechecked before turning or submission. The six new groups covered all108
non-study cases with zero occurrences of those cached-path rejection warnings.
The earlier full run timed out and a larger partition was interrupted without
results; neither is counted as passing. The latest stationary scripted defense
won at172.53 simulation seconds with10 player shots/kills, two completed reloads
and three surviving friends; it is not a native human playthrough or balance claim.

Geometric combat casualties now leave a visible, full-length fallen body with
relaxed arms and a separate resting rifle instead of disappearing. Four bounded
fall directions check the surrounding static geometry; the adjacent-wall case
selects a clear direction. Accepted physical shots now retain their horizontal
travel direction and prefer the closest compatible fall direction, independent
of the victim's facing. A blocked preference still checks every alternate
direction and the folded fallback; damage, accuracy and kill-feed rules are
unchanged. Eight actual-AI-shot cases cover four victim facings with and without
a wall, with GPU views of the clear and blocked choices inspected.
Two upper-floor fixtures verify standing/prone casualties and their dropped
rifles rest above the actual upper slab with0.025 m clearance rather than falling
through to the ground floor; both GPU views were inspected. A scoped last-stand
damage fixture confirms rejected later hits cannot replace the fatal direction,
pause freezes the last-shot window, and handoff does not reorient the corpse.
Those upper-floor and last-stand additions changed tests only.
An additional upper-hold fixture starts real follower ascent, then a normally
aimed physical AI rifle shot kills the downstairs leader. Normal casualty
handoff retains the upper-floor order and the surviving AI follower actually
reaches its retained slot above2.7 m, with the leader's corpse still visible.
Shooter placement and selectively enabled combat isolate this integration
fixture; it is not an unmodified defense encounter. No runtime fix was needed.
Six actual-stair fixtures then reproduced four body/riser intersections.
Resting now samples the footprint and permits a rigid pose to bridge at most
one0.2 m tread; centered placements and bounded0.15 m offsets give the existing
orientations room within the stair width. Every candidate still checks static
geometry. The six lower/middle/upper stair cases now pass for two facings,
including an independent physical bottom-support query for both body and rifle.
Two actual GPU stair views were inspected. This is bounded rigid placement on
the prototype's stairs, not terrain-conforming joints or arbitrary slope coverage.
Already crouched/prone actors do not become miniature
compressed corpses or stand back up. Hitboxes and navigation agents remain disabled,
and a later control handoff cannot raise the dropped rifle. The existing refined
soldier study and street art are unchanged. This is a static placeholder pose,
not skeletal collapse, ragdoll physics or the document's complete corpse system.
Bodies and dropped rifles now remain for at least180 simulation seconds; pause
freezes their age and the death frame does not prematurely age a newly created body.
Above120 visible casualties, only the oldest bodies already at least180 seconds
old are removed, together with their rifles. Young bodies stay even above the
budget; age alone never removes bodies below the budget. Dead roster records remain
dead and a refresh cannot recreate removed visuals. A122-body scene fixture covers
the exact180-second threshold and oldest-first cleanup; pause and new-drill cleanup
are also covered.
If all extended directions are blocked, a separate cached folded-leg variant
rotates the thigh, calf and boot without shortening any limb or scaling the torso.
Four side-lying orientations center this compact body at the casualty's position.
The dropped rifle also tries bounded resting angles when a straight drop does not
fit. Physical enclosure cases cover1.5 m square and0.95-by1.5 m spaces, including
the full-size rifle, ground clearance and unchanged segment dimensions.
Real GPU views of both spaces have been inspected. Impossible smaller spaces
still report an explicit placement warning; this is not a general ragdoll solver.
Corpse aging runs before control synchronization as well as actor updates, so a
controlled soldier's handoff cannot charge the whole death frame to its new body.
A separate physical rifle-range scenario keeps ordinary shot accuracy and cycling:
AI shoots a second live soldier beyond the first corpse, then actually walks over
both casualty locations to its original destination. The real-input defense checks
all12 naturally shot corpses and dropped rifles, disabled collision/navigation,
and destruction on ordinary result restart. Scoped range placement is a test fixture,
not evidence of an unmodified native human playthrough.
The latest real-input scripted defense passed at172.86
simulation seconds with10 player shots/kills, two reloads and three surviving friends.

The squad-loss result's scene-view button previously remained blocked after
the entire casualty handoff finished: the general gameplay-input lock also
locks when no soldier survives. Scene viewing now checks the actual casualty
transition instead. Last stand and handoff remain protected; viewing a
finished result does not resume combat, and a new drill clears scene viewing.
F2 uses the same casualty guard; a separate real Input System case caught
the old shortcut still rejecting post-loss viewing after the button fix.
All 94 non-study checks passed after both routes were corrected.
The scene-view footer also reserves space for the global menu button instead
of overlapping its own return button. Production rectangle/scale calculations
are disjoint at eight checked viewport sizes; the21:51 package additionally
passed the native footer/button checks above.

### Autonomous single-leaf door passage

A closed prototype door now remains a plannable route, including ground
orders on its other side. AI checks the actual intended path before
committing it to navigation, waits for the physical leaf to open, then
walks across the real floor. The temporary planning link is not a teleport
or permission to cross a shut panel. Replacing a movement order immediately
invalidates the old route; unrelated and incomplete paths cannot open doors.

F opens away from the actual operator's side. The default opening remains
90 degrees and leaf speed approximately 103 degrees/second. Small swept
increments stop even a long frame from passing the leaf through an occupant;
the door resumes when the person clears it, without pushing them. A player
close request finishes closing and retains a full one-second closed grace
before AI can request reopening. Simulation pause freezes this process.

An AI obstructing a nearly open leaf can take a real, clearance-checked
backward step, capped at 0.9 m per opening. No available space leaves an
explicit blocked status instead of forcing passage. Chinese squad status
distinguishes waiting, opening, yielding and blocked. Seven new cases cover
actual walking/overlap, both opening sides, occupancy, pause/grace, bounded
retreat, route validity and replacement orders, with GPU door views.
Moving-door queries synchronize current occupants before swept motion and
the changed leaf afterward. A negative reproduction caught a visibly closed
leaf that did not yet block a physical ray; the new case checks close/open
queries immediately, without a test-only physics synchronization.
Looking at the actual frame or open leaf within 3 m now shows an F open/close
prompt, using the same first-physical-hit query as the key. A nearer wall
occludes interaction; pause, last stand, handoff and scene viewing hide it.
The lintel and two narrow fixed jamb trims belong to the door without moving
with its hinge or narrowing the original opening. Both opening directions
were checked against frame penetration throughout the swing.

Distinct synthesized spatial hinge cues start once per opening/closing
request, only after the leaf actually moves. A blocked request stays silent
until clear; continued travel or pause/resume does not restart the cue.
They share mute/pause handling, and encounter resets stop and retain the
single registered door source instead of duplicating it. These are temporary
procedural cues, not recorded period Foley. Batch checks cover motion events,
source setup and lifecycle, not audible output or native visual prompts.
The actual F fixture sets the soldier's yaw/pitch because input reconstructs
the camera from the actor; aiming only the test camera was an invalid fixture.
This is the existing single-leaf sandbox doorway, not residential double
doors, door destruction, locks or the complete v3 scope.

The actual unassisted defense checks reached real losing outcomes: one
180.03-second first-wave timeout with two enemy casualties and one friendly
survivor, and one 80.20-second squad loss with one enemy casualty. These are
editor combat observations, not a three-wave victory or native HUD review;
the state-machine victory fixture uses direct casualty setup.

An additional scripted-player scenario now clears all three normal waves
using virtual mouse movement/button edges through the actual input handler,
real muzzle traces, five-round magazines, bolt timing and regroup reloads.
It does not warp actors, remove cover, directly apply damage or change enemy
rules. Two runs won at109.73s and117.93s: each recorded ten player shots/ten
player kills and two completed reloads, with respectively one and two friendly
survivors; the other two casualties came from normal AI fighting.
The final run also viewed the real victory result, returned while paused and
restarted a clean drill. Shot origins/endpoints, ammunition, reload times and
phase changes are logged in the test result.
After the raise-timing correction below, the final integrated run won at98.03s
with ten player shots/kills, two completed reloads and two friendly survivors.
After the navigation/braking follow-up, a further integrated run won at159.00s
with ten player shots/kills, two completed reloads and all three friends alive.
These varying frame-driven outcomes are not deterministic-time or balance claims.
This is precise, stationary scripted support through the editor Input System,
not native human play, physical-keyboard coverage, difficulty balance or proof
that an unassisted squad can win. Existing direct-casualty state-machine fixtures
remain separate from this actual-combat evidence.

### Physical AI rifle accuracy

Geometric combat placeholders now carry the actual rifle 25 degrees down
while idle or walking without an immediate engagement, including returning
from player control. The muzzle remains above the floor in all three existing
stance representations. Contact smoothly raises the actual rifle; its
alignment must finish before the existing continuous stable-aim timer can
produce a shot. This is not a skeletal shoulder/cheek or hand animation, and
the refined character study remains separate.

Body turning uses 4.2 rad/s when stationary and 3.3 rad/s when moving.
Large route turns above75 degrees now brake on the existing physical route,
stop before turning, and resume once within35 degrees of the new route heading.
Small bends reduce the requested speed with heading mismatch. A real NavMesh
reversal reproduced2.7m/s travel opposite the body; the corrected run recorded
no travel above0.2m/s while movement/body mismatch exceeded75 degrees.
Replacement routes still validate before submission, and body turning around
cover no longer gets cancelled by trying to face a currently blocked target
every frame. Physical navigation, resumed legal shots and teammate-lane safety
remain checked. HUD reports braking/turning in Chinese; three GPU phase frames
were captured and the stopped/resumed views inspected. These are navigation
changes, not alternate-step foot animation on the geometric placeholders.
The moving cap also applies when a frame's real displacement precedes a stop
order; clearing the movement flag does not retroactively grant the stationary
rate. Real walking, pose bounds, raise/first-shot timing and low-cover behavior
passed alongside the existing physical-shot and navigation cases. Seven
D3D11 camera frames cover stance carry, walking and raising; key standing,
prone and raised views were inspected. These are geometric-placeholder
renders, not native input or anatomically complete combat animation.

A coarse frame completing rifle rotation no longer counts its entire duration
as stable aiming. Only the time left after the actual angular travel is added.
A real0.25-second-step reproduction caught a6m shot at0.54 seconds despite part
of that interval being spent raising. Stable-aim durations themselves remain
unchanged; range/follow-up fixtures now first let the actual barrel align rather
than treating carry-to-aim travel as completed aim. Short/long-range, low-cover
and full real-input defense checks pass with the corrected accounting.

Both sides now use the v3 base distance table: 55% at zero distance, 50% at
10 m, 25% at 20 m, 10% at 40 m, 3% at 60 m and 1% at 75 m, with linear
interpolation using actual eye-to-eye distance. The existing 75 m observation
limit still applies. These are unobstructed base attempts, not guaranteed
casualty rates after cover, target movement and friendly-fire vetoes.

A miss sends a real muzzle-origin trajectory beyond the target's current
posed capsule, rather than silently skipping the trigger or faking damage.
The same physical first-hit query checks the final direction for friends
before spending ammunition, and resolves accepted shots against the world.
Misses still consume a round and cycle the bolt. Continuous aim, long-range
follow-up timing, pause and control-handoff rules remain in force.

The earlier perfect-friendly-fire behavior was reproduced with ten actual
40 m shots. Distance/posture checks now sample 32,768 physical first-hit
rays; separate real firing checks cover misses, ammunition and cycling.
Geometry/timing fixtures select reproducible real-hit samples, without a
production accuracy override. This does not implement suppression modifiers,
complete cover tactics or refined-character combat animation.

### Contextual infantry orders

Short X now uses the actual first hit of a 65 m ray, including actor hitboxes.
A living enemy under the reticle becomes the squad's fire priority rather
than a ground marker behind it. Each AI still needs its own real sight and
clear muzzle lane, continuous stable aim and ammunition. An explicitly
visible priority can interrupt movement; an occluded priority does not
reveal its position or authorize shooting through cover. Ordinary target
selection and navigation apply when that priority cannot be seen.

Fire priority does not replace the previous movement destination, survives
control handoff and expires when the target dies. A successful ground order
clears it; holding X for more than 0.45 seconds and releasing clears the
priority and resumes following. Pausing discards an unfinished X press.
The Chinese command header distinguishes focus from hold/follow.
A contextual `[X] 集火敌兵` prompt now appears only for a valid enemy at
the same65 m physical first hit used by the command. A nearer friend or wall,
an out-of-range target, pause, last stand, handoff and scene viewing suppress
it. Reading the prompt does not issue an order or change the current target.
The existing range/occlusion and real virtual-X cases cover the shared query;
the new prompt's native visual appearance remains unreviewed.

With no ray hit, the fallback is 45 m ahead, projected down onto physical
ground within the current eye height plus 0.6 m, then checked against the
real NavMesh height and complete route. Walls, friendly first hits and
invalid markers leave the previous order intact. This is the current
infantry sandbox subset, not tank attacks, semantic objective capture
orders, window-to-closed-room planning or the complete v3 command system.

A real virtual-keyboard reproduction initially selected HOLD instead of
FOCUS. Three new cases now exercise actual X press/release, pause/handoff,
first-hit range boundaries, fallback ground and actual visible/occluded
priority shots. Five GPU diagnostic views show the isolated physical
test lane, not new production-map art or native command-menu acceptance.

### Controlled movement and sprint recovery

The renewed review build adds world-space movement inertia: acceleration is
8 m/s² and neutral-input braking is 12 m/s², while existing stance, ADS and
backward target speeds remain unchanged. Pausing, changing control or changing
the current instantaneous placeholder stance discards momentum. Navigation
clips movement against boundaries before sliding, so pushing into a wall does
not manufacture tangential motion or continue draining sprint stamina.

Actual sprint movement starts an individual 0.45-simulation-second weapon
recovery. Releasing sprint cannot immediately aim or fire; changing soldier
does not clear recovery, and pausing freezes it. The first-person placeholder
rifle lowers and recovers, with a timed restriction label; blocked attempts
spend no ammunition. This does not add combat poses to the refined study rig.

The first milestone passed core 42 and all 75 rendered PlayMode checks, including frame-rate
distance comparisons, reversals, wall sliding and real stair traversal.
The non-development review was rebuilt at 14:11 on 2026-11-24. Native review
confirmed startup/menu and sandbox rendering, not sustained physical-key
sprint gameplay: tool-driven capture released focus and paused. Three actual
GPU poses separately cover lowered recovery, almost-ready and restored ADS.
The later 14:51 build also corrects the documented stamina recovery rates:
controlled slow walking/crouching recover 14%/s, other movement 6.5%/s and
standing 20%/s; non-controlled members retain 10%/s and the 1.4 s post-sprint
delay remains individual. Requesting C while still braking above slow-walk
speed does not immediately grant slow-walk recovery. Core 44 and all 80
rendered checks passed before packaging.

### AI readiness and Chinese combat interface

AI now observes unobstructed eye-to-eye targets through an inclusive 75 m.
Leaving that range invalidates even a cached target between perception scans.
Before firing, AI checks actual displacement and agent speed
against 0.1 m/s, facing, weapon/sprint recovery and a clear eye-to-target ray
plus physical muzzle clearance. It must continuously aim at the same target
for `0.45 + 0.65 * min(distance, 75) / 75` simulation seconds. Moving, changing
target, cycling/reloading or losing the firing lane resets that aim; waiting
behind cover does not count. Perception refreshes every 0.1 simulation second.
After an actor's first accepted AI shot, subsequent rifle shots beyond 35 m
require 6–10 continuous stable-aim seconds, interpolated to 75 m (8 s at 55 m).
Changing target or taking/returning control cannot turn that into another
short first-shot aim. Pausing freezes progress; actual sight loss or control
changes restart it. The existing near-range cadence and blocked mission-attacker
navigation remain intact. Physical distance accuracy and limited single-leaf
door passage are described above; suppression, cover tactics and a complete
weapon-raising animation system remain absent.

Combat controls, status/stance labels, notifications, restrictions, names,
casualty transitions and drill results now use Chinese with the already
bundled OFL Noto font. Buttons have explicit font styles; the map is honestly
marked as an all-units **debug** map, not a fog-of-war feature. The stamina/
ammo panel moved clear of the host's return-menu button.

The AI change passed all 78 rendered integration checks, including the actual
blocked-attacker detour. The subsequent Chinese interface passed 16 selected
glyph-fit, encounter, casualty and settings checks and all 79 integration
checks at 14:38. Native review then covered combat, a squad-loss result at
101.6 simulation seconds with 3/12 enemy casualties, returning to the sandbox,
pause controls and sensitivity settings. This was not a three-wave win.
It exposed clipped Chinese title/map-legend lines despite passing glyph-width
checks; the affected rectangles now allow the bundled font's full line height.
The corrected 14:51 non-development build passed all 80 integration checks,
and native review confirmed the full header, both map-legend lines, pause
controls, mission lines and separated stamina/ammo panel.
That corrected native drill ended in squad loss at 156.7 mission seconds with
4/12 enemy casualties; its readable result/kill feed are not a three-wave win.

The 15:14 review build separates horizontal body heading from
rifle elevation, so clear upstairs/downstairs targets no longer deadlock the
yaw-only body gate. The actual geometric rifle pitches toward the target.
Its shot lane must also hit the target first from the actual muzzle, not
merely be visible from the eye or clear the short barrel segment. Teammates
block firing without consuming ammunition; mission attackers with reachable
unfinished goals can still navigate around structural cover. The selected
four lane/navigation cases passed, including real four-corner detours at
both near-barrel and downrange cover. All 86 rendered integration checks and
44 core checks passed before rebuilding. Native startup and live first-wave
combat were reviewed, not native upstairs/downstairs play or a three-wave win.
The floor-to-floor shots and geometric rifle angles were separately checked
through real rendered tests and GPU captures. Virtual keyboard/mouse checks
also cover C/Shift/ADS precedence, recovery rates and pause-neutral input;
actual NavMesh traversal covers descent and handoff impulse cleanup. These
are not physical-keyboard native gameplay claims. The refined human rig and
its missing combat arm/weapon poses remain separate.

Source now also reports the documented blocked-headroom hint when Shift
cannot raise a crouching/prone soldier into a sprint. Six focused input,
stamina and restriction cases passed, including a real ceiling and held-key
recovery after clearance, followed by all 87 integration checks. This small
follow-up was first packaged in the 15:47 candidate, not the 15:14 fallback.
That running review was left untouched after user input was detected; it will
not be overwritten while in use.

Source also adds a bounded last-seen check: after actual visual loss, a
stationary AI can turn toward the last position it really observed for five
simulation seconds. Its Chinese status is **复查目击点**. The cached point does
not follow hidden movement or authorize shooting. Pause freezes the memory;
changing control or disabling combat clears it, expiry restores the guard
heading, and a real movement order takes priority. Reacquisition still needs
fresh continuous stable aim. Fourteen selected checks passed after a real
wall reproduction, followed by all 92 integration checks and 44 core checks.
Two actual GPU views confirm the old-point check and restored guard heading;
they show geometric combat placeholders, not the refined human character.
This is not moving search patrols, sound memory or complete tactical AI,
and is packaged only in the independent candidate, not the active review.

The 16:00 candidate also checks the actual randomized shot direction before
spending an AI round. A real reproduction showed a nominally clear aim ray
but a final spread ray hitting a teammate beyond the target and still
consuming ammunition. Planning and actual impact now share the same 180 m
first-hit query. A teammate first hit vetoes ammunition/cycling and restarts
stable aim; a solid first obstruction still shields actors behind it.
Removing the teammate allows subsequent legal fire. The selected three and
all 93 rendered checks passed. Spread angles, successful-shot intervals,
existing muzzle/eye checks, memory and player impact behavior are retained.
This candidate has not had a native launch review.

The 16:22 candidate extends observation and follow-up rifle aim as described
above. Real actors on a separate physical/NavMesh lane cover 75/75.05 m,
the 35 m threshold and 55/75 m timing, target changes, paused time, a real
wall and control handoff. Five selected checks and all 97 rendered checks
passed before packaging. The test lane does not alter the production map.
The core remains unchanged from its 44 passing checks; native candidate
review remains pending to protect the running 15:14 fallback.

### Combat look sensitivity

The unified menu's **操作设置（灵敏度）** and the sandbox/defense pause panel's
**操作设置（灵敏度）** share staged normal/ADS sliders, from 25% to 300% in
5% steps. **应用并保存** applies and saves; **恢复灵敏度默认值** immediately applies
and saves 100%/100%. Returning without either action discards slider edits.
Esc closes settings first and keeps combat paused; gameplay F2/F5 shortcuts do
not pass through this panel. The setting does not change the separate street
study's free-look controller.

At 100%, normal look now follows v3 section 2.9: 0.0022 radians per input pixel
(about 0.12605 degrees, replacing the prototype's previous 0.12). ADS uses 0.6
times that baseline and its **own** percentage, not the normal percentage.
The host shares one settings store across both combat entries. A combat scene
run without the unified host uses the documented defaults.

Only these two preferences persist, in versioned `control-settings.json`
under `Application.persistentDataPath`; this is not encounter saving or Steam
Cloud integration. Save uses a same-directory temporary file and atomic
replacement. Invalid data produces an explicit warning and defaults for this
run without automatically overwriting the source. A failed save explicitly
reports that values apply **only for this run** and permits retry. No gait,
audio, graphics, tank or sniper settings are implied.
The non-development unified executable includes these controls. Native review
confirmed saving 200%/50%, shared menu/pause values, discarded unsaved edits and
cold-start persistence; preferences were then restored to 100%/100% and checked
after another launch. The settings panel has an opaque backplate and visible
slider rails. Injected native Esc did not demonstrate physical-key handling;
the Input System integration checks cover closing-before-resuming instead.
Ordinary combat notifications and pause/results panels now also use dark
backplates for bright-sky readability; notification height follows wrapped
text, with its right edge kept clear of the debug map.

The unified menu and combat pause header also provide **全屏 / 退出全屏**.
This uses desktop-resolution **borderless fullscreen**, not an exclusive
display-mode change. Returning within the same process restores the previous
windowed client dimensions when available. It does not reload the scene,
discard sensitivity drafts or reset the encounter; there is no new F11 binding.
Native review covered menu/pause transitions in both directions, retained
150% unsaved drafts and an encounter-local sound toggle, and fullscreen
character/street views. Review ended windowed with 100%/100% saved sensitivity
and sound enabled. Window position/maximized state is not promised to restore.

## Reference-driven street reconstruction

The separate `Assets/Scenes/WarehouseStreet.unity` scene rebuilds a small
warehouse entrance and adjoining street, rather than enlarging the original
test courtyard. Run **Shanhe > Prepare prototype** to create it, then use
**Shanhe > Build warehouse street study** for `Builds\StreetDetail\Shanhe.exe`.
Keep the complete build folder together. The original sandbox and defense
scene/build remain separate and unchanged in purpose.
The earlier street review is preserved in `Builds\Street` for comparison.

The street study has genuinely open door/window apertures, thick structural
walls, recessed frames, an enterable ground-floor interior, exposed roof
trusses, an open sliding plank door, broken masonry silhouettes, worn plaster patches,
neighbouring buildings, curbs, drainage depressions and shallow wheel ruts.
The uneven collision mesh blends photographic earth and paving materials in
world space; it is not the reference image projected onto a flat scene.
Crates and the steel drum use real CC0 Poly Haven FBX meshes, UVs and PBR maps,
normalized to their published physical dimensions.
The interior floor and loading threshold use a photographic concrete scan.
A separate CC0 photographed overcast panorama replaces the generated sky in
this study, with softer daylight and street-local reflection capture. The
masonry retains the photographic PBR maps while adding non-repeating
world-space tonal variation, rain streaks and a darker damp base.

The detail pass adds physically raised, collidable rubble heaps, wet road
shoulders and level rainwater clipped against the same triangles as the
collision terrain. Water uses the local cubemap reflection, not screen-space
or ray-traced reflections. The neighbouring shops have different plaster,
windows, shutters, canopies and cornices; the far end is a windowed building
rather than a blank box. Chinese merchant signs use a bundled, unmodified
SIL-OFL Noto Serif CJK TC font, with Traditional Chinese labels and subdued
aged-paint lettering. Global lighting is unchanged by that lettering correction.
The shop names are fictional dressing, not historical evidence.

It starts at a reference viewpoint. **F2** switches between reference view and
walking; **F3** cycles the street, entrance, interior, shops and rubble viewpoints.
**WASD / mouse** moves/looks, **Shift** moves faster and **Esc** releases
the mouse. The menu can resume walking. Focus loss stops input; release movement
keys and the left mouse button after capturing the mouse.

This is an **environment-only reconstruction**, not a new combat level.
It intentionally does not populate the street with the old geometric soldiers.
There are no new rigged humans, weapon assets, destructible structures, baked
global illumination or additional Azure model calls. The upper floor/roof is
scenery, not a fully playable second storey. Matching the AI target's visual
quality is not implied by implementing the same kinds of structures.
The target image and generation provenance live in `..\ArtReferences`, outside
the Unity runtime assets.

## Separate 1937 rifleman study

`Assets/Scenes/WarehouseSoldierStudy.unity` is a separate character/wardrobe
study in the same street. Run **Shanhe > Prepare 1937 rifleman study**, then
**Shanhe > Prepare prototype** to prepare its assets and scene.
**Shanhe > Build 1937 rifleman study** writes `Builds\SoldierReview\Shanhe.exe`.
This is the current fixed review entry: a non-development single-player build,
without development-player discovery/profiler broadcasting. No firewall rule
changes are required. Older snapshot folders below remain unchanged.
Native Test Runner players are development programs with separate temporary
paths and connection discovery; do not repeatedly launch them for local review.
Prefer bounded editor PlayMode checks and reserve native tests for platform-only
issues. A firewall dialog is not a request to enable public network access.
It does not replace the earlier street or combat builds.
The updated hand-fit snapshot is in
`Builds\SoldierStudyHands\Shanhe.exe`; keep its complete folder together.
The ongoing eight-hour refinement candidate is separately packaged at
`Builds\SoldierStudyEightHour\Shanhe.exe`, including the rendering correction,
relaxed carry, slimmer sleeves, leather pouches and rifle-metal detail below.
It is a review candidate, not final production character art. Keep its complete
folder and four included license/attribution notices together.
The later camera-review candidate is in
`Builds\SoldierStudyEightHourReview\Shanhe.exe`. It additionally fixes detail
cameras losing a patrolling character. It was built separately because the
earlier eight-hour executable was still open during review.
The stride-calibrated candidate is in
`Builds\SoldierStudyEightHourMotion\Shanhe.exe`. It retains the camera correction
and matches patrol translation to the retargeted clips' planted-foot pace.
The later patrol-framing candidate is in
`Builds\SoldierStudyEightHourPatrol\Shanhe.exe`. Its wider full-body camera
keeps the complete patrol and rifle in frame; detail cameras are unchanged.
The later start/turn candidate is in
`Builds\SoldierStudyEightHourTransitions\Shanhe.exe`. It additionally brakes
into an idle pivot and blends the stride back in while accelerating.
The current `SoldierReview` build replaces that idle pivot with MIT Rocketbox
left-90/right-180 stepping turns. Root yaw comes from the authored animation;
translation remains on the study patrol route. Changing motion or camera
cancels a turn before recentering. It is not a terrain-adaptive foot-lock system.
The source refinement under review (not yet rebuilt into that entry) adds
alternating humanoid foot-IK support while retaining the authored torso/root yaw.
Each swing has a fixed landing; a closing pair settles into the actual idle pose
before releasing IK. This is limited to the study's stationary 90/180-degree
turns, not terrain-adaptive walking/running IK.
The source also replaces the roughly two-second near-idle endpoint crawl with
finite-distance braking at the existing acceleration limit, preserving the
last stride's actual foot contacts when entering the turn.
These refinements are included in `Builds\Review`, not the older fixed
`SoldierReview` snapshot. The unified version also widens and recenters the
two-hand inspection camera: the previous close-up clipped the support hand
during blended jogging. Finger-joint projections retain a 4% frame margin
across 40 idle/walk/jog blend poses at 4:3, 16:10 and 16:9. The face, helmet,
hand fitting, side-grip cameras and street lighting are unchanged.
The previous carry-pose and tailoring snapshot remains in `Builds\SoldierStudyTailored`.
The accepted helmet/head baseline remains in `Builds\SoldierStudyArtPass`.
The earlier `SoldierStudy` and `SoldierStudyRefined` executables are older
iterations, not the current visual reference.

The target is a 1937 Shanghai National Revolutionary Army 88th Division,
524th Regiment ordinary rifleman, following the v3 design rather than a
generic WWII or modern faction. A MIT-licensed Rocketbox human supplies the
rig, articulated hands and retargeted idle, walk and jog clips. A separate
licensed `Male_Adult_10` head replaces the rejected military-source face;
its original geometry, skin maps and weights are remapped to the existing rig,
not approximated by changing skin color. The helmet-on prefab masks occluded
scalp/hair triangles; the original donor FBX remains intact.
The source's modern uniform and equipment are
removed, not simply recolored. Separate original skinned cotton tunic,
trousers, puttees, cloth shoes and M1935-style helmet replace them, with
period-style belt, cartridge cells and a Zhongzheng-style proportion rifle.
The hands use a two-bone grip solver instead of floating next to the stock.
The hand-fit pass authors each finger joint about its anatomical flexion axis,
opposes the thumbs, straightens the right index outside the trigger guard and
corrects palm/wrist alignment. The study-only rifle has a rounded, graspable
walnut stock/handguard at approximately 1.11 m overall length; the original
combat rifle is unchanged. Modern donor cuff islands are excluded from the
hand mesh, and the period cloth cuffs blend forearm/hand weights at the wrist.
The revised helmet uses a taller crown, narrower shell, short front visor,
lower side/rear skirt, rolled rim and ventilation eyelets. Shape dimensions
were cross-checked against the IWM M1935 collection record, not its German
insignia. The tunic now includes a raised button placket, cuff bands, pocket
flaps, double seams, belt gathering and elbow folds.
The tailoring pass replaces rigid red collar blocks with curved skinned
cloth patches that share the collar's neck/chest weights. The collar has
an inner facing and turned top edge; pockets/flaps have sewn edges and
thickness instead of floating single sheets. Short running stitches replace
the thick continuous seam cords, and domed fasteners deform with the garment.
A CC0 photographed twill supplies fine albedo, normal and roughness variation;
its neutralized albedo retains the established olive color. This is a generic
fabric reference, not a scan of a historical Chinese uniform.
The rifle is carried diagonally across and forward of the torso, with both
hands solving to its grips. Character tests check the rendered rifle edges
against the actual skinned chest throughout idle/walk/jog, and check collar
patch clearance against the posed collar during neck turns.
Hand-fit regressions sample actual baked fingertip and whole-hand skin against
the rendered wooden surfaces in all three motions, with a 3 mm penetration
tolerance, bounded fingertip gaps and a 55-degree maximum wrist bend.
The relaxed carry lowers the rifle by 5 cm and uses an elbow pole fitted to the
actual two-bone arc, rather than forcing the wrist to accommodate a lower elbow.
The right upper arm stays within 65 degrees of the downward body axis.
Fit checks sample 108 deterministic poses across complete idle/walk/jog cycles,
intermediate acceleration blends and four turn states. The reachable
elbow circle limits carry elevation during torso turns without moving the grip.
If a torso pose would over-bend the carry wrist, a small counter-rotation pivots
the rifle about that fixed grip; the authored carry is restored before each
pose so corrections cannot accumulate.
Shoe-ground checks sample 24 phases at the patrol center/endpoints in both
travel headings and the initial review heading, including the two intermediate
locomotion blends (1,080 poses). They bound the lower sole's
street clearance, allowing the run clip's flight phase; they do not establish
foot locking, eliminate sliding or provide terrain-adaptive foot IK.
Patrol speeds are 1.5 m/s walking and 3.15 m/s jogging, calibrated against
median backward ankle velocity during the low-foot portion of each retargeted
clip (approximately 1.518 and 3.145 m/s). A full-cycle regression samples both
feet with the actual clip duration. This reduces straight-line pace mismatch;
it does not establish exact stance locking.
Patrol approaches ease down before each endpoint, play the authored stepping
turn instead of running on the spot, then build speed with a matching
locomotion blend. Right 90-degree and left 180-degree variants mirror the
existing licensed humanoid takes; endpoint reversals now alternate left/right.
The original left 90-degree and right 180-degree takes remain unchanged.
`Shanhe/Prepare rifleman turn variants` refreshes the controller states without
regenerating the accepted wardrobe or head. Retargeted turns are not exact planted-foot locking;
some sliding on uneven ground remains possible.
Sleeves have a slimmer upper-arm profile and directional, lower-amplitude elbow
folds instead of concentric corrugations; the accepted head/helmet is unchanged.
The leather cartridge pouches now have rounded closed bodies, thick curved
flaps, fastening straps, domed studs and restrained saddle stitches, arranged
around the waist rather than as a flat row of cubes. Original leather-grain
albedo and micro-normal maps are separate from the accepted belt/chinstrap
materials. A skinned-surface fit check follows the weighted waist frame over
72 locomotion/blend/turn poses to check pouch backing against the animated tunic.
The study rifle has formed barrel bands, rounded receiver rings with an
exposed bolt, beveled sight components and a fitted butt plate. Its validated
walnut grip/contact profiles remain unchanged, as does the combat rifle.

**F4** cycles idle/walk/jog; **F5** cycles full-body, face, rear, hand-close and
two side-grip cameras. **F6** or **Shoulder / Lower** raises or lowers the
study rifle over 0.4 seconds. Raising stops the patrol; choosing walk/jog or
starting a stepping turn cancels aiming. Moving animation eases into and out
of the raised pose instead of snapping the hands to the next clip.
The three hand-detail cameras follow both grips while raising and restore
their original carry framing after lowering; they do not seize F2 free-walk.
The on-screen buttons provide the same options; choosing a motion resets the
review pose/position so the character does not remain off-camera after patrol.
Character and street study controls now use height-scaled 17-point text and
32-unit buttons, matching the launcher navigation scale. The compact character
header leaves the inspection subject clear; the street footer stays above the
window edge and below the return button.
Choosing a character camera also recenters the soldier. Close-up/rear review
views play the chosen animation in place rather than letting the patrol walk
out of frame; the full-body camera and street walking retain the patrol.
The full-body camera is a wider patrol shot, checked against actual posed
character/rifle bounds at the center/endpoints, four headings and four phases
of walk/jog with a 3% frame margin at 4:3, 16:10 and 16:9.
**F2** retains street walking.
The blue missing-surface corruption was reproduced at 1440x960 with the SSAO
depth-normal prepass on the reviewed Adreno D3D11 device. SSAO now reconstructs
normals from depth, retaining ambient occlusion, 4x MSAA, threading and lighting.
The original setting fails the added GPU regression; three editor review runs
and all 18 Windows x64 player review views are clean with the changed source.
This validates camera rendering on that device, not every GPU or desktop capture
path. Existing snapshot executables remain unchanged.
For unattended visual review, run a separate batch editor with
`-executeMethod Shanhe.Editor.NraSoldierReview.Capture -shanheReviewPath "<absolute output directory>"`,
`-batchmode -force-d3d11` and this project path; omit `-quit` and `-nographics`.
It writes six 1440x960 PNG views for each of idle/walk/jog and exits.
Use `Shanhe.Editor.NraSoldierReview.CaptureCycle` instead for 54 supplementary
views at normalized phases 0, 0.5 and 0.75; `Capture` covers phase 0.25.
`Shanhe.Editor.NraSoldierReview.CaptureBlends` writes eight focused body/hand
views of the 0.5 and 1.5 locomotion blends at phases 0.25 and 0.75.
`Shanhe.Editor.NraSoldierReview.CapturePatrol` writes 240 fixed-step engine
frames at 24 fps (ten simulated seconds), including the authored turn and
patrol. This is deterministic animation evidence, not a performance recording.
`Shanhe.Editor.NraSoldierReview.CaptureTurns` writes four focused four-second
turn sequences (384 frames total at 24 simulated fps, 1440x960): left 90,
right 180, right 90 and left 180, including
the closing steps and return to idle. Its closer diagnostic camera is separate
from the packaged study's full-body patrol view.
`Shanhe.Editor.NraSoldierReview.CaptureLocomotion` writes 480 frames at
1440x960/24 simulated fps: ten seconds walking followed by ten seconds jogging.
A closer root-following review camera shows the complete rifleman and carry;
the packaged study cameras are unchanged.
For the isolated Palm Street Heat full-body comparison, first prepare its
candidate assets with `Shanhe.Editor.NraPalmStreetHeatReview.PrepareCandidateAssets`,
then run `Shanhe.Editor.NraSoldierReview.CapturePalmStreetHeatFullBodyBaseline`
and `Shanhe.Editor.NraSoldierReview.CapturePalmStreetHeatFullBodyLocomotion`
with separate review paths. Both disable root motion and follow the same scripted
path. For locomotion, the isolated candidate uses the same imported blend tree
on the base, rifle, leg and torso layers; its other states and the formal
controller are not changed. This candidate is forward-only: replacing the
directional leg tree also removes the original side and backward motions.
Each capture writes `locomotion-evidence.csv` with
the route, active clips and weights, foot positions, grip errors, and the rifle's
forward direction and pitch relative to the character. Pitch is in degrees,
positive upward. These measurements and sampled frames do not establish
animation quality by themselves.
`CapturePalmStreetHeatFullBodyStraightBaseline` and
`CapturePalmStreetHeatFullBodyStraightCandidate` instead use the gameplay
`DriveCombat` pose path for five seconds of straight walking and five seconds of
straight jogging at 24 simulated fps, resetting the start position between
gaits. They are scripted comparisons, not player or squad navigation tests.
`Shanhe.Editor.NraPalmStreetHeatReview.PrepareSharedAvatarTrial` separately
copies the walk and run FBX files into isolated `root.fbx` paths, imports them
with the source character's Avatar, and creates a separate forward-only
controller. `CapturePalmStreetHeatSharedAvatarStraightCandidate` can be compared
with the same straight baseline. Set `SHANHE_PALM_SHARED_AVATAR_REVIEW=1` to
run the optional clip/foot-motion diagnostic; it checks that the trial is
actually evaluated, not that it is acceptable. The shared-Avatar candidate
still fails gait and carry checks and is not assigned to the runtime character.
Preparation resets the trial clips' root-height offset to zero. The later
cadence, height and rifle-position experiments shown in the comparison video
exist only in the temporary review project; this entry does not reproduce them.
`Shanhe.Editor.NraSoldierReview.CaptureAim` writes 30 views across five
raising phases and the six runtime cameras, including the original carry
framing. It uses the study's camera code rather than separate capture-only
aim offsets.

The raised study pose fits the actual skinned eye, cheek and tunic against
the rifle's iron sights, walnut stock and rendered rear plate. The accepted
face, helmet, clothing and rifle geometry were not reshaped to fit the pose.
Ten breathing phases and 192 actual transition/cancellation poses check
contact, facial clearance and discontinuities; the original carry wrist
and elbow limits remain unchanged. The aiming milestone passed all 113
rendered PlayMode cases in two bounded groups (32 character, 81 other),
plus 44 core checks. Thirty shared-camera GPU views were generated, with
raised, transition and carry views inspected. These are editor/rendered
and virtual-input results, not native physical-keyboard or IMGUI-layout
acceptance. This is a separate procedural shoulder study, not combat
firing, reloading or a finished production animation set.
The GPU regression also runs in a Windows test player; optional environment
variable `SHANHE_GPU_REVIEW_PATH` writes its 18 actual camera outputs as PPM.
This is a first wardrobe/animation study, not certified historical restoration,
final character art, combat integration, or a completed Chinese/Japanese roster.
At the time of this study the original sandbox used geometric actors. No paid assets,
additional Azure image calls, modern weapons or modern combat equipment are
introduced into this character study. Keep the complete build folder and the
included OFL/MIT notices together.

## Open

1. Install Unity `6000.3.29f1` and activate an eligible license through Unity Hub.
   On Windows ARM64, use the ARM64 editor. Windows x64 players are a separate
   build target; the editor architecture does not establish player compatibility.
2. In Hub, choose **Add > Add project from disk** and select this `Shanhe.Unity`
   folder, not its parent. Do not create another project.
3. Allow package import and compilation to finish. First import automatically
   creates URP settings and `Assets/Scenes/SquadPrototype.unity`. If necessary,
   select **Shanhe > Prepare prototype**, then open that scene.
4. Press Play, then **VIEW VISUAL SHOWCASE**, or **Resume / capture mouse** to play.

The scene starts paused, with combat OFF. Khaki-clad enemies are passive targets until
you press T. Enabling combat lets both friendly AI and enemies fire lethal
shots; F5 restarts the sandbox. Defenders wear olive cloth. The debug map reveals
all living units; it is not final reconnaissance or fog-of-war behavior.

## View the visual study

The standalone visual build is `Builds\Warehouse\Shanhe.exe`.
It does not require opening the Unity editor. The original, simpler 3v3 build
is preserved in `Builds\Windows`.
Keep the whole `Warehouse` folder together; the executable alone is not portable.

Select **VIEW VISUAL SHOWCASE** in the pause menu or press **F2**. The scene
remains live-rendered by Unity, while simulation pauses and the camera shows
the courtyard. **Next viewpoint** cycles through the facade, sandbag
and brickwork close-ups. **Return / Esc** returns to the pause panel without resetting
soldiers, ammunition or orders. These are actual scene views, not concept art.

The visual study includes:

- A three-storey brick warehouse with recessed industrial windows, broken glass,
  stone sills, drainpipes, roof details and signage.
- Rounded burlap sandbags, braced wooden crates, rusted steel drums, draped
  canvas, masonry debris, overhead wires and warm courtyard lamps.
- Free CC0 photographic brick and cobblestone materials from Poly Haven,
  including normal, roughness and ambient-occlusion detail. Source ARM maps are
  repacked for URP; physical-scale UVs keep bricks and stones correctly sized.
- Original generated cloth, concrete, timber and iron textures, with separate
  matte fabric, weathering, rust and reflective glass.
- Linear-color URP rendering, contact-scale ambient occlusion, soft directional
  shadows, ACES tone mapping, restrained bloom, fog and an overcast cubemap sky.
- A local box-projected reflection probe and small reflective puddles. These
  are cubemap reflections, not ray tracing or planar-reflection water.
- A more detailed prototype rifle and segmented placeholder uniforms/helmets.
  Characters, gripping hands and stance changes still are not finished rigged art.

No purchased assets or live image-generation service is required at runtime.
Static AI-generated character surface maps are bundled; see
`ThirdPartyNotices.txt` for provenance and the CC0 sources, authors and license
links. A copy is included beside the executable. Assets are local, with no
runtime downloads.
Static decoration is combined by material, and character meshes are reused
across waves and restarts. Headless tests use 64px generated textures; the
desktop player uses 512px generated textures. The imported wall and ground
maps are 2k in both. Geometry, collision and navigation remain the same.
Visual quality and frame rate still need evaluation on target Steam hardware.

## Play the defense drill

From the initial pause panel, select **START DEFENSE DRILL**. This creates a new
three-soldier squad and replaces the passive targets with a separate encounter:

- 12 seconds to prepare, then three waves of 3, 4 and 5 advancing attackers.
- Stop all waves within 180 seconds. There are 8 seconds between cleared waves.
- Protect the blue depot circle near the squad's starting position. An enemy
  inside an undefended circle adds 10% capture per second. Friendly presence
  contests capture; an empty circle recovers 5% per second.
- 100% capture, losing the squad, or exhausting the time limit ends the drill.
  Upstairs soldiers do not count as occupying the ground-floor depot.
- Combat stays ON. Friendly rifle hits remain lethal. For this training mode
  only, enemy hits deal 35 damage, use aim delay and spread, and fire more slowly.
  The original sandbox's damage and combat toggle are unchanged.

The result panel shows casualties, surviving squad members and elapsed time.
F5 or **New defense drill** starts a fresh encounter, resetting the squad.
**Return to 3v3 sandbox** reloads the original passive-target mode.
This is deliberately a gameplay exercise, not the v3 Sihang historical mission:
it does not implement that campaign's withdrawal or commemorative ending.

Shots, bolt/reload transitions and incoming waves have generated placeholder
sounds, with no downloaded recordings. Use **Sound: ON/OFF**
in the pause panel to mute. The rifle has simple recoil/reload movement; an `x`
at the crosshair confirms a hit and a red screen border indicates player damage.

## Controls

| Key | Action |
| --- | --- |
| WASD / mouse | Move / look |
| Left / right mouse | Single shot / aim |
| R | Reload, or queue reload while cycling the bolt |
| Y | Next living squad member |
| Shift + forward / C | Sprint / slow walk |
| Ctrl / Z | Toggle crouch / prone |
| G | Throw a grenade (three-versus-three skirmish only) |
| X tap / hold then release | Hold reachable ground or focus a visible enemy / cancel and follow |
| F | Toggle the door when looking at it within 3 meters |
| T | Toggle AI combat |
| Esc | Pause / resume |
| F2 | Enter visual showcase / return to pause |
| F5 | Restart |

After switching or resuming, release WASD, Shift and both mouse buttons before
moving or firing. Each soldier retains their own health, magazine, reload/bolt
progress, stamina, stance and viewing direction. Formerly controlled members
continue their own weapon timers under AI control. Selecting a soldier adds a
0.35-second firing lock; it does not refill their state.

Automatic casualty handoff is separate from ordered manual Y switching.
The controlled soldier first has a 1.5-second fatal-wound stage: look/aim and
at most one accepted rifle shot, with no movement, stance changes, new reload
request, orders or Y switch. Entering this stage cancels active and queued reloads
without adding ammunition, as required by v3 section 4.20; an unfinished bolt
cycle must still finish. Even an emptying last shot cannot start another reload.
A blocked, cycling or empty attempt does not spend the last-shot allowance. The scene
darkens red, then fades from that shade to black for 0.6 seconds and selects the nearest living infantry
member using three times the vertical difference, holds the memorial through
2.6 seconds and fades out over 0.3 seconds. Gameplay input stays locked for
the whole 2.9 seconds; the battlefield and each member's weapon timers continue.
Pause freezes both stages. A casualty while already input-locked restarts the
handoff without a new last-shot window or flashing the black screen clear.
Drill results wait for an active fatal-wound/handoff sequence to finish, including
when the time limit expires during the fatal-wound stage.
Total loss reaches the drill result or sandbox
restart menu after the transition. Old hit/damage/recoil feedback is not
inherited. The prototype memorial has a role label, not invented historical
names or service dates. The skirmish grenade is not available in the older
sandbox or defense drill; other explosives and the full deployment/reserve system
are not implemented. The rebuilt Review package's fatal-wound overlay, full-window
damage border, memorial and restored squad HUD have been reviewed in the native
program. Reload cancellation and actual-damage-only feedback have also passed
runtime integration checks and are included in the nondevelopment Review build.

Five-round rifles use the v3 document's 0.65-second bolt cycle, queued reload,
3.8-second empty reload, and `2.8 + missing rounds * 0.4` partial reload.
Reserve rifle ammunition is unlimited, as in v3.

Current source now aims the actual prototype muzzle toward the camera's first
visible aim point. Both player and AI shots start at their rifle muzzle;
intervening geometry still receives the first hit. A short swept barrel probe
also checks embedded endpoints and the recoil pose. Close cover blocks firing
without spending ammunition, exits ADS and raises/retracts the rifle, with
`MUZZLE BLOCKED` feedback. The check uses the intended ready pose, not the
already retracted weapon, so it cannot clear itself by lowering the rifle.
Moving clear restores aim. The geometric prototype's front/rear sights align
with the view at 48 degrees; ADS hides the hip-fire crosshair. This is not a
replacement for the separate accepted service-rifle mesh or rigged hands.
These changes are not yet in the older standalone builds.

The current Review build also adds a rifle-only kill feed beneath the upper-left
header: attacker, a small rifle silhouette and victim, without a death sentence
or arrow. It keeps at most four entries for five **simulation** seconds.
Credit is captured on the actual opposing soldier's fatal hit, including
entry into the last stand; repeated hits on a dead/dying target, friendly
fire and nonlethal wounds do not add credit. Switching soldiers preserves the
original attribution and does not light a player hit marker for an AI kill.
Pause freezes feed expiry; a new encounter clears it. This is not a full
scoreboard or support for unimplemented weapon types.
Native review confirmed readable names and the rifle silhouette against bright
sky, retention on the paused result and clearing on a new drill. That run
reached wave two and ended with the squad lost at 136.1 seconds, with three
enemy casualties; it was not a three-wave win.

Set `SHANHE_RIFLE_REVIEW_PATH` to an output directory while running the rifle
PlayMode checks with a real D3D11 device to save their four actual camera
views as PPM images. These omit IMGUI overlays and are not performance samples.

## Squad navigation

Nearby followers wait instead of continually chasing formation slots. Moving
followers stop within 3 meters on the same floor and resume beyond 4.5 meters.
Turning the player's view in place does not rotate their assigned positions.
Separated followers can sprint to catch up, spending their own stamina; cycling
the bolt, reloading, fatigue and non-standing stances prevent catch-up sprinting.

Hold orders use validated, separated NavMesh positions. The hold anchor and
other members' normal slots survive control handoff; invalid new targets leave
the previous order intact. Followers use the stairs to reach upstairs orders,
not teleportation or direct vertical movement. Agents have distinct avoidance
priorities, cached paths and periodic blocked-path retries. The upper-right HUD
shows each member's movement, guard, combat or blocked-path status.

Moving to a hold point and catching up take priority over ordinary distant
firefights; nearby threats and an explicitly visible focus order can still
interrupt movement. This is basic order prioritization,
not tactical combat AI. There is no guarantee of clearing every obstruction:
unreachable slots are reported in the HUD. Limited autonomous single-leaf
door passage is described above.

Mission attackers with an unfinished, reachable advance order now continue
along their existing NavMesh route when they can see a defender over cover
but their rifle barrel is blocked. They still cannot fire through that cover
or spend ammunition on a blocked shot. Friendly holding behavior, unreachable
orders and already-reached goals retain their stationary behavior. A controlled
carved-obstacle reproduction failed before this correction and recovered actual
movement and a legal shot afterward. This does not establish the cause of the
earlier native defense timeout or implement a general tactical-cover system.
The nondevelopment Review build includes the correction. Its native drill
cleared the first wave and subsequently ended with the squad lost at 111.7
seconds, three enemy casualties and no survivors; this is not a three-wave win.

## Development

- `Assets/Shanhe/Core`: engine-independent soldier, weapon, squad and defense
  mission state; no Unity references.
- `Assets/Shanhe/Runtime`: shared soldier actor, player input, basic AI,
  scene generation, procedural art/audio, door, shooting and debug HUD.
- `Assets/Shanhe/Editor`: repeatable initial setup and Windows build command.
  Existing scene edits are not overwritten by Prepare.
- `Assets/Shanhe/Tests/PlayMode`: Unity scene/navigation/shooting smoke tests.
- `../Tests/CoreChecks`: executable checks of the actual shared core sources,
  runnable without Unity or third-party test packages.

From the parent workspace:

```powershell
dotnet run --project ".\Tests\CoreChecks\CoreChecks.csproj" --configuration Release
```

In Unity, run the PlayMode suite in **Window > General > Test Runner**.
Prepare the prototype first so its scene is in Build Settings.

For a non-development Windows player, select **Shanhe > Build Windows prototype**.
The output is `Builds\Warehouse\Shanhe.exe` inside this Unity project.
It includes both the visual showcase and defense drill, preserving the original
playable build in `Builds\Windows`. Close the preview player before rebuilding
that same output. `-shanheBuildPath` can select another output directory.
The installed editor must include support for the requested build target.
The prototype targets Direct3D 11 rather than relying on automatic graphics API selection.
The initial automatically selected Direct3D 12 player crashed during startup on
the development Windows ARM64/Qualcomm machine. The Direct3D 11 player was
successfully launched and played on that machine; other hardware is not yet verified.

For automated import/build validation with a licensed editor, close any editor
instance that has this project open, then run these separately:

```powershell
$unity = "C:\Program Files\Unity 6000.3.29f1\Editor\Unity.exe"
$project = Join-Path (Get-Location) "Shanhe.Unity"
& $unity -batchmode -nographics -quit -projectPath $project -executeMethod Shanhe.Editor.PrototypeProject.Prepare -logFile ".\unity-import.log" | Out-Null
& $unity -batchmode -force-d3d11 -projectPath $project -runTests -testPlatform PlayMode -testResults ".\unity-tests.xml" -logFile ".\unity-tests.log" | Out-Null
& $unity -batchmode -nographics -quit -projectPath $project -executeMethod Shanhe.Editor.PrototypeProject.BuildWindows -logFile ".\unity-build.log" | Out-Null
```

Piping to `Out-Null` makes PowerShell wait for the GUI-subsystem executable.
Check `$LASTEXITCODE` after each command and stop if it is nonzero.
Adjust the editor executable path to your actual installation. The files named
above are outputs, not proof that those commands have run successfully.
The PlayMode suite includes rendered-camera checks and needs a graphics device;
do not replace its Direct3D 11 argument with `-nographics`.

The current Review candidate passed 39 core checks and all 69 D3D11 PlayMode
checks before its nondevelopment Windows build. Native review covered the
unified entries, settings persistence, borderless transitions, fatal-wound
handoff, readable combat/result panels and the rifle kill feed. Native defense
observations reached wave two, not a three-wave victory. These are bounded
functional observations on the development machine, not Steam certification,
physical-keyboard coverage or a real-time performance benchmark.

## Deliberate limitations

- Three identical riflemen, a six-unit sandbox and a separate wave-defense drill;
  no 11-person mixed-role squad, reinforcement pool, vehicles, civilians or
  campaign progression.
- NavMesh-based locomotion and basic follow/hold/combat only. No jump, vault,
  tactical cover selection or cooperative doorway queuing.
- Skinned characters have prototype stance animation and grip IK, but no
  ragdoll/get-up or complete first/third-person animation synchronization.
  Weapon motion and sound are procedural placeholders, not production assets.
- A single capsule hitbox per soldier; hits are lethal in the original sandbox.
  Controlled infantry have the limited 1.5-second last stand described above;
  limb damage, a full wound system, ballistic recoil and projectiles are absent.
- Automatic handoff now uses nearest-member selection and a locked death fade,
  but historical memorial metadata and deployment/respawn are absent.
- The single-leaf door opens away from its operator, blocks shots and carves
  navigation. Swept occupancy, bounded AI yielding and player-close grace do
  not implement general cooperative doorway queuing or residential double doors.
- Navigation and geometry are generated once when entering Play. This is not
  a production art, AI-performance or Steam compatibility benchmark.
- The combat debug HUD remains English; the unified Chinese menu uses the
  bundled OFL font. Final UI and full localization are not implemented.
