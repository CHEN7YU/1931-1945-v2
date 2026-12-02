import argparse
import math
from pathlib import Path

from CheckRecoveryAnchor import check, read_evidence


def load_capture(directory):
    names = ("runtime-evidence.csv", "weapon-evidence.csv", "leg-evidence.csv",
             "aim-shot-evidence.csv", "knee-region-evidence.csv")
    tables = [read_evidence(directory / name) for name in names]
    check(all(len(table) == len(tables[0]) for table in tables),
          f"{directory}: evidence sample counts differ")
    for index, rows in enumerate(zip(*tables)):
        check(all(row["frame"] == index and row["time"] == rows[0]["time"] for row in rows),
              f"{directory}: evidence is not aligned at frame {index}")
        if index:
            check(rows[0]["time"] > tables[0][index - 1]["time"],
                  f"{directory}: time is not increasing at frame {index}")
        for side in ("left", "right"):
            count = rows[4][f"{side}_region_vertices"]
            minimum = rows[4][f"{side}_region_min_y"]
            check(count > 0 and count == int(count),
                  f"{directory}: invalid {side} knee region at frame {index}")
            check(minimum >= rows[0]["skin_min_y"] - 0.00001,
                  f"{directory}: {side} knee region is below the body minimum at frame {index}")
    return tables


def distance(first, second, bone):
    return math.sqrt(sum((first[f"{bone}_{axis}"] - second[f"{bone}_{axis}"]) ** 2
                         for axis in "xyz"))


def main():
    parser = argparse.ArgumentParser(
        description="Compare isolated single-knee aim and shot screens, without accepting the motion.")
    parser.add_argument("--aim-only", required=True, type=Path)
    parser.add_argument("--shot", required=True, type=Path)
    parser.add_argument("--rise-baseline", type=Path,
                        help="compare a hold-through-rise capture against the original shot screen")
    args = parser.parse_args()
    control, control_weapon, _, control_action, _ = load_capture(args.aim_only)
    shot, shot_weapon, _, shot_action, knees = load_capture(args.shot)
    check(len(control) == len(shot), "The two captures have different lengths")

    active = []
    for index, (first, second, base_action, fired_action) in enumerate(
            zip(control, shot, control_action, shot_action)):
        check(first["time"] == second["time"], f"Capture times differ at frame {index}")
        check(abs(base_action["source_time"] - fired_action["source_time"]) <= 0.00001,
              f"The base motion differs at frame {index}")
        if args.rise_baseline is None or second["time"] <= 4.05:
            check(abs(base_action["aim_weight"] - fired_action["aim_weight"]) <= 0.00001,
                  f"The aim timing differs at frame {index}")
        check(base_action["shot_weight"] == 0,
              f"The aim-only control fired at frame {index}")
        check(0 <= fired_action["aim_weight"] <= 1 and 0 <= fired_action["shot_weight"] <= 1,
              f"The animation-layer weight is invalid at frame {index}")
        if fired_action["shot_weight"] > 0:
            active.append(index)
        if second["time"] < 2.7:
            for bone in ("head", "left_hand", "right_hand", "left_foot", "right_foot"):
                check(distance(first, second, bone) <= 0.00005,
                      f"The shot changed {bone} before firing at frame {index}")
            check(abs(control_weapon[index]["weapon_min_y"] - shot_weapon[index]["weapon_min_y"]) <= 0.00005,
                  f"The shot changed the rifle before firing at frame {index}")

    check(len(active) >= 5 and max(shot_action[index]["shot_weight"] for index in active) >= 0.95,
          "The firing clip was not visibly weighted in")
    check(shot_action[active[-1]]["shot_time"] - shot_action[active[0]]["shot_time"] >= 0.3,
          "The firing clip did not advance while active")
    displacement = max(distance(control[index], shot[index], "left_hand") for index in active)
    check(displacement > 0.02, "The firing clip did not change the recorded hand pose")

    aiming = [row for row in knees if 2 <= row["time"] <= 4]
    check(aiming, "The knee aiming interval was not captured")
    minimum = min(row["right_region_min_y"] for row in aiming)
    maximum = max(row["right_region_min_y"] for row in aiming)
    print(f"PASS shot layer: {len(active)} active frames; maximum left-hand difference "
          f"{displacement:.3f} m versus aim-only.")
    print(f"Right knee-region clearance during 2-4 s: {minimum:.3f}-{maximum:.3f} m. "
          "This is a geometry indicator, not proof of contact, grip, or a complete action.")

    if args.rise_baseline is not None:
        baseline, baseline_weapon, _, baseline_action, _ = load_capture(args.rise_baseline)
        check(len(baseline) == len(shot), "The rise comparison has different sample counts")
        for index, (first, second) in enumerate(zip(baseline, shot)):
            check(first["time"] == second["time"], f"Rise times differ at frame {index}")
            if first["time"] <= 4.05:
                for bone in ("head", "left_hand", "right_hand", "left_foot", "right_foot"):
                    check(distance(first, second, bone) <= 0.00005,
                          f"The rise candidate changed the preceding {bone} at frame {index}")
        rising = [index for index, row in enumerate(shot) if 4.3 <= row["time"] <= 5.5]
        check(rising, "The rise interval was not captured")
        check(any(shot_action[index]["aim_weight"] >= 0.99 and
                  baseline_action[index]["aim_weight"] <= 0.01 for index in rising),
              "The rise candidate did not retain the aiming layer")
        original_gap = max(baseline_weapon[index]["left_hand_nearest_vertex_m"] for index in rising)
        candidate_gap = max(shot_weapon[index]["left_hand_nearest_vertex_m"] for index in rising)
        check(candidate_gap < original_gap * 0.5,
              "The rise candidate did not reduce the hand-to-rifle proximity indicator")
        print(f"PASS rise comparison: maximum left-hand-to-rifle vertex distance "
              f"{candidate_gap:.3f} m versus {original_gap:.3f} m; this does not prove a grip.")


if __name__ == "__main__":
    main()
