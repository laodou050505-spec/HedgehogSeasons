"""小刺猬“栗子”（Blender 里运行）：Blender -b -P Tools/blender_hedgehog.py -- <输出目录>

几何按 Unity 本地坐标写（x 右、y 上、z 前 = 脸朝向，米，脚底 y=0），导出 Hedgehog.fbx：
  Hog_Main    身体 + 脸 + 耳朵 + 眼睛 + 鼻头 + 腮红 + 嘴（多材质）
  Hog_Spines  毛毡刺（顶点色：刺根栗色、刺尖外侧蜜色）
  Hog_SpinesFuzz  同一套刺的低精度版，只用来画绒毛壳（Unity 里不单独显示）
  Hog_Leg_FL / FR / BL / BR   小短腿，物体原点在髋部（走路时绕本地 X 摆动）
  Hog_Main / Hog_Spines 带 blend shape：
    Curl   缩成球：刺滑到球面上，脸缩到前下方只露出小鼻吻（参考图 Hedgehog_Ball）
    Blink  闭眼：两颗豆豆眼压扁成一条缝
运行时只调权重即可连续卷起 / 展开，不需要骨骼。
材质 M_xxx 在 Unity 导入时映射到 Resources/Felt/xxx。每个部件都是封闭网格。
"""
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix, Quaternion, noise
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
os.makedirs(OUT, exist_ok=True)
TAU = math.tau
rng = random.Random(11)


def U(p):
    """Unity 坐标 → Blender 坐标（FBX 导出 -Z forward / Y up 的逆映射）"""
    return Vector((-p[0], -p[2], p[1]))


def srgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def lerp3(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def smooth(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


# ───────── 网格容器：基础形 + 若干 shape key（同拓扑），面带材质槽与角点颜色 ─────────
class Part:
    def __init__(self, name, mats):
        self.name, self.mats = name, mats
        self.v = []                  # 基础位置（Unity 坐标）
        self.keys = {}               # key 名 → 位置列表（缺省 = 基础位置）
        self.f, self.fm = [], []     # 面（顶点索引）与材质槽
        self.col = []                # 每个顶点的 sRGB 颜色

    def add(self, verts, faces, mat=0, color=(1, 1, 1), keys=None):
        """verts: 基础位置；keys: {名: 位置列表}；color: 单色或逐顶点列表"""
        o = len(self.v)
        self.v += [Vector(p) for p in verts]
        for k in set(self.keys) | set(keys or {}):
            if k not in self.keys: self.keys[k] = [Vector(p) for p in self.v[:o]]
            src = (keys or {}).get(k, verts)
            self.keys[k] += [Vector(p) for p in src]
        self.f += [[o + i for i in f] for f in faces]
        self.fm += [mat] * len(faces)
        self.col += color if isinstance(color, list) else [color] * len(verts)

    def build(self, origin=(0, 0, 0)):
        org = Vector(origin)
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([U(p - org) for p in self.v], [], self.f)
        me.update()
        for m in self.mats:
            me.materials.append(bpy.data.materials.get(m) or bpy.data.materials.new(m))
        for p, mi in zip(me.polygons, self.fm):
            p.material_index = mi; p.use_smooth = True
        ca = me.color_attributes.new('Col', 'BYTE_COLOR', 'POINT')
        for i, c in enumerate(self.col): ca.data[i].color_srgb = (c[0], c[1], c[2], c[3] if len(c) > 3 else 1)   # alpha = 绒毛遮罩
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        ob.location = U(org)
        # 法线朝外：按网格外向一致化
        bm = bmesh.new(); bm.from_mesh(me)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bd = sum(1 for e in bm.edges if not e.is_manifold)
        bm.to_mesh(me); bm.free()
        if bd: raise SystemExit(f'{self.name} 不封闭: {bd} 条非流形边')
        if self.keys:
            ob.shape_key_add(name='Basis', from_mix=False)
            for k, pts in self.keys.items():
                sk = ob.shape_key_add(name=k, from_mix=False)
                for i, p in enumerate(pts): sk.data[i].co = U(p - org)
        print('PART', self.name, len(self.v), 'verts', len(self.f), 'faces', list(self.keys))
        return ob


# ───────── 几何生成器（返回 verts, faces；局部坐标） ─────────
def sphere(seg=24, rings=14):
    """单位球：极点各一个顶点"""
    vs = [Vector((0, 1, 0))]
    for j in range(1, rings):
        th = math.pi * j / rings
        for i in range(seg):
            a = TAU * i / seg
            vs.append(Vector((math.sin(th) * math.cos(a), math.cos(th), math.sin(th) * math.sin(a))))
    vs.append(Vector((0, -1, 0)))
    fs = []
    for i in range(seg): fs.append([0, 1 + (i + 1) % seg, 1 + i])
    for j in range(rings - 2):
        a0, b0 = 1 + j * seg, 1 + (j + 1) * seg
        for i in range(seg):
            fs.append([a0 + i, a0 + (i + 1) % seg, b0 + (i + 1) % seg, b0 + i])
    last = len(vs) - 1; b = 1 + (rings - 2) * seg
    for i in range(seg): fs.append([b + i, b + (i + 1) % seg, last])
    return vs, fs


def resample(profile, k):
    """Catmull-Rom 把车削轮廓加密 k 倍：环更多，光照不再一圈圈分段"""
    P_ = [Vector(p) for p in profile]; n = len(P_); out = []
    for i in range(n - 1):
        p0, p1, p2, p3 = P_[max(i - 1, 0)], P_[i], P_[i + 1], P_[min(i + 2, n - 1)]
        for j in range(k):
            t = j / k; t2, t3 = t * t, t * t * t
            q = 0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3)
            out.append((p1.x, p1.y) if j == 0 else (max(2e-5, q.x), q.y))   # 原有点保持原样（两端 r=0 仍是极点）
    out.append(tuple(P_[-1]))
    return out


def lathe(profile, seg):
    """沿 +Z 车削：profile [(r, z)]，首尾 r=0；返回顶点与每个顶点的 (t 沿程比例, 角度)"""
    vs, meta, rings = [], [], []
    n = len(profile)
    for j, (r, z) in enumerate(profile):
        t = j / (n - 1)
        if r <= 1e-9:
            rings.append([len(vs)]); vs.append(Vector((0, 0, z))); meta.append((t, 0.0))
        else:
            ring = []
            for i in range(seg):
                a = TAU * i / seg
                ring.append(len(vs)); vs.append(Vector((math.cos(a) * r, math.sin(a) * r, z))); meta.append((t, a))
            rings.append(ring)
    fs = []
    for A, B in zip(rings[:-1], rings[1:]):
        if len(A) == 1:
            for i in range(seg): fs.append([A[0], B[(i + 1) % seg], B[i]])
        elif len(B) == 1:
            for i in range(seg): fs.append([A[i], A[(i + 1) % seg], B[0]])
        else:
            for i in range(seg): fs.append([A[i], A[(i + 1) % seg], B[(i + 1) % seg], B[i]])
    return vs, fs, meta


def tube(pts, r, seg=8):
    """沿折线扫圆截面，两端封顶"""
    P_ = [Vector(p) for p in pts]; n = len(P_)
    T = [(P_[min(i + 1, n - 1)] - P_[max(i - 1, 0)]).normalized() for i in range(n)]
    up = Vector((0, 1, 0)) if abs(T[0].y) < 0.9 else Vector((1, 0, 0))
    N = (up - T[0] * up.dot(T[0])).normalized()
    vs, rings = [], []
    for i in range(n):
        N = (N - T[i] * N.dot(T[i])).normalized(); B = T[i].cross(N)
        rr = r * (0.55 + 0.45 * math.sin(math.pi * i / (n - 1)))   # 两头细
        ring = []
        for k in range(seg):
            a = TAU * k / seg
            ring.append(len(vs)); vs.append(P_[i] + (N * math.cos(a) + B * math.sin(a)) * rr)
        rings.append(ring)
    fs = []
    for A, B in zip(rings[:-1], rings[1:]):
        for k in range(seg): fs.append([A[k], A[(k + 1) % seg], B[(k + 1) % seg], B[k]])
    c0 = len(vs); vs.append(P_[0] - T[0] * r * 0.5)
    c1 = len(vs); vs.append(P_[-1] + T[-1] * r * 0.5)
    for k in range(seg):
        fs.append([rings[0][(k + 1) % seg], rings[0][k], c0])
        fs.append([rings[-1][k], rings[-1][(k + 1) % seg], c1])
    return vs, fs


def frame(z_axis, hint=Vector((0, 1, 0))):
    """以 z_axis 为局部 Z 的正交基（列 = x, y, z）"""
    z = z_axis.normalized()
    h = hint if abs(hint.dot(z)) < 0.95 else Vector((1, 0, 0))
    x = h.cross(z).normalized(); y = z.cross(x)
    return Matrix((x, y, z)).transposed()


# ───────── 尺寸（Unity 坐标，米） ─────────
BODY_C = Vector((0, 0.0262, -0.004))
BODY_R = Vector((0.0255, 0.0232, 0.0255))   # 参考图：圆滚滚的高圆顶，不是长条
HEAD_C = Vector((0, 0.0238, 0.0145))   # 头往身体里收，脸贴在身体前面（不是一颗球挂在前面）     # 头的“中心”（射线投点、缩球变换都以它为准）
BALL_C = Vector((0, 0.0236, -0.002))
BALL_R = 0.0232
FACE_W = Vector((0, -0.36, 0.93)).normalized()   # 缩成球时脸露出的方向

# 参考图的栗色偏暖偏亮（红棕），刺尖是浅蜜色
CHESTNUT = srgb('#83472b')
CHESTNUT_D = srgb('#6f3a21')
CHESTNUT_L = srgb('#905434')
HONEY = srgb('#dfa159')
HONEY_L = srgb('#e9b678')


def body_dir_point(d):
    """身体椭球上方向 d（参数球单位向量）对应的表面点：下半略扁、屁股略大（梨形）"""
    k = 1 + 0.07 * max(0.0, -d.z)
    ry = BODY_R.y * (0.86 if d.y < 0 else 1.0)
    return BODY_C + Vector((d.x * BODY_R.x * k, d.y * ry * k, d.z * BODY_R.z))


def body_normal(d):
    p = body_dir_point(d)
    e = 1e-4
    # 数值法线：参数球上取两个切向
    t1 = d.cross(Vector((0, 1, 0)) if abs(d.y) < 0.9 else Vector((1, 0, 0))).normalized()
    t2 = d.cross(t1).normalized()
    a = body_dir_point((d + t1 * e).normalized()) - p
    b = body_dir_point((d + t2 * e).normalized()) - p
    n = a.cross(b).normalized()
    return n if n.dot(p - BODY_C) > 0 else -n


# ───────── 头（奶油色大脸 + 收尖的小鼻吻） ─────────
# 参考图的脸：圆鼓鼓的大脸蛋 + 短而钝的鼻吻（不是老鼠那样的尖嘴）
HEAD_PROFILE = [(0, 0.008), (0.0100, 0.0095), (0.0155, 0.0130), (0.0182, 0.0180), (0.0188, 0.0230), (0.0180, 0.0275),
                (0.0160, 0.0313), (0.0130, 0.0345), (0.0100, 0.0366), (0.0076, 0.0383), (0.0052, 0.0396), (0.0027, 0.0405), (0, 0.0409)]
FACE_CREAM = srgb('#f3dfc4')
FACE_SNOUT = srgb('#e9cba9')
BLUSH = srgb('#dc9478')
EAR_INNER = srgb('#dfa08a')
THREAD = srgb('#4a2a1c')


def head_shape(p):
    """车削坐标（沿 +Z）→ Unity：截面横向略宽、上下略扁，鼻吻沿程微微下垂"""
    z = p.z
    yc = HEAD_C.y - max(0.0, z - 0.024) * 0.16
    r = max(1e-9, math.hypot(p.x, p.y))
    # 下半张脸两侧鼓出来：肉嘟嘟的腮帮子
    cheek = 1 + 0.08 * max(0.0, -p.y / r) * math.exp(-((z - 0.026) / 0.008) ** 2)
    return Vector((p.x * 1.12 * cheek, yc + p.y * 0.95, z))


def face_curl(p):
    """头部及五官跟着缩成球：缩小、低头，挪到球的前下方"""
    rel = (p - HEAD_C) * 0.70
    rel = Matrix.Rotation(math.radians(24), 3, 'X') @ rel     # 绕 X 正转 = 低头（z 往下）
    return BALL_C + FACE_W * (BALL_R - 0.0092) + rel


# ───────── 雕刻头部（SDF：平滑并集 / 平滑差集，按方向从脸内部的点往外找表面） ─────────
import numpy as np


def _n(v): return np.linalg.norm(v, axis=-1)


def sd_ell(P, c, r):
    q = (P - np.array(c)) / np.array(r)
    k0 = _n(q); k1 = _n(q / np.array(r))
    return k0 * (k0 - 1) / np.maximum(k1, 1e-9)


def sd_sphere(P, c, r): return _n(P - np.array(c)) - r


def sd_round_cone(P, a, b, r1, r2):
    a, b = np.array(a), np.array(b)
    ba = b - a; l2 = ba @ ba; rr = r1 - r2; a2 = l2 - rr * rr; il2 = 1.0 / l2
    pa = P - a; y = pa @ ba; z = y - l2
    x2 = np.sum((pa * l2 - np.outer(y, ba)) ** 2, -1); y2 = y * y * l2; z2 = z * z * l2
    k = np.sign(rr) * rr * rr * x2
    d = (np.sqrt(np.maximum(x2 * a2 * il2, 0)) + y * rr) * il2 - r1
    d = np.where(np.sign(y) * a2 * y2 < k, np.sqrt(x2 + y2) * il2 - r1, d)
    d = np.where(np.sign(z) * a2 * z2 > k, np.sqrt(x2 + z2) * il2 - r2, d)
    return d


def sd_torus(P, c, axis, R, r):
    q = P - np.array(c); ax = np.array(axis)
    h = q @ ax; rad = _n(q - np.outer(h, ax))
    return np.sqrt((rad - R) ** 2 + h * h) - r


def sd_capsule(P, a, b, r):
    a, b = np.array(a), np.array(b)
    pa = P - a; ba = b - a
    h = np.clip((pa @ ba) / (ba @ ba), 0, 1)
    return _n(pa - np.outer(h, ba)) - r


def smin(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0) / k
    return np.minimum(a, b) - h * h * k * 0.25


def smax(a, b, k): return -smin(-a, -b, k)


def seg_dist(p, a, b):
    ab = b - a; t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.dot(ab), 1e-12)))
    return (p - (a + ab * t)).length


