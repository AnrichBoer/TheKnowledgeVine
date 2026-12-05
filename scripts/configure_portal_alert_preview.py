#!/usr/bin/env python3
"""Configure only this laptop's KnowledgeVine alert simulation. Never sends messages."""
from datetime import datetime, timezone
from pathlib import Path
import base64
import json
import os
import subprocess
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives.serialization import Encoding, PublicFormat

ROOT = Path(__file__).resolve().parents[1]
os.umask(0o077)
config = json.loads((ROOT / '.local/portal/database.json').read_text())
if config['database'] != 'knowledgevine_local':
    raise RuntimeError('Only the dedicated local KnowledgeVine configuration is allowed.')
folder = ROOT / '.local/portal/notification-keys'
folder.mkdir(mode=0o700, exist_ok=True)
folder.chmod(0o700)
path = folder / 'vapid.json'
if not path.exists():
    key = ec.generate_private_key(ec.SECP256R1())
    encoded = lambda value: base64.urlsafe_b64encode(value).decode().rstrip('=')
    data = {
        'publicKey': encoded(key.public_key().public_bytes(Encoding.X962, PublicFormat.UncompressedPoint)),
        'privateKey': encoded(key.private_numbers().private_value.to_bytes(32, 'big')),
        'activatedAt': datetime.now(timezone.utc).isoformat(),
    }
    with path.open('x') as stream:
        json.dump(data, stream)
path.chmod(0o600)
keys = json.loads(path.read_text())
values = {
    'Portal:Notifications:Mode': 'Preview',
    'Portal:Notifications:GenerationEnabled': 'true',
    'Portal:Notifications:SendingEnabled': 'false',
    'Portal:Notifications:WorkerEnabled': 'true',
    'Portal:Notifications:KeyFile': str(path),
    'Portal:Notifications:ActivatedAt': keys['activatedAt'],
}
result = subprocess.run(['dotnet', 'user-secrets', 'set', '--project',
                         str(ROOT / 'KnowledgeVineAPI/KnowledgeVineAPI/KnowledgeVineAPI.csproj')],
                        input=json.dumps(values), text=True, capture_output=True)
if result.returncode:
    raise RuntimeError('Could not save local notification preview settings.')
print('Local KnowledgeVine alert simulation configured. Signing keys preserved privately; real sending is disabled.')
