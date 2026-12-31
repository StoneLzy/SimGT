"""Keep NACP metadata, nxlink and the SD deployment path in step with the HUD."""
from pathlib import Path
import re

source = Path(__file__).resolve().parents[1]/"drive/version.h"
VERSION = re.search(r'^#define SIMGT_NX_VERSION "(\d+\.\d+\.\d+)"$', source.read_text(), re.M)[1]
SLOT = "SimGT-NX-Drive-" + VERSION.replace(".", "")
