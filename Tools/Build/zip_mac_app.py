"""Zip a macOS .app built on Windows so it still runs on a Mac.

Windows has no exec bit, so tar/Compress-Archive produce an .app whose binary
macOS refuses to launch. This writes Unix permissions into every entry:
directories 755, files 644, and files under Contents/MacOS 755.

    python zip_mac_app.py <path/to/MusicTowers.app> <out.zip> [extra files...]

Extra files (README.txt, build-info.txt) go at the top level of the zip, next
to the .app.
"""
import os
import sys
import time
import zipfile

UNIX = 3


def add_entry(zf, path, arcname, mode):
    info = zipfile.ZipInfo.from_file(path, arcname)
    info.create_system = UNIX
    if os.path.isdir(path):
        info.external_attr = (0o040000 | mode) << 16 | 0x10  # 0x10 = MS-DOS directory flag
        zf.writestr(info, b"")
        return
    info.external_attr = (0o100000 | mode) << 16
    info.compress_type = zipfile.ZIP_DEFLATED
    with open(path, "rb") as src, zf.open(info, "w") as dst:
        while True:
            chunk = src.read(1 << 20)
            if not chunk:
                break
            dst.write(chunk)


def main():
    if len(sys.argv) < 3:
        sys.exit(__doc__)
    app = os.path.abspath(sys.argv[1].rstrip("\\/"))
    out = os.path.abspath(sys.argv[2])
    extras = sys.argv[3:]
    if not os.path.isdir(os.path.join(app, "Contents", "MacOS")):
        sys.exit(f"Not a .app bundle (no Contents/MacOS): {app}")

    app_name = os.path.basename(app)
    started = time.time()
    count = 0
    with zipfile.ZipFile(out, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6, allowZip64=True) as zf:
        add_entry(zf, app, app_name + "/", 0o755)
        for root, dirs, files in os.walk(app):
            dirs.sort()
            rel_root = os.path.relpath(root, app).replace(os.sep, "/")
            in_macos = rel_root == "Contents/MacOS" or rel_root.startswith("Contents/MacOS/")
            for d in dirs:
                rel = f"{app_name}/{rel_root}/{d}/" if rel_root != "." else f"{app_name}/{d}/"
                add_entry(zf, os.path.join(root, d), rel, 0o755)
            for f in sorted(files):
                rel = f"{app_name}/{rel_root}/{f}" if rel_root != "." else f"{app_name}/{f}"
                add_entry(zf, os.path.join(root, f), rel, 0o755 if in_macos else 0o644)
                count += 1
        for extra in extras:
            add_entry(zf, extra, os.path.basename(extra), 0o644)

    size_mb = os.path.getsize(out) / (1024 * 1024)
    print(f"Zipped {count} files from {app_name} -> {out} ({size_mb:.0f} MB, {time.time() - started:.0f}s)")


if __name__ == "__main__":
    main()
