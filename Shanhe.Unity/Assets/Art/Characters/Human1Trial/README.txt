Human1 experimental uniform model
=================================

This is an isolated trial asset, not the current 3v3 appearance. The FBX was
round-tripped through Blender with 53 bones and 24 skinned mesh parts. It
contains no animation. The FBX, textures and their import settings are local
only and are not included in the repository. To reproduce this trial on another
machine, restore the complete local Resources/Characters/Human1Trial folder,
including its .meta files, from an authorized copy of the trial.

The slimmer, meter-scale model is under Assets/Resources/Characters/Human1Trial for a
strictly opt-in 3v3 trial. In Unity, use Shanhe > 3v3 > Use Human1 trial
appearance. The menu configures the FBX as Humanoid and refuses to enable the
trial unless the Avatar and skin data validate. The existing 3v3 appearance
remains the default; missing or invalid trial assets fall back to it. The
option can also be enabled for one run with
-shanheHuman1SkirmishAppearance.

Unity 6000.3.29f1 imports the trial as a readable Humanoid. Human1 keeps its
own skeleton and original mesh bind poses while playing the existing Kevin
Humanoid controller. It no longer rebinds the body onto Kevin's skeleton or
copies the hidden rifleman's full-body procedural pose. The Avatar rest
positions/scales are validated against the meter-scale FBX; centimeter-era
rest data must not survive a meter-scale re-export.

The visible rifle is fitted to Human1's eye line, with separate native-hand
grip frames and arm IK. Only finger muscles transfer from the hidden
rifleman; bolt operation and reload follow the visible rifle's action.
The open sleeve roots sit farther inside
the torso and blend from the upper chest into the arms. The three friendly
squad slots wear olive, khaki and grey-green variants of the same cut. Only
cloth is tinted; the colors stay with each soldier when control changes.
These are prototype colorways, not three different historical uniform patterns.

Sources: user-provided Human1 mesh; MakeHuman/MPFB GameEngine rig and CC0
skin, eye, eyebrow and eyelash assets (Data Collection AB, Joel Palmius and
Jonas Hauquier); existing project 1937 uniform meshes and Rocketbox-derived
weights (Microsoft Rocketbox, MIT); Poly Haven denim_fabric_05 normal map
(CC0). See the project's ThirdPartyNotices.txt for existing outfit and
Rocketbox notices. MakeHuman asset license:
https://creativecommons.org/publicdomain/zero/1.0/
