import argparse
import math
from pathlib import Path

from CheckRecoveryAnchor import check, foot_rotation_difference, read_evidence


def load_capture(directory):
    body = read_evidence(directory / "runtime-evidence.csv")
    weapon = read_evidence(directory / "weapon-evidence.csv")
    check(len(body) == len(weapon), f"{directory}: body and rifle sample counts differ")
    for index, (pose, rifle) in enumerate(zip(body, weapon)):
        check(pose["frame"] == rifle["frame"] == index and pose["time"] == rifle["time"],
              f"{directory}: body and rifle samples do not align at {index}")
        check(pose["skin_min_y"] >= 0.0005 and rifle["weapon_min_y"] >= 0.0005,
              f"{directory}: a sampled mesh is below the flat-floor margin at {index}")
        if index:
            check(pose["time"] > body[index - 1]["time"],
                  f"{directory}: sample times are not strictly increasing")
    return body


def point(row, name):
    return [row[f"{name}_{axis}"] for axis in "xyz"]


def knee_angle(row):
    hip, knee, foot = (point(row, name) for name in ("left_hip", "left_knee", "left_foot"))
    upper = [a - b for a, b in zip(hip, knee)]
    lower = [a - b for a, b in zip(foot, knee)]
    denominator = math.sqrt(sum(value * value for value in upper) *
                            sum(value * value for value in lower))
    check(denominator > 0, "A sampled leg segment has zero length")
    cosine = sum(a * b for a, b in zip(upper, lower)) / denominator
    return math.degrees(math.acos(max(-1, min(1, cosine))))


def root_relative_distance(first, second, bone):
    return math.sqrt(sum(
        ((first[f"{bone}_{axis}"] - first[f"root_{axis}"]) -
         (second[f"{bone}_{axis}"] - second[f"root_{axis}"])) ** 2
        for axis in "xyz"
    ))


def foot_drift(rows):
    first = rows[0]
    return max(math.hypot(row["left_foot_x"] - first["left_foot_x"],
                          row["left_foot_z"] - first["left_foot_z"]) for row in rows)


def near_ground_motion(rows):
    selected = [row for row in rows if row["left_near_ground_vertices"] > 0]
    check(len(selected) >= len(rows) - 2, "Too few near-ground left-foot samples")
    return sum(row["left_near_ground_displacement_sum"] /
               row["left_near_ground_vertices"] for row in selected)


def check_foot_evidence(directory, body, anchored):
    evidence = read_evidence(directory / "foot-ground-evidence.csv")
    expected = [row for row in body if row["blend_weight"] < 1]
    check(len(evidence) == len(expected), f"{directory}: incomplete active IK evidence")
    anchors = []
    for pose, sample in zip(expected, evidence):
        check(pose["frame"] == sample["frame"] and pose["time"] == sample["time"],
              f"{directory}: IK samples do not align")
        requested = max(0, min(0.15, sample["before_left"] - sample["before_right"]))
        check(abs(sample["target_down"] - requested) <= 0.00001 and
              abs(sample["weight"] - (1 - pose["blend_weight"])) <= 0.00001,
              f"{directory}: IK target does not match the current pose")
        for side in ("left", "right"):
            corrected = sample[f"after_{side}"] + pose["ground_offset_y"]
            check(abs(corrected - pose[f"{side}_foot_mesh_min_y"]) <= 0.00003,
                  f"{directory}: recorded {side} foot minimum does not match the pose")
        if anchored:
            check(sample["anchor_enabled"] == 1, "The foot anchor was not enabled")
            anchors.append((sample["anchor_x"], sample["anchor_z"]))
    if anchored:
        check(all(math.dist(anchors[0], anchor) <= 0.00001 for anchor in anchors),
              "The anchored world-space target changed during the rise")


def main():
    parser = argparse.ArgumentParser(description="Check the isolated crouch-rise IK comparison.")
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--grounded", type=Path, required=True)
    parser.add_argument("--anchored", type=Path, required=True)
    args = parser.parse_args()
    captures = [load_capture(path) for path in (args.baseline, args.grounded, args.anchored)]
    baseline, grounded, anchored = captures
    check(len(baseline) == len(grounded) == len(anchored), "Sample counts differ")
    for rows in zip(*captures):
        for field in ("frame", "time", "source_time", "blend_weight"):
            check(max(row[field] for row in rows) - min(row[field] for row in rows) <= 0.00001,
                  f"The compared {field} values differ")
        for candidate in rows[1:]:
            check(math.hypot(candidate["root_x"] - rows[0]["root_x"],
                             candidate["root_z"] - rows[0]["root_z"]) <= 0.00002,
                  "The horizontal root motion changed")
            for bone in ("head", "left_hand", "right_hand", "right_foot"):
                check(root_relative_distance(rows[0], candidate, bone) <= 0.00004,
                      f"The left-foot experiment changed {bone} relative to the root")

    check(abs(max(row["source_time"] for row in baseline) - 1.5999) <= 0.0001,
          "The source did not stop at the planned crouch-rise endpoint")
    check(max(row["head_y"] for row in baseline if row["time"] <= 1.2) -
          baseline[0]["head_y"] >= 0.2, "The source does not visibly rise")
    check(any(row["blend_weight"] == 1 and row["proxy_enabled"] == 1 for row in baseline),
          "The layered controller and proxy did not resume")
    early = [[row for row in capture if row["time"] <= 1.2] for capture in captures]
    check(min(row["left_foot_mesh_min_y"] for row in early[0]) > 0.06,
          "The baseline no longer demonstrates the left-foot height gap")
    for rows in early[1:]:
        check(max(row["left_foot_mesh_min_y"] for row in rows) <= 0.01,
              "The corrected left-foot minimum remains more than 1 cm above the floor")

    check_foot_evidence(args.grounded, grounded, False)
    check_foot_evidence(args.anchored, anchored, True)
    unanchored_drift = foot_drift(early[1])
    anchored_drift = foot_drift(early[2])
    check(unanchored_drift >= 0.02 and anchored_drift <= 0.002 and
          anchored_drift < unanchored_drift * 0.1, "The world-space anchor did not limit foot drift")
    unanchored_motion = near_ground_motion(early[1])
    anchored_motion = near_ground_motion(early[2])
    check(anchored_motion < unanchored_motion * 0.6,
          "The anchor did not improve the near-ground vertex-motion indicator")
    check(max(knee_angle(row) for row in early[2]) < 165, "The anchored leg is nearly straight")
    check(max(abs(knee_angle(a) - knee_angle(b)) for a, b in zip(early[1], early[2])) < 5,
          "The anchor changed the knee angle excessively")
    check(max(foot_rotation_difference(a, b) for a, b in zip(early[1], early[2])) < 3,
          "The anchor changed the foot orientation excessively")
    print(f"PASS isolated rise: left-foot drift {unanchored_drift:.4f} m -> "
          f"{anchored_drift:.4f} m; near-ground vertex indicator "
          f"{unanchored_motion:.4f} m -> {anchored_motion:.4f} m.")
    print("Sampled geometry is not proof of load-bearing contact, natural motion or collision safety.")


if __name__ == "__main__":
    main()
