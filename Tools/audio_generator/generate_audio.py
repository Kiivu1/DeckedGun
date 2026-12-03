"""
Generador de sonidos y música de DeckedGun (síntesis procedural, sin samples externos).

Crea los efectos en Assets/Audio/SFX y la música en Assets/Audio/Music, les pone su .meta
(conservando el GUID si ya existía) y los asigna en los SoundData y en Resources/AudioConfig.

Uso (desde la raíz del proyecto, con numpy y soundfile instalados):
    python Tools/audio_generator/generate_audio.py              (todo)
    python Tools/audio_generator/generate_audio.py . SFX_ReloadEnd SFX_ReloadShell   (solo esos)

Para cambiar un sonido: edita su función, vuelve a ejecutar el script y vuelve a la ventana de Unity.
"""
import os
import re
import sys
import uuid
from functools import lru_cache

import numpy as np
import soundfile as sf

SR = 44100
PROJECT = os.path.abspath(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", ".."))
ASSETS = os.path.join(PROJECT, "Assets")
SFX_DIR = os.path.join(ASSETS, "Audio", "SFX")
MUSIC_DIR = os.path.join(ASSETS, "Audio", "Music")
SOUNDDATA_DIR = os.path.join(ASSETS, "Audio", "SoundData")
CONFIG_PATH = os.path.join(ASSETS, "Resources", "AudioConfig.asset")


# ============================================================ utilidades DSP

def T(d):
    return np.arange(int(d * SR)) / SR


def noise(d, seed):
    return np.random.default_rng(seed).uniform(-1, 1, int(d * SR))


def expenv(d, tau, attack=0.0, delay=0.0):
    t = T(d) - delay
    e = np.where(t >= 0, np.exp(-np.maximum(t, 0) / tau), 0.0)
    if attack > 0:
        e *= np.clip(t / attack, 0, 1)
    return e


def sweep(f0, f1, dur, d):
    """Frecuencia que va de f0 a f1 (exponencial) en dur segundos y luego se queda en f1."""
    k = np.clip(T(d) / dur, 0, 1)
    return f0 * (f1 / f0) ** k


def phase(f, d):
    f = np.broadcast_to(np.asarray(f, float), (int(d * SR),)) if np.ndim(f) == 0 else f[: int(d * SR)]
    return 2 * np.pi * np.cumsum(f) / SR, f


def sine(f, d):
    ph, _ = phase(f, d)
    return np.sin(ph)


def additive(f, d, kind="saw", maxk=40):
    """Onda de banda limitada (sin aliasing): saw, square o triangle."""
    ph, f = phase(f, d)
    out = np.zeros_like(ph)
    for k in range(1, maxk + 1):
        if kind in ("square", "triangle") and k % 2 == 0:
            continue
        if kind == "triangle":
            amp = (-1) ** ((k - 1) // 2) / k ** 2
        else:
            amp = 1.0 / k
        mask = np.clip((15000 - k * f) / 3000, 0, 1)  # Desvanece armónicos cerca de Nyquist
        if not mask.any():
            break
        out += amp * mask * np.sin(k * ph)
    return out


def fft_filter(x, lp=None, hp=None, order=2):
    n = len(x)
    N = 1 << int(np.ceil(np.log2(max(n, 2) * 2)))
    X = np.fft.rfft(x, N)
    f = np.fft.rfftfreq(N, 1 / SR)
    H = np.ones_like(f)
    if lp:
        H *= 1 / np.sqrt(1 + (f / lp) ** (2 * order))
    if hp:
        H *= 1 / np.sqrt(1 + (hp / np.maximum(f, 1e-6)) ** (2 * order))
    return np.fft.irfft(X * H, N)[:n]


def bp(x, c, q=1.0):
    return fft_filter(x, lp=c * (1 + 0.5 / q), hp=c / (1 + 0.5 / q))


def tv_lowpass(x, cut):
    """Filtro paso bajo de un polo con frecuencia de corte variable (para barridos)."""
    a = np.exp(-2 * np.pi * np.asarray(cut) / SR)
    y = np.empty_like(x)
    s = 0.0
    for i in range(len(x)):
        s = (1 - a[i]) * x[i] + a[i] * s
        y[i] = s
    return y


def tv_bandpass(x, lo, hi):
    y = tv_lowpass(tv_lowpass(x, hi), hi)
    return y - tv_lowpass(tv_lowpass(y, lo), lo)


def place(buf, sig, at):
    i = int(at * SR)
    end = min(len(buf), i + len(sig))
    buf[i:end] += sig[: end - i]
    return buf


def make_ir(decay, seed, damp=6000):
    ir = np.random.default_rng(seed).normal(0, 1, int(decay * SR)) * np.exp(-T(decay) * 6.9 / decay)
    ir = fft_filter(ir, lp=damp)
    return ir / np.sqrt(np.sum(ir ** 2))


def reverb(x, decay=0.8, mix=0.2, seed=7, damp=6000):
    ir = make_ir(decay, seed, damp)
    pre = np.zeros(int(0.012 * SR))
    ir = np.concatenate([pre, ir])
    n = len(x) + len(ir)
    N = 1 << int(np.ceil(np.log2(n)))
    wet = np.fft.irfft(np.fft.rfft(x, N) * np.fft.rfft(ir, N), N)[:n]
    dry = np.concatenate([x, np.zeros(len(ir))])
    return dry + wet * mix * (np.max(np.abs(x)) / (np.max(np.abs(wet)) + 1e-9))


def finish(x, peak=0.89):
    x = np.asarray(x, float)
    # Recorta el silencio del final (por debajo de -60 dB)
    thr = np.max(np.abs(x)) * 0.001
    idx = np.where(np.abs(x) > thr)[0]
    x = x[: idx[-1] + 1] if len(idx) else x
    fade_in = min(len(x), int(0.001 * SR))
    fade_out = min(len(x), int(0.015 * SR))
    x[:fade_in] *= np.linspace(0, 1, fade_in)
    x[-fade_out:] *= np.linspace(1, 0, fade_out)
    return x / (np.max(np.abs(x)) + 1e-9) * peak


def drive(x, amount):
    return np.tanh(amount * x) / np.tanh(amount)


# ============================================================ efectos

def pistol(seed):
    r = np.random.default_rng(seed)
    d = 0.5
    crack = fft_filter(noise(d, seed), hp=1500) * expenv(d, 0.008)
    body = fft_filter(noise(d, seed + 1), lp=3500 * r.uniform(0.85, 1.15), hp=150) * expenv(d, 0.045)
    thump = sine(sweep(170 * r.uniform(0.9, 1.1), 50, 0.09, d), d) * expenv(d, 0.07)
    tail = fft_filter(noise(d, seed + 2), lp=1000) * expenv(d, 0.16) * 0.35
    x = drive(0.9 * crack + body + 1.1 * thump + tail, 2.2)
    return reverb(x, 0.6, 0.18, seed)


def shotgun(seed):
    r = np.random.default_rng(seed)
    d = 1.0
    crack = fft_filter(noise(d, seed), hp=1200) * expenv(d, 0.012)
    body = fft_filter(noise(d, seed + 1), lp=2200 * r.uniform(0.9, 1.1), hp=80) * expenv(d, 0.09)
    thump = sine(sweep(120 * r.uniform(0.9, 1.1), 38, 0.14, d), d) * expenv(d, 0.13) * 1.4
    tail = fft_filter(noise(d, seed + 2), lp=800) * expenv(d, 0.32) * 0.5
    x = drive(crack + body + thump + tail, 2.8)
    return reverb(x, 0.9, 0.22, seed)


def weapon_switch(seed):
    d = 0.28
    t = T(d)
    swish_env = np.where(t < 0.13, np.sin(np.pi * np.clip(t / 0.13, 0, 1)) ** 2, 0)
    swish = tv_bandpass(noise(d, seed), sweep(700, 2000, 0.12, d), sweep(1800, 6000, 0.12, d)) * swish_env
    click = fft_filter(noise(d, seed + 1), hp=3000) * expenv(d, 0.003, delay=0.15)
    tick = sine(2600, d) * expenv(d, 0.01, delay=0.15) * 0.3
    return reverb(swish * 1.5 + click + tick, 0.4, 0.12, seed)


def card_depleted(seed):
    d = 0.7
    r = np.random.default_rng(seed)
    swoosh = tv_bandpass(noise(d, seed), sweep(1200, 200, 0.4, d), sweep(5000, 700, 0.4, d))
    swoosh *= expenv(d, 0.22, attack=0.01)
    tone = sine(sweep(900, 180, 0.35, d), d) * expenv(d, 0.18) * 0.35
    sparks = (r.random(int(d * SR)) < 0.003) * r.uniform(-1, 1, int(d * SR))
    sparks = fft_filter(sparks, lp=5000, hp=800) * expenv(d, 0.25) * 4
    return reverb(swoosh * 2 + tone + sparks, 0.5, 0.2, seed)


def enemy_hurt(seed):
    r = np.random.default_rng(seed)
    d = 0.3
    f = r.uniform(160, 230)
    thud = sine(sweep(f, f * 0.45, 0.08, d), d) * expenv(d, 0.06)
    squish = bp(noise(d, seed), r.uniform(700, 1300), 1.5) * expenv(d, 0.035) * 1.5
    x = drive(thud + squish, 2.0)
    return reverb(x, 0.3, 0.12, seed)


def enemy_death(seed):
    r = np.random.default_rng(seed)
    d = 1.0
    t = T(d)
    f = sweep(r.uniform(150, 200), 45, 0.7, d) * (1 + 0.06 * np.sin(2 * np.pi * 28 * t))
    growl = fft_filter(additive(f, d, "saw", 30), lp=1400) * expenv(d, 0.3, attack=0.01)
    burst = bp(noise(d, seed), 900, 1.0) * expenv(d, 0.08)
    thud = sine(sweep(110, 40, 0.1, d), d) * expenv(d, 0.1)
    x = drive(growl + burst + thud, 1.8)
    return reverb(x, 0.8, 0.2, seed)


def enemy_attack(seed):
    r = np.random.default_rng(seed)
    d = 0.4
    t = T(d)
    peak = 0.15
    hi = np.where(t < peak, 800 * (4500 / 800) ** (t / peak), 4500 * (1200 / 4500) ** np.clip((t - peak) / 0.2, 0, 1))
    env = np.where(t < 0.3, np.sin(np.pi * np.clip(t / 0.3, 0, 1)) ** 2, 0)
    whoosh = tv_bandpass(noise(d, seed), hi * 0.3, hi) * env * 2.5
    f0 = r.uniform(120, 160)
    grunt = fft_filter(additive(sweep(f0, f0 * 0.75, 0.15, d), d, "saw", 20), lp=900) * expenv(d, 0.08, attack=0.02) * 0.35
    return reverb(whoosh + grunt, 0.4, 0.12, seed)


def player_hurt(seed):
    r = np.random.default_rng(seed)
    d = 0.5
    thud = sine(sweep(130, 48, 0.1, d), d) * expenv(d, 0.09) * 1.2
    hit = fft_filter(noise(d, seed), lp=1800) * expenv(d, 0.05)
    k = r.uniform(0.95, 1.05)
    sting = fft_filter(additive(220 * k, d, "saw", 20) + additive(233 * k, d, "saw", 20), lp=1500) * expenv(d, 0.12) * 0.35
    x = drive(thud + hit + sting, 2.0)
    return reverb(x, 0.5, 0.15, seed)


def player_death(seed):
    d = 2.4
    t = T(d)
    bend = sweep(1, 0.5, 1.6, d)
    chord = np.zeros(int(d * SR))
    for m in (57, 60, 64):  # La menor
        f = 440 * 2 ** ((m - 69) / 12)
        for det in (0.997, 1.003):
            chord += additive(f * det * bend, d, "saw", 25)
    chord = fft_filter(chord, lp=1600) * np.clip(1 - t / 2.0, 0, 1) * np.clip(t / 0.02, 0, 1)
    thud = sine(sweep(100, 35, 0.2, d), d) * expenv(d, 0.2) * 3
    x = drive(chord * 0.3 + thud, 1.5)
    return reverb(x, 1.6, 0.35, seed)


def bell(f, d, tau, delay=0.0, metallic=0.0):
    env = expenv(d, tau, attack=0.004, delay=delay)
    return (sine(f, d) + 0.3 * sine(2 * f, d) + metallic * sine(2.76 * f, d)) * env


def player_heal(seed):
    d = 1.2
    x = np.zeros(int(d * SR))
    for i, f in enumerate((523.25, 659.25, 783.99, 1046.5)):
        x += bell(f, d, 0.25, delay=i * 0.07)
    t = T(d)
    shimmer = (sine(2093, d) + sine(2637, d)) * expenv(d, 0.3, attack=0.1) * (0.6 + 0.4 * np.sin(2 * np.pi * 9 * t)) * 0.15
    return reverb(x + shimmer, 1.0, 0.3, seed)


def player_jump(seed):
    d = 0.25
    t = T(d)
    env = np.where(t < 0.18, np.sin(np.pi * np.clip(t / 0.18, 0, 1)) ** 2, 0)
    whoosh = tv_bandpass(noise(d, seed), sweep(300, 900, 0.15, d), sweep(800, 3000, 0.15, d)) * env * 2.5
    tick = fft_filter(noise(d, seed + 1), lp=1500) * expenv(d, 0.01) * 0.4
    return whoosh + tick


def player_land(seed):
    d = 0.3
    thud = sine(sweep(95, 42, 0.08, d), d) * expenv(d, 0.07)
    dust = fft_filter(noise(d, seed), lp=700) * expenv(d, 0.045) * 0.9
    gravel = bp(noise(d, seed + 1), 2500, 1.0) * expenv(d, 0.02) * 0.25
    return drive(thud + dust + gravel, 1.5)


def footstep(seed):
    r = np.random.default_rng(seed)
    d = 0.18
    body = fft_filter(noise(d, seed), lp=r.uniform(600, 1100)) * expenv(d, r.uniform(0.018, 0.03))
    heel = fft_filter(noise(d, seed + 1), hp=2500) * expenv(d, 0.004, delay=r.uniform(0, 0.01)) * 0.25
    low = sine(r.uniform(70, 95), d) * expenv(d, 0.02) * 0.6
    scuff = bp(noise(d, seed + 2), 3000, 1.0) * expenv(d, 0.012, delay=0.03) * 0.15
    return body + heel + low + scuff


def brass(freqs, d, start, length):
    t = T(d) - start
    env = np.clip(t / 0.05, 0, 1) * np.where(t < length, 0.85 + 0.15 * np.exp(-np.maximum(t, 0) / 0.1),
                                            0.85 * np.exp(-np.maximum(t - length, 0) / 0.08))
    env *= t >= 0
    vib = 1 + 0.004 * np.sin(2 * np.pi * 5 * T(d)) * np.clip((t - 0.2) / 0.2, 0, 1)
    x = np.zeros(int(d * SR))
    for f in freqs:
        for det in (0.996, 1.0, 1.004):
            x += additive(f * det * vib, d, "saw", 30)
    return fft_filter(x, lp=1800) * env


def wave_start(seed):
    d = 2.2
    x = brass((146.83, 220.0), d, 0.0, 0.42) + brass((220.0, 293.66), d, 0.55, 0.9)
    boom = sine(sweep(80, 35, 0.2, d), d) * expenv(d, 0.25) * 4
    boom2 = np.roll(boom, int(0.55 * SR))
    x = drive(x * 0.15 + boom + boom2, 1.4)
    return reverb(x, 1.4, 0.3, seed)


def wave_complete(seed):
    d = 2.0
    x = np.zeros(int(d * SR))
    for i, f in enumerate((392.0, 523.25, 659.25, 783.99)):
        x += bell(f, d, 0.12, delay=i * 0.09)
    for f in (523.25, 659.25, 783.99, 1046.5):
        x += bell(f, d, 0.5, delay=0.38) * 0.7
    return reverb(x, 1.2, 0.3, seed)


def shop_open(seed):
    d = 0.7
    return reverb(bell(659.25, d, 0.15, metallic=0.4) + bell(987.77, d, 0.25, delay=0.08, metallic=0.4), 0.6, 0.25, seed)


def shop_close(seed):
    d = 0.7
    return reverb(bell(987.77, d, 0.15, metallic=0.4) + bell(659.25, d, 0.25, delay=0.08, metallic=0.4), 0.6, 0.25, seed)


def coin(d, notes, seed, tail=0.35):
    x = np.zeros(int(d * SR))
    for i, (f, at) in enumerate(notes):
        tau = 0.05 if i < len(notes) - 1 else tail
        x += fft_filter(additive(f, d, "square", 9), lp=6000) * expenv(d, tau, attack=0.002, delay=at)
        x += sine(2.76 * f, d) * expenv(d, 0.08, delay=at) * 0.2
    return reverb(x, 0.7, 0.2, seed)


def purchase_success(seed):
    return coin(0.9, [(987.77, 0.0), (1318.5, 0.07)], seed)


def purchase_fail(seed):
    d = 0.5
    x = np.zeros(int(d * SR))
    for at in (0.0, 0.17):
        t = T(d) - at
        env = (t >= 0) * np.clip(t / 0.005, 0, 1) * np.where(t < 0.12, 1, np.exp(-np.maximum(t - 0.12, 0) / 0.02))
        x += fft_filter(additive(110, d, "square", 15) + additive(116.5, d, "square", 15), lp=1200) * env
    return reverb(x, 0.3, 0.1, seed)


def coins_gained(seed):
    return coin(0.45, [(1318.5, 0.0), (1975.5, 0.05)], seed, tail=0.12)


def button_hover(seed):
    d = 0.06
    return sine(1600, d) * expenv(d, 0.012) * 0.6 + fft_filter(noise(d, seed), hp=4000) * expenv(d, 0.002) * 0.2


def button_click(seed):
    d = 0.12
    return fft_filter(noise(d, seed), hp=2500) * expenv(d, 0.003) * 0.5 + sine(sweep(900, 700, 0.03, d), d) * expenv(d, 0.03)


def metal_click(d, at, seed, bright=3000.0, ring=2400.0, level=1.0):
    """Chasquido metálico corto: golpe de ruido agudo con una pequeña resonancia."""
    click = fft_filter(noise(d, seed), hp=bright) * expenv(d, 0.004, delay=at)
    body = fft_filter(noise(d, seed + 1), lp=2500, hp=300) * expenv(d, 0.015, delay=at) * 0.6
    tone = (sine(ring, d) + 0.5 * sine(ring * 1.53, d)) * expenv(d, 0.03, delay=at) * 0.25
    return (click + body + tone) * level


def reload_start(seed):
    """Soltar el cargador: clic del retén, roce al salir y golpe seco."""
    d = 0.6
    x = metal_click(d, 0.0, seed, ring=2800)
    t = T(d)
    slide_env = np.where((t > 0.06) & (t < 0.26), np.sin(np.pi * np.clip((t - 0.06) / 0.2, 0, 1)) ** 2, 0)
    scrape = tv_bandpass(noise(d, seed + 5), sweep(1400, 900, 0.3, d), sweep(4200, 2600, 0.3, d)) * slide_env * 1.2
    x += scrape + metal_click(d, 0.28, seed + 9, bright=1500, ring=900, level=0.6)
    return reverb(x, 0.35, 0.1, seed)


def reload_shell(seed):
    """Meter un cartucho: roce corto y clic de encaje."""
    d = 0.3
    t = T(d)
    env = np.where(t < 0.07, np.sin(np.pi * np.clip(t / 0.07, 0, 1)) ** 2, 0)
    push = tv_bandpass(noise(d, seed), sweep(900, 1500, 0.07, d), sweep(2600, 4000, 0.07, d)) * env
    x = push + metal_click(d, 0.075, seed + 3, ring=2100, level=0.9)
    return reverb(x, 0.3, 0.1, seed)


def reload_end(seed):
    """Meter el cargador y montar el arma: clac, y corredera atrás y adelante (chk-chak)."""
    d = 0.8
    x = metal_click(d, 0.0, seed, bright=1800, ring=1200, level=1.0)
    x += fft_filter(noise(d, seed + 2), lp=900) * expenv(d, 0.03) * 0.8      # Golpe del cargador
    x += metal_click(d, 0.2, seed + 4, ring=2600, level=0.8)                 # Corredera atrás
    x += metal_click(d, 0.3, seed + 6, bright=2200, ring=1800, level=1.1)   # Corredera adelante
    return reverb(x, 0.4, 0.12, seed)


# Nombre del SoundData -> (función, número de variaciones)
SFX = {
    "SFX_PistolShot": (pistol, 3),
    "SFX_ShotgunShot": (shotgun, 2),
    "SFX_WeaponSwitch": (weapon_switch, 1),
    "SFX_CardDepleted": (card_depleted, 1),
    "SFX_ReloadStart": (reload_start, 1),
    "SFX_ReloadShell": (reload_shell, 2),
    "SFX_ReloadEnd": (reload_end, 1),
    "SFX_EnemyHurt": (enemy_hurt, 3),
    "SFX_EnemyDeath": (enemy_death, 2),
    "SFX_EnemyAttack": (enemy_attack, 2),
    "SFX_PlayerHurt": (player_hurt, 2),
    "SFX_PlayerDeath": (player_death, 1),
    "SFX_PlayerHeal": (player_heal, 1),
    "SFX_PlayerJump": (player_jump, 1),
    "SFX_PlayerLand": (player_land, 1),
    "SFX_PlayerFootstep": (footstep, 4),
    "SFX_WaveStart": (wave_start, 1),
    "SFX_WaveComplete": (wave_complete, 1),
    "UI_ShopOpen": (shop_open, 1),
    "UI_ShopClose": (shop_close, 1),
    "UI_PurchaseSuccess": (purchase_success, 1),
    "UI_PurchaseFail": (purchase_fail, 1),
    "UI_CoinsGained": (coins_gained, 1),
    "UI_ButtonHover": (button_hover, 1),
    "UI_ButtonClick": (button_click, 1),
}


# ============================================================ música

def midi(m):
    return 440.0 * 2 ** ((m - 69) / 12)


@lru_cache(maxsize=None)
def kick():
    d = 0.4
    x = sine(sweep(140, 45, 0.06, d), d) * expenv(d, 0.18) + fft_filter(noise(d, 11), hp=3000) * expenv(d, 0.003) * 0.3
    return drive(x, 1.5)


@lru_cache(maxsize=None)
def snare():
    d = 0.3
    return bp(noise(d, 12), 2000, 0.7) * expenv(d, 0.11) + sine(190, d) * expenv(d, 0.04) * 0.5 \
        + fft_filter(noise(d, 13), hp=5000) * expenv(d, 0.05) * 0.3


@lru_cache(maxsize=None)
def hat(open_hat=False):
    d = 0.3
    return fft_filter(noise(d, 14), hp=7000) * expenv(d, 0.12 if open_hat else 0.025)


@lru_cache(maxsize=None)
def bass(m, dur, soft=False):
    d = dur + 0.05
    t = T(d)
    env = np.clip(t / 0.005, 0, 1) * np.where(t < dur, 1, np.exp(-(t - dur) / 0.015))
    x = additive(midi(m), d, "saw", 4 if soft else 20)
    x = fft_filter(x, lp=500 if soft else 900)
    return drive(x * env, 1.2 if soft else 1.6)


@lru_cache(maxsize=None)
def pad(notes, dur):
    rel = 0.8
    d = dur + rel
    t = T(d)
    env = np.clip(t / 0.5, 0, 1) * np.where(t < dur, 1, np.exp(-(t - dur) / (rel / 4)))
    x = np.zeros(int(d * SR))
    for m in notes:
        for det in (0.997, 1.003):
            x += additive(midi(m) * det, d, "saw", 12)
    return fft_filter(x, lp=1400) * env / len(notes)


@lru_cache(maxsize=None)
def pluck(m, kind="square"):
    d = 0.5
    if kind == "bell":
        return bell(midi(m), d, 0.35)
    x = additive(midi(m), d, "square", 15)
    return fft_filter(x, lp=2600) * expenv(d, 0.12, attack=0.002)


class Song:
    """Secuenciador sencillo en semicorcheas. Todo lo que pasa del final vuelve al principio,
    así el bucle enlaza sin cortes."""

    def __init__(self, bpm, bars):
        self.step = 60 / bpm / 4
        self.n = int(round(bars * 16 * self.step * SR))
        self.dry = np.zeros((2, self.n))
        self.send = np.zeros((2, self.n))

    def add(self, sig, step, gain=1.0, pan=0.0, rev=0.2):
        start = int(round(step * self.step * SR)) % self.n
        gl, gr = np.cos((pan + 1) * np.pi / 4) * gain, np.sin((pan + 1) * np.pi / 4) * gain
        for ch, g in ((0, gl), (1, gr)):
            self._mix(self.dry[ch], start, sig * g)
            if rev > 0:
                self._mix(self.send[ch], start, sig * g * rev)

    def _mix(self, buf, start, sig):
        pos = 0
        while pos < len(sig):
            i = (start + pos) % self.n
            count = min(len(sig) - pos, self.n - i)
            buf[i:i + count] += sig[pos:pos + count]
            pos += count

    def render(self, decay=1.6):
        out = self.dry.copy()
        for ch in range(2):
            ir = np.zeros(self.n)
            r = make_ir(decay, 100 + ch, damp=5000)
            ir[int(0.02 * SR): int(0.02 * SR) + len(r)] = r[: self.n - int(0.02 * SR)]
            wet = np.fft.irfft(np.fft.rfft(self.send[ch]) * np.fft.rfft(ir), self.n)  # Convolución circular
            out[ch] += wet * 0.5
        out = drive(out / (np.max(np.abs(out)) + 1e-9) * 1.1, 1.2)
        return (out / np.max(np.abs(out)) * 0.89).T


def chord_tones(root, quality):
    intervals = {"m": (0, 3, 7), "M": (0, 4, 7), "m7": (0, 3, 7, 10), "M7": (0, 4, 7, 11), "sus2": (0, 2, 7, 14)}
    return tuple(root + i for i in intervals[quality])


def combat_music():
    # 140 BPM, re menor. 8 compases de base y 8 más con arpegio
    song = Song(140, 16)
    prog = [(38, "m"), (34, "M"), (36, "M"), (33, "m")]  # Dm Bb C Am (2 compases cada uno)
    bass_pat = [0, 0, 12, 0, 0, 12, 10, 7]
    for bar in range(16):
        root, q = prog[(bar // 2) % 4]
        b0 = bar * 16
        for beat in range(4):
            song.add(kick(), b0 + beat * 4, 0.9, rev=0.05)
        if bar % 2 == 1:
            song.add(kick(), b0 + 10, 0.6, rev=0.05)
        for s in (4, 12):
            song.add(snare(), b0 + s, 0.55, rev=0.25)
        if bar == 15:
            for s in (13, 14, 15):
                song.add(snare(), b0 + s, 0.35, rev=0.25)
        for s in range(0, 16, 2):
            song.add(hat(), b0 + s, 0.22, pan=0.3, rev=0.05)
            if bar >= 8:
                song.add(hat(), b0 + s + 1, 0.12, pan=0.3, rev=0.05)
        if bar % 4 == 3:
            song.add(hat(True), b0 + 14, 0.18, pan=0.3)
        for i, off in enumerate(bass_pat):
            song.add(bass(root + off, song.step * 1.8), b0 + i * 2, 0.45, rev=0.0)
        if bar % 2 == 0:
            song.add(pad(chord_tones(root + 24, q), song.step * 32), b0, 0.35, rev=0.5)
        if bar >= 8:
            tones = chord_tones(root + 36, q)
            seq = list(tones) + [tones[0] + 12] + list(reversed(tones))[:-1] + [tones[0] + 12]
            for s in range(16):
                song.add(pluck(seq[s % len(seq)]), b0 + s, 0.16, pan=-0.35 if s % 2 else 0.35, rev=0.35)
    return song.render(1.4)


def rest_music():
    # 90 BPM, tranquila: acordes largos, bajo suave y campanitas
    song = Song(90, 16)
    prog = [(38, "m7"), (34, "M7"), (41, "M7"), (36, "sus2")]  # Dm7 Bbmaj7 Fmaj7 Csus2 (4 compases cada uno)
    bell_steps = (0, 3, 6, 8, 11, 14)
    for bar in range(16):
        root, q = prog[bar // 4]
        b0 = bar * 16
        if bar % 4 == 0:
            song.add(pad(chord_tones(root + 24, q), song.step * 64), b0, 0.5, rev=0.6)
        song.add(bass(root, song.step * 15, soft=True), b0, 0.45, rev=0.05)
        song.add(kick(), b0, 0.35, rev=0.1)
        song.add(kick(), b0 + 10, 0.2, rev=0.1)
        for s in range(0, 16, 2):
            song.add(hat(), b0 + s, 0.08, pan=0.4, rev=0.2)
        tones = chord_tones(root + 36, q)
        for i, s in enumerate(bell_steps):
            song.add(pluck(tones[(i + bar) % len(tones)], "bell"), b0 + s, 0.13, pan=-0.4 if i % 2 else 0.4, rev=0.6)
    return song.render(2.2)


def menu_music():
    # 100 BPM, la menor: más relajada que el combate pero con ritmo
    song = Song(100, 16)
    prog = [(33, "m"), (29, "M"), (36, "M"), (31, "M")]  # Am F C G (2 compases cada uno)
    for bar in range(16):
        root, q = prog[(bar // 2) % 4]
        b0 = bar * 16
        song.add(kick(), b0, 0.75, rev=0.1)
        song.add(kick(), b0 + 8, 0.6, rev=0.1)
        song.add(snare(), b0 + 12, 0.4, rev=0.35)
        for s in range(0, 16, 2):
            song.add(hat(), b0 + s, 0.14, pan=0.3, rev=0.1)
        for s, off in ((0, 0), (6, 0), (8, 12), (14, 7)):
            song.add(bass(root + off, song.step * 1.8), b0 + s, 0.4, rev=0.0)
        if bar % 2 == 0:
            song.add(pad(chord_tones(root + 36, q), song.step * 32), b0, 0.4, rev=0.5)
        tones = chord_tones(root + 48, q)
        for i, s in enumerate(range(0, 16, 2)):
            song.add(pluck(tones[i % 3] + (12 if i == 3 or i == 7 else 0)), b0 + s, 0.13, pan=-0.3 if i % 2 else 0.3, rev=0.4)
    return song.render(1.8)


MUSIC = {
    "combatMusic": ("Music_Combat", combat_music),
    "restMusic": ("Music_Rest", rest_music),
    "menuMusic": ("Music_Menu", menu_music),
}


# ============================================================ Unity: .meta y asignaciones

def write_meta(path, streaming):
    """Crea el .meta (o conserva el GUID del que ya existe) y devuelve el GUID."""
    meta = path + ".meta"
    if os.path.exists(meta):
        with open(meta, encoding="utf-8") as f:
            m = re.search(r"^guid: ([0-9a-f]{32})", f.read(), re.M)
        if m:
            return m.group(1)
    guid = uuid.uuid4().hex
    with open(meta, "w", encoding="utf-8", newline="\n") as f:
        f.write(f"""fileFormatVersion: 2
guid: {guid}
AudioImporter:
  externalObjects: {{}}
  serializedVersion: 7
  defaultSettings:
    serializedVersion: 2
    loadType: {2 if streaming else 0}
    sampleRateSetting: 0
    sampleRateOverride: 44100
    compressionFormat: 1
    quality: {0.7 if streaming else 1}
    conversionMode: 0
    preloadAudioData: {0 if streaming else 1}
  platformSettingOverrides: {{}}
  forceToMono: 0
  normalize: 1
  loadInBackground: {1 if streaming else 0}
  ambisonic: 0
  3D: 1
  userData:
  assetBundleName:
  assetBundleVariant:
""")
    return guid


def clip_ref(guid):
    return f"{{fileID: 8300000, guid: {guid}, type: 3}}"


def assign_sound_data(name, guids):
    path = os.path.join(SOUNDDATA_DIR, name + ".asset")
    if not os.path.exists(path):
        print(f"  ! No existe {name}.asset (ejecuta antes Tools > DeckedGun > Audio > Configurar audio)")
        return
    with open(path, encoding="utf-8") as f:
        text = f.read()
    clips = "  clips:\n" + "".join(f"  - {clip_ref(g)}\n" for g in guids)
    text = re.sub(r"^  clips:.*?(?=^  category:)", clips, text, flags=re.M | re.S)
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def assign_music(field, guid):
    with open(CONFIG_PATH, encoding="utf-8") as f:
        text = f.read()
    text = re.sub(rf"^  {field}: .*$", f"  {field}: {clip_ref(guid)}", text, flags=re.M)
    with open(CONFIG_PATH, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)


def main():
    os.makedirs(SFX_DIR, exist_ok=True)
    os.makedirs(MUSIC_DIR, exist_ok=True)

    # Opcional: nombres a generar después de la ruta del proyecto (por ejemplo SFX_ReloadEnd).
    # Sin nombres se genera todo
    only = set(sys.argv[2:])

    for name, (fn, variations) in SFX.items():
        if only and name not in only:
            continue
        guids = []
        for v in range(variations):
            x = finish(fn(1000 + v * 17))
            path = os.path.join(SFX_DIR, f"{name}_{v + 1:02d}.wav")
            sf.write(path, x.astype(np.float32), SR, subtype="PCM_16")
            guids.append(write_meta(path, streaming=False))
        assign_sound_data(name, guids)
        print(f"  {name}: {variations} clip(s)")

    for field, (name, fn) in MUSIC.items():
        if only and name not in only:
            continue
        x = fn()
        path = os.path.join(MUSIC_DIR, name + ".ogg")
        # Por bloques: libsndfile desborda la pila en Windows si recibe todo el OGG de golpe
        with sf.SoundFile(path, "w", SR, channels=x.shape[1], format="OGG", subtype="VORBIS") as f:
            for i in range(0, len(x), 4096):
                f.write(x[i:i + 4096].astype(np.float32))
        assign_music(field, write_meta(path, streaming=True))
        print(f"  {name}: {len(x) / SR:.1f} s")

    print("Listo. Vuelve a la ventana de Unity para que importe los sonidos.")


if __name__ == "__main__":
    main()
