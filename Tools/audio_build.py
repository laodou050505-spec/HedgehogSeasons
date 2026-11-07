# 音效：裁首尾静音、归一化、转单声道；环境声：频域合成无缝循环
import sys, os, struct, numpy as np
sys.path.insert(0, '/tmp/siji/tools')
from audio_stats import load
SR = 44100; OUT = '/tmp/siji/audio_out'
for d in ['SFX', 'Amb', 'Music']: os.makedirs(f'{OUT}/{d}', exist_ok=True)

def save(p, a):
    a = np.atleast_2d(a.T).T if a.ndim == 1 else a
    if a.ndim == 1: a = a[:, None]
    ch = a.shape[1]; d = (np.clip(a, -1, 1) * 32767).astype('<i2').tobytes()
    with open(p, 'wb') as f:
        f.write(b'RIFF' + struct.pack('<I', 36 + len(d)) + b'WAVEfmt ' + struct.pack('<IHHIIHH', 16, 1, ch, SR, SR * ch * 2, ch * 2, 16) + b'data' + struct.pack('<I', len(d)) + d)

# ───── 音效 ─────
SFX = ['ui_hover','ui_press','ui_press_big','ui_tick','cloth','reward','reward_soft','complete','nope','season_magic','shimmer','ice_chime','crank',
       'bird_1','bird_2','bird_3','bird_4','rustle_dry_1','rustle_grass','thunder','gust_1','gust_2','wings_1','wings_2','honk','bee','splash',
       'water_whoosh_1','water_whoosh_2','splash_big','plop','boing_1','boing_2','boing_3','wood_soft_1','wood_soft_2','wood_hit_1','wood_hit_2',
       'wood_snap','glass_1','glass_2','jar_plop','step_grass_1','step_grass_2','step_snow_1','step_snow_2','thud_1','thud_2',
       'squeak_1','squeak_2','squeak_3','squeak_4','squeak_toy']
