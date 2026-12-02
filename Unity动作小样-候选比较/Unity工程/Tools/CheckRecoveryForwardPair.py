import argparse
import math
from pathlib import Path

from CheckRecoveryAnchor import check, read_evidence
from CheckRecoveryCrouchRise import load_capture, root_relative_distance
from CheckRecoveryCrouchRoundTrip import (
    ankle_rotation,
    check_leg_evidence,
    quaternion,
    rotation_difference,
    smooth,
)
from CheckRecoveryHoldOverlay import check_hand_evidence
from CheckRecoveryWeapon import check_capture


IN_LENGTH = 2.5
OUT_LENGTH = 80 / 30
HOLD = 0.6
END_MARGIN = 0.0001
SHALLOW_IN_END = 29 / 30
SHALLOW_OUT_START = 53 / 60
SHALLOW_EASE = 0.25
ENTRY_START = 0.4
ENTRY_DURATION = 0.8


def pair_times(shallow, entry=None):
    source_end = SHALLOW_IN_END if shallow else IN_LENGTH
    entry_delay = ENTRY_START + (ENTRY_DURATION if entry == "held" else 0) if entry else 0
    in_duration = source_end + (SHALLOW_EASE / 2 if shallow else 0) + entry_delay
    next_start = SHALLOW_OUT_START if shallow else 0
    source_duration = (in_duration + HOLD + OUT_LENGTH - next_start +
                       (SHALLOW_EASE / 2 if shallow else 0))
    return source_end, in_duration, next_start, source_duration


def check_timeline(body, rate, shallow=False, entry=None):
    source_end, in_duration, next_start, source_duration = pair_times(shallow, entry)
    entry_delay = ENTRY_START + (ENTRY_DURATION if entry == "held" else 0) if entry else 0
    duration = source_duration - 0.4 + 0.8 + 3
    count = math.ceil((duration - END_MARGIN) * rate) + 1
    check(len(body) == count, "The forward-pair sample count is incorrect")
    for frame, row in enumerate(body):
        time = min(frame / rate, duration - END_MARGIN)
        if shallow:
            ramp_start = source_end - END_MARGIN - SHALLOW_EASE / 2
            source_clock = max(0, time - entry_delay)
            elapsed = max(0, min(source_clock - ramp_start, SHALLOW_EASE))
            source = (source_clock if source_clock <= ramp_start else
                      ramp_start + elapsed - elapsed * elapsed / (2 * SHALLOW_EASE))
            elapsed = max(0, time - in_duration - HOLD)
            advance = (elapsed * elapsed / (2 * SHALLOW_EASE) if elapsed < SHALLOW_EASE
                       else elapsed - SHALLOW_EASE / 2)
            next_time = min(next_start + advance, OUT_LENGTH - END_MARGIN)
        else:
            source = min(time, source_end - END_MARGIN)
            next_time = max(0, min(time - in_duration - HOLD, OUT_LENGTH - END_MARGIN))
        next_weight = smooth((time - in_duration - 0.1) / 0.3)
        blend = (1 - smooth((time - ENTRY_START) / ENTRY_DURATION)
                 if entry and time < ENTRY_START + ENTRY_DURATION else
                 smooth((time - source_duration + 0.4) / 0.8))
        for field, expected, tolerance in (
            ("frame", frame, 0), ("time", time, 0.00001),
            ("source_time", source, 0.00003), ("next_source_time", next_time, 0.00003),
            ("next_weight", next_weight, 0.00004), ("blend_weight", blend, 0.00004),
        ):
            check(abs(row[field] - expected) <= tolerance,
                  f"Incorrect {field} at frame {frame}: {row[field]} versus {expected}")
        if entry and time < ENTRY_START - 0.00002:
            check(row["proxy_enabled"] == 1, f"Initial idle proxy disabled at frame {frame}")
        elif time < source_duration + 0.4 - 0.00002 and (
                not entry or time > ENTRY_START + 0.00002):
            check(row["proxy_enabled"] == 0, f"Proxy enabled too early at frame {frame}")
        if time > source_duration + 0.4 + 0.00002:
            check(row["proxy_enabled"] == 1, f"Proxy did not resume at frame {frame}")
        check(abs(row["root_y"] - row["ground_offset_y"]) <= 0.00002,
              f"Unexpected vertical root motion at frame {frame}")


