"""Exercise only temporary test files; don't read the user's profile or SD card."""
import ctypes as C
import os
from pathlib import Path
import struct
import sys
from tempfile import TemporaryDirectory

lib=C.CDLL(str(Path(sys.argv[1]).resolve()/"libsimdrive.dylib"))
for func in (lib.drive_ghost_save,lib.drive_ghost_read):
    func.argtypes=[C.c_int,C.c_void_p,C.c_int]
    func.restype=C.c_int
# This test is about interrupted write protection, not the managed driving and
# interpolation checks that produce a genuine timed lap in sprint.py guides.
def fixture(last_byte):
    return struct.pack("<IIII f I",0x53474c34,2,0,0,20.,600)+bytes(600*84-1)+bytes([last_byte])
first=fixture(1);second=fixture(2)
def write(blob):
    return lib.drive_ghost_save(9,blob,len(blob))
def read():
    size=lib.drive_ghost_read(9,None,0)
    if not size:return b""
    buf=C.create_string_buffer(size)
    assert lib.drive_ghost_read(9,buf,size)==size
    return buf.raw
with TemporaryDirectory() as tmp:
    os.environ["NX_DRIVER_DIR"]=tmp
    p=Path(tmp)/"ghost-9.lap";previous=Path(str(p)+".previous");pending=Path(str(p)+".pending")
    assert not read() and write(first) and read()==first
    assert not write(first[:-1]) and read()==first and not pending.exists()
    assert write(second) and read()==second and previous.read_bytes()==first
    p.write_bytes(b"unknown future format");assert read()==first and not write(second)
    assert p.read_bytes()==b"unknown future format" and previous.read_bytes()==first
    p.unlink();assert read()==first
    pending.mkdir();assert not write(second) and read()==first
    pending.rmdir();assert write(second) and read()==second
print("Ghost file: verified primary, older generation, interrupted/temp write, unknown version protected.")
