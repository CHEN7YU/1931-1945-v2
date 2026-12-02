import argparse
import math
from pathlib import Path

from CheckRecoveryAnchor import check, check_causal_ground, read_evidence
from CheckRecoveryCrouchRise import load_capture, root_relative_distance
from CheckRecoveryHoldOverlay import check_hand_evidence


CLIP_LENGTH = 191 / 60
END_MARGIN = 0.0001


def smooth(value):
    value = max(0, min(1, value))
    return value * value * (3 - 2 * value)


def check_timeline(body, rate):
    duration = CLIP_LENGTH + 3.5
    expected_count = math.ceil((duration - END_MARGIN) * rate) + 1
    check(len(body) == expected_count, "The round-trip sample count is incorrect")
    for frame, row in enumerate(body):
        time = min(frame / rate, duration - END_MARGIN)
        source = min(1.6 + max(0, time - 0.4), CLIP_LENGTH - END_MARGIN)
        next_time = max(0, min(1.6 - END_MARGIN, time - (CLIP_LENGTH - 0.7)))
        next_weight = smooth((time - (CLIP_LENGTH - 1.1)) / 0.3)
        blend = (1 - smooth((time - 0.4) / 0.8) if time < 1.2 else
                 smooth((time - (CLIP_LENGTH - 0.3)) / 0.8))
        for field, expected, tolerance in (
            ("frame", frame, 0), ("time", time, 0.00001),
            ("source_time", source, 0.00002), ("next_source_time", next_time, 0.00002),
            ("next_weight", next_weight, 0.00003), ("blend_weight", blend, 0.00003),
        ):
            check(abs(row[field] - expected) <= tolerance,
                  f"Incorrect {field} at frame {frame}: {row[field]} versus {expected}")
        if time < CLIP_LENGTH + 0.5 - 0.00001:
            check(row["proxy_enabled"] == 0, f"Proxy enabled too early at frame {frame}")
        if time >= CLIP_LENGTH + 0.5 + 0.00001:
            check(row["proxy_enabled"] == 1, f"Proxy did not resume at frame {frame}")

    start = next(row for row in body if row["time"] >= CLIP_LENGTH - 1.1)
    end = next(row for row in body if row["time"] >= CLIP_LENGTH - 0.8)
    check(start["source_time"] >= CLIP_LENGTH - 0.001 and start["next_source_time"] == 0 and
          end["next_weight"] >= 0.999 and end["next_source_time"] == 0,
          "The clip seam is not within the planned crouched hold")
    for bone in ("head", "left_hand", "right_hand", "left_foot", "right_foot"):
        check(root_relative_distance(start, end, bone) <= 0.002,
              f"The crouched seam moved {bone} by more than 2 mm")


def check_leg_evidence(directory, body):
    legs = read_evidence(directory / "leg-evidence.csv")
    check(len(legs) == len(body), f"{directory}: incomplete leg evidence")
    for frame, (pose, leg) in enumerate(zip(body, legs)):
        check(pose["frame"] == leg["frame"] == frame and pose["time"] == leg["time"],
              f"{directory}: leg and body samples do not align at frame {frame}")
        for side in ("left", "right"):
            for name, row in ((f"{side}_knee", leg),
                              (f"{side}_foot", leg if side == "right" else pose)):
                length = math.sqrt(sum(row[f"{name}_q{axis}"] ** 2 for axis in "xyzw"))
                check(abs(length - 1) <= 0.0001,
                      f"{directory}: invalid {name} quaternion at frame {frame}")
    return legs


def check_feet(directory, body, dual_ground):
    evidence = read_evidence(directory / "foot-ground-evidence.csv")
    required = {"right_anchor_enabled", "right_anchor_x", "right_anchor_z"}
    if dual_ground:
        required.update({"left_anchor_qx", "left_anchor_qy", "left_anchor_qz", "left_anchor_qw",
                         "right_anchor_qx", "right_anchor_qy", "right_anchor_qz", "right_anchor_qw",
                         "final_left_down", "final_right_down", "solve_passes"})
    check(required <= evidence[0].keys(), f"{directory}: missing two-foot evidence")
    expected = [row for row in body if row["blend_weight"] < 1]
    check(len(evidence) == len(expected), f"{directory}: incomplete active IK evidence")
    first = evidence[0]
    for pose, sample in zip(expected, evidence):
        frame = int(pose["frame"])
        check(pose["frame"] == sample["frame"] and pose["time"] == sample["time"],
              f"{directory}: foot samples do not align at frame {frame}")
        requested = max(0, min(0.15, sample["before_left"] - sample["before_right"]))
        check(abs(sample["target_down"] - requested) <= 0.00001 and
              abs(sample["weight"] - (1 - pose["blend_weight"])) <= 0.00001,
              f"{directory}: invalid IK input at frame {frame}")
        for side in ("left", "right"):
            corrected = sample[f"after_{side}"] + pose["ground_offset_y"]
            check(abs(corrected - pose[f"{side}_foot_mesh_min_y"]) <= 0.00003,
                  f"{directory}: {side} foot minimum does not match at frame {frame}")
        check(sample["anchor_enabled"] == sample["right_anchor_enabled"] == 1,
              f"{directory}: a position anchor is disabled at frame {frame}")
        for name in ("anchor_x", "anchor_z", "right_anchor_x", "right_anchor_z"):
            check(abs(sample[name] - first[name]) <= 0.000001,
                  f"{directory}: {name} changed at frame {frame}")
        if dual_ground:
            for side in ("left", "right"):
                for axis in "xyzw":
                    field = f"{side}_anchor_q{axis}"
                    check(abs(sample[field] - first[field]) <= 0.000001,
                          f"{directory}: {side} rotation anchor changed at frame {frame}")
            left = sample["final_left_down"]
            right = sample["final_right_down"]
            passes = sample["solve_passes"]
            check(requested - 0.00001 <= left <= 0.150001 and 0 <= right <= 0.150001,
                  f"{directory}: foot target exceeds its bounds at frame {frame}")
            check(passes in (1, 2, 3) and (passes == 1 or sample["weight"] >= 0.049999),
                  f"{directory}: invalid solve pass count at frame {frame}")
    if dual_ground:
        check(any(row["solve_passes"] > 1 and row["final_right_down"] > 0.05 for row in evidence),
              f"{directory}: the second foot was never materially corrected")
        for side in ("left", "right"):
            check(max(row[f"{side}_foot_mesh_min_y"] for row in expected) < 0.01,
                  f"{directory}: sampled {side} foot clearance exceeds 1 cm")
    return evidence


