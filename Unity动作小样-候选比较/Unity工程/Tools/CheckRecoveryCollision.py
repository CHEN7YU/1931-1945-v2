import argparse
import math
from pathlib import Path

from CheckRecoveryAnchor import check, read_evidence


def load_capture(directory):
    body = read_evidence(directory / "runtime-evidence.csv")
    collision = read_evidence(directory / "collision-evidence.csv")
    check(len(body) == len(collision), "Body and root-collision sample counts differ")
    for index, (pose, root) in enumerate(zip(body, collision)):
        check(pose["frame"] == root["frame"] == index and pose["time"] == root["time"],
              f"Body and root-collision samples do not align at frame {index}")
        check(abs(pose["root_x"] - root["controller_x"]) <= 0.00001 and
              abs(pose["root_z"] - root["controller_z"]) <= 0.00001,
              f"The animation root does not follow the probe capsule at frame {index}")
        if index:
            check(root["time"] > collision[index - 1]["time"],
                  f"Sample times are not strictly increasing at frame {index}")
    return body, collision


def load_weapon_capture(directory, body, collision):
    weapon = read_evidence(directory / "weapon-evidence.csv")
    wall = read_evidence(directory / "weapon-collision-evidence.csv")
    check(len(weapon) == len(wall) == len(body), "Weapon wall sample counts differ")
    for index, (rifle, sample, pose, root) in enumerate(zip(weapon, wall, body, collision)):
        check(rifle["frame"] == sample["frame"] == pose["frame"] == index and
              rifle["time"] == sample["time"] == pose["time"],
              f"Weapon wall samples do not align at frame {index}")
        check(abs(sample["wall_face_z"] - root["wall_face_z"]) <= 0.00001,
              f"Weapon and body wall positions differ at frame {index}")
        count = sample["weapon_vertices_past_wall"]
        depth = sample["weapon_crossing_depth"]
        check(count >= 0 and count == int(count) and depth >= 0,
              f"Weapon wall measurements are invalid at frame {index}")
        check((count == 0 and depth == 0) or
              (count > 0 and depth > 0 and
               depth <= sample["wall_face_z"] - sample["weapon_min_z"] + 0.00002),
              f"Weapon crossing depth is inconsistent at frame {index}")
    return weapon, wall


def main():
    parser = argparse.ArgumentParser(
        description="Screen a root capsule and body vertices against one flat-wall fixture.")
    parser.add_argument("--free", type=Path, required=True)
    parser.add_argument("--wall", type=Path, required=True)
    parser.add_argument("--unconstrained-reference", type=Path, required=True)
    parser.add_argument("--weapon-reference", type=Path)
    args = parser.parse_args()
    free_body, free = load_capture(args.free)
    wall_body, wall = load_capture(args.wall)
    reference = read_evidence(args.unconstrained_reference)
    check(free_body == reference, "The free capsule changed the unblocked animation")
    check(len(free) == len(wall) and
          all(a["time"] == b["time"] for a, b in zip(free, wall)),
          "The compared captures do not have matching sample times")
    face = wall[0]["wall_face_z"]
    check(all(abs(row["wall_face_z"] - face) <= 0.00001 for row in free + wall),
          "The wall moved or differs between captures")
    check(abs(wall[0]["body_min_z"] - face - 0.05) <= 0.00002 and
          wall[0]["body_vertices_past_wall"] == 0,
          "The initial body does not have the intended clearance from the wall")
    check(not any(int(row["collision_flags"]) & 1 for row in free),
          "The free capsule unexpectedly hit a side obstacle")
    check(all(math.hypot(row["desired_dx"] - row["actual_dx"],
                         row["desired_dz"] - row["actual_dz"]) <= 0.000002
              for row in free), "The free capsule did not follow the requested root motion")

    contacts = [row for row in wall if int(row["collision_flags"]) & 1]
    crossed = [row for row in wall if row["body_vertices_past_wall"] > 0]
    check(contacts and crossed, "The wall probe did not exercise both root contact and body crossing")
    check(any(math.hypot(row["desired_dx"] - row["actual_dx"],
                         row["desired_dz"] - row["actual_dz"]) > 0.001
              for row in contacts), "The wall did not constrain the root's requested motion")
    check(all(row["controller_z"] >= face + 0.32 for row in wall),
          "The capsule passed the wall beyond its skin-width tolerance")
    check(crossed[0]["time"] < contacts[0]["time"] and
          any(row["body_vertices_past_wall"] > 0 for row in contacts),
          "The expected body crossing was not observed around capsule contact")
    depth = face - min(row["body_min_z"] for row in wall)
    print(f"PASS root capsule blocked; body vertices still crossed the wall "
          f"up to {depth:.4f} m in {len(crossed)} samples")
    if args.weapon_reference:
        free_weapon, _ = load_weapon_capture(args.free, free_body, free)
        _, wall_weapon = load_weapon_capture(args.wall, wall_body, wall)
        check(free_weapon == read_evidence(args.weapon_reference),
              "The free capsule changed the unblocked weapon capture")
        weapon_crossed = sum(row["weapon_vertices_past_wall"] > 0 for row in wall_weapon)
        weapon_depth = max(row["weapon_crossing_depth"] for row in wall_weapon)
        print(f"Weapon vertices crossed the wall in {weapon_crossed} samples; "
              f"maximum observed depth {weapon_depth:.4f} m. "
              "This fixture does not establish general weapon collision safety.")


if __name__ == "__main__":
    main()
