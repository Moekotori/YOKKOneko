"""Mirror the newest signed Windows release without GitHub or signing credentials."""
import base64
import hashlib
import json
import os
from pathlib import Path
import re
import shutil
from urllib.error import HTTPError
from urllib.request import urlopen

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec

SOURCE = "https://github.com/Moekotori/YOKKOneko/releases/"
STATE = Path("/var/lib/yokko-neko")
PUBLIC = STATE / "windows"
KEY = Path(__file__).with_name("release.pub")
MAX = 8 * 1024 * 1024


def verify(envelope):
    data = json.loads(envelope)
    payload = base64.b64decode(data["Payload"], validate=True)
    key = serialization.load_der_public_key(base64.b64decode(KEY.read_bytes()))
    key.verify(base64.b64decode(data["Signature"], validate=True), payload, ec.ECDSA(hashes.SHA256()))
    release = json.loads(payload)
    version = release["Version"]
    if release["Schema"] != 1 or not re.fullmatch(r"[0-9]+\.[0-9]+\.[0-9]+", version):
        raise ValueError("Unsupported release")
    size = sum(b["Packed"] for f in release["Files"] for b in f["Blocks"])
    if not 0 < size < 2**31:
        raise ValueError("Invalid pack size")
    return version, size, release["PackSha256"]


def number(version):
    return tuple(map(int, version.split(".")))


def sync():
    try:
        with urlopen(SOURCE + "latest/download/windows.json", timeout=20) as response:
            envelope = response.read(MAX + 1)
    except HTTPError as error:
        if error.code == 404 and not (PUBLIC / "windows.json").exists():
            print("Waiting for the first release")
            return
        raise
    if len(envelope) > MAX:
        raise ValueError("Oversized manifest")
    version, size, digest = verify(envelope)
    current = PUBLIC / "windows.json"
    if current.exists():
        previous = verify(current.read_bytes())[0]
        if number(version) < number(previous):
            return
        if version == previous and (PUBLIC / ("v" + version) / "windows.bin").is_file():
            return

    asset = f"v{version}/windows.bin"
    temp = STATE / "incoming.bin"
    if shutil.disk_usage(STATE).free < size + 512 * 1024**2:
        raise OSError("Insufficient mirror space")
    try:
        with urlopen(SOURCE + "download/" + asset, timeout=45) as response, temp.open("wb") as out:
            sha = hashlib.sha256()
            while chunk := response.read(1024 * 1024):
                if out.tell() + len(chunk) > size:
                    raise ValueError("Oversized pack")
                sha.update(chunk)
                out.write(chunk)
            if out.tell() != size or sha.hexdigest().upper() != digest:
                raise ValueError("Wrong pack digest")
        (PUBLIC / asset).parent.mkdir(parents=True, exist_ok=True)
        os.replace(temp, PUBLIC / asset)
    finally:
        temp.unlink(missing_ok=True)
    ready = STATE / "incoming.json"
    ready.write_bytes(envelope)
    os.replace(ready, current)
    print("Mirrored", version)
    versions = [p for p in PUBLIC.iterdir() if re.fullmatch(r"v[0-9]+\.[0-9]+\.[0-9]+", p.name)]
    for old in sorted(versions, key=lambda p: number(p.name[1:]), reverse=True)[3:]:
        if old.name != "v" + version:
            (old / "windows.bin").unlink(missing_ok=True)
            old.rmdir()


if __name__ == "__main__":
    sync()
