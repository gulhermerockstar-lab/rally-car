#!/usr/bin/env python3
"""Monta as texturas de folhagem do jogo (Assets/RallyCar/Fotos/Folhas.png, Galho.png e Capim.png) com recortes de
folhas, ramos, capim e casca fotografados pelo Poly Haven (licença livre CC0).

uso: python3 folhagem.py pasta_dos_originais pasta_de_saida      (precisa de numpy, scipy e pillow)
Originais, de dl.polyhaven.org/file/ph-assets/Models/jpg/2k/<modelo>/: island_tree_02 (leaves), searsia_lucida, fir_tree_01 (twig),
grass_medium_01, grass_medium_02 e pine_tree_01 (bark); a casca lisa é a textura bark_brown_02. O que faltar na pasta é baixado.

Folhas: três punhados de folhas e a casca do tronco. Galho: ramo de pinheiro, ramo com neve, folha de coqueiro e duas cascas.
Capim: dois tufos. As cores saem neutras (a média vira cinza): quem dá a cor é o vértice. Só o ramo com neve guarda a cor.
"""
import math, os, random, sys, urllib.request
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

R = random.Random(7)
BASE = 'https://dl.polyhaven.org/file/ph-assets/Models/jpg/2k/'
NEED = ['island_tree_02/island_tree_02_leaves_diff', 'island_tree_02/island_tree_02_leaves_alpha', 'searsia_lucida/searsia_lucida_diff', 'searsia_lucida/searsia_lucida_alpha',
        'fir_tree_01/fir_tree_01_twig_diff', 'fir_tree_01/fir_tree_01_twig_alpha', 'grass_medium_01/grass_medium_01_diff', 'grass_medium_01/grass_medium_01_alpha',
        'grass_medium_02/grass_medium_02_diff', 'grass_medium_02/grass_medium_02_alpha', 'pine_tree_01/pine_tree_01_bark_diff', 'bark_brown_02/bark_brown_02_diff']


def linear(c): return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
def srgb(c): c = np.clip(c, 0, 1); return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def load(src, name):
    f = os.path.join(src, name.split('/')[1] + '_2k.jpg')
    if not os.path.exists(f):
        urllib.request.urlretrieve((BASE if 'bark_brown' not in name else BASE.replace('Models', 'Textures')) + name + '_2k.jpg', f)
    return Image.open(f)


def sheet(src, name):
    d, a = load(src, name + '_diff').convert('RGB'), load(src, name + '_alpha').convert('L')
    d.putalpha(a)
    return d


def cut(im, x, y, w, h):
    """Recorta e apaga o que não pertence à maior peça do recorte."""
    c = np.array(im.crop((x - 2, y - 2, x + w + 2, y + h + 2)))
    l, n = nd.label(nd.binary_closing(c[..., 3] > 100, iterations=2))
    if n > 1:
        big = 1 + int(np.argmax(nd.sum(c[..., 3] > 100, l, range(1, n + 1))))
        c[..., 3] = np.where(l == big, c[..., 3], 0)
    return Image.fromarray(c)


def neutral(im, mean=0.40):
    """Divide pela cor média (em luz linear): sobra só a variação de tom."""
    c = np.array(im).astype(float) / 255
    lin, w = linear(c[..., :3]), c[..., 3:4] if c.shape[2] == 4 else np.ones(c.shape[:2] + (1,))
    avg = (lin * w).sum((0, 1)) / w.sum()
    grey = avg.mean()
    lin = lin / (avg * 0.75 + grey * 0.25) * mean
    c[..., :3] = srgb(lin)
    return Image.fromarray((c * 255 + 0.5).astype(np.uint8), im.mode)


def paste(canvas, sprite, foot, size, angle, tone, pivot=(0.5, 1.0), squeeze=1.0):
    """Cola a peça com o pé em 'foot', virada 'angle' radianos (0 = para cima)."""
    k = size / sprite.height
    w, h = max(2, int(sprite.width * k * squeeze)), max(2, int(size))
    s = sprite.resize((w, h), Image.LANCZOS)
    c = np.array(s).astype(float)
    c[..., :3] = np.clip(c[..., :3] * tone, 0, 255)
    s = Image.fromarray(c.astype(np.uint8), 'RGBA')
    px, py = w * pivot[0], h * pivot[1]
    r = int(math.hypot(max(px, w - px), max(py, h - py))) + 2
    big = Image.new('RGBA', (2 * r, 2 * r), (0, 0, 0, 0))
    big.paste(s, (int(r - px), int(r - py)))
    big = big.rotate(-math.degrees(angle), Image.BICUBIC)
    x, y = int(foot[0] - r), int(foot[1] - r)
    box = (max(0, -x), max(0, -y), min(2 * r, canvas.width - x), min(2 * r, canvas.height - y))
    if box[2] > box[0] and box[3] > box[1]:
        canvas.alpha_composite(big.crop(box), (x + box[0], y + box[1]))


