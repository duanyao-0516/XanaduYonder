#!/usr/bin/env python3
"""Compare every offline PNG in two Android APKs or content AARs at decoded RGBA precision."""
import argparse
import hashlib
import io
import json
import zipfile
from pathlib import Path

from PIL import Image


def images(archive):
    return {p for p in archive.namelist() if p.startswith("assets/cut-the-rope/") and p.endswith(".png")}


def decode(archive, name):
    with Image.open(io.BytesIO(archive.read(name))) as bitmap:
        return bitmap.size, bitmap.convert("RGBA").tobytes()


def compare(before, after):
    with zipfile.ZipFile(before) as original, zipfile.ZipFile(after) as candidate:
        required = images(original)
        if not required or required != images(candidate):
            raise ValueError("The two packages have different PNG inventories")
        rows = []
        for path in sorted(required):
            size, pixels = decode(original, path)
            dimensions, actual = decode(candidate, path)
            if dimensions != size or pixels != actual:
                raise ValueError("Decoded artwork differs: " + path)
            rows.append(dict(path=path, size=size, rgba=hashlib.sha256(pixels).hexdigest(),
                             before=original.getinfo(path).compress_size, after=candidate.getinfo(path).compress_size))
    return rows


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("before", type=Path)
    parser.add_argument("after", type=Path)
    parser.add_argument("--report", type=Path)
    args = parser.parse_args()
    rows = compare(args.before, args.after)
    if args.report:
        args.report.write_text(json.dumps(rows, indent=2) + "\n")
    print(f"{len(rows)} identical RGBA images, {sum(row['before'] - row['after'] for row in rows):,} compressed bytes saved")
