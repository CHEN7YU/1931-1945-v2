import argparse
from pathlib import Path

from CheckKneelAimScreen import distance, load_capture
from CheckKneelExit import verify_exit
from CheckRecoveryAnchor import check, read_evidence


def check_variant(directory, expected):
    body, _, _, action, _ = load_capture(directory)
    variants = read_evidence(directory / "kneel-variant-evidence.csv")
    check(len(variants) == len(body), f"{directory}: variant samples are incomplete")
    for index, (variant, sample, pose) in enumerate(zip(variants, body, action)):
        check(variant["frame"] == index and variant["time"] == sample["time"] == pose["time"],
              f"{directory}: variant samples are not aligned at frame {index}")
        check(variant["variant_id"] == expected,
              f"{directory}: the selected variant changed at frame {index}")
    check(max(row["shot_weight"] for row in action) >= 0.95,
          f"{directory}: the chosen variant did not fire")
    first_aim = next((row for row in action if row["aim_weight"] > 0.001), None)
    check(first_aim is not None and first_aim["time"] <= 1 / 30 + 0.00002,
          f"{directory}: rifle aim did not begin during the first 30 Hz sample")
    check(any(row["time"] <= 0.6 + 0.00002 and row["aim_weight"] >= 0.95 for row in action),
          f"{directory}: rifle aim did not blend in by 0.6 s")
    return expected


def check_agile_support(directory):
    body, weapon, _, action, knees = load_capture(directory)
    active = [index for index, row in enumerate(action) if row["shot_weight"] >= 0.95]
    check(len(active) >= 5, f"{directory}: no sustained firing interval")
    check(all(body[index]["left_foot_mesh_min_y"] <= 0.01 and
              body[index]["right_foot_mesh_min_y"] <= 0.01 and
              knees[index]["right_region_min_y"] <= 0.015 for index in active),
          f"{directory}: the foot or kneeling region is visibly raised during firing")
    check(min(row["skin_min_y"] for row in body) >= -0.0005 and
          min(row["weapon_min_y"] for row in weapon) >= -0.0005,
          f"{directory}: sampled body or rifle geometry is below the floor")
    for side in ("left", "right"):
        path = sum(distance(body[first], body[second], f"{side}_foot")
                   for first, second in zip(active, active[1:]))
        check(path <= 0.03, f"{directory}: the {side} foot moved excessively during firing")
    source_start = action[active[0]]["source_time"]
    source_end = action[active[-1]]["source_time"]
    check(source_end - source_start > 0.03,
          f"{directory}: the underlying body animation froze during the shot")
    check(active[-1] < next((index for index, row in enumerate(body)
                            if row["blend_weight"] > 0), len(body)),
          f"{directory}: the controller handoff started before firing ended")
    return max(knees[index]["right_region_min_y"] for index in active)


def check_shot_control(aim_only, shot):
    control, _, _, control_action, _ = load_capture(aim_only)
    fired, _, _, action, _ = load_capture(shot)
    check(len(control) == len(fired), "The aim-only and firing controls differ in length")
    first_shot = next((index for index, row in enumerate(action) if row["shot_weight"] > 0), None)
    check(first_shot is not None, "The shot clip never reached full weight")
    active = []
    for index, (first, second, base, current) in enumerate(
            zip(control, fired, control_action, action)):
        check(first["time"] == second["time"] and
              abs(base["source_time"] - current["source_time"]) <= 0.00001 and
              abs(base["aim_weight"] - current["aim_weight"]) <= 0.00001,
              f"The matched firing controls differ in timing at frame {index}")
        check(base["shot_weight"] == 0, f"The aim-only control fired at frame {index}")
        if current["shot_weight"] > 0:
            active.append(index)
        if index < first_shot:
            for bone in ("head", "left_hand", "right_hand", "left_foot", "right_foot"):
                check(distance(first, second, bone) <= 0.00005,
                      f"The shot changed {bone} before firing at frame {index}")
    check(len(active) >= 5 and max(action[index]["shot_weight"] for index in active) >= 0.95,
          "The shot clip never reached full weight")
    check(action[active[-1]]["shot_time"] - action[active[0]]["shot_time"] >= 0.3,
          "The shot clip did not advance")
    hand_difference = max(distance(control[index], fired[index], "left_hand") for index in active)
    check(hand_difference > 0.02, "The shot clip did not change the recorded hand pose")
    return hand_difference


