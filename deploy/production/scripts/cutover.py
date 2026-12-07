#!/usr/bin/env python3
"""Retired. Do not copy a release onto the server or build images there.

Images are pulled from ghcr.io. See deploy/production/README.md.
"""
import sys

sys.stderr.write(
    'Retired: do not copy source to the server or build images there. '
    'Set KV_TAG to the published commit SHA, pull '
    'ghcr.io/anrichboer/knowledgevine-api and ghcr.io/anrichboer/knowledgevine-web, '
    'then recreate api and web with --no-build. See deploy/production/README.md.\n'
)
raise SystemExit(1)