HEAD_O = np.array((0.0, 0.0215, 0.0215))       # 头内部的“中心”：所有表面都从这里按方向找


def head_base(P):
    d = sd_ell(P, (0, 0.0252, 0.0195), (0.0186, 0.0168, 0.0152))                  # 头骨
    d = smin(d, sd_round_cone(P, (0, 0.0210, 0.0250), (0, 0.0186, 0.0402), 0.0104, 0.0035), 0.0070)  # 鼻吻：往前收尖
    for sx in (-1, 1):
        d = smin(d, sd_ell(P, (sx * 0.0098, 0.0183, 0.0272), (0.0072, 0.0062, 0.0068)), 0.0045)   # 腮帮子
    d = smin(d, sd_ell(P, (0, 0.0143, 0.0278), (0.0076, 0.0044, 0.0072)), 0.0045)  # 下巴
    # 脖子：把身体靠近头的那一片也并进来，用很大的平滑半径融合 → 头和身体之间是一整块顺下来的毛毡，没有折痕。
    # 这片身体略小于真正的身体网格（往里缩 0.4 毫米），离开脖子的地方藏在身体下面，不会和身体抢面
    body = sd_ell(P, tuple(BODY_C), (BODY_R.x, BODY_R.y * 0.94, BODY_R.z)) + 0.0004
    body = smax(body, sd_sphere(P, (0, 0.0245, 0.008), 0.021), 0.004)
    d = smin(d, body, 0.0085)
    return d


