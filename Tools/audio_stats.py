import sys, wave, glob, os, numpy as np
import struct
def load(p):
    b = open(p, 'rb').read(); i = 12; ch = sr = 0; data = None
    while i < len(b) - 8:
        cid = b[i:i+4]; sz = struct.unpack('<I', b[i+4:i+8])[0]
        if cid == b'fmt ': _, ch, sr = struct.unpack('<HHI', b[i+8:i+16])
        if cid == b'data': data = b[i+8:i+8+sz]
        i += 8 + sz + (sz & 1)
    a = np.frombuffer(data[:len(data)//(2*ch)*2*ch], dtype=np.int16).astype(np.float32) / 32768
    return a.reshape(-1, ch), sr
rows = []
for p in (sorted(glob.glob(sys.argv[1] + '/*.wav')) if __name__ == '__main__' else []):
    a, sr = load(p); m = a.mean(axis=1)
    dur = len(m) / sr; peak = np.abs(a).max() + 1e-9
    rms = np.sqrt((m ** 2).mean()) + 1e-9
    thr = peak * 0.02; idx = np.where(np.abs(m) > thr)[0]
    lead = idx[0] / sr if len(idx) else 0; tail = (len(m) - idx[-1]) / sr if len(idx) else 0
    # 频谱质心
    seg = m[:sr * 20]; sp = np.abs(np.fft.rfft(seg * np.hanning(len(seg)))); fr = np.fft.rfftfreq(len(seg), 1 / sr)
    cen = (sp * fr).sum() / (sp.sum() + 1e-9)
    print(f"{os.path.basename(p)[:-4]:16s} {a.shape[1]}ch {dur:7.2f}s peak {20*np.log10(peak):6.1f}dB rms {20*np.log10(rms):6.1f}dB lead {lead:5.2f} tail {tail:5.2f} cen {cen:6.0f}Hz")
