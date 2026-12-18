"""Renders the MindSim icon: the glowing mind with two orbits and one particle.

Writes web/icons/iconN.png (N = 16 ... 256) and Gui/MindSim.ico.
Run from the repository root: python3 tools/make_icon.py
Needs numpy and Pillow.
"""
import numpy as np
from PIL import Image

def render(size):
    ss = 4 if size >= 64 else 8
    N = size * ss
    small = size <= 32
    c = (np.arange(N) + 0.5) / N - 0.5
    x, y = np.meshgrid(c, c)
    px = 1.0 / size  # one target pixel in normalized units
    out = np.zeros((N, N, 3), np.float32)   # premultiplied colour
    alpha = np.zeros((N, N), np.float32)

    def over(col, a):
        nonlocal out, alpha
        a = np.clip(a, 0, 1)
        out[:] = out * (1 - a[..., None]) + np.array(col, np.float32) * a[..., None]
        alpha[:] = alpha * (1 - a) + a

    def add(col, a):
        out[:] += np.array(col, np.float32) * np.clip(a, 0, None)[..., None] * alpha[..., None]

    # rounded square
    half = 0.5 - (0.035 if size >= 48 else 0.01)
    r = 0.2 if size >= 32 else 0.16
    qx, qy = np.abs(x) - (half - r), np.abs(y) - (half - r)
    sd = np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) + np.minimum(np.maximum(qx, qy), 0) - r
    mask = np.clip(0.5 - sd / (px * 0.9), 0, 1)
    d = np.hypot(x + 0.04, y + 0.06)
    t = np.clip(d / 0.62, 0, 1)
    inner = np.array([0.075, 0.17, 0.32]); outer = np.array([0.02, 0.045, 0.1])
    bg = inner[None, None] * (1 - t[..., None]) + outer[None, None] * t[..., None]
    out[:] = bg * mask[..., None]; alpha[:] = mask
    # bluish edge glow inside the square (like the app's edge glow)
    edge = np.exp(sd / 0.05) * mask
    add((0.18, 0.42, 0.85), 0.35 * edge)

    # faint stars
    if size >= 64:
        rng = np.random.default_rng(7)
        for _ in range(18):
            sx, sy = rng.uniform(-0.42, 0.42, 2)
            if np.hypot(sx, sy) < 0.3: continue
            b = rng.uniform(0.15, 0.5)
            add((0.75, 0.85, 1.0), b * np.exp(-((x - sx) ** 2 + (y - sy) ** 2) / (2 * (0.9 * px) ** 2)))

    teal = (0.44, 0.9, 0.88)
    lw = 0.011 if size >= 64 else (0.65 * px if size > 24 else 0.55 * px)
    tiny = size <= 24
    def stroke(dist, gain, glow):
        line = np.clip((lw - dist) / (px * 0.8) + 0.5, 0, 1)
        halo = np.exp(-(dist / max(0.028, 2.5 * px)) ** 2)
        return gain * line + (glow * halo if size >= 64 else 0)
    # flat circular orbit
    dc = np.hypot(x, y)
    if not tiny: add(teal, stroke(np.abs(dc - 0.3), 0.5 if size >= 64 else 0.4, 0.12))
    # tilted orbit
    ang = np.radians(24)
    ca, sa = np.cos(ang), np.sin(ang)
    ex, ey = x * ca - y * sa, x * sa + y * ca
    rx, ry = 0.405, 0.15
    f = (ex / rx) ** 2 + (ey / ry) ** 2 - 1
    g = np.hypot(2 * ex / rx ** 2, 2 * ey / ry ** 2)
    dist = np.abs(f) / np.maximum(g, 1e-6)
    front = np.clip(0.5 + ey / 0.02, 0, 1)        # lower half lies in front of the mind
    add(teal, stroke(dist, 0.7, 0.2) * (1 - front))

    # the mind: corona and sphere
    R = 0.13 if not small else 0.155
    corona = (np.exp(-dc / 0.07) * 0.85 + np.exp(-(dc / 0.22) ** 2) * 0.3) * (1 if not small else 0.6)
    add((1.0, 0.8, 0.56), corona * (dc > R * 0.8))
    sphere = np.clip((R - dc) / (px * 0.8) + 0.5, 0, 1)
    lx, ly = (x + 0.035) / R, (y + 0.045) / R
    shade = np.clip(1 - 0.35 * (lx ** 2 + ly ** 2), 0, 1)
    rim = np.clip(dc / R, 0, 1) ** 6
    col = np.stack([np.full_like(x, 1.0), 0.9 + 0.08 * shade - 0.12 * rim, 0.78 + 0.16 * shade - 0.25 * rim], -1)
    out[:] = out * (1 - sphere[..., None]) + col * sphere[..., None] * alpha[..., None]

    add(teal, stroke(dist, 0.8, 0.22) * front)

    # one particle on the tilted orbit: glow, trail and pale core like in the theses
    p = -0.32
    dsz = 0.03 if not small else 1.3 * px
    for j in range(7 if not small else 1):
        q = p + j * 0.09
        qx_, qy_ = rx * np.cos(q), ry * np.sin(q)
        wx, wy = qx_ * ca + qy_ * sa, -qx_ * sa + qy_ * ca
        dd = np.hypot(x - wx, y - wy)
        sz = dsz * (1 - j * 0.09)
        if j == 0:
            add(teal, (0.6 if not small else 0.25) * np.exp(-(dd / (sz * 2.6)) ** 2))
            pale = [v + 0.62 * (max(teal) - v) for v in teal]
            core = np.clip((sz - dd) / (px * 0.8) + 0.5, 0, 1)
            out[:] = out * (1 - core[..., None]) + np.array(pale, np.float32) * core[..., None] * alpha[..., None]
        else:
            add(teal, (0.35 - j * 0.04) * np.clip((sz * 0.8 - dd) / (px * 0.8) + 0.5, 0, 1))

    out = np.clip(out, 0, 1)
    # downsample (premultiplied box filter)
    out = out.reshape(size, ss, size, ss, 3).mean((1, 3))
    alpha = alpha.reshape(size, ss, size, ss).mean((1, 3))
    rgb = np.where(alpha[..., None] > 1e-4, out / np.maximum(alpha[..., None], 1e-4), 0)
    img = np.dstack([np.clip(rgb, 0, 1), alpha])
    return Image.fromarray((img * 255 + 0.5).astype(np.uint8), 'RGBA')

sizes = [256, 128, 64, 48, 32, 24, 16]
imgs = {s: render(s) for s in sizes}
for s, im in imgs.items():
    im.save(f'web/icons/icon{s}.png')
imgs[256].save('Gui/MindSim.ico', sizes=[(s, s) for s in sizes], append_images=[imgs[s] for s in sizes[1:]])