def compare_upper_body(first, second):
    check(len(first) == len(second), "Compared sample counts differ")
    for frame, (a, b) in enumerate(zip(first, second)):
        for field in ("time", "source_time", "next_source_time", "next_weight", "blend_weight"):
            check(abs(a[field] - b[field]) <= 0.00001,
                  f"The compared {field} values differ at frame {frame}")
        check(math.hypot(a["root_x"] - b["root_x"], a["root_z"] - b["root_z"]) <= 0.00002,
              f"The horizontal root motion changed at frame {frame}")
        for bone in ("head", "left_hand", "right_hand"):
            check(root_relative_distance(a, b, bone) <= 0.00004,
                  f"The foot experiment changed {bone} relative to the root at frame {frame}")


def quaternion(row, name):
    return [row[f"{name}_q{axis}"] for axis in "xyzw"]


def multiply(first, second):
    x, y, z, w = first
    a, b, c, d = second
    return [w * a + x * d + y * c - z * b,
            w * b - x * c + y * d + z * a,
            w * c + x * b - y * a + z * d,
            w * d - x * a - y * b - z * c]


def ankle_rotation(pose, leg, side):
    x, y, z, w = quaternion(leg, f"{side}_knee")
    foot = quaternion(leg if side == "right" else pose, f"{side}_foot")
    return multiply((-x, -y, -z, w), foot)


def rotation_difference(first, second):
    norm = math.sqrt(sum(value * value for value in first) *
                     sum(value * value for value in second))
    check(norm > 0, "A rotation has zero length")
    dot = abs(sum(a * b for a, b in zip(first, second))) / norm
    return math.degrees(2 * math.acos(min(1, dot)))


def peak_knee_speed(body):
    active = [(a, b) for a, b in zip(body, body[1:]) if b["time"] <= CLIP_LENGTH + 0.5]
    return max(root_relative_distance(a, b, "left_knee") / (b["time"] - a["time"])
               for a, b in active)


def main():
    parser = argparse.ArgumentParser(
        description="Check an isolated crouch round-trip and compare two-foot IK evidence.")
    parser.add_argument("--position", type=Path, required=True)
    parser.add_argument("--dual-ground", type=Path, required=True)
    parser.add_argument("--rate", type=int, choices=(30, 60, 120, 240, 480), required=True)
    parser.add_argument("--diagnostic-only", action="store_true",
                        help="Report, rather than reject, excess peak left-knee speed")
    args = parser.parse_args()
    captures = []
    for directory, dual in ((args.position, False), (args.dual_ground, True)):
        body = load_capture(directory)
        check_timeline(body, args.rate)
        check_causal_ground(directory / "runtime-evidence.csv")
        check_hand_evidence(directory, body)
        legs = check_leg_evidence(directory, body)
        check_feet(directory, body, dual)
        captures.append((body, legs))
    (baseline, baseline_legs), (candidate, candidate_legs) = captures
    compare_upper_body(baseline, candidate)
    original_speed = peak_knee_speed(baseline)
    candidate_speed = peak_knee_speed(candidate)
    ankle_changes = {
        side: max(rotation_difference(ankle_rotation(a, la, side),
                                      ankle_rotation(b, lb, side))
                  for a, la, b, lb in zip(baseline, baseline_legs, candidate, candidate_legs))
        for side in ("left", "right")
    }
    stable = candidate_speed <= 2 * original_speed
    print(f"Fixture timing and sampled clearance verified at {args.rate} Hz. "
          f"Peak root-relative left-knee speed: {original_speed:.3f} -> {candidate_speed:.3f} m/s.")
    print(f"Maximum ankle-relative rotation change: left {ankle_changes['left']:.1f} deg, "
          f"right {ankle_changes['right']:.1f} deg.")
    print(f"Twice-control knee-speed screening: {'pass' if stable else 'FAIL'}.")
    print("Sampled mesh clearance and this speed heuristic do not prove natural motion, "
          "load-bearing contact, grip or gameplay safety.")
    if not args.diagnostic_only:
        check(stable, "The candidate exceeds twice the position-only peak left-knee speed")


if __name__ == "__main__":
    main()
