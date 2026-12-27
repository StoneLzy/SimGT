"""Generate a four-scale model of an aperture's diffraction wings.

The lens simulation uses a rounded, nine-blade aperture, three spectral
sensitivities, then fits the enclosed energy at different radii. The
fit excludes the central pixel: its unscattered energy stays on the
original image. The narrow spatial star is used for unresolved lamps.
Run from the project directory with .work/py SourceArt/iris.py.
"""
from pathlib import Path
import numpy as np
from scipy.ndimage import map_coordinates, gaussian_filter
from scipy.optimize import nnls
import math

root = Path(__file__).resolve().parents[1] / "Assets/Resources/Radiance"
n, diameter = 1536, 352
stops = 2.**(np.arange(10)/2)
# Four approximately Gaussian colour lobes measured on a virtual
# 1080-line sensor. A smaller transfer pixel retains very weak wings.
pitch = 4.85
widths = np.array([1.97, 5.83, 14.65, 42.1])
lambda_nm = np.arange(405.,716.,10)
response = np.exp(-.5*((lambda_nm[:,None]-[617.,548.,458.])/[39.,34.,32.])**2)
response /= response.sum(axis=0)
blades = 9


def pupil(fstop):
    # The iris is rounder wide open. Cover the blade edges by area.
    radius = diameter/2
    delta = diameter//2+3
    v, u = np.mgrid[-delta:delta, -delta:delta]
    sector = np.pi/blades
    angle = (np.arctan2(v,u) + sector + .061) % (2*sector)-sector
    shape = np.cos(sector)/np.cos(angle)
    strength = np.clip(.23+.34*np.log2(fstop/1.4142),.25,.95)
    opening = np.clip(radius*(1-strength+strength*shape)-np.hypot(u,v)+.5,0.,1.)
    freq = np.fft.fftshift(np.fft.fft2(opening, s=(n,n), axes=(0,1)))
    psf = np.abs(freq)**2
    return psf/psf.sum()


def weights(psf, fstop):
    # In the image plane, x = lambda * N * spatial frequency.
    # Compare tail integrals to avoid a high weight on noisy zeroes.
    v = np.arange(n)-n//2
    scale = diameter/n
    radius = np.hypot(v[:,None],v[None,:])
    shells = np.bincount(np.rint(radius*16).astype(int).ravel(), weights=psf.ravel())
    outer = shells[::-1].cumsum()[::-1]
    samples = np.geomspace(1.47,77.,89)
    freq = samples[:,None]*pitch/(fstop*lambda_nm[None,:]*1.e-3)
    signal = np.interp(freq, np.arange(len(outer))*scale/16, outer, right=0) @ response
    basis = np.exp(-.5*(samples[:,None]/widths[None,:])**2)
    importance = np.sqrt(samples)
    result = np.stack([nnls(importance[:,None]*basis, importance*y)[0] for y in signal.T], axis=1)
    # Soft forward scattering from intervening optical surfaces.
    interfaces = np.array([.016,.0123,.0063,.0032])
    result += interfaces[:,None]
    if not np.all(np.isfinite(result)) or result.min()<0 or result.sum(axis=0).max()>.67:
        raise ValueError(fstop)
    return result


def star(psf):
    size = 160
    y,x = (np.mgrid[:size,:size]-(size-1)/2)
    radius = np.hypot(y,x)
    pattern = np.zeros((size,size,3))
    for wave,s in zip(lambda_nm,response):
        zoom = .88*(555./wave)*n/diameter
        val = map_coordinates(psf,[n/2+zoom*y,n/2+zoom*x],order=1)
        pattern += (val*zoom**2)[:,:,None]*s
    # Integrate the finite width of a glass lens, and store only
    # the high-frequency directional residue. The film handles the DC
    # component, including its chromatic spread.
    pattern = gaussian_filter(pattern,(.53,.53,0))
    shell = np.rint(radius).astype(int)
    for k in range(3):
        channel = pattern[:,:,k]
        mean = np.bincount(shell.ravel(), weights=channel.ravel())/np.maximum(1,np.bincount(shell.ravel()))
        channel[:] = np.maximum(0.,channel-mean[shell]*.86)
    pattern *= np.clip((size*.494-radius[:,:,None])/9.,0.,1.)
    pattern *= np.clip((radius[:,:,None]-1.91)/1.32,0.,1.)
    # Square root encoding in a tiny linear texture.
    pattern = np.sqrt(pattern/np.max(pattern))
    packed = np.zeros((size,size,4),dtype=np.uint8)
    packed[:,:,:3] = np.rint(pattern*255.)
    packed[:,:,3] = 255
    return packed


def create():
    table = np.ones((10,4,4),dtype="<f2")
    for k, fstop in enumerate(stops):
        distribution = pupil(fstop)
        table[k,:,:3] = weights(distribution,fstop)
        if k==5:
            star(distribution).tofile(root/"IrisStar.bytes")
        print(f"f/{fstop:5.2f}  green", np.round(table[k,:,1].astype(float),5),
              "total", np.round(table[k,:,:3].sum(axis=0,dtype=float),5))
    table.tofile(root/"Iris.bytes")


if __name__ == "__main__":
    create()
