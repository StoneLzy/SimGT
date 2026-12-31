"""A single action, only on the named test console. Do not blindly retry inputs."""
import argparse
import ipaddress
import os
from pathlib import Path
import socket
import struct
import sys

from nacl.secret import SecretBox
from nacl.exceptions import CryptoError

ROOT = Path(__file__).resolve().parents[2]
LOCAL = ROOT/".work/nx/pad"
COMMANDS = ("status", "connect", "disconnect", "shot", "up", "r", "plus", "r-a", "stop")


def receive(peer, n):
    buf = bytearray()
    while len(buf) < n:
        data = peer.recv(n-len(buf))
        if not data:
            raise OSError("Connection closed. Inspect the screen before retrying.")
        buf.extend(data)
    return bytes(buf)


def exchange(peer, box, cmd):
    nonce = receive(peer, SecretBox.NONCE_SIZE)
    if nonce[0] != 0:
        raise ValueError("Unexpected test endpoint")
    code = COMMANDS.index(cmd)
    packet = box.encrypt(struct.pack("<I",code),nonce)
    peer.sendall(packet.ciphertext)
    length, = struct.unpack("<I",receive(peer,4))
    if not 32 <= length <= 32+524288:
        raise ValueError("Invalid packet size")
    result = box.decrypt(receive(peer,length),b"\x01"+nonce[1:])
    rc, version, attached, ack = struct.unpack_from("<4I", result)
    if ack != code or attached not in (0,1):
        raise ValueError("Mismatched test reply")
    if rc:
        if rc == 0xffffffff:
            raise RuntimeError("Virtual controller is detached. Connect first.")
        raise RuntimeError(f"Console returned 0x{rc:08x} for {cmd}")
    image = result[16:]
    if cmd=="shot":
        if not image.startswith(b"\xff\xd8") or not image.endswith(b"\xff\xd9"):
            raise ValueError("No complete JPEG. Check the screen on the console.")
    elif image:
        raise ValueError("Unexpected image")
    return f"{version>>16 & 255}.{version>>8 & 255}.{version & 255}", bool(attached), image


def request(address, cmd, *, persist=False):
    ip = ipaddress.IPv4Address(address)
    if not any(ip in ipaddress.ip_network(net) for net in ("192.168.0.0/16","172.16.0.0/12","10.0.0.0/8")):
        raise ValueError("Select a private Switch LAN address")
    box = SecretBox((LOCAL/"key").read_bytes())
    with socket.create_connection((str(ip),35168),timeout=3) as peer:
        peer.settimeout(8)
        version, attached, picture = exchange(peer,box,cmd)
    if picture and persist:
        tmp = LOCAL/"screen.tmp"
        tmp.write_bytes(picture)
        tmp.replace(LOCAL/"screen.jpg")
    print(f"{cmd} ok, HOS {version}, controller {'attached' if attached else 'detached'}")
    return picture


if __name__ == "__main__":
    cli=argparse.ArgumentParser(description=__doc__)
    cli.add_argument("ip")
    cli.add_argument("command",choices=COMMANDS)
    args=cli.parse_args()
    os.umask(0o077)
    try:
        request(args.ip,args.command,persist=True)
    except (ValueError,OSError,RuntimeError,CryptoError) as exc:
        sys.exit(str(exc))
