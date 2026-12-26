"""
Путь мастера — звуки двора (этап 10), синтез без чужих записей: ветер, шелест листвы, птицы.

Запуск: python ArtSource/Tools/make_ambient_audio.py   (нужен numpy)
Пишет 16-битные моно WAV в Assets/_Project/Audio/Ambient/:
  Wind_Loop.wav     40 с, бесшовная петля: низкий шум с медленными порывами
  Rustle_Loop.wav   40 с, бесшовная петля: высокий шум листвы, громче на порывах, с мелкой дрожью
  Bird_01..06.wav   щебет, трели, посвисты с лёгким эхом
Зерно генератора фиксировано — результат повторяется.
"""

import os
import wave

import numpy as np

SR = 44100
OUT = os.path.join(os.path.dirname(__file__), '..', '..', 'Assets', '_Project', 'Audio', 'Ambient')
rng = np.random.default_rng(10)


def save(name, x):
    os.makedirs(OUT, exist_ok=True)
    x = x / (np.max(np.abs(x)) + 1e-9) * 0.9
    data = (x * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name), 'wb') as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(SR)
        w.writeframes(data.tobytes())
    print('wrote', name, f'{len(x) / SR:.1f}s')


def band(x, lo, hi):
    """Полосовой фильтр через БПФ (петля остаётся бесшовной — фильтр круговой)."""
    spec = np.fft.rfft(x)
    f = np.fft.rfftfreq(len(x), 1 / SR)
    gain = np.clip((f - lo * 0.7) / (lo * 0.3 + 1e-9), 0, 1) * np.clip((hi * 1.3 - f) / (hi * 0.3), 0, 1)
    return np.fft.irfft(spec * gain, len(x))


def periodic_envelope(seconds, periods, seed):
    """Медленная огибающая порывов, период ровно seconds — петля без шва."""
    r = np.random.default_rng(seed)
    t = np.arange(int(seconds * SR)) / SR
    env = np.zeros_like(t)
    for k in periods:
        env += np.sin(2 * np.pi * k * t / seconds + r.uniform(0, 2 * np.pi)) / k ** 0.5
    env = (env - env.min()) / (env.max() - env.min())
    return t, env


def wind(seconds=40):
    n = int(seconds * SR)
    white = rng.standard_normal(n)
    low = band(white, 40, 900)
    _, env = periodic_envelope(seconds, [1, 2, 3, 5, 8], 1)
    whistle = band(white, 300, 700) * env ** 3 * 0.6  # на сильных порывах — свист
    return low * (0.35 + 0.65 * env) + whistle


def rustle(seconds=40):
    n = int(seconds * SR)
    white = rng.standard_normal(n)
    hiss = band(white, 1800, 7500)
    t, env = periodic_envelope(seconds, [1, 2, 3, 5, 8], 1)  # те же порывы, что у ветра
    flutter = np.abs(band(rng.standard_normal(n), 4, 18))     # дрожь листьев
    flutter = flutter / flutter.max()
    return hiss * (0.15 + 0.85 * env ** 1.5) * (0.5 + 0.5 * flutter)


def chirp(f0, f1, dur, harm=0.3, vib=0.0):
    t = np.arange(int(dur * SR)) / SR
    f = f0 + (f1 - f0) * (t / dur) ** 0.7 + vib * np.sin(2 * np.pi * 38 * t) * f0 * 0.04
    phase = 2 * np.pi * np.cumsum(f) / SR
    env = np.sin(np.pi * t / dur) ** 1.5
    return (np.sin(phase) + harm * np.sin(2 * phase)) * env


def bird(kind):
    parts = []
    if kind == 0:   # короткий щебет из 4–6 нот
        for _ in range(rng.integers(4, 7)):
            f0 = rng.uniform(3200, 4200)
            parts += [chirp(f0, f0 * rng.uniform(1.2, 1.5), rng.uniform(0.05, 0.09)), np.zeros(int(rng.uniform(0.04, 0.09) * SR))]
    elif kind == 1:  # трель
        parts.append(chirp(4200, 4600, 0.9, harm=0.2, vib=1.0))
    elif kind == 2:  # посвист вниз-вверх
        parts += [chirp(2600, 1900, 0.25), np.zeros(int(0.08 * SR)), chirp(1900, 2900, 0.3)]
    elif kind == 3:  # два высоких «тинь»
        for _ in range(2):
            parts += [chirp(5200, 4800, 0.07, harm=0.1), np.zeros(int(0.12 * SR))]
    elif kind == 4:  # серия ускоряющихся нот
        gap = 0.14
        for i in range(7):
            parts += [chirp(3600 + i * 80, 3000 + i * 60, 0.06), np.zeros(int(gap * SR))]
            gap *= 0.8
    else:            # мягкое воркование-свист
        parts += [chirp(1500, 1700, 0.35, harm=0.05), np.zeros(int(0.1 * SR)), chirp(1700, 1400, 0.45, harm=0.05)]
    x = np.concatenate(parts + [np.zeros(int(0.6 * SR))])
    # лёгкое эхо двора
    for delay, gain in ((0.11, 0.25), (0.23, 0.12), (0.37, 0.06)):
        d = int(delay * SR)
        x[d:] += x[:-d] * gain
    return x


save('Wind_Loop.wav', wind())
save('Rustle_Loop.wav', rustle())
for i in range(6):
    save(f'Bird_{i + 1:02d}.wav', bird(i))