for n in SFX:
    a, sr = load(f'/tmp/siji/audio_wav/{n}.wav'); m = a.mean(axis=1)
    pk = np.abs(m).max() + 1e-9
    idx = np.where(np.abs(m) > pk * 0.01)[0]
    s0 = max(0, idx[0] - int(0.004 * SR)); s1 = min(len(m), idx[-1] + int(0.03 * SR))
    m = m[s0:s1]
    fi = min(len(m) // 4, int(0.003 * SR)); fo = min(len(m) // 3, int(0.02 * SR))
    m[:fi] *= np.linspace(0, 1, fi); m[-fo:] *= np.linspace(1, 0, fo)
    m = m / (np.abs(m).max() + 1e-9) * 0.89
    save(f'{OUT}/SFX/{n}.wav', m)

# ───── 环境声（频域合成 → 天然无缝） ─────
rng = np.random.default_rng(7)
def noise(N, shape):                # shape(f) → 幅度
    f = np.fft.rfftfreq(N, 1 / SR); mag = shape(np.maximum(f, 1))
    ph = rng.uniform(0, 2 * np.pi, len(f)); X = mag * np.exp(1j * ph); X[0] = 0
    x = np.fft.irfft(X, N); return x / (np.abs(x).max() + 1e-9)
def env(N, parts):                   # 周期包络：整数圈的正弦叠加
    t = np.arange(N) / N; e = np.ones(N)
    for k, amp, ph in parts: e += amp * np.sin(2 * np.pi * k * t + ph)
    return e / e.max()
def band(lo, hi, tilt=1.0):
    return lambda f: (1 / f ** (0.5 * tilt)) * (1 / (1 + (lo / f) ** 4)) * (1 / (1 + (f / hi) ** 4))
def stereo(N, shape, e):
    return np.stack([noise(N, shape) * e, noise(N, shape) * e], 1)
def norm(x, peak=0.7): return x / (np.abs(x).max() + 1e-9) * peak

N = SR * 24
# 春夏：柔和的风底
save(f'{OUT}/Amb/amb_breeze.wav', norm(stereo(N, band(60, 700, 1.4), env(N, [(1, .25, 0), (3, .12, 1), (7, .06, 2)])), 0.55))
# 秋：干一点、带阵风的风（叶子声由运行时随机叠加）
save(f'{OUT}/Amb/amb_autumn.wav', norm(stereo(N, band(150, 2200, 1.1), env(N, [(2, .35, 0), (5, .18, 2), (9, .08, 1)])), 0.6))
# 冬：冷、空的风（高频嘶声 + 低低的呼号）
w = stereo(N, band(700, 5200, 0.6), env(N, [(1, .3, 0), (4, .15, 3)])) * 0.6
howl = noise(N, lambda f: np.exp(-((f - 380) / 60) ** 2) + 0.6 * np.exp(-((f - 520) / 50) ** 2))
howl = howl * env(N, [(2, .6, 1), (3, .3, 0)]) * 0.5
save(f'{OUT}/Amb/amb_winter.wav', norm(w + howl[:, None], 0.5))
# 夏：蟋蟀（几只，不同节奏、不同远近、左右分开）
t = np.arange(N) / SR; cr = np.zeros((N, 2))
for k, (fc, rate, chirps, vol, pan) in enumerate([(4700, 1.25, 3, 1.0, 0.25), (4420, 0.8, 4, 0.6, 0.8), (5100, 1.6, 2, 0.4, 0.5), (4550, 0.55, 5, 0.35, 0.1)]):
    period = N / round(24 * rate); x = np.zeros(N)
    for g in range(round(24 * rate)):
        st = int(g * period + rng.uniform(0, period * 0.3))
        for c in range(chirps):
            s = st + int(c * 0.045 * SR); L = int(0.028 * SR)
            ii = (np.arange(L) + s) % N
            x[ii] += np.sin(2 * np.pi * fc * np.arange(L) / SR) * np.sin(np.pi * np.arange(L) / L) ** 2
    cr[:, 0] += x * vol * (1 - pan); cr[:, 1] += x * vol * pan
cr += stereo(N, band(60, 700, 1.4), env(N, [(1, .25, 0), (3, .12, 1)])) * 0.25
save(f'{OUT}/Amb/amb_summer.wav', norm(cr, 0.5))

# 溪流（单声道，挂在河上做空间声）：带通噪声 + 快速起伏 + 小气泡
Ns = SR * 12
x = noise(Ns, band(250, 5000, 0.9)) * (0.75 + 0.25 * noise(Ns, lambda f: np.exp(-f / 6)) )
for _ in range(110):
    s = rng.integers(0, Ns); L = int(rng.uniform(0.02, 0.06) * SR); f0 = rng.uniform(500, 1400)
    tt = np.arange(L) / SR; fr = f0 * (1 + 1.8 * tt / (L / SR))
    b = np.sin(2 * np.pi * np.cumsum(fr) / SR) * np.exp(-tt * rng.uniform(40, 90)) * rng.uniform(0.15, 0.45)
    x[(np.arange(L) + s) % Ns] += b
save(f'{OUT}/Amb/loop_stream.wav', norm(x, 0.8))
# 瀑布：更宽更厚的噪声 + 低频轰鸣
x = noise(Ns, band(80, 7000, 0.7)) * 0.8 + noise(Ns, band(40, 300, 1.2)) * 0.5
save(f'{OUT}/Amb/loop_fall.wav', norm(x * env(Ns, [(3, .05, 0)]), 0.8))
# 蜂群：几只蜜蜂（锯齿波 + 颤音，频率取整保证循环）
Nb = SR * 6; t = np.arange(Nb) / SR; x = np.zeros(Nb)
for f0, vib, vr, amp in [(212, 9, 7, 1.0), (236, 7, 5, .7), (198, 11, 6, .6), (251, 6, 4, .45)]:
    f0 = round(f0 * 6) / 6; vr = round(vr * 6) / 6
    ph = 2 * np.pi * np.cumsum(f0 + vib * np.sin(2 * np.pi * vr * t)) / SR
    saw = sum(np.sin(k * ph) / k for k in range(1, 14))
    x += saw * amp * (0.7 + 0.3 * np.sin(2 * np.pi * round(rng.uniform(0.5, 1.5) * 6) / 6 * t))
X = np.fft.rfft(x); f = np.fft.rfftfreq(Nb, 1 / SR); X *= 1 / (1 + (f / 1800) ** 2); x = np.fft.irfft(X, Nb)
save(f'{OUT}/Amb/loop_bees.wav', norm(x, 0.7))
print('ok')