def surface(fn, dirs, tmax=0.05, dt=0.0006):
    """沿各方向从 HEAD_O 往外，找 fn 第一次变正的位置（粗步进 + 二分）"""
    n = len(dirs); lo = np.zeros(n); hi = np.full(n, tmax); found = np.zeros(n, bool)
    t = dt
    while t <= tmax and not found.all():
        v = fn(HEAD_O + dirs * t)
        hit = (v > 0) & ~found
        hi[hit] = t; lo[hit] = t - dt; found |= hit
        t += dt
    for _ in range(22):
        mid = (lo + hi) * 0.5
        v = fn(HEAD_O + dirs * mid[:, None])
        inside = v < 0
        lo = np.where(inside, mid, lo); hi = np.where(inside, hi, mid)
    return HEAD_O + dirs * ((lo + hi) * 0.5)[:, None]


def grad(fn, P, e=2e-5):
    g = np.stack([fn(P + np.array(o)) - fn(P - np.array(o)) for o in ((e, 0, 0), (0, e, 0), (0, 0, e))], -1)
    return g / np.maximum(_n(g)[:, None], 1e-12)


def unit(v): v = np.array(v, float); return v / np.linalg.norm(v)


HEAD_RATIO = float(os.environ.get('HOG_HEAD_RATIO', '0.33'))   # 头部雕刻网格减面比例（二次误差折叠：平坦处减得多，眼窝 / 眼皮 / 微笑沟保留）


def decimate(verts, faces, ratio):
    """用 Blender 的 Decimate（Collapse）减面，返回新的顶点 / 面（三角形）"""
    if ratio >= 0.999: return verts, faces
    me = bpy.data.meshes.new('tmp_dec'); me.from_pydata(verts, [], faces); me.update()
    ob = bpy.data.objects.new('tmp_dec', me); bpy.context.scene.collection.objects.link(ob)
    md = ob.modifiers.new('dec', 'DECIMATE'); md.decimate_type = 'COLLAPSE'; md.ratio = ratio; md.use_collapse_triangulate = True
    dg = bpy.context.evaluated_depsgraph_get()
    em = ob.evaluated_get(dg).to_mesh()
    nv = [v.co.copy() for v in em.vertices]; nf = [list(p.vertices) for p in em.polygons]
    ob.evaluated_get(dg).to_mesh_clear(); bpy.data.objects.remove(ob); bpy.data.meshes.remove(me)
    print('DECIMATE', len(verts), '->', len(nv), 'verts', len(faces), '->', len(nf), 'faces')
    return nv, nf


