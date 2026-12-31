"""Suppress excess repeating amplitude sidebands in measured engine grains.

Retain integer 720-degree orders (including unequal combustion
pulses), phase and row RMS. Attenuate the repeating sidebands near
firing harmonics. Preserve the measured energy around the first firing
carrier locally so suppression does not thin the low engine note. The runtime uses
continuous read heads with slow transitions at crank-synchronous
boundaries, not rpm. The diagnosed mid-order sidebands are refined
without a broad EQ or gain change.
This is specific to the three diagnosed takes, not a fleet-wide EQ.
"""
import argparse
import hashlib
from pathlib import Path
import struct
import numpy as np

TAKES = frozenset(('CivicOff', 'Jazz', 'SwiftRev'))
# Original approved TRS4 bank, before balancing (also retained by Git).
STOCK = 'df5349a1b9c0395cbfedd21541eabc44ba738a065637da92676441a8d5831275'


def balance(name, pcm, events, period):
    if name not in TAKES:
        return pcm
    n = pcm.shape[-1]
    k = np.arange(n//2+1)
    near = abs(k-np.rint(k/(events*period))*events*period) <= period/2
    sideband = (k % period != 0) & near
    weight = np.where(sideband, .15, 1.)
    x = pcm / 32768.
    original = np.fft.rfft(x, axis=-1)
    filtered = original*weight
    # Preserve the energy of the measured first firing group. Transferring
    # suppressed sideband energy into its own existing firing line avoids
    # boosting unrelated upper orders with only a whole-grain RMS gain.
    # Keep the actual carrier phase and cap gain where that line is weak.
    carrier = events*period
    group = sideband & (abs(k-carrier) <= period/2)
    removed = (abs(original[:,group])**2-abs(filtered[:,group])**2).sum(axis=1)
    compensation = np.sqrt(1+removed/np.maximum(1e-20,abs(original[:,carrier])**2))
    filtered[:,carrier] *= np.minimum(1.8,compensation)
    y = np.fft.irfft(filtered,n=n,axis=-1)
    # Match each original grain's RMS, without digital clipping.
    gain = np.sqrt((x*x).sum(axis=-1, keepdims=True)/(y*y).sum(axis=-1, keepdims=True))
    y *= np.minimum(gain, .9999/abs(y).max(axis=-1, keepdims=True))
    # Preserve the earlier low-order carrier recovery above. On these
    # diagnosed takes only, refine the remaining *noninteger* sidebands
    # between the second shaft-cycle order and eighth firing harmonic of
    # a four-cylinder. This region covers the observed fast flutter in
    # the loaded Jazz exhaust. Leave all integer-cycle harmonics, the
    # suborders, and the upper texture in their measured phase. Use the
    # same quantized intermediate bank as the offline R2 comparison, so
    # the R2 -> R3 change is exactly reproducible from the stock bank.
    r2 = np.rint(y*32768).astype('<i2').astype(float)/32768.
    h = np.fft.rfft(r2, axis=-1)
    mid = (k % period != 0) & (k >= 2*period) & (k <= 32*period)
    h[:,mid] *= .5
    refined = np.fft.irfft(h, n=n, axis=-1)
    gain = np.sqrt((r2*r2).mean(axis=-1)/(refined*refined).mean(axis=-1))
    refined *= np.minimum(gain, .9999/abs(refined).max(axis=-1))[:,None]
    return np.rint(refined*32768).astype('<i2')


def apply(bank):
    """Migrate the stock bank once, keeping unrelated bytes identical."""
    if hashlib.sha256(bank).hexdigest() != STOCK:
        raise ValueError('Expected the pinned original approved TRS4 bank')
    data = bytearray(bank)
    magic, size, rows = struct.unpack_from('<4sII', data)
    if magic != b'TRS4' or size != 8192:
        raise ValueError('Bad grain bank')
    offset = 12
    seen = set()
    for _ in range(rows):
        events, r, period, length = struct.unpack_from('4B', data, offset)
        offset += 4
        name = data[offset:offset+length].decode('ascii')
        offset += length
        samples = np.frombuffer(data, '<i2', r*size, offset).reshape(r, size)
        if name in TAKES:
            samples[:] = balance(name, samples, events, period)
            seen.add(name)
        offset += r*size*2
    if seen != TAKES:
        raise ValueError('Missing expected engine source')
    return data


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('original', type=Path)
    p.add_argument('output', type=Path)
    a = p.parse_args()
    a.output.write_bytes(apply(a.original.read_bytes()))