def report_diagnostics(body, legs, shallow=False, entry=None):
    _, in_duration, _, source_duration = pair_times(shallow, entry)
    active = [row for row in body if row["time"] < source_duration - 0.4]
    seam = [row for row in active if in_duration + 0.1 <= row["time"] <= in_duration + 0.4]
    check(len(seam) >= 2, "Insufficient samples around the crouched seam")
    for bone in ("head", "left_foot", "right_foot"):
        first = seam[0]
        drift = max(math.dist(
            [first[f"{bone}_{axis}"] for axis in "xyz"],
            [row[f"{bone}_{axis}"] for axis in "xyz"]) for row in seam)
        print(f"Seam {bone} world displacement: {drift:.4f} m")
    for side in ("left", "right"):
        maximum = max(row[f"{side}_foot_mesh_min_y"] for row in active)
        above = sum(row[f"{side}_foot_mesh_min_y"] > 0.02 for row in active)
        angular_speeds = []
        for index in range(1, len(active)):
            dt = body[index]["time"] - body[index - 1]["time"]
            angular_speeds.append(rotation_difference(
                ankle_rotation(body[index - 1], legs[index - 1], side),
                ankle_rotation(body[index], legs[index], side)) / dt)
        print(f"{side} foot minimum: peak {maximum:.4f} m, "
              f"{above}/{len(active)} samples above 0.02 m; "
              f"ankle-relative peak {max(angular_speeds):.1f} degrees/s")
    knee_speed = max(
        root_relative_distance(previous, current, "left_knee") /
        (current["time"] - previous["time"])
        for previous, current in zip(active, active[1:])
    )
    print(f"Left-knee relative peak: {knee_speed:.3f} m/s")
    if entry:
        transition = [row for row in body if ENTRY_START <= row["time"] <= ENTRY_START + ENTRY_DURATION]
        for bone in ("head", "left_foot", "right_foot"):
            start = transition[0]
            drift = max(math.dist(
                [start[f"{bone}_{axis}"] for axis in "xz"],
                [row[f"{bone}_{axis}"] for axis in "xz"]) for row in transition)
            print(f"Entry {bone} horizontal displacement: {drift:.4f} m")


def compare_alignment(baseline, baseline_legs, candidate, candidate_legs):
    check(len(baseline) == len(baseline_legs) == len(candidate) == len(candidate_legs),
          "Aligned and unaligned sample counts differ")
    _, in_duration, _, _ = pair_times(True)
    start = [row for row in baseline if row["time"] <= in_duration + 0.1][-1]
    end = next(row for row in baseline if row["time"] >= in_duration + 0.4)
    check(start["next_weight"] == 0 and end["next_weight"] >= 0.99999 and
          end["time"] < in_duration + HOLD,
          "The alignment comparison lacks two held seam poses")
    offset = [
        sum(start[f"{foot}_{axis}"] - end[f"{foot}_{axis}"]
            for foot in ("left_foot", "right_foot")) / 2
        for axis in "xz"
    ]
    check(0.005 < math.hypot(*offset) < 0.5,
          "The baseline does not provide a bounded, observable alignment")
    max_error = 0
    max_rotation = 0
    for frame, (first, first_leg, second, second_leg) in enumerate(
            zip(baseline, baseline_legs, candidate, candidate_legs)):
        for field in ("frame", "time", "source_time", "next_source_time", "next_weight", "blend_weight"):
            check(abs(first[field] - second[field]) <= 0.00001,
                  f"Aligned and unaligned {field} differ at frame {frame}")
        check(math.dist([first[f"root_{axis}"] for axis in "xyz"],
                        [second[f"root_{axis}"] for axis in "xyz"]) <= 0.00002,
              f"The alignment moved the root at frame {frame}")
        weight = first["next_weight"] * (1 - first["blend_weight"])
        expected = [offset[0] * weight, 0, offset[1] * weight]
        for bone, a, b in (
            *((bone, first, second) for bone in
              ("head", "left_hand", "right_hand", "left_hip", "left_knee",
               "left_foot", "right_foot")),
            *((bone, first_leg, second_leg) for bone in ("right_hip", "right_knee")),
        ):
            actual = [b[f"{bone}_{axis}"] - a[f"{bone}_{axis}"] for axis in "xyz"]
            error = math.dist(actual, expected)
            max_error = max(max_error, error)
            check(error <= 0.00005, f"The alignment changed {bone} non-rigidly at frame {frame}")
        for bone, a, b in (
            ("spine", first, second), ("left_foot", first, second),
            ("right_foot", first_leg, second_leg),
            ("left_knee", first_leg, second_leg), ("right_knee", first_leg, second_leg),
        ):
            angle = rotation_difference(quaternion(a, bone), quaternion(b, bone))
            max_rotation = max(max_rotation, angle)
            check(angle <= 0.001, f"The alignment changed {bone} rotation at frame {frame}")
    print(f"Alignment {math.hypot(*offset):.4f} m; sampled rigid-translation error "
          f"{max_error:.6f} m, max recorded joint rotation change {max_rotation:.4f} deg.")


