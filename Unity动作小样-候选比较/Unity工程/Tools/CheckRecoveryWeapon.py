import argparse
from pathlib import Path

from CheckRecoveryAnchor import check, read_evidence


def check_capture(body, weapon, include_weapon):
    check(len(body) == len(weapon), "Body and weapon sample counts differ")
    for index, (pose, rifle) in enumerate(zip(body, weapon)):
        check(pose["frame"] == rifle["frame"] == index and pose["time"] == rifle["time"],
              f"Body and weapon samples do not align at frame {index}")
        check(abs(pose["skin_min_y"] - rifle["skin_min_y"]) <= 0.00001 and
              abs(pose["ground_offset_y"] - rifle["ground_offset_y"]) <= 0.00001,
              f"Body and weapon measurements disagree at frame {index}")
        minimum = min(pose["skin_min_y"], rifle["weapon_min_y"]) if include_weapon \
            else pose["skin_min_y"]
        check(minimum >= 0.0005, f"Grounded geometry penetrates at frame {index}")
        offset = pose["ground_offset_y"]
        raw_minimum = minimum - offset
        expected = 0.001 - raw_minimum
        if index:
            dt = pose["time"] - body[index - 1]["time"]
            check(dt > 0, f"Sample times are not strictly increasing at frame {index}")
            expected = max(expected, body[index - 1]["ground_offset_y"] - 1.3 * dt)
        check(abs(offset - expected) <= 0.00005,
              f"Ground correction does not match the sampled geometry at frame {index}")


def main():
    parser = argparse.ArgumentParser(
        description="Screen a rifle-ground comparison, not gameplay collision or contact.")
    parser.add_argument("--body-only", type=Path, required=True)
    parser.add_argument("--body-only-weapon", type=Path, required=True)
    parser.add_argument("--weapon-aware", type=Path, required=True)
    parser.add_argument("--weapon-aware-weapon", type=Path, required=True)
    parser.add_argument("--unmeasured-reference", type=Path)
    args = parser.parse_args()
    body = read_evidence(args.body_only)
    weapon = read_evidence(args.body_only_weapon)
    aware_body = read_evidence(args.weapon_aware)
    aware_weapon = read_evidence(args.weapon_aware_weapon)
    check_capture(body, weapon, include_weapon=False)
    check_capture(aware_body, aware_weapon, include_weapon=True)
    check(len(body) == len(aware_body) and
          all(a["time"] == b["time"] for a, b in zip(body, aware_body)),
          "The compared captures do not have matching sample times")
    if args.unmeasured_reference:
        reference = read_evidence(args.unmeasured_reference)
        check(body == reference, "Measuring the weapon changed the body capture")

    worst_weapon = min(row["weapon_min_y"] for row in weapon)
    worst_float = max(row["skin_min_y"] for row in aware_body)
    check(worst_weapon < -0.1, "The body-only comparison no longer demonstrates weapon penetration")
    check(worst_float > 0.1, "The weapon-aware comparison no longer demonstrates body flotation")
    print(f"PASS rejected comparisons: weapon minimum {worst_weapon:.4f} m; "
          f"weapon-aware body clearance maximum {worst_float:.4f} m")


if __name__ == "__main__":
    main()