def finish(im, hard=1.25):
    """Borda firme e, no fundo transparente, a cor da folha mais próxima: sem contorno nos mipmaps."""
    c = np.array(im).astype(float)
    a = np.clip((c[..., 3] / 255 - 0.5) * hard + 0.5, 0, 1)
    solid = c[..., 3] > 90
    if solid.any():
        d, idx = nd.distance_transform_edt(~solid, return_indices=True)
        near = c[..., :3][idx[0], idx[1]]
        mean = c[..., :3][solid].mean(0)
        k = np.clip(d / 24, 0, 1)[..., None]
        fill = near * (1 - k) + mean * k
        c[..., :3] = np.where(solid[..., None], c[..., :3], fill)
    c[..., 3] = a * 255
    return Image.fromarray(c.astype(np.uint8), 'RGBA')


def clump(leaves, size, seed):
    """Punhado de folhas: raminhos que saem do meio, com folhas dos dois lados; as de trás ficam no escuro."""
    R.seed(seed)
    S = 2
    im = Image.new('RGBA', (size * S, size * S), (0, 0, 0, 0))
    jobs, lines = [], []
    c = size * S / 2
    for t in range(44):
        a = t * 2.39996 + R.uniform(-0.3, 0.3)
        reach = (0.16 + 0.31 * R.random()) * size * S
        x, y, d, depth = c + R.uniform(-0.05, 0.05) * size * S, c + R.uniform(-0.05, 0.05) * size * S, a, R.random()
        steps = 15
        pts = [(x, y)]
        for k in range(steps):
            x += math.sin(d) * reach / steps
            y -= math.cos(d) * reach / steps
            d += R.uniform(-0.22, 0.22)
            pts.append((x, y))
            f = (k + 1) / steps
            for side in (-1, 1):
                for _ in range(2 if f > 0.35 else 1):
                    jobs.append((depth * 0.6 + 0.4 * R.random(), x, y, d + side * R.uniform(0.35, 1.5), R.uniform(0.050, 0.078) * size * S * (0.8 + 0.3 * f), f))
        lines.append((depth, pts))
        jobs.append((1, x, y, d, 0.07 * size * S, 1))
    jobs.sort(key=lambda j: j[0])
    draw = ImageDraw.Draw(im)
    for depth, pts in sorted(lines, key=lambda l: l[0]): draw.line(pts, fill=(70, 62, 50, 255), width=3)
    for depth, x, y, d, s, f in jobs:
        tone = (0.42 + 0.62 * depth) * R.uniform(0.86, 1.14) * (0.86 + 0.18 * f)
        paste(im, R.choice(leaves), (x, y), s, d, tone, squeeze=R.uniform(0.55, 1.0))
    return finish(im.resize((size, size), Image.LANCZOS))


def fir(twigs, size, snow):
    """Ramo de pinheiro: pé embaixo, ponta em cima."""
    R.seed(21 + snow)
    S = 2
    n = size * S
    im = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    jobs = []
    for k in range(13):
        v = 0.02 + 0.80 * k / 12
        reach = 0.47 * math.sin(math.pi * min(1, 0.24 + 0.76 * v)) ** 0.7
        for side in (-1, 1):
            a = side * R.uniform(0.72, 1.0)
            jobs.append((R.random() * 0.5 + 0.2 * v, n / 2, n * (1 - v), a, reach / math.sin(abs(a)) * n * R.uniform(0.92, 1.05)))
    for k in range(9):
        v = 0.03 + 0.10 * k
        jobs.append((0.7 + 0.3 * R.random(), n / 2 + R.uniform(-4, 4), n * (1 - v), R.uniform(-0.35, 0.35), 0.27 * n))
    jobs.sort(key=lambda j: j[0])
    ImageDraw.Draw(im).line([(n / 2, n), (n / 2, n * 0.08)], fill=(66, 52, 40, 255), width=8)
    for depth, x, y, a, s in jobs: paste(im, R.choice(twigs), (x, y), min(s, 0.62 * n), a, (0.55 + 0.55 * depth) * R.uniform(0.9, 1.1), squeeze=0.85)
    im = im.resize((size, size), Image.LANCZOS)
    if snow:
        # Neve assentada em montinhos, mais grossa no eixo dos raminhos.
        c = np.array(im).astype(float)
        rng = np.random.default_rng(5)
        noise = nd.gaussian_filter(rng.random((size, size)), 7)
        noise = (noise - noise.min()) / (noise.max() - noise.min())
        body = nd.gaussian_filter((c[..., 3] > 100).astype(float), 3.2)
        load = np.clip((body - 0.50) * 1.8 + (noise - 0.56) * 3.4, 0, 1) * 0.92
        load = nd.gaussian_filter(load, 0.8)[..., None]
        shade = 0.93 + 0.07 * nd.gaussian_filter(rng.random((size, size)), 1.0)[..., None] * 2 - 0.07
        c[..., :3] = c[..., :3] * (1 - load) + np.array([219, 229, 240]) * shade * load
        im = Image.fromarray(np.clip(c, 0, 255).astype(np.uint8), 'RGBA')
    return finish(im)


