#!/usr/bin/env python3
"""Fail when a Dockerfile builds on a base image that is not pinned by tag and sha256 digest."""
import re
import subprocess
import sys
from pathlib import Path

ROOT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).resolve().parent.parent
FROM = re.compile(r'^FROM\s+(?:--platform=\S+\s+)?(\S+)(?:\s+AS\s+(\S+))?\s*$', re.I | re.M)
PINNED = re.compile(r'^[^\s:@$]+(?::[^\s:@$]+)?:[^\s:@$]+@sha256:[0-9a-f]{64}$')


def main():
    out = subprocess.run(['git', 'ls-files', '*Dockerfile'], cwd=ROOT, check=True, capture_output=True, text=True).stdout
    dockerfiles = [line for line in out.splitlines() if line]
    errors = []
    for path in dockerfiles:
        stages = set()
        for image, stage in FROM.findall((ROOT / path).read_text(encoding='utf-8')):
            if image not in stages and image != 'scratch' and not PINNED.match(image):
                errors.append(f'{path}: FROM {image}')
            if stage:
                stages.add(stage)
    if errors:
        print('Pin every base image by version tag and digest, e.g. FROM nginx:1.31.10-alpine@sha256:<digest>.\n'
              'Copy the pin from the matching deploy/production Dockerfile when one exists. Unpinned:', file=sys.stderr)
        print('\n'.join('  ' + error for error in errors), file=sys.stderr)
        return 1
    if not dockerfiles:
        print('Found no Dockerfiles; this check is looking in the wrong place.', file=sys.stderr)
        return 1
    print(f'All base images in {len(dockerfiles)} Dockerfiles are pinned by digest.')
    return 0


if __name__ == '__main__':
    sys.exit(main())
