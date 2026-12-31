"""Local test build. All generated files containing key material stay outside Git."""
import ipaddress
import json
from pathlib import Path
import secrets
import sys

program = "4200000053475450"
host = ipaddress.IPv4Address(sys.argv[1])
if not any(host in ipaddress.ip_network(cidr) for cidr in ("10.0.0.0/8","172.16.0.0/12","192.168.0.0/16")):
    raise SystemExit("Expected the Mac's private LAN address")
out = Path(sys.argv[2])
keyfile = out/"key"
if not keyfile.exists():
    with keyfile.open("xb") as f:
        f.write(secrets.token_bytes(32))
key = keyfile.read_bytes()
if len(key)!=32: raise ValueError("Invalid pairing key")
(out/"pair.h").write_text(f"#define PAIR_IPV4 {int(host)}U\nstatic const unsigned char pair_key[32]={{"+
                          ",".join(str(b) for b in key)+"};\n")
(out/"id.h").write_text(f"#define PAD_ID 0x{program}ULL\n")
(out/"toolbox.json").write_text(json.dumps(dict(tid=program,name="SimGT NX Pad",requires_reboot=False))+"\n")
# Core libnx calls, IPC and transfer memory. No filesystem, process control,
# debugging, code mapping or access to other processes' address spaces.
calls = [2,3,5,6,7,11,21,22,26,27,28,29,31,33,38,40,41,82]
config=dict(name="simgt-pad", program_id="0x"+program,program_id_range_min="0x"+program,
    program_id_range_max="0x"+program,main_thread_stack_size="0x18000",main_thread_priority=44,
    default_cpu_id=3,version="0x0",system_resource_size="0x0",signature_key_generation=0,
    optimize_memory_allocation=False,disable_device_address_space_merge=False,
    enable_alias_region_extra_size=False,prevent_code_reads=False,is_retail=True,pool_partition=2,is_64_bit=True,address_space_type=1,
    filesystem_access=dict(permissions="0x0000000000000000"),
    service_access=["set:sys","hid:dbg","csrng","bsd:u","caps:sc"],service_host=[],
    kernel_capabilities=[
        dict(type="kernel_flags",value=dict(highest_thread_priority=63,lowest_thread_priority=24,
                                            highest_cpu_id=3,lowest_cpu_id=3)),
        dict(type="syscalls",value={f"svc{i:02x}":hex(i) for i in calls}),
        dict(type="min_kernel_version",value="0x0030"),dict(type="handle_table_size",value=128),
        dict(type="debug_flags",value=dict(allow_debug=False,force_debug=False,force_debug_prod=False))])
(out/"module.json").write_text(json.dumps(config,indent=2)+"\n")
