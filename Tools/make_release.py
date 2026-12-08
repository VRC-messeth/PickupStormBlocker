"""Build the two release files from this repo, without Unity:

  dist/vip.afterdarkclub.pickupstormblocker-<version>.zip   the VCC / VPM package
  dist/PickupStormBlocker-<version>.unitypackage          drag-in copy of the guard, lands in Assets/PickupStormBlocker
  dist/PickupStormBlocker-Example-<version>.unitypackage  the example scene and its demo scripts; needs the one above

Run from anywhere:  python Tools/make_release.py

The package lives in Packages/vip.afterdarkclub.pickupstormblocker. README.md, CHANGELOG.md and LICENSE are edited at
the repo root; this script copies them into the package first. In the zip the Samples folder is renamed to
Samples~ (Unity's convention: the user imports it from the Package Manager, because a scene inside an
installed package cannot be opened).
"""
import io
import json
import os
import re
import shutil
import tarfile
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PKG = os.path.join(ROOT, "Packages", "vip.afterdarkclub.pickupstormblocker")
DIST = os.path.join(ROOT, "dist")
ASSETS_PREFIX = "Assets/PickupStormBlocker/"


def shipped_files():
    out = []
    for base, dirs, files in os.walk(PKG):
        dirs[:] = sorted(d for d in dirs if not d.startswith(".") and not d.endswith("~"))
        for name in sorted(files):
            if name.startswith("."):
                continue
            full = os.path.join(base, name)
            out.append((os.path.relpath(full, PKG).replace("\\", "/"), full))
    return out


BLUEPRINT_ID = re.compile(rb"((?:propertyPath: blueprintId\r?\n\s*value|blueprintId):) ?wrld_[0-9a-fA-F-]+")


def read(path):
    """File bytes as shipped. Scenes and prefabs lose their world id: the example scene in the repo is
    the one uploaded as the demo world, and a copy that kept the id would try to upload over it."""
    with open(path, "rb") as f:
        data = f.read()
    if path.endswith((".unity", ".prefab")):
        data = BLUEPRINT_ID.sub(rb"\1 ", data)
        assert b"wrld_" not in data, f"world id left in {path}"
    return data


def add_bytes(tar, name, data):
    info = tarfile.TarInfo(name)
    info.size = len(data)
    tar.addfile(info, io.BytesIO(data))


def main():
    for name in ("README.md", "CHANGELOG.md", "LICENSE"):
        shutil.copyfile(os.path.join(ROOT, name), os.path.join(PKG, name))
    with open(os.path.join(PKG, "package.json"), encoding="utf-8") as f:
        package = json.load(f)
    name, version = package["name"], package["version"]
    os.makedirs(DIST, exist_ok=True)
    files = shipped_files()
    has_sample = any(rel.startswith("Samples/") for rel, _ in files)
    if not has_sample:
        print("WARNING: no Samples folder yet. Build the example scene in Unity first "
              "(Tools > Pickup Storm Blocker > Dev - Build example scene).")

    zip_path = os.path.join(DIST, f"{name}-{version}.zip")
    with zipfile.ZipFile(zip_path, "w", zipfile.ZIP_DEFLATED) as z:
        for rel, full in files:
            if rel == "Samples.meta":
                continue
            if rel.startswith("Samples/"):
                rel = "Samples~/" + rel[len("Samples/"):]
            z.writestr(rel, read(full))

    # A .unitypackage is a gzipped tar with one folder per asset, named by its GUID:
    #   <guid>/asset  <guid>/asset.meta  <guid>/pathname
    # package.json is left out so the Assets copy is a plain folder, not a package.
    # The example (scene, props, demo scripts) goes into a file of its own, so a normal install is the
    # guard and its setup menu and nothing else.
    metas = {rel[:-5]: full for rel, full in files if rel.endswith(".meta")}
    guard_path = os.path.join(DIST, f"PickupStormBlocker-{version}.unitypackage")
    example_path = os.path.join(DIST, f"PickupStormBlocker-Example-{version}.unitypackage")
    guard_count = write_unitypackage(guard_path, {r: m for r, m in metas.items() if not is_example(r)})
    example_count = write_unitypackage(example_path, {r: m for r, m in metas.items() if is_example(r)})

    print(f"{zip_path}  ({len(files)} files)")
    print(f"{guard_path}  ({guard_count} assets)")
    print(f"{example_path}  ({example_count} assets)")


def is_example(rel):
    return rel in ("Samples", "Runtime/Demo") or rel.startswith(("Samples/", "Runtime/Demo/"))


def write_unitypackage(path, metas):
    count = 0
    with tarfile.open(path, "w:gz") as tar:
        for rel, meta_full in sorted(metas.items()):
            if rel == "package.json":
                continue
            meta = read(meta_full)
            guid = re.search(rb"^guid: ([0-9a-f]{32})", meta, re.M).group(1).decode("ascii")
            asset_full = os.path.join(PKG, rel)
            if os.path.isfile(asset_full):
                add_bytes(tar, f"{guid}/asset", read(asset_full))
            add_bytes(tar, f"{guid}/asset.meta", meta)
            add_bytes(tar, f"{guid}/pathname", (ASSETS_PREFIX + rel).encode("utf-8"))
            count += 1
    return count


if __name__ == "__main__":
    main()