def sculpt_head():
    # 五官在“基础脸”上的位置
    eye_dirs = np.array([unit((sx * 0.52, 0.32, 0.79)) for sx in (-1, 1)])   # 眼睛更靠前（参考图）
    eye_p = surface(head_base, eye_dirs); eye_n = grad(head_base, eye_p)
    nose_p = surface(head_base, np.array([unit((0, -0.17, 1))]))[0]; nose_n = grad(head_base, nose_p[None])[0]
    blush_p = surface(head_base, np.array([unit((sx * 0.78, -0.26, 0.58)) for sx in (-1, 1)]))
    # 微笑：鼻头下面一小段人中，再分成两道往上翘的弧
    us = np.linspace(-1, 1, 17)
    mdirs = np.array([unit((u * 0.44, -0.37 + 0.13 * u * u, 1)) for u in us])
    mouth = surface(head_base, mdirs)
    phil = surface(head_base, np.array([unit((0, -0.24 - 0.13 * t, 1)) for t in np.linspace(0, 1, 5)]))
    groove = np.concatenate([phil[:-1], mouth[len(us) // 2:]])        # 人中 → 右半弧
    groove_l = mouth[:len(us) // 2 + 1][::-1]                            # 左半弧（从中间往左）
    ER, NR = 0.0025, 0.0031     # 鼻头只比眼睛大一点（参考图）
    eyes = [(eye_p[i] - eye_n[i] * 0.0009, eye_n[i]) for i in range(2)]
    nose = (nose_p - nose_n * 0.0006, nose_n)      # 鼻头大半露在外面，鼻窝很浅（鼻吻尖很细，挖深了会穿）

    def full(P):
        d = head_base(P)
        for c, n in eyes:
            d = smax(d, -sd_sphere(P, c, ER + 0.00015), 0.0006)                       # 眼窝
        for c, n in eyes:
            ring_r = math.sqrt(max(ER * ER - 0.0009 ** 2, 1e-12)) + 0.00015
            d = smin(d, sd_torus(P, c + n * 0.0008, n, ring_r, 0.00075), 0.0011)       # 毛毡眼皮
        c, n = nose
        # 鼻头：不挖窝（鼻吻尖太细），而是用一个比珠子略小的球做平滑并集 → 毛毡在珠子根部鼓起一圈裹住它
        d = smin(d, sd_sphere(P, c, NR * 0.80), 0.0016)
        for line in (groove, groove_l):
            for k in range(len(line) - 1):
                d = smax(d, -sd_capsule(P, line[k], line[k + 1], 0.00058), 0.00045)    # 压进去的微笑沟
        return d

    sv, sf = sphere(210, 140)
    dirs = np.array([tuple(v) for v in sv])
    # 先在基础脸上取点，再沿基础脸的法线找最终表面（从外往里找第一次进入实体的位置）：
    # 眼皮、鼻圈有“外翻”，从头中心打射线会锯齿；沿法线找就是干净的
    P0 = surface(head_base, dirs); N0 = grad(head_base, P0)
    lo = np.full(len(P0), -0.0036); hi = np.full(len(P0), 0.0020)
    t = hi.copy(); found = np.zeros(len(P0), bool)
    step = 0.00012
    tt = 0.0020
    while tt >= -0.0036 and not found.all():
        v = full(P0 + N0 * tt)
        hit = (v < 0) & ~found
        lo[hit] = tt; hi[hit] = tt + step; found |= hit
        tt -= step
    for _ in range(18):
        mid = (lo + hi) * 0.5
        v = full(P0 + N0 * mid[:, None])
        ins = v < 0
        lo = np.where(ins, mid, lo); hi = np.where(ins, hi, mid)
    P = P0 + N0 * ((lo + hi) * 0.5)[:, None]
    verts, faces = decimate([Vector(p) for p in P], sf, HEAD_RATIO)
    gl = [Vector(p) for p in groove] ; gl2 = [Vector(p) for p in groove_l]
    print('HEAD SCULPT', len(verts))
    return dict(verts=verts, faces=faces,
                eyes=[(Vector(c), Vector(n), ER) for c, n in eyes],
                nose=(Vector(nose[0]), Vector(nose[1]), NR),
                blush=[Vector(p) for p in blush_p],
                groove=gl + [None] + gl2)


def build():
    # 毛毡部分全部用 HogFelt（颜色在顶点色里，alpha=1 表示长绒毛）；眼睛、鼻头是亮珠子，不长绒毛
    main = Part('Hog_Main', ['M_HogFelt', 'M_HogEye', 'M_HogNose'])
    spines = Part('Hog_Spines', ['M_HogSpine'])
    spines_fz = Part('Hog_SpinesFuzz', ['M_HogSpine'])   # 只给绒毛壳用的低精度刺（6 边，形状 / 动作和本体一致）

    # 身体核心
    sv, sf = sphere(36, 22)
    base = [body_dir_point(d) for d in sv]
    ball = [BALL_C + d * BALL_R * 0.97 for d in sv]
    main.add(base, sf, 0, CHESTNUT + (1,), keys={'Curl': ball})

    # 头：雕出来的脸（头骨 + 往前收尖的鼻吻 + 肉嘟嘟的腮 + 下巴，平滑融合），
    # 眼窝、鼻窝挖进去，周围鼓起一圈“毛毡包住珠子”的眼皮；微笑是压进脸里的一道沟
    H = sculpt_head()
    head, hf = H['verts'], H['faces']
    bvh = BVHTree.FromPolygons(head, hf)

    def on_head(direction):
        loc, nrm, _, _ = bvh.ray_cast(HEAD_C, Vector(direction).normalized())
        if loc is None: raise SystemExit(f'头部投点失败 {direction}')
        return loc, nrm.normalized()

    # 脸的顶点色：棕色的头 + 前面一块奶油色脸罩；腮红柔边；微笑沟里是深棕色毛线（不长绒毛）
    FACE_AXIS = Vector((0, -0.12, 1)).normalized()
    mask_c = HEAD_C + Vector((0, -0.001, 0.002))
    groove = H['groove']
    hcol = []
    for p in head:
        d = (p - mask_c).normalized()
        ang = math.degrees(d.angle(FACE_AXIS))
        lim = 68 + 22 * max(0.0, -d.y) + 3 * noise.noise(p * 700)   # 脸罩大一圈
        face = smooth(lim + 8, lim - 8, ang)
        c = lerp3(FACE_CREAM, FACE_SNOUT, smooth(0.031, 0.040, p.z))
        c = lerp3(CHESTNUT, c, face)
        b = max(math.exp(-((p - bc).length / 0.0042) ** 2) for bc in H['blush'])
        c = lerp3(c, BLUSH, 0.8 * b)
        gd = min(seg_dist(p, groove[k], groove[k + 1]) for k in range(len(groove) - 1) if groove[k] is not None and groove[k + 1] is not None)
        th = smooth(0.00110, 0.00065, gd)
        c = lerp3(c, THREAD, th)
        # 珠子周围的毛毡不长绒毛壳（否则壳会从珠子表面穿出来，鼻头看着毛茸茸的）
        near_bead = min([(p - ec).length - er - 0.0005 for ec, en, er in H['eyes']] +
                        [(p - H['nose'][0]).length - H['nose'][2] - 0.0014])
        fuzz = 0.0 if (th > 0.5 or near_bead < 0) else 1.0
        hcol.append(c + (fuzz,))
    main.add(head, hf, 0, hcol, keys={'Curl': [face_curl(p) for p in head]})

    def feature(verts, faces, mat, color=(1, 1, 1, 1), blink_center=None, curl_shrink=1.0):
        keys = {'Curl': [face_curl(p) for p in verts]}
        if blink_center is not None:
            c, up, nn = blink_center
            # 闭眼：珠子在眼窝里压扁，露出来的是眼窝四周的毛毡 → 看起来就是合上的眼皮
            keys['Blink'] = [p - up * (p - c).dot(up) * 0.88 + nn * 0.0007 for p in verts]
            # 缩成球时眼睛变成两颗小黑点（参考图里球形态的眼睛很小）
            cc = face_curl(c)
            keys['Curl'] = [cc + (q - cc) * curl_shrink for q in keys['Curl']]
        main.add(verts, faces, mat, color, keys)

    def ellipsoid_at(center, normal, radii, seg=18, rings=12, roll_hint=Vector((0, 1, 0))):
        """局部 Z = 法线方向（radii.z 为厚度）"""
        R = frame(normal, roll_hint)
        v, f = sphere(seg, rings)
        return [center + R @ Vector((p.x * radii[0], p.z * radii[1], p.y * radii[2])) for p in v], f

    NOFUZZ = (1, 1, 1, 0)
    # 豆豆眼：珠子大半埋在眼窝里，四周一圈毛毡眼皮包着
    for (c, n, r) in H['eyes']:
        v, f = ellipsoid_at(c, n, (r, r * 1.06, r), 28, 18)
        R = frame(n)
        up = (R @ Vector((0, 1, 0))).normalized()
        feature(v, f, 1, NOFUZZ, blink_center=(c, up, n), curl_shrink=0.62)
    # 鼻头：鼻吻尖上嵌着的一颗亮珠子
    c, n, r = H['nose']
    v, f = ellipsoid_at(c, n, (r * 1.08, r * 0.94, r), 28, 18)
    feature(v, f, 2, NOFUZZ)
    # 耳朵：圆耳片，前面凹成小碗，碗心是粉棕色渐变的内耳
    ear_cs = []
    for sx in (-1, 1):
        # 参考图的耳朵：小而圆，长在头顶两侧、紧贴刺帽（不是老鼠那样的大圆耳）
        loc, n = on_head((sx * 0.80, 0.60, 0.02))
        face_dir = Vector((sx * 0.55, 0.20, 1)).normalized()
        c = loc + n * 0.0022
        ear_cs.append(c)
        R = frame(face_dir, Vector((0, 1, 0)))
        rx, ry, rz = 0.0062, 0.0066, 0.0027
        sv_, sf_ = sphere(28, 18)
        ev, ec = [], []
        for q in sv_:
            x, y, z = q.x * rx, q.z * ry, q.y * rz        # 局部：z = 朝前
            rr = (q.x ** 2 + q.z ** 2)
            col = FACE_CREAM
            if q.y > 0:
                z -= 0.0034 * max(0.0, 1 - rr) ** 1.5       # 前面挖成碗
                col = lerp3(FACE_CREAM, EAR_INNER, smooth(0.80, 0.25, rr))
            ev.append(c + R @ Vector((x, y, z)))
            ec.append(col + (1,))
        feature(ev, sf_, 0, ec)

    # ───────── 毛毡刺 ─────────
    def inside_head(p, pad):
        loc, nrm, _, dist = bvh.find_nearest(p)
        return (p - loc).dot(nrm) < 0 or dist < pad

    # 身体上的刺位：参数球上的 Fibonacci 点，去掉肚子和脸
    N_ALL = 200   # 参考图大约 90 簇：少而肥，才像手戳的羊毛，不像松果
    body_sites = []
    for i in range(N_ALL):
        y = 1 - 2 * (i + 0.5) / N_ALL
        r = math.sqrt(1 - y * y); a = i * 2.399963
        d = Vector((math.cos(a) * r, y, math.sin(a) * r))
        # 肚子不长刺；侧面一直长到腿的上方，前面在脸后面收住
        low = -0.46 + 0.20 * max(0.0, d.z)
        if d.y < low: continue
        p = body_dir_point(d); n = body_normal(d)
        if inside_head(p, 0.0012):
            # 落在头/脖子里的刺位：挪到头表面上，一直长到脸罩边上（参考图里刺紧贴着脸罩和耳朵后面长，没有光秃秃的脖子）
            loc, nrm, _, _ = bvh.find_nearest(p)
            dm = (loc - mask_c).normalized()
            if math.degrees(dm.angle(FACE_AXIS)) < 68 + 22 * max(0.0, -dm.y) + 12: continue   # 脸罩上不长刺
            if dm.y < -0.15: continue                                                          # 下巴、脖子底下不长
            if min((loc - c).length for c in ear_cs) < 0.0085: continue
            p, n = loc, (nrm + n).normalized()
        body_sites.append((d, p, n))
    n_sp = len(body_sites)

    # 球上的刺位：同样数量，铺满球面但留出脸的窗口
    def ball_sites(n):
        lo, hi = n, n * 3
        for _ in range(40):
            m = (lo + hi) // 2
            pts = []
            for i in range(m):
                y = 1 - 2 * (i + 0.5) / m
                r = math.sqrt(1 - y * y); a = i * 2.399963
                d = Vector((math.cos(a) * r, y, math.sin(a) * r))
                if d.angle(FACE_W) < 0.64: continue
                if d.y < -0.62: continue          # 着地的底部不需要刺
                pts.append(d)
            if len(pts) == n: return pts
            if len(pts) < n: lo = m + 1
            else: hi = m - 1
        pts.sort(key=lambda d: -d.angle(FACE_W))
        while len(pts) < n: pts.append(pts[len(pts) % max(1, len(pts))])
        return pts[:n]

    bsites = ball_sites(n_sp)
    # 身体刺位 → 球刺位：按方向就近配对（贪心），卷起时每根刺走最短的路
    pairs = sorted(((body_sites[i][0].angle(bsites[j]), i, j) for i in range(n_sp) for j in range(n_sp)))
    used_i, used_j, match = set(), set(), {}
    for _, i, j in pairs:
        if i in used_i or j in used_j: continue
        used_i.add(i); used_j.add(j); match[i] = j
        if len(match) == n_sp: break

    # 棒槌形：根细、靠近刺尖最胖、圆头（参考图的毛毡刺）
    PROFILE = [(0.55, 0.0), (0.70, 0.10), (0.82, 0.24), (0.91, 0.40), (0.97, 0.55), (1.0, 0.67), (0.97, 0.77),
               (0.89, 0.85), (0.75, 0.92), (0.56, 0.96), (0.31, 0.988), (0.0, 1.0)]
    SEG = int(os.environ.get('HOG_SPINE_SEG', '11'))

    def tuft(base, nrm, axis, L, W, tint, bend, honey=HONEY, hshift=0.0, seed=0, SEG=SEG):
        """一簇泪滴形毛毡刺：base 埋在表面下，沿 axis 伸出；截面在法线方向偏扁；刺尖往外翘"""
        side = axis.cross(nrm).normalized()
        up = side.cross(axis).normalized()        # 垂直于刺、偏向外侧
        verts, cols = [], []
        prof = [(0.0, 0.0)] + PROFILE             # 底部封口
        for j, (rk, tk) in enumerate(prof):
            r = W * rk; t = tk
            cen = base + axis * (L * t) + up * (L * bend * t * t)
            ring = 1 if r <= 0 else SEG
            for i in range(ring):
                a = TAU * i / SEG
                ca, sa = math.cos(a), math.sin(a)
                # 手戳毛毡的疙瘩感：沿截面方向的低频噪声起伏（根部和刺尖收敛）
                lump = 1 + 0.11 * noise.noise(Vector((ca * 1.3, sa * 1.3, t * L / W * 0.9)) + Vector((seed * 7.1, seed * 3.7, 0))) * math.sin(math.pi * min(1.0, t * 1.15))
                off = side * (ca * r * lump) + up * (sa * r * 0.80 * lump)
                verts.append(cen + off)
                # 蜜色刺尖：外侧（sa>0）更早变色，形成参考图里那道月牙；每簇的分界略有不同
                k = smooth(0.68 + hshift, 0.80 + hshift, t) * smooth(-0.05, 0.40, sa)   # 参考图：蜜色是刺尖朝外那一面的月牙，刺尖底面仍是栗色
                cols.append(lerp3(tint, honey, k * 0.96) + (1,))
        # 面
        fs, idx = [], 0
        rings = []
        for rk, tk in prof:
            n = 1 if rk <= 0 else SEG
            rings.append(list(range(idx, idx + n))); idx += n
        for A, B in zip(rings[:-1], rings[1:]):
            if len(A) == 1:
                for i in range(SEG): fs.append([A[0], B[(i + 1) % SEG], B[i]])
            elif len(B) == 1:
                for i in range(SEG): fs.append([A[i], A[(i + 1) % SEG], B[0]])
            else:
                for i in range(SEG): fs.append([A[i], A[(i + 1) % SEG], B[(i + 1) % SEG], B[i]])
        return verts, fs, cols

    for i, (d, p, n) in enumerate(body_sites):
        rnd = random.Random(1000 + i)
        # 背上的大、靠脸和靠下的小（参考图里刺从后背往前、往下逐渐变短）
        size = 1.0 + 0.10 * max(0.0, d.y) - 0.14 * max(0.0, d.z - 0.2) - 0.12 * max(0.0, -d.y)
        L = 0.0168 * size * (0.88 + 0.24 * rnd.random())
        W = 0.0058 * (0.95 + 0.05 * size) * (0.88 + 0.22 * rnd.random())
        tint = lerp3(CHESTNUT_L, CHESTNUT_D, rnd.random())
        honey = lerp3(HONEY, HONEY_L, rnd.random())
        hshift = (rnd.random() - 0.5) * 0.06
        bend = 0.16 + 0.10 * rnd.random()   # 刺尖往外翘
        # 身体形态：刺向后倒伏（越靠后越往下），侧面略带向上翘
        back = Vector((0, -0.20 - 0.9 * max(0.0, -d.y), -1))
        tb = back - n * back.dot(n)
        if tb.length < 1e-3: tb = Vector((0, -1, 0)) - n * (-n.y)
        tb.normalize()
        ax = (n * 0.60 + tb * 0.80).normalized()   # 一排排往后压着叠，轮廓是圆顶   # 参考图的刺更“立”，一根根往外拱
        jit = Quaternion(n, (rnd.random() - 0.5) * 0.35)
        ax = (jit @ ax).normalized()
        b0 = p - n * 0.0022
        v0, fs, cols = tuft(b0, n, ax, L, W, tint, bend, honey, hshift, i)
        # 球形态：配对的球面位置，刺背离脸的方向倒伏
        db = bsites[match[i]]
        nb = db
        pb = BALL_C + db * BALL_R
        away = -FACE_W
        tb2 = away - nb * away.dot(nb)
        if tb2.length < 1e-3: tb2 = Vector((0, -1, 0)) - nb * (-nb.y)
        tb2.normalize()
        ax2 = (jit @ (nb * 0.48 + tb2 * 0.88).normalized()).normalized()
        v1, _, _ = tuft(pb - nb * 0.0022, nb, ax2, L * (0.94 - 0.22 * max(0.0, -db.y)), W, tint, bend * 0.5, honey, hshift, i)
        spines.add(v0, fs, 0, cols, keys={'Curl': v1})
        w0, fz, czs = tuft(b0, n, ax, L, W, tint, bend, honey, hshift, i, SEG=6)
        w1, _, _ = tuft(pb - nb * 0.0022, nb, ax2, L * (0.94 - 0.22 * max(0.0, -db.y)), W, tint, bend * 0.5, honey, hshift, i, SEG=6)
        spines_fz.add(w0, fz, 0, czs, keys={'Curl': w1})
    print('SPINES', n_sp)

    obs = [main.build(), spines.build(), spines_fz.build()]

    # ───────── 小短腿（物体原点 = 髋部） ─────────
    for name, x, z in (('FL', 0.0135, 0.010), ('FR', -0.0135, 0.010), ('BL', 0.0140, -0.019), ('BR', -0.0140, -0.019)):
        hip = Vector((x, 0.0105, z))
        leg = Part('Hog_Leg_' + name, ['M_HogFelt'])
        prof = [(0, 0.0), (0.0042, 0.0006), (0.0056, 0.0026), (0.0058, 0.0056), (0.0055, 0.0088), (0.0046, 0.0112), (0.0030, 0.0126), (0, 0.0132)]
        lv, lf, _ = lathe(resample(prof, 2), 18)
        verts = []
        for p in lv:
            # 车削沿 +Z → 竖起来（脚底 y=0），脚掌向前鼓一点
            q = Vector((p.x, p.z, p.y))
            if q.y < 0.005: q.z += (0.005 - q.y) / 0.005 * 0.0018 + max(0.0, q.z) * 0.25
            verts.append(Vector((x, 0, z)) + q)
        leg.add(verts, lf, 0, CHESTNUT + (1,))
        obs.append(leg.build(origin=hip))
    return obs


def bake_ao(targets, rays=28, maxd=0.011, strength=0.8):
    """把环境光遮蔽烘进顶点色：刺与刺之间的缝、脸和身体的交界自然变暗（参考图里那种深深的缝隙）。
    展开、缩球两种形态各算一次，取偏亮的那个为主（只在两种形态都被挡住的缝里才明显变暗，
    否则展开时藏在脖子缝里的刺，缩成球后会变成一块块黑斑）。颜色往暖色方向压暗（毛毡暗部是深栗色，不是灰）。"""
    def state(ob, key):
        bm = bmesh.new(); bm.from_mesh(ob.data)
        if key:
            kb = ob.data.shape_keys.key_blocks[key]
            for v in bm.verts: v.co = kb.data[v.index].co
        bm.transform(ob.matrix_world); bm.normal_update()
        return bm

    rnd2 = random.Random(5)
    dirs = []
    for i in range(rays):   # 余弦分布的半球方向（局部 Z 向上）
        u, v = (i + 0.5) / rays, rnd2.random()
        r = math.sqrt(u); a = TAU * v
        dirs.append(Vector((r * math.cos(a), r * math.sin(a), math.sqrt(max(0.0, 1 - u)))))
    aos = {ob.name: [] for ob in targets}
    for key in (None, 'Curl'):
        occl = bmesh.new()
        for ob in targets:
            tmp = state(ob, key)
            # 亮珠子（眼睛、鼻头）不当遮挡物：缩成球时眼睛会缩小，烘在脸上的黑圈会留下脏印
            bmesh.ops.delete(tmp, geom=[f for f in tmp.faces if f.material_index != 0], context='FACES')
            me = bpy.data.meshes.new('_ao'); tmp.to_mesh(me); tmp.free(); occl.from_mesh(me); bpy.data.meshes.remove(me)
        tree = BVHTree.FromBMesh(occl); occl.free()
        for ob in targets:
            bm = state(ob, key); bm.verts.ensure_lookup_table()
            res = []
            for vt in bm.verts:
                n = vt.normal.normalized(); p = vt.co + n * 0.00025
                R = frame(n, Vector((0, 0, 1)))
                occ = 0.0
                for d in dirs:
                    hit = tree.ray_cast(p, R @ d, maxd)
                    if hit[0] is not None: occ += 1 - hit[3] / maxd
                res.append(1 - strength * occ / rays)
            bm.free()
            aos[ob.name].append(res)
    for ob in targets:
        ca = ob.data.color_attributes['Col']
        a0, a1 = aos[ob.name]
        for vi in range(len(ob.data.vertices)):
            ao = 0.75 * max(a0[vi], a1[vi]) + 0.25 * min(a0[vi], a1[vi])
            c = ca.data[vi].color_srgb
            ca.data[vi].color_srgb = (c[0] * ao, c[1] * ao ** 1.12, c[2] * ao ** 1.3, c[3])
        print('AO', ob.name, len(ob.data.vertices))


bpy.ops.wm.read_factory_settings(use_empty=True)
objs = build()
bake_ao([o for o in objs if o.name in ('Hog_Main', 'Hog_Spines')])
# 绒毛壳用的低精度刺：颜色（含 AO）直接取最近的本体刺顶点（不参与遮挡计算，否则和本体重叠会把本体压暗）
from mathutils.kdtree import KDTree
_hi = next(o for o in objs if o.name == 'Hog_Spines'); _lo = next(o for o in objs if o.name == 'Hog_SpinesFuzz')
_kd = KDTree(len(_hi.data.vertices))
for v in _hi.data.vertices: _kd.insert(v.co, v.index)
_kd.balance()
_hc, _lc = _hi.data.color_attributes['Col'], _lo.data.color_attributes['Col']
for v in _lo.data.vertices: _lc.data[v.index].color_srgb = tuple(_hc.data[_kd.find(v.co)[1]].color_srgb)
bpy.ops.object.select_all(action='DESELECT')
for ob in objs: ob.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
path = os.path.join(OUT, 'Hedgehog.fbx')
bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', object_types={'MESH'}, mesh_smooth_type='FACE', bake_space_transform=True,
                         use_mesh_modifiers=False, colors_type='SRGB')
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'ArtSource', 'Hedgehog.blend'))
print('HEDGEHOG DONE', path)