def compare_entry_reference(reference, candidate, rate, entry):
    delay = ENTRY_START + (ENTRY_DURATION if entry == "held" else 0)
    sample_delay = round(delay * rate)
    check(abs(sample_delay / rate - delay) < 0.00001,
          "The entry delay does not align with the sample grid")
    _, _, _, source_duration = pair_times(True)
    start = ENTRY_DURATION if entry == "moving" else 0
    max_difference = 0
    for index, first in enumerate(reference):
        if first["time"] < start - 0.00001 or first["time"] >= source_duration + 0.4 - 0.00002:
            continue
        check(index + sample_delay < len(candidate), "Entry reference is longer than the candidate")
        second = candidate[index + sample_delay]
        for field in ("source_time", "next_source_time", "next_weight", "blend_weight"):
            check(abs(first[field] - second[field]) <= 0.00003,
                  f"The entry altered {field} after its blend at reference frame {index}")
        for bone in ("head", "left_hand", "right_hand", "left_hip", "left_knee",
                     "left_foot", "right_foot"):
            difference = root_relative_distance(first, second, bone)
            max_difference = max(max_difference, difference)
            check(difference <= 0.00005,
                  f"The entry altered the later {bone} pose at reference frame {index}")
    print(f"Post-entry body-relative pose matches the aligned reference within "
          f"{max_difference:.6f} m before controller resume.")


def main():
    parser = argparse.ArgumentParser(
        description="Check the isolated Rocketbox forward-pair timeline, not motion acceptance.")
    parser.add_argument("--capture", type=Path, required=True)
    parser.add_argument("--rate", type=int, choices=(30, 60, 120, 240, 480), required=True)
    parser.add_argument("--shallow", action="store_true")
    parser.add_argument("--alignment-baseline", type=Path)
    parser.add_argument("--entry", choices=("moving", "held"))
    parser.add_argument("--entry-reference", type=Path)
    args = parser.parse_args()
    check(args.alignment_baseline is None or args.shallow,
          "The alignment comparison requires the shallow-pair fixture")
    check(args.entry is None or args.shallow,
          "The entry comparison requires the shallow-pair fixture")
    check(args.entry is None or args.alignment_baseline is None,
          "The rigid-alignment comparison requires matching non-entry fixtures")
    check(args.entry_reference is None or args.entry is not None,
          "The entry reference requires an entry fixture")
    body = load_capture(args.capture)
    weapon = read_evidence(args.capture / "weapon-evidence.csv")
    check_timeline(body, args.rate, args.shallow, args.entry)
    check_capture(body, weapon, include_weapon=True)
    check_hand_evidence(args.capture, body)
    legs = check_leg_evidence(args.capture, body)
    if args.alignment_baseline:
        baseline = load_capture(args.alignment_baseline)
        check_timeline(baseline, args.rate, True)
        baseline_legs = check_leg_evidence(args.alignment_baseline, baseline)
        compare_alignment(baseline, baseline_legs, body, legs)
    if args.entry_reference:
        reference = load_capture(args.entry_reference)
        check_timeline(reference, args.rate, True)
        compare_entry_reference(reference, body, args.rate, args.entry)
    report_diagnostics(body, legs, args.shallow, args.entry)
    print("PASS fixture timing and sampled geometry; not grip, contact, collision or natural-motion acceptance.")


if __name__ == "__main__":
    main()
