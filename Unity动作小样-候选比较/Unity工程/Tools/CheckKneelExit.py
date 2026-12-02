import argparse
import math
from pathlib import Path

from CheckKneelAimScreen import distance, load_capture
from CheckRecoveryAnchor import check, read_evidence


def verify_exit(directory, reference, target, clip_name):
    body, weapon, _, action, _ = load_capture(directory)
    movement = read_evidence(directory / "locomotion-exit-evidence.csv")
    check(len(movement) == len(body), f"{directory}: movement evidence has a different length")
    start = next((index for index, row in enumerate(movement) if row["target_speed"] > 0), None)
    check(start is not None and start > 0, f"{directory}: movement never started")

    for index in range(start):
        check(index < len(reference) and body[index]["time"] == reference[index]["time"],
              f"{directory}: reference time differs at frame {index}")
        for bone in ("head", "left_hand", "right_hand", "left_foot", "right_foot"):
            check(distance(body[index], reference[index], bone) <= 0.00005,
                  f"{directory}: the exit changed the preceding {bone} at frame {index}")
        check(movement[index]["current_speed"] == 0,
              f"{directory}: the subject moved before the exit")

    check(body[start]["blend_weight"] >= 0.999 and body[start]["proxy_enabled"] == 1,
          f"{directory}: movement started before the controller handoff")
    check(max(row["shot_weight"] for row in action[:start]) >= 0.95,
          f"{directory}: firing did not precede the exit")
    for index in range(start, len(movement)):
        previous, current = movement[index - 1], movement[index]
        check(current["frame"] == body[index]["frame"] and current["time"] == body[index]["time"],
              f"{directory}: movement evidence is misaligned at frame {index}")
        dt = current["time"] - previous["time"]
        check(dt > 0 and current["target_speed"] == target,
              f"{directory}: invalid movement target or time at frame {index}")
        expected_speed = min(target, previous["current_speed"] + 3.5 * dt)
        check(abs(current["current_speed"] - expected_speed) <= 0.0001,
              f"{directory}: acceleration differs from the accepted pilot at frame {index}")
        for axis in "xz":
            displacement = current[f"subject_{axis}"] - previous[f"subject_{axis}"]
            expected = current["current_speed"] * dt * current[f"forward_{axis}"]
            check(abs(displacement - expected) <= 0.0001,
                  f"{directory}: unexpected horizontal root motion at frame {index}")

    final = movement[-1]
    check(abs(final["current_speed"] - target) <= 0.0001 and
          final[f"{clip_name}_clip_weight"] >= 0.95 and final["in_transition"] == 0,
          f"{directory}: the expected locomotion clip did not settle")
    check(min(row["skin_min_y"] for row in body) >= -0.0005 and
          min(row["weapon_min_y"] for row in weapon) >= -0.0005,
          f"{directory}: sampled body or rifle geometry is below the floor")
    start_position = movement[start - 1]
    travel = math.hypot(final["subject_x"] - start_position["subject_x"],
                        final["subject_z"] - start_position["subject_z"])
    check(travel > target, f"{directory}: the subject did not travel through the exit")
    return travel


def main():
    parser = argparse.ArgumentParser(
        description="Check isolated single-knee walk/run handoffs, not animation acceptance.")
    parser.add_argument("--reference", required=True, type=Path)
    parser.add_argument("--walk", required=True, type=Path)
    parser.add_argument("--run", required=True, type=Path)
    args = parser.parse_args()
    reference, _, _, _, _ = load_capture(args.reference)
    walk_distance = verify_exit(args.walk, reference, 2.0, "walk")
    run_distance = verify_exit(args.run, reference, 4.0, "run")
    check(run_distance > walk_distance,
          "The run exit did not travel farther than the matched walk exit")
    print(f"PASS isolated walk/run exits: {walk_distance:.3f}/{run_distance:.3f} m; "
          "the sampled geometry and controller state do not establish support or collision safety.")


if __name__ == "__main__":
    main()
