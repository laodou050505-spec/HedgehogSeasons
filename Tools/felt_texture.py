"""把 Tripo 生成的羊毛毡微距照片做成无缝的纤维贴图：python3 -I Tools/felt_texture.py <照片> <输出 png>
输出 RGBA：RG = 切线空间法线（由亮度当高度求导），B = 纤维高度/明暗（拉伸到 0~1），A = 255。
做无缝：原图与“平移半张”的自身按窗口函数交叉混合，接缝落在窗口为 0 的边上。"""
import sys
import numpy as np
from PIL import Image, ImageFilter

src, dst = sys.argv[1], sys.argv[2]
N = 1024
im = Image.open(src).convert('L').resize((N, N), Image.LANCZOS)
a = np.asarray(im, dtype=np.float32) / 255.0
# 去掉大尺度明暗（照片里的光照不均），只留纤维
low = np.asarray(im.filter(ImageFilter.GaussianBlur(48)), dtype=np.float32) / 255.0
a = a - low + low.mean()
# 无缝
y, x = np.mgrid[0:N, 0:N] / (N - 1)
w = (np.sin(np.pi * x) * np.sin(np.pi * y)) ** 0.8
b = np.roll(np.roll(a, N // 2, 0), N // 2, 1)
t = a * w + b * (1 - w)
# 拉伸对比（交叉混合会让对比变弱）
lo, hi = np.percentile(t, 1.5), np.percentile(t, 98.5)
h = np.clip((t - lo) / (hi - lo), 0, 1)
# 法线（循环边界的中心差分）
dx = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 3.0
dy = (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 3.0
n = np.stack([-dx, dy, np.ones_like(h)], -1)
n /= np.linalg.norm(n, axis=-1, keepdims=True)
out = np.zeros((N, N, 4), np.uint8)
out[..., 0] = ((n[..., 0] * 0.5 + 0.5) * 255).astype(np.uint8)
out[..., 1] = ((n[..., 1] * 0.5 + 0.5) * 255).astype(np.uint8)
out[..., 2] = (h * 255).astype(np.uint8)
out[..., 3] = 255
Image.fromarray(out, 'RGBA').save(dst)
# 预览：2x2 平铺看接缝
pv = Image.fromarray((h * 255).astype(np.uint8)).resize((512, 512))
tile = Image.new('L', (1024, 1024)); [tile.paste(pv, (i * 512, j * 512)) for i in range(2) for j in range(2)]
tile.save(dst.replace('.png', '_tilecheck.png'))
print('ok', dst)
