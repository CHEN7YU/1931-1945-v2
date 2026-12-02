import argparse
import math
from pathlib import Path

from CheckRecoveryAnchor import check, read_evidence


def read_mesh(path):
    vertices, faces = [], []
    with path.open(encoding="utf-8") as source:
        for line in source:
            parts = line.split()
            if not parts:
                continue
            if parts[0] == "v":
                check(len(parts) == 4, f"{path}: invalid vertex")
                vertex = tuple(float(value) for value in parts[1:])
                check(all(math.isfinite(value) for value in vertex), f"{path}: non-finite vertex")
                vertices.append(vertex)
            elif parts[0] == "f":
                check(len(parts) == 4, f"{path}: non-triangular face")
                face = tuple(int(value) - 1 for value in parts[1:])
                check(all(0 <= index < len(vertices) for index in face),
                      f"{path}: face references an invalid vertex")
                faces.append(face)
            else:
                raise ValueError(f"{path}: unsupported OBJ record {parts[0]}")
    check(vertices and faces, f"{path}: empty mesh")
    return vertices, faces


def check_snapshots(root):
    body = {int(row["frame"]): row for row in read_evidence(root / "runtime-evidence.csv")}
    weapon = {int(row["frame"]): row for row in read_evidence(root / "weapon-evidence.csv")}
    directories = sorted((root / "mesh-snapshots").glob("frame-*"))
    check(directories, "No mesh snapshots found")
    for directory in directories:
        suffix = directory.name[len("frame-"):]
        check(suffix.isascii() and suffix.isdigit(), f"Invalid snapshot directory: {directory}")
        frame = int(suffix)
        check(frame in body and frame in weapon, f"{directory}: missing frame evidence")
        check(body[frame]["time"] == weapon[frame]["time"], f"{directory}: evidence times differ")
        body_vertices, body_faces = read_mesh(directory / "body-sample.obj")
        rifle_vertices, _ = read_mesh(directory / "rifle-sample.obj")
        check(abs(min(vertex[1] for vertex in body_vertices) - body[frame]["skin_min_y"]) <= 0.000006,
              f"{directory}: body minimum differs from evidence")
        check(abs(min(vertex[1] for vertex in rifle_vertices) - weapon[frame]["weapon_min_y"]) <= 0.000006,
              f"{directory}: rifle minimum differs from evidence")
        body_face_set = set(body_faces)
        for region in ("head", "left", "right"):
            vertices, faces = read_mesh(directory / f"{region}-sample.obj")
            check(vertices == body_vertices and set(faces) <= body_face_set,
                  f"{directory}: {region} mesh is not a body-face subset")
    print(f"PASS {len(directories)} sampled meshes: topology and recorded minima")


def main():
    parser = argparse.ArgumentParser(
        description="Check exported recovery mesh snapshots against recorded poses, not contact or collision.")
    parser.add_argument("capture", type=Path)
    check_snapshots(parser.parse_args().capture)


if __name__ == "__main__":
    main()
