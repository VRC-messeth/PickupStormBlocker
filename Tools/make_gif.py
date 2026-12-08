"""Turn a screen recording into the README's GIF. Needs ffmpeg on PATH.

  python Tools/make_gif.py recording.mp4 --start 12.5 --end 19

Writes docs/media/demo.gif: 720 px wide, 15 frames a second, with a palette made
from the clip itself (two passes), which is what keeps dark scenes from banding.
Aim for 5 to 8 seconds and under 8 MB, so the page loads quickly. If the file is
too big, the script says so: shorten the cut, or pass --width 600 or --fps 12.

  --crop W:H:X:Y   cut a region out of the picture first (ffmpeg's crop syntax),
                   for example to drop a desktop window's border
  --speed 1.5      play faster than real time
"""
import argparse
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def main():
    ap = argparse.ArgumentParser(description="Screen recording to README GIF.")
    ap.add_argument("video")
    ap.add_argument("--start", type=float, default=0.0, help="seconds into the recording")
    ap.add_argument("--end", type=float, help="seconds into the recording (default: the end)")
    ap.add_argument("--width", type=int, default=720)
    ap.add_argument("--fps", type=int, default=15)
    ap.add_argument("--speed", type=float, default=1.0)
    ap.add_argument("--crop")
    ap.add_argument("--out", default=os.path.join(ROOT, "docs", "media", "demo.gif"))
    ap.add_argument("--max-mb", type=float, default=8.0)
    a = ap.parse_args()

    if not os.path.isfile(a.video):
        sys.exit(f"No such file: {a.video}")
    if a.end is not None and a.end <= a.start:
        sys.exit("--end must be later than --start")

    chain = []
    if a.crop:
        chain.append(f"crop={a.crop}")
    if a.speed != 1.0:
        chain.append(f"setpts=PTS/{a.speed}")
    chain.append(f"fps={a.fps}")
    chain.append(f"scale={a.width}:-2:flags=lanczos")
    # One palette for the whole clip, then dithering that does not shimmer on
    # flat dark walls.
    graph = (",".join(chain) + ",split[a][b];[a]palettegen=max_colors=256:stats_mode=diff[p];"
             "[b][p]paletteuse=dither=bayer:bayer_scale=4:diff_mode=rectangle")

    cmd = ["ffmpeg", "-hide_banner", "-loglevel", "error", "-y", "-ss", str(a.start)]
    if a.end is not None:
        cmd += ["-t", str(a.end - a.start)]
    cmd += ["-i", a.video, "-filter_complex", graph, "-loop", "0", a.out]
    os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
    if subprocess.run(cmd).returncode != 0:
        sys.exit("ffmpeg failed")

    mb = os.path.getsize(a.out) / 1048576
    print(f"{a.out}  {mb:.1f} MB")
    if mb > a.max_mb:
        print(f"That is over {a.max_mb:g} MB. Shorten the cut, or try --width 600 or --fps 12.")
        sys.exit(2)


if __name__ == "__main__":
    main()
