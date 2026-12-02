import argparse
import math
from pathlib import Path

from CheckRecoveryAnchor import check, read_evidence
from CheckRecoveryWeapon import check_capture


def load_capture(directory):
    body = read_evidence(directory / "runtime-evidence.csv")
    weapon = read_evidence(directory / "weapon-evidence.csv")
    check(len(body) == len(weapon), "Body and rifle sample counts differ")
    for index, (pose, rifle) in enumerate(zip(body, weapon)):
        check(pose["frame"] == rifle["frame"] == index and pose["time"] == rifle["time"],
              f"Body and rifle samples do not align at frame {index}")
        check(abs(pose["skin_min_y"] - rifle["skin_min_y"]) <= 0.00001,
              f"Body and rifle ground measurements differ at frame {index}")
        check(pose["skin_min_y"] >= 0.0005,
              f"The sampled body penetrates the floor at frame {index}")
        if index:
            check(pose["time"] > body[index - 1]["time"],
                  f"Sample times are not strictly increasing at frame {index}")
    return body, weapon


def relative_distance(first, second, bone):
    return math.sqrt(sum(
        ((first[f"{bone}_{axis}"] - first[f"root_{axis}"]) -
         (second[f"{bone}_{axis}"] - second[f"root_{axis}"])) ** 2
        for axis in "xyz"
    ))


def check_hand_evidence(directory, body):
    hands = read_evidence(directory / "hand-evidence.csv")
    check(len(hands) == len(body), "Hand and body sample counts differ")
    for index, (hand, pose) in enumerate(zip(hands, body)):
        check(hand["frame"] == pose["frame"] == index and hand["time"] == pose["time"],
              f"Hand and body samples do not align at frame {index}")
        for side in ("left", "right"):
            minimum = hand[f"{side}_hand_mesh_min_y"]
            count = hand[f"{side}_hand_near_ground_vertices"]
            check(minimum >= pose["skin_min_y"] - 0.00001,
                  f"The {side} hand lies below the full-body minimum at frame {index}")
            check(count >= 0 and count == int(count),
                  f"The {side} hand vertex count is invalid at frame {index}")
            check((count == 0 or minimum <= 0.02001) and
                  (minimum >= 0.01999 or count > 0),
                  f"The {side} hand near-ground count is inconsistent at frame {index}")
    return hands


def main():
    parser = argparse.ArgumentParser(
        description="Compare an isolated rifle-hold layer with the same unarmed-source recovery.")
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--overlay", type=Path, required=True)
    parser.add_argument("--preserve-left", action="store_true")
    parser.add_argument("--joint-ground", action="store_true")
    parser.add_argument("--hand-evidence", action="store_true")
    args = parser.parse_args()
    baseline, baseline_weapon = load_capture(args.baseline)
    overlay, overlay_weapon = load_capture(args.overlay)
    if args.hand_evidence:
        baseline_hands = check_hand_evidence(args.baseline, baseline)
        overlay_hands = check_hand_evidence(args.overlay, overlay)
    if args.joint_ground:
        check_capture(overlay, overlay_weapon, include_weapon=True)
    check(len(baseline) == len(overlay), "The compared sample counts differ")
    preserved_bones = ("head", "left_foot", "right_foot")
    if args.preserve_left:
        preserved_bones += ("left_hand",)
    for index, (first, second) in enumerate(zip(baseline, overlay)):
        for field in ("time", "source_time", "next_source_time", "next_weight", "blend_weight"):
            check(abs(first[field] - second[field]) <= 0.00001,
                  f"The recovery timing differs for {field} at frame {index}")
        check(math.hypot(first["root_x"] - second["root_x"],
                         first["root_z"] - second["root_z"]) <= 0.00002,
              f"The horizontal root motion changed at frame {index}")
        for bone in preserved_bones:
            check(relative_distance(first, second, bone) <= 0.00004,
                  f"The hold layer unexpectedly changed {bone} relative to the root at frame {index}")
        if args.hand_evidence and args.preserve_left:
            baseline_height = baseline_hands[index]["left_hand_mesh_min_y"] - first["root_y"]
            overlay_height = overlay_hands[index]["left_hand_mesh_min_y"] - second["root_y"]
            check(abs(baseline_height - overlay_height) <= 0.00004,
                  f"The hold layer changed left-hand mesh height relative to the root at frame {index}")

    original_min = min(row["weapon_min_y"] for row in baseline_weapon)
    overlay_min = min(row["weapon_min_y"] for row in overlay_weapon)
    original_bad = sum(row["weapon_min_y"] < -0.002 for row in baseline_weapon)
    overlay_bad = sum(row["weapon_min_y"] < -0.002 for row in overlay_weapon)
    check(original_min < -0.1 and original_bad > 0,
          "The baseline no longer demonstrates the expected rifle-floor conflict")
    check(overlay_min >= -0.002 and overlay_bad == 0,
          "The overlaid rifle crosses the -2 mm screening threshold")
    height_delta = max(abs(first["root_y"] - second["root_y"])
                       for first, second in zip(baseline, overlay))
    print(f"PASS sampled rifle-floor comparison: baseline {original_min:.4f} m "
          f"({original_bad} samples below -2 mm); overlay {overlay_min:.4f} m "
          f"({overlay_bad} samples below -2 mm).")
    print(f"Largest root-height difference: {height_delta:.4f} m. "
          "This does not validate grip, body/weapon collision, support or natural motion.")


if __name__ == "__main__":
    main()
