import argparse
import csv
import math
from pathlib import Path


def read_evidence(path):
    with path.open(newline="", encoding="utf-8") as source:
        rows = [{key: float(value) for key, value in row.items()}
                for row in csv.DictReader(source)]
    if not rows:
        raise ValueError(f"{path} contains no evidence")
    if not all(math.isfinite(value) for row in rows for value in row.values()):
        raise ValueError(f"{path} contains non-finite evidence")
    return rows


def distance(first, second, bone, axes="xyz"):
    return math.sqrt(sum(
        (first[f"{bone}_{axis}"] - second[f"{bone}_{axis}"]) ** 2
        for axis in axes
    ))


def foot_rotation_difference(first, second):
    left = [first[f"left_foot_q{axis}"] for axis in "xyzw"]
    right = [second[f"left_foot_q{axis}"] for axis in "xyzw"]
    norm = math.sqrt(sum(value * value for value in left) *
                     sum(value * value for value in right))
    if norm == 0:
        raise ValueError("A recorded foot quaternion has zero length")
    dot = abs(sum(a * b for a, b in zip(left, right))) / norm
    return math.degrees(2 * math.acos(min(1.0, dot)))


def check(condition, message):
    if not condition:
        raise AssertionError(message)


def check_anchor(baseline, candidate):
    check(len(baseline) == len(candidate), "Evidence sample counts differ")
    check(all(abs(a["time"] - b["time"]) < 0.00001
              for a, b in zip(baseline, candidate)), "Evidence times differ")

    start = next((row["time"] for row in candidate if row["anchor_weight"] > 0), None)
    check(start is not None, "The foot anchor never engaged")
    stable = [index for index, row in enumerate(candidate)
              if row["anchor_weight"] >= 0.95 and row["step_weight"] >= 0.95]
    check(len(stable) >= 3, "No stable anchored interval was recorded")
    first = stable[0]
    locked_motion = max(distance(candidate[first], candidate[index], "left_foot", "xz")
                        for index in stable)
    baseline_motion = max(distance(baseline[first], baseline[index], "left_foot", "xz")
                          for index in stable)
    check(baseline_motion >= 0.01 and locked_motion <= 0.005 and
          locked_motion < baseline_motion * 0.25,
          "The anchor did not substantially reduce foot movement")

    entry = [index for index, row in enumerate(candidate)
             if index > 0 and start <= row["time"] <= start + 0.1]
    check(len(entry) >= 3, "Insufficient samples around anchor engagement")
    base_knee_step = max(distance(baseline[i - 1], baseline[i], "left_knee") for i in entry)
    anchor_knee_step = max(distance(candidate[i - 1], candidate[i], "left_knee") for i in entry)
    check(anchor_knee_step <= base_knee_step + 0.002,
          "The anchor caused a knee-position jump when engaged")

    for bone in ("head", "left_hand", "right_hand", "right_foot"):
        check(max(distance(a, b, bone) for a, b in zip(baseline, candidate)) <= 0.001,
              f"The isolated left-foot correction unexpectedly moved {bone}")
    check(max(foot_rotation_difference(a, b) for a, b in zip(baseline, candidate)) <= 2,
          "The correction changed the foot orientation excessively")
    settled = next((index for index, row in enumerate(candidate)
                    if row["time"] > start and row["blend_weight"] >= 1), None)
    check(settled is not None and
          distance(baseline[settled], candidate[settled], "left_foot") <= 0.002,
          "The foot did not return to the controller pose")
    print(f"PASS anchor: locked {locked_motion:.4f} m versus {baseline_motion:.4f} m; "
          f"entry knee step {anchor_knee_step:.4f} m")


def check_ground(path):
    rows = read_evidence(path)
    minimum = min(row["skin_min_y"] for row in rows)
    maximum = max(row["skin_min_y"] for row in rows)
    check(minimum >= -0.0005 and maximum <= 0.01,
          f"{path}: sampled body clearance is {minimum:.4f}..{maximum:.4f} m")
    print(f"PASS sampled clearance: {path.parent.name} {minimum:.4f}..{maximum:.4f} m")


def check_causal_ground(path):
    rows = read_evidence(path)
    check_ground(path)
    check(len(rows) >= 3, f"{path}: insufficient causal samples")
    maximum_rise = 0.0
    for previous, current in zip(rows, rows[1:]):
        dt = current["time"] - previous["time"]
        check(dt > 0, f"{path}: sample times are not strictly increasing")
        previous_offset = previous["ground_offset_y"]
        current_offset = current["ground_offset_y"]
        raw_minimum = current["skin_min_y"] - current_offset
        expected = max(0.001 - raw_minimum, previous_offset - 1.3 * dt)
        check(abs(current_offset - expected) <= 0.00005,
              f"{path}: causal correction does not match the sampled pose")
        maximum_rise = max(maximum_rise, (current_offset - previous_offset) / dt)
    print(f"PASS causal correction: {path.parent.name}; "
          f"largest upward correction {maximum_rise:.3f} m/s")


def check_future_independence(reference_path, alternate_path):
    reference = read_evidence(reference_path)
    alternate = read_evidence(alternate_path)
    pairs = list(zip(reference, alternate))
    prefix = []
    for first, second in pairs:
        if first["next_weight"] != 0 or second["next_weight"] != 0:
            break
        check(first["blend_weight"] == 0 and second["blend_weight"] == 0,
              "The return blend overlaps the future-independence prefix")
        prefix.append((first, second))
    check(len(prefix) >= 30, "Insufficient unchanged-prefix samples")
    fields = reference[0].keys() - {"next_source_time"}
    for first, second in prefix:
        for field in fields:
            check(abs(first[field] - second[field]) <= 0.00002,
                  f"Changing a future clip changed prefix field {field}")
    check(any(first["next_weight"] > 0.1 and second["next_weight"] > 0.1 and
              abs(first["next_source_time"] - second["next_source_time"]) > 0.5
              for first, second in pairs),
          "The alternate recording did not actually change the later clip")
    print(f"PASS future independence: {len(prefix)} unchanged prefix samples")


def main():
    parser = argparse.ArgumentParser(
        description="Check an isolated recovery anchor against matched Unity capture evidence.")
    parser.add_argument("--baseline", type=Path, required=True)
    parser.add_argument("--candidate", type=Path, required=True)
    parser.add_argument("--grounded", type=Path, nargs="+", required=True)
    parser.add_argument("--causal", type=Path, nargs="*", default=[])
    parser.add_argument("--future-variant", type=Path, nargs=2)
    args = parser.parse_args()
    check_anchor(read_evidence(args.baseline), read_evidence(args.candidate))
    for path in args.grounded:
        check_ground(path)
    for path in args.causal:
        check_causal_ground(path)
    if args.future_variant:
        check_future_independence(*args.future_variant)


if __name__ == "__main__":
    main()
