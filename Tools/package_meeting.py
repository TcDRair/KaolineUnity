"""Create Windows and static-host WebGL packages. Requires Python 3 and Node.js."""
import argparse
from hashlib import sha256
from pathlib import Path
import re
import shutil
import subprocess
from zipfile import ZipFile, ZIP_DEFLATED


def package_web(src, dst, label):
    # Expand Unity Brotli files so the host doesn't need custom Content-Encoding headers.
    for path in src.rglob('*'):
        if not path.is_file():
            continue
        dest = dst / path.relative_to(src)
        dest.parent.mkdir(parents=True, exist_ok=True)
        if path.suffix == '.br':
            script = """const fs = require('node:fs'), zlib = require('node:zlib');
            fs.writeFileSync(process.argv[2], zlib.brotliDecompressSync(fs.readFileSync(process.argv[1])));"""
            subprocess.run(['node', '-e', script, str(path), str(dest.with_suffix(''))], check=True)
        else:
            shutil.copyfile(path, dest)
    index = dst / 'index.html'
    html = index.read_text(encoding='utf-8').replace('lang="en-us"', 'lang="ko"').replace('.br"', '"')
    html = html.replace('Unity Web Player | Kaoline', '카오라인 · ' + label)
    html = html.replace('id="unity-build-title">Kaoline<', 'id="unity-build-title">카오라인 · ' + label + '<')
    html = html.replace('fullscreenContainer.style.width = "960px"',
                        'fullscreenContainer.style.width = "min(100vw, 160vh)"')
    html = html.replace('fullscreenContainer.style.height = "600px"',
                        'fullscreenContainer.style.height = "min(62.5vw, calc(100vh - 40px))"')
    refs = re.findall(r'buildUrl \+ "/([^"]+)"', html)
    if len(refs) != 4 or any(not (dst / 'Build' / ref).is_file() for ref in refs):
        raise ValueError(f'Check Unity loader references in {index}')
    for suffix, magic in [('.wasm', b'\x00asm'), ('.data', b'UnityWebData1.0')]:
        file, = [dst / 'Build' / ref for ref in refs if ref.endswith(suffix)]
        with file.open('rb') as data:
            if data.read(len(magic)) != magic:
                raise ValueError(f'Invalid {file}')
    index.write_text(html, encoding='utf-8')


def package_windows(src, dst):
    for name in ['Kaoline.exe', 'UnityPlayer.dll', 'Kaoline_Data/Managed/Kaoline.Runtime.dll']:
        if not (src / name).is_file():
            raise FileNotFoundError(src / name)
    shutil.copytree(src, dst, ignore=shutil.ignore_patterns('*DoNotShip*', '*DontShip*', '*.pdb', '*.log'))


def archive(src):
    path = src.with_name(src.name + '.zip')
    with ZipFile(path, 'x', compression=ZIP_DEFLATED, compresslevel=5) as z:
        for item in sorted(src.rglob('*')):
            if item.is_file():
                z.write(item, item.relative_to(src))
    with ZipFile(path) as z:
        damaged = z.testzip()
        if damaged:
            raise ValueError(f'CRC error in {damaged}')
    return path


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('windows', type=Path)
    parser.add_argument('webgl', type=Path)
    parser.add_argument('output', type=Path)
    args = parser.parse_args()
    for build in (args.windows, args.webgl):
        result = (build / 'results.txt').read_text(encoding='utf-8')
        if not all(f'{key} Succeeded 0 errors' in result for key in 'AB'):
            raise ValueError(f'Unverified build pair in {build}')
    args.output.mkdir(exist_ok=False, parents=True)
    hashes = {}
    for variant in 'AB':
        label = 'P2.2' + variant
        web = args.output / ('Kaoline-' + label + '-WebGL')
        win = args.output / ('Kaoline-' + label + '-Windows')
        package_web(args.webgl / variant, web, label)
        package_windows(args.windows / variant, win)
        for folder in [web, win]:
            file = archive(folder)
            hashes[file.name] = sha256(file.read_bytes()).hexdigest()
            print(file, file.stat().st_size, flush=True)
    (args.output / 'SHA256SUMS.txt').write_text(
        ''.join(f'{digest}  {name}\n' for name, digest in sorted(hashes.items())), encoding='utf-8')


if __name__ == '__main__':
    main()