def frond(blade, size):
    """Folha de coqueiro: nervura no meio e folíolos compridos, um pouco desencontrados."""
    R.seed(3)
    S = 2
    n = size * S
    im = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    for k in range(62):
        v = 0.03 + 0.94 * k / 61
        reach = 0.50 * (0.30 + 1.55 * v * (1.18 - v)) * n
        for side in (-1, 1):
            if R.random() < 0.04: continue
            a = side * (1.12 - 0.62 * v + R.uniform(-0.09, 0.09))
            paste(im, R.choice(blade), (n / 2, n * (1 - v * 0.93)), reach / max(0.45, math.sin(abs(a))) * R.uniform(0.84, 1.0), a, R.uniform(0.62, 1.12), squeeze=0.030 * n / (reach * 0.16 + 1) * R.uniform(0.8, 1.2))
    d = ImageDraw.Draw(im)
    d.polygon([(n / 2 - 7, n), (n / 2 + 7, n), (n / 2 + 2, n * 0.05), (n / 2 - 2, n * 0.05)], fill=(188, 190, 150, 255))
    return finish(im.resize((size, size), Image.LANCZOS))


def tuft(clumps, blades, size, seed):
    """Tufo de capim em pé."""
    R.seed(seed)
    S = 2
    n = size * S
    im = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    jobs = [(R.random(), R.uniform(0.10, 0.90)) for _ in range(230)]
    jobs.sort()
    for depth, x in jobs:
        mid = 1 - abs(x - 0.5) * 1.1
        paste(im, R.choice(blades), (x * n, n * 1.005), n * R.uniform(0.38, 0.95) * mid ** 0.5, (x - 0.5) * 0.9 + R.uniform(-0.28, 0.28), (0.45 + 0.65 * depth) * R.uniform(0.85, 1.15), squeeze=R.uniform(0.22, 0.5))
    for k in range(6): paste(im, R.choice(clumps), ((0.16 + 0.136 * k) * n, n * 1.01), n * R.uniform(0.26, 0.40), R.uniform(-0.1, 0.1), R.uniform(0.6, 0.95))
    return finish(im.resize((size, size), Image.LANCZOS))


def bark(im, w, h, tone=0.55, rings=0):
    c = neutral(im.convert('RGB'), tone).resize((w, h), Image.LANCZOS)
    a = np.array(c).astype(float)
    c = Image.fromarray((a * 0.35 + a.mean(2, keepdims=True) * 0.65).astype(np.uint8))
    if rings:
        a = np.array(c).astype(float)
        y = np.arange(h)[:, None, None] / h * rings
        a *= 0.74 + 0.36 * np.minimum(1, (y % 1) * 3.5)
        c = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8))
    return c.convert('RGBA')


def main():
    src, out = [a for a in sys.argv[1:] if not a.startswith('--')]
    island, searsia = sheet(src, 'island_tree_02/island_tree_02_leaves'), sheet(src, 'searsia_lucida/searsia_lucida')
    firs, g1, g2 = sheet(src, 'fir_tree_01/fir_tree_01_twig'), sheet(src, 'grass_medium_01/grass_medium_01'), sheet(src, 'grass_medium_02/grass_medium_02')
    leaves = [neutral(cut(island, *b)) for b in ((338, 42, 352, 760), (34, 42, 263, 760), (1422, 42, 248, 805), (740, 65, 248, 674), (36, 1290, 336, 756), (866, 1235, 283, 811))]
    fans = [cut(firs, *b) for b in ((626, 819, 694, 769), (1299, 926, 662, 774), (1336, 82, 585, 673))]
    plain = [neutral(t, 0.36) for t in fans]
    blades = [neutral(cut(g2, *b)) for b in ((66, 35, 288, 1940), (305, 338, 307, 1652), (1374, 352, 322, 1477), (739, 476, 94, 1011), (1763, 52, 243, 1994))]
    low = [neutral(cut(g1, *b)) for b in ((418, 1520, 698, 333), (511, 1821, 508, 225), (1181, 1766, 436, 280), (1201, 1551, 560, 218))]
    straight = [blades[3]]
    trunk, pine = load(src, NEED[11]), load(src, NEED[10])

    f = Image.new('RGBA', (1024, 1024))
    f.paste(clump(leaves, 512, 1), (0, 512)); f.paste(clump(leaves, 512, 2), (512, 512)); f.paste(clump(leaves, 512, 3), (0, 0)); f.paste(bark(trunk, 512, 512), (512, 0))
    f.save(os.path.join(out, 'Folhas.png'), optimize=True)
    g = Image.new('RGBA', (1024, 1024))
    g.paste(fir(plain, 512, 0), (0, 512)); g.paste(fir(fans, 512, 1), (512, 512)); g.paste(frond(straight, 512), (0, 0)); g.paste(bark(pine, 256, 512), (512, 0)); g.paste(bark(pine, 256, 512, 0.55, 14), (768, 0))
    g.save(os.path.join(out, 'Galho.png'), optimize=True)
    c = Image.new('RGBA', (1024, 512))
    c.paste(tuft(low, blades, 512, 4), (0, 0)); c.paste(tuft(low, blades, 512, 5), (512, 0))
    c.save(os.path.join(out, 'Capim.png'), optimize=True)


main()