def check_agile_arrival(directory):
    body, _, _, action, knees = load_capture(directory)
    shot = next((index for index, row in enumerate(action) if row["shot_weight"] > 0), None)
    check(shot is not None, f"{directory}: the firing layer did not start")

    def ready(index):
        return (action[index]["aim_weight"] >= 0.95 and
                knees[index]["right_region_min_y"] <= 0.015 and
                body[index]["left_foot_mesh_min_y"] <= 0.01 and
                body[index]["right_foot_mesh_min_y"] <= 0.01)

    arrival = next((index for index in range(shot) if all(ready(i) for i in range(index, shot))), None)
    check(arrival is not None, f"{directory}: the low aiming pose did not settle before the shot")
    ready_time = body[arrival]["time"]
    shot_time = action[shot]["time"]
    check(ready_time <= 0.7,
          f"{directory}: low aiming geometry took {ready_time:.3f} s to settle")
    check(shot_time - ready_time >= 0.08,
          f"{directory}: the shot followed the settled pose too quickly")
    return ready_time, shot_time


def check_sample_rates(low_rate, high_rate):
    low, _, _, low_action, _ = load_capture(low_rate)
    high, _, _, high_action, _ = load_capture(high_rate)
    movement = read_evidence(low_rate / "locomotion-exit-evidence.csv")
    start = next((index for index, row in enumerate(movement) if row["target_speed"] > 0), None)
    check(start is not None, f"{low_rate}: no locomotion exit")
    check(abs(low[1]["time"] - 1 / 30) < 0.00002 and
          abs(high[1]["time"] - 1 / 120) < 0.00002 and len(high) > 4 * (start - 1),
          "The frame-rate comparison requires aligned 30 Hz and 120 Hz captures")
    maximum = 0.0
    for index in range(start):
        first, second = low[index], high[4 * index]
        check(abs(first["time"] - second["time"]) < 0.00002 and
              abs(low_action[index]["source_time"] - high_action[4 * index]["source_time"]) < 0.00002,
              f"Frame-rate captures differ in timing at frame {index}")
        for bone in ("head", "left_hand", "right_hand", "left_foot", "right_foot"):
            maximum = max(maximum, distance(first, second, bone))
    check(maximum <= 0.01, f"Frame rate changed a sampled pose by {maximum:.3f} m")
    return maximum


def main():
    parser = argparse.ArgumentParser(
        description="Check isolated random kneel screens, not physical contact or visual acceptance.")
    for name in ("original-reference", "original-walk", "original-run", "agile-reference",
                 "agile-aim-only", "agile-walk", "agile-run", "agile-high-rate"):
        parser.add_argument("--" + name, required=True, type=Path)
    args = parser.parse_args()

    variants = {
        check_variant(args.original_walk, 0), check_variant(args.original_run, 0),
        check_variant(args.agile_walk, 1), check_variant(args.agile_run, 1),
        check_variant(args.agile_high_rate, 1)
    }
    check(variants == {0, 1}, "Both variants were not selected")
    original_reference, _, _, _, _ = load_capture(args.original_reference)
    agile_reference, _, _, _, _ = load_capture(args.agile_reference)
    for reference, walk, run in (
            (original_reference, args.original_walk, args.original_run),
            (agile_reference, args.agile_walk, args.agile_run)):
        walk_distance = verify_exit(walk, reference, 2.0, "walk")
        run_distance = verify_exit(run, reference, 4.0, "run")
        check(run_distance > walk_distance, "The run exit did not travel farther than walking")

    clearance = max(check_agile_support(path) for path in
                    (args.agile_reference, args.agile_walk, args.agile_run, args.agile_high_rate))
    arrivals = [check_agile_arrival(path) for path in
                (args.agile_walk, args.agile_run, args.agile_high_rate)]
    hand_difference = check_shot_control(args.agile_aim_only, args.agile_reference)
    rate_difference = check_sample_rates(args.agile_walk, args.agile_high_rate)
    print(f"PASS random variants and walk/run exits; maximum knee-region clearance during "
          f"the agile shot {clearance:.3f} m; shot/control hand difference {hand_difference:.3f} m; "
          f"30/120 Hz pose difference {rate_difference:.3f} m; low aiming geometry settled "
          f"by {max(ready for ready, _ in arrivals):.3f} s.")
    print("Sampled mesh clearance and bone motion do not establish contact, grip, collision, or visual quality.")


if __name__ == "__main__":
    main()
