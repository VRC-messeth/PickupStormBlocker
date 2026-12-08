"""Re-wrap full-line C# comments (// and ///) to 80 columns. Code is never touched.

A run of consecutive comment lines with the same indent and the same marker is treated as paragraphs
(blank comment lines and XML tag lines such as <summary> split them) and re-flowed.

  python Tools/rewrap_comments.py            rewrite the package and Assets/Editor scripts
  python Tools/rewrap_comments.py --check    only report files that would change
"""
import glob
import os
import re
import sys
import textwrap

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WIDTH = 80
LINE = re.compile(r"^(\s*)(///|//)(?!/)( ?)(.*)$")
TAG = re.compile(r"^\s*</?\w+[^>]*>\s*$")
# Leave these alone: separators, commented-out markers, and lines that are layout, not prose.
KEEP = re.compile(r"^\s*(-{3,}|={3,}|[-*] |\d+\. )")


def rewrap(text):
    out, lines, i = [], text.split("\n"), 0
    while i < len(lines):
        m = LINE.match(lines[i])
        if not m:
            out.append(lines[i]); i += 1
            continue
        indent, marker = m.group(1), m.group(2)
        run = []
        while i < len(lines):
            n = LINE.match(lines[i])
            if not n or n.group(1) != indent or n.group(2) != marker:
                break
            run.append(n.group(4)); i += 1
        prefix = indent + marker + " "
        room = max(30, WIDTH - len(prefix))
        para = []

        def flush():
            if para:
                for piece in textwrap.wrap(" ".join(para), room, break_long_words=False, break_on_hyphens=False):
                    out.append(prefix + piece)
                para.clear()

        for body in run:
            stripped = body.strip()
            if stripped == "":
                flush(); out.append(indent + marker)
            elif TAG.match(body) or KEEP.match(body):
                flush(); out.append(prefix + stripped)
            elif stripped.startswith("<") and not stripped.endswith(">") or "</summary>" in stripped and not stripped.startswith("</"):
                # A one-line doc comment such as <summary>text</summary>, possibly spilling over lines.
                para.append(stripped)
            else:
                para.append(stripped)
        flush()
    return "\n".join(out)


def main():
    check = "--check" in sys.argv
    files = glob.glob(os.path.join(ROOT, "Packages", "vip.afterdarkclub.pickupstormblocker", "**", "*.cs"), recursive=True)
    files += glob.glob(os.path.join(ROOT, "Assets", "Editor", "*.cs"))
    changed = 0
    for path in sorted(files):
        with open(path, encoding="utf-8") as f:
            old = f.read()
        new = rewrap(old)
        if new != old:
            changed += 1
            print(("would change " if check else "rewrapped ") + os.path.relpath(path, ROOT))
            if not check:
                with open(path, "w", encoding="utf-8", newline="\n") as f:
                    f.write(new)
    print(changed, "file(s)")


if __name__ == "__main__":
    main()
