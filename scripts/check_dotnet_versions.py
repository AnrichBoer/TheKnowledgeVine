#!/usr/bin/env python3
"""Fail when the .NET servicing version is not the same everywhere it is written down."""
import json
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent.parent
SERVICED_PACKAGE = re.compile(r'^(Microsoft\.AspNetCore\.|Microsoft\.EntityFrameworkCore|Microsoft\.Extensions\.|System\.Security\.Cryptography\.Pkcs$)')
PACKAGE = re.compile(r'<PackageReference\s+Include="([^"]+)"\s+Version="([^"]+)"')
DOTNET_IMAGE = re.compile(r'^FROM\s+(?:--platform=\S+\s+)?mcr\.microsoft\.com/dotnet/(?:aspnet|runtime|sdk):([0-9][^-@\s]*)', re.M)


def tracked(pattern):
    out = subprocess.run(['git', 'ls-files', pattern], cwd=ROOT, check=True, capture_output=True, text=True).stdout
    return [line for line in out.splitlines() if line]


def main():
    found = []
    for path in tracked('*.csproj'):
        for name, version in PACKAGE.findall((ROOT / path).read_text(encoding='utf-8-sig')):
            if SERVICED_PACKAGE.match(name):
                found.append((version, f'{path}: {name}'))
    manifests = tracked('*dotnet-tools.json')
    for path in manifests:
        tools = json.loads((ROOT / path).read_text(encoding='utf-8-sig')).get('tools', {})
        if 'dotnet-ef' in tools:
            found.append((tools['dotnet-ef']['version'], f'{path}: dotnet-ef'))
    for path in tracked('*Dockerfile'):
        for version in DOTNET_IMAGE.findall((ROOT / path).read_text(encoding='utf-8')):
            found.append((version, f'{path}: base image'))

    errors = []
    if manifests != ['dotnet-tools.json']:
        errors.append('Keep one dotnet tool manifest, dotnet-tools.json at the repo root (dotnet finds it from any subfolder). Found: '
                      + ', '.join(manifests))
    versions = sorted({version for version, _ in found})
    if len(versions) > 1:
        errors.append('The .NET servicing version differs between files. Bump all of these together:\n'
                      + '\n'.join(f'  {version}  {where}' for version, where in sorted(found)))
    if not found:
        errors.append('Found no .NET package, dotnet-ef or base image versions; this check is looking in the wrong place.')
    for error in errors:
        print(error, file=sys.stderr)
    if errors:
        return 1
    print(f'.NET servicing version {versions[0]} matches in {len(found)} places.')
    return 0


if __name__ == '__main__':
    sys.exit(main())
