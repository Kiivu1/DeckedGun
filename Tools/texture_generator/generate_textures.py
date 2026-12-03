"""
Generador de texturas de casino para el mapa de DeckedGun (síntesis procedural, sin imágenes externas).

Crea en Assets/Art/Textures/Casino una textura de color (_Albedo) y un normal map (_Normal) por material.
Todas se repiten sin costuras. Después, Tools > DeckedGun > Mapa > Construir arena crea los materiales.

Uso (desde la raíz del proyecto, con numpy y pillow instalados):
    python Tools/texture_generator/generate_textures.py
"""
import os
import sys

import numpy as np
from PIL import Image

PROJECT = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", ".."))
OUT = os.path.join(PROJECT, "Assets", "Art", "Textures", "Casino")
N = 1024


# ============================================================ utilidades

def periodic_noise(size, freq, seed, aniso=(1.0, 1.0)):
    """Ruido suave que se repite sin costura (se filtra en frecuencia). freq ~ número de 'manchas' por textura.
    aniso estira el ruido: (x, y) > 1 lo hace más fino en ese eje."""
    rng = np.random.default_rng(seed)
    white = rng.normal(0, 1, (size, size))
    fy = np.fft.fftfreq(size)[:, None] * size / aniso[1]
    fx = np.fft.fftfreq(size)[None, :] * size / aniso[0]
    spectrum = np.fft.fft2(white) * np.exp(-(fx ** 2 + fy ** 2) / (2 * freq ** 2))
    out = np.real(np.fft.ifft2(spectrum))
    return (out - out.min()) / (out.max() - out.min() + 1e-9)


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0, 1)
    return t * t * (3 - 2 * t)


def mix(a, b, t):
    t = t[..., None] if np.ndim(t) == 2 else t
    return a * (1 - t) + b * t


