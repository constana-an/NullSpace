"""Shared tileable paper-fibre texture for compiled rooms (grey, mean 0.5; the shader maps it to albedo x (1 +- a)).

python3 Tools/Blender/hero/fibre_texture.py  -> Assets/_Project/Art/Textures/TEX_PaperFibre.png (1024, seamless)
Periodic by construction: band-limited noise synthesised in the frequency domain (fine grain + long fibres in a few
directions + soft cockle).
"""
import os

import numpy as np
from PIL import Image

N = 1024
OUT = os.path.join(os.path.dirname(__file__), "../../../Assets/_Project/Art/Textures/TEX_PaperFibre.png")


def band(rng, lo, hi, aniso=None, angle=0.0):
    f = np.fft.fftfreq(N)
    fx, fy = np.meshgrid(f, f)
    if aniso:
        c, s = np.cos(angle), np.sin(angle)
        u, v = fx * c + fy * s, -fx * s + fy * c
        r = np.sqrt((u * aniso) ** 2 + (v / aniso) ** 2)
    else:
        r = np.sqrt(fx ** 2 + fy ** 2)
    mask = np.exp(-((np.log(r + 1e-9) - np.log((lo + hi) / 2)) ** 2) / (2 * 0.35 ** 2))
    noise = rng.standard_normal((N, N)) + 1j * rng.standard_normal((N, N))
    img = np.real(np.fft.ifft2(np.fft.fft2(np.real(noise)) * mask))
    return img / (img.std() + 1e-9)


def main():
    rng = np.random.default_rng(7)
    grain = band(rng, 0.18, 0.35)
    fibres = sum(band(rng, 0.03, 0.08, aniso=6.0, angle=a) for a in (0.3, 1.2, 2.3)) / 3 ** 0.5
    cockle = band(rng, 0.002, 0.006)
    t = 0.45 * grain + 0.45 * fibres + 0.35 * cockle
    t = t / (t.std() * 6.0) + 0.5
    Image.fromarray((np.clip(t, 0, 1) * 255).astype(np.uint8)).save(OUT)
    print("fibre", os.path.abspath(OUT))


if __name__ == "__main__":
    main()
