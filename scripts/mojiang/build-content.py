#!/usr/bin/env python3
"""Build Mojiang's pinned offline web payload for Android and iOS."""

import argparse
import hashlib
import io
import json
import os
from pathlib import Path
import re
import stat
import tempfile
import zipfile


ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT / 'ThirdParty/Mojiang'
STAGE = ROOT / 'artifacts/mojiang/content'
AAR = ROOT / 'Assets/Plugins/Android/MojiangContent.aar'
ASSET_PREFIX = 'assets/mojiang/'
TYPES = {
    '.bin': 'application/octet-stream',
    '.css': 'text/css',
    '.html': 'text/html',
    '.js': 'application/javascript',
    '.m4a': 'audio/mp4',
    '.png': 'image/png',
    '.txt': 'text/plain',
    '.wasm': 'application/wasm',
    '.webmanifest': 'application/manifest+json',
}
ANDROID_MANIFEST = (
    '<manifest xmlns:android="http://schemas.android.com/apk/res/android"'
    ' package="com.xanaduyonder.mojiang.content">'
    '<uses-sdk android:minSdkVersion="26" android:targetSdkVersion="36" /></manifest>'
).encode()


def sha(data):
    return hashlib.sha256(data).hexdigest()


def check_locked_bytes(data, entry, name):
    if len(data) != entry['bytes'] or sha(data) != entry['sha256']:
        raise ValueError(f'Pinned Mojiang source differs: {name}')


def read_source():
    lock = json.loads((SOURCE / 'upstream-lock.json').read_text(encoding='utf-8'))
    entries = {}
    required = {'index.html', 'manifest.webmanifest', *lock['licenseSources']}
    for entry in lock['files']:
        name = entry['path']
        if (
            not re.fullmatch(r'[A-Za-z0-9_-][A-Za-z0-9_.-]*(/[A-Za-z0-9_-][A-Za-z0-9_.-]*)*', name)
            or Path(name).suffix not in TYPES
            or name in entries
        ):
            raise ValueError(f'Invalid or duplicate Mojiang source path: {name}')
        entries[name] = entry
    if not required.issubset(entries) or not any(name.endswith('.wasm') for name in entries):
        raise ValueError('Incomplete Mojiang content lock')

    data = (SOURCE / 'upstream-web.zip').read_bytes()
    check_locked_bytes(data, lock['archive'], 'upstream-web.zip')
    with zipfile.ZipFile(io.BytesIO(data)) as archive:
        items = archive.infolist()
        if len(items) != len(entries) or set(archive.namelist()) != set(entries):
            raise ValueError('Mojiang source archive inventory differs from its lock')
        files = {}
        for info in items:
            if not stat.S_ISREG(info.external_attr >> 16) or info.file_size != entries[info.filename]['bytes']:
                raise ValueError(f'Unexpected Mojiang archive member: {info.filename}')
            value = archive.read(info)
            check_locked_bytes(value, entries[info.filename], info.filename)
            files[info.filename] = value
    return files


def build():
    """Return the verified web tree and content AAR without writing either."""
    files = read_source()
    manifest = {'files': [
        {'path': name, 'bytes': len(data), 'sha256': sha(data), 'mime': TYPES[Path(name).suffix]}
        for name, data in sorted(files.items())
    ]}
    files['manifest.json'] = (json.dumps(manifest, ensure_ascii=False, indent=2) + '\n').encode()

    buffer = io.BytesIO()
    entries = {'AndroidManifest.xml': ANDROID_MANIFEST, **{ASSET_PREFIX + name: data for name, data in files.items()}}
    with zipfile.ZipFile(buffer, 'w') as archive:
        for name, data in sorted(entries.items()):
            info = zipfile.ZipInfo(name)
            info.create_system = 3
            info.external_attr = (stat.S_IFREG | 0o644) << 16
            archive.writestr(info, data, compress_type=zipfile.ZIP_DEFLATED, compresslevel=6)
    return files, buffer.getvalue()


def verify_apk(apk, files):
    with zipfile.ZipFile(apk) as archive:
        members = [
            info for info in archive.infolist()
            if info.filename.startswith(ASSET_PREFIX) and not info.is_dir()
        ]
        expected = {ASSET_PREFIX + name for name in files}
        if len(members) != len(expected) or {info.filename for info in members} != expected:
            raise ValueError('APK Mojiang asset inventory differs')
        for info in members:
            expected_data = files[info.filename[len(ASSET_PREFIX):]]
            if info.file_size != len(expected_data) or archive.read(info) != expected_data:
                raise ValueError(f'APK Mojiang asset differs: {info.filename}')


def stage_and_write(files, aar):
    STAGE.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=STAGE.parent) as folder:
        candidate = Path(folder)
        for name, data in files.items():
            path = candidate / name
            path.parent.mkdir(parents=True, exist_ok=True)
            path.write_bytes(data)
        for path in STAGE.rglob('*'):
            if path.is_symlink() or (path.is_file() and path.relative_to(STAGE).as_posix() not in files):
                path.unlink()
        for name in files:
            target = STAGE / name
            target.parent.mkdir(parents=True, exist_ok=True)
            os.replace(candidate / name, target)

    if AAR.is_file() and not AAR.is_symlink() and AAR.read_bytes() == aar:
        return
    with tempfile.NamedTemporaryFile(dir=AAR.parent, delete=False) as output:
        temporary = Path(output.name)
        try:
            output.write(aar)
            output.close()
            temporary.chmod(0o644)
            os.replace(temporary, AAR)
        finally:
            temporary.unlink(missing_ok=True)


def verify_generated(files, aar):
    if not AAR.is_file() or AAR.is_symlink() or AAR.read_bytes() != aar:
        raise ValueError('Mojiang AAR is missing or differs from the pinned content')
    paths = list(STAGE.rglob('*'))
    if any(path.is_symlink() for path in paths):
        raise ValueError('Mojiang staging contains symbolic links')
    if {path.relative_to(STAGE).as_posix() for path in paths if path.is_file()} != set(files):
        raise ValueError('Mojiang staged file inventory differs')
    for name, data in files.items():
        if (STAGE / name).read_bytes() != data:
            raise ValueError(f'Mojiang staged content differs: {name}')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--verify', action='store_true', help='verify generated assets without writing')
    mode.add_argument('--verify-apk', type=Path, help='verify the Android build contains the exact assets')
    args = parser.parse_args()
    files, aar = build()
    if args.verify_apk:
        verify_apk(args.verify_apk, files)
    elif args.verify:
        verify_generated(files, aar)
    else:
        stage_and_write(files, aar)
    print(json.dumps({
        'files': len(files),
        'contentBytes': sum(len(data) for data in files.values()),
        'aarBytes': len(aar),
        'aarSha256': sha(aar),
        'apkVerified': str(args.verify_apk) if args.verify_apk else None,
    }))


if __name__ == '__main__':
    main()