def normal_from_height(h, strength):
    """Normal map en convención de Unity (verde = arriba). La altura h se repite sin costura."""
    dx = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * strength
    dy = (np.roll(h, -1, axis=0) - np.roll(h, 1, axis=0)) * strength
    n = np.stack([-dx, dy, np.ones_like(h)], axis=-1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return n * 0.5 + 0.5


def save(name, albedo, height, strength):
    os.makedirs(OUT, exist_ok=True)
    Image.fromarray((np.clip(albedo, 0, 1) * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, name + "_Albedo.png"))
    normal = normal_from_height(height, strength)
    Image.fromarray((np.clip(normal, 0, 1) * 255).astype(np.uint8), "RGB").save(os.path.join(OUT, name + "_Normal.png"))
    print(f"  {name}")


def downsample(img, factor):
    h, w = img.shape[:2]
    return img.reshape(h // factor, factor, w // factor, factor, *img.shape[2:]).mean(axis=(1, 3))


def rgb(hex_color):
    return np.array([int(hex_color[i:i + 2], 16) / 255 for i in (1, 3, 5)])


# ============================================================ palos de la baraja (máscaras 0..1)
# Coordenadas locales: x a la derecha, y hacia arriba, el palo ocupa más o menos [-1, 1]

def heart(x, y):
    y = y * 1.1 + 0.15
    return ((x ** 2 + y ** 2 - 1) ** 3 - x ** 2 * y ** 3) <= 0


def diamond(x, y):
    return np.abs(x) / 0.75 + np.abs(y) <= 1


def spade(x, y):
    body = heart(x, -(y - 0.2))
    stem = (y < -0.35) & (y > -1.0) & (np.abs(x) < 0.12 + (-0.35 - y) * 0.45)
    return body | stem


def club(x, y):
    r = 0.42
    circles = ((x ** 2 + (y - 0.45) ** 2) < r ** 2) | (((x + 0.48) ** 2 + (y + 0.1) ** 2) < r ** 2) \
        | (((x - 0.48) ** 2 + (y + 0.1) ** 2) < r ** 2) | ((x ** 2 + y ** 2) < 0.2 ** 2)
    stem = (y < -0.1) & (y > -1.0) & (np.abs(x) < 0.1 + (-0.1 - y) * 0.4)
    return circles | stem


SUITS = [spade, heart, club, diamond]


# ============================================================ texturas

def carpet():
    """Moqueta de casino: granate con un enrejado de rombos dorado y un palo de la baraja en cada rombo.
    Se usa con 1 repetición cada 4 m."""
    ss = 2  # Supersampling para que los bordes no salgan dentados
    size = N * ss
    y, x = np.mgrid[0:size, 0:size].astype(float)
    period = size / 2  # 2 rombos por textura en cada dirección

    # Distancia a las líneas diagonales del enrejado (en píxeles de la textura final)
    a = np.mod(x + y, period)
    b = np.mod(x - y, period)
    da = np.minimum(a, period - a) / np.sqrt(2) / ss
    db = np.minimum(b, period - b) / np.sqrt(2) / ss
    line = np.minimum(da, db)
    gold_line = 1 - smoothstep(2.5, 4.0, line)
    dark_border = (1 - smoothstep(5.0, 8.0, line)) * (1 - gold_line)

    # Palos de la baraja en el centro de cada rombo (se repiten sin costura)
    suits = np.zeros((size, size), bool)
    centers = [(period / 2 + i * period / 2, j * period / 2) for i in range(4) for j in range(4)
               if (i + j) % 2 == 0]
    k = 0
    scale = size / 15
    for cx, cy in centers:
        suit = SUITS[k % 4]
        k += 1
        for ox in (-size, 0, size):
            for oy in (-size, 0, size):
                lx = (x - (cx + ox)) / scale
                ly = -(y - (cy + oy)) / scale
                near = (np.abs(lx) < 1.3) & (np.abs(ly) < 1.3)
                if near.any():
                    suits[near] |= suit(lx[near], ly[near])
    suits = downsample(suits.astype(float), ss)
    gold_line = downsample(gold_line, ss)
    dark_border = downsample(dark_border, ss)

    fibers = periodic_noise(N, 300, 1)
    mottle = periodic_noise(N, 6, 2)
    base = mix(rgb("#4a0a14"), rgb("#6e1220"), mottle * 0.7 + fibers * 0.3)
    base *= (0.85 + 0.3 * fibers)[..., None]
    base = mix(base, rgb("#2a0408"), dark_border)
    gold = rgb("#c9a14a") * (0.8 + 0.3 * fibers)[..., None]
    albedo = mix(base, gold, np.maximum(gold_line, suits * 0.85))

    height = fibers * 0.6 + gold_line * 0.5 + suits * 0.4
    save("Carpet", albedo, height, 2.0)


def planks(name, count, horizontal, dark, light, gap_color, seed, strength):
    """Tablones de madera con veta. count tablones por textura."""
    rng = np.random.default_rng(seed)
    y, x = np.mgrid[0:N, 0:N].astype(float)
    across, along = (y, x) if horizontal else (x, y)
    width = N / count
    index = np.floor(across / width).astype(int) % count
    local = np.mod(across, width)

    # Veta: ruido muy estirado en la dirección del tablón, distinto en cada tablón
    aniso = (0.08, 1.0) if horizontal else (1.0, 0.08)
    grain = periodic_noise(N, 90, seed, aniso=aniso)
    rings = 0.5 + 0.5 * np.sin((across + grain * 60 + index * 37) * 0.35)
    tone = rng.uniform(0.82, 1.12, count)[index]
    wood = mix(rgb(dark), rgb(light), np.clip(grain * 0.6 + rings * 0.4, 0, 1))
    wood *= tone[..., None]

    # Juntas: a lo largo de los lados de cada tablón y una junta transversal por tablón
    side_gap = 1 - smoothstep(1.0, 3.0, np.minimum(local, width - local))
    joint_pos = rng.uniform(0, N, count)[index]
    d_joint = np.abs(np.mod(along - joint_pos + N / 2, N) - N / 2)
    end_gap = 1 - smoothstep(1.0, 3.0, d_joint)
    gap = np.maximum(side_gap, end_gap)
    albedo = mix(wood, rgb(gap_color), gap)

    height = grain * 0.3 + rings * 0.1 - gap * 1.0
    save(name, albedo, height, strength)


def felt():
    """Tapete verde de mesa de juego. Se usa con 1 repetición cada 2 m."""
    fibers = periodic_noise(N, 350, 11)
    mottle = periodic_noise(N, 5, 12)
    albedo = mix(rgb("#0b4a26"), rgb("#13663a"), mottle * 0.8 + fibers * 0.2)
    albedo *= (0.9 + 0.2 * fibers)[..., None]
    save("Felt", albedo, fibers * 0.5 + mottle * 0.2, 1.5)


def chip_stack():
    """Columna de fichas de póker apiladas. Cubre el lateral entero de un pilar (u alrededor, v de abajo arriba)."""
    rng = np.random.default_rng(21)
    chips = 16
    y, x = np.mgrid[0:N, 0:N].astype(float)
    chip_h = N / chips
    index = (np.floor(y / chip_h).astype(int)) % chips
    local = np.mod(y, chip_h)

    palette = [rgb("#b3121d"), rgb("#16161a"), rgb("#1d3f9e"), rgb("#14753a"), rgb("#6a1b8a"), rgb("#e9e4d8")]
    colors = np.array([palette[rng.integers(len(palette))] for _ in range(chips)])
    offsets = rng.uniform(0, N, chips)
    base = colors[index]

    # Rectángulos blancos alrededor del canto (6 por ficha), girados al azar en cada ficha
    spots = 6
    u = np.mod(x + offsets[index], N) / N * spots
    in_spot = (np.mod(u, 1.0) < 0.35) & (local > chip_h * 0.18) & (local < chip_h * 0.82)
    spot_color = np.where((colors[index].sum(-1) > 2.4)[..., None], rgb("#b3121d"), rgb("#f2efe6"))
    albedo = np.where(in_spot[..., None], spot_color, base)

    # Separación oscura entre fichas y un poco de brillo en el centro del canto
    edge = 1 - smoothstep(0.0, 3.5, np.minimum(local, chip_h - local))
    shade = 0.85 + 0.25 * np.sin(np.pi * local / chip_h)
    noise = periodic_noise(N, 200, 22)
    albedo = albedo * (shade * (0.95 + 0.1 * noise))[..., None]
    albedo = mix(albedo, rgb("#050505"), edge * 0.8)

    height = np.sin(np.pi * local / chip_h) * 0.6 + in_spot * 0.15 + noise * 0.05
    save("ChipStack", albedo, height, 3.0)


if __name__ == "__main__":
    carpet()
    planks("WallWood", 4, horizontal=False, dark="#2c120a", light="#5a2a16", gap_color="#120604", seed=31, strength=2.5)
    planks("CrateWood", 6, horizontal=True, dark="#7a5530", light="#b98a55", gap_color="#3a2410", seed=41, strength=2.5)
    felt()
    chip_stack()
    print(f"Listo: {OUT}")
