"""毛毡树（Blender 里运行）：Blender -b -P Tools/blender_tree.py -- <输出目录>

输出 TreeFruit.fbx / TreeLeaf.fbx（Unity 坐标：y 上，底部 y=0，总高约 0.16 米）：
  Tree_Trunk   树干 + 往四面八方分叉的枝（M_Bark，带根部隆起），顶点色有深浅
  Tree_Leaves  每个枝头一团毛毡叶（M_TreeLeaves：四季色板 + 冬天一片片缩回去；每片叶子的枢轴在导入时写进 UV2）
  Tree_Fruits  （只有果树）挂在叶团下面的红果（M_RedFruit；只在果子熟了时显示）
"""
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix, Quaternion, noise

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
os.makedirs(OUT, exist_ok=True)
TAU = math.tau


def U(p): return Vector((-p[0], -p[2], p[1]))


class Part:
    def __init__(self, name, mat):
        self.name, self.mat = name, mat
        self.v, self.f, self.c = [], [], []

    def add(self, verts, faces, color):
        o = len(self.v)
        self.v += verts
        self.f += [[o + i for i in f] for f in faces]
        self.c += color if isinstance(color, list) else [color] * len(verts)

    def build(self):
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([U(p) for p in self.v], [], self.f)
        me.update()
        me.materials.append(bpy.data.materials.get(self.mat) or bpy.data.materials.new(self.mat))
        for p in me.polygons: p.use_smooth = True
        ca = me.color_attributes.new('Col', 'BYTE_COLOR', 'POINT')
        for i, c in enumerate(self.c): ca.data[i].color_srgb = (c[0], c[1], c[2], 1)
        bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(me); bm.free()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def sphere(seg, rings):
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
        for i in range(seg): fs.append([a0 + i, a0 + (i + 1) % seg, b0 + (i + 1) % seg, b0 + i])
    last = len(vs) - 1; b = 1 + (rings - 2) * seg
    for i in range(seg): fs.append([b + i, b + (i + 1) % seg, last])
    return vs, fs


def frame(z):
    z = z.normalized()
    h = Vector((0, 1, 0)) if abs(z.y) < 0.95 else Vector((1, 0, 0))
    x = h.cross(z).normalized(); y = z.cross(x)
    return Matrix((x, y, z)).transposed()


def branch(pts, r0, r1, seg=10, seed=0):
    """沿折线扫圆截面的枝条（两端封口），截面有毛毡疙瘩"""
    P = [Vector(p) for p in pts]; n = len(P)
    T = [(P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized() for i in range(n)]
    up = Vector((0, 0, 1)) if abs(T[0].z) < 0.9 else Vector((1, 0, 0))
    N = (up - T[0] * up.dot(T[0])).normalized()
    vs, rings = [], []
    for i in range(n):
        N = (N - T[i] * N.dot(T[i])).normalized(); B = T[i].cross(N)
        t = i / (n - 1)
        r = r0 + (r1 - r0) * t
        ring = []
        for k in range(seg):
            a = TAU * k / seg
            lump = 1 + 0.12 * noise.noise(P[i] * 180 + Vector((math.cos(a), math.sin(a), seed)))
            ring.append(len(vs)); vs.append(P[i] + (N * math.cos(a) + B * math.sin(a)) * r * lump)
        rings.append(ring)
    fs = []
    for A, Bn in zip(rings[:-1], rings[1:]):
        for k in range(seg): fs.append([A[k], A[(k + 1) % seg], Bn[(k + 1) % seg], Bn[k]])
    # 两端用半球圆头收口（以前只是一圈很浅的锥，近看像锯平的树桩）
    def dome(ring, center, axis, r, sign):
        prev = ring
        for j in (1, 2, 3):
            th = (math.pi / 2) * j / 4
            nr = []
            for k in range(seg):
                d = vs[ring[k]] - center
                nr.append(len(vs)); vs.append(center + d * math.cos(th) + axis * (r * math.sin(th)))
            for k in range(seg):
                q = [prev[k], prev[(k + 1) % seg], nr[(k + 1) % seg], nr[k]]
                fs.append(q if sign > 0 else q[::-1])
            prev = nr
        c = len(vs); vs.append(center + axis * r)
        for k in range(seg):
            t = [prev[k], prev[(k + 1) % seg], c]
            fs.append(t if sign > 0 else t[::-1])
    dome(rings[-1], P[-1], T[-1], r1, 1)
    dome(rings[0], P[0], -T[0], r0 * 0.6, -1)
    return vs, fs


def curve(a, b, bend, n=7):
    """a→b 的弧线，中段往 bend 方向拱"""
    return [a.lerp(b, i / (n - 1)) + bend * math.sin(math.pi * i / (n - 1)) for i in range(n)]


def leaf(base, direction, length, width, thick, roll, res=(12, 9)):
    """一片毛毡叶：圆胖的椭圆、钝尖头、厚实（羊毛戳出来的叶子不是纸片），略微卷成小碗"""
    sv, sf = sphere(*res)
    R = frame(direction) @ Matrix.Rotation(roll, 3, 'Z')
    vs = []
    for p in sv:
        u = (1 - p.y) * 0.5                          # 0 叶柄 → 1 叶尖（球的 -y 极点 = 叶尖）
        w = width * math.sin(math.pi * min(1.0, u * 1.0)) ** 0.55 * (1 - 0.18 * u)
        t = thick * (0.6 + 0.4 * math.sin(math.pi * u))
        x, z = p.x * w, p.z * t
        z += 0.25 * width * (p.x ** 2)               # 两边往上卷
        vs.append(base + R @ Vector((x, z, u * length)))
    return vs, sf


def make_tree(name, fruit, seed, small=False):
    """small：路边布景用的轻量小树（3~4 根枝、叶团小、叶片分段低，面数约十分之一）"""
    rnd = random.Random(seed)
    trunk = Part('Tree_Trunk', 'M_Bark')
    leaves = Part('Tree_Leaves', 'M_TreeLeaves')
    fruits = Part('Tree_Fruits', 'M_RedFruit')
    BARK = (1.0, 1.0, 1.0); BARK_D = (0.78, 0.74, 0.7)   # 颜色由 Bark 材质给，这里只做深浅
    H = 0.05 if small else 0.07
    # 主干：底部隆起，微微弯
    base, top = Vector((0, 0, 0)), Vector((0.004, H, -0.002))
    pts = curve(base, top, Vector((0.004, 0, 0.003)), 14)
    v, f = branch(pts, 0.0065 if small else 0.0085, 0.0045 if small else 0.0058, 16, seed)
    trunk.add(v, f, [BARK_D if p.y < 0.01 else BARK for p in v])
    # 根部：三四条往外趴的根
    for i in range(4):
        a = TAU * i / 4 + rnd.uniform(-0.4, 0.4)
        d = Vector((math.cos(a), 0, math.sin(a)))
        rp = [Vector((0, 0.012, 0)) + d * 0.004, Vector((0, 0.004, 0)) + d * 0.012, d * 0.019 + Vector((0, -0.001, 0))]
        v, f = branch([rp[0], rp[0].lerp(rp[1], 0.5), rp[1], rp[1].lerp(rp[2], 0.5), rp[2]], 0.0045, 0.0018, 12, seed + i)
        trunk.add(v, f, BARK_D)
    # 分叉：主干顶上往四面八方的枝（三维，不是一个平面）
    tips = []
    nb = rnd.choice((3, 4)) if small else 5
    for i in range(nb):
        a = TAU * i / nb + rnd.uniform(-0.3, 0.3)
        up = rnd.uniform(0.55, 0.9)
        d = Vector((math.cos(a) * (1 - up * 0.5), up, math.sin(a) * (1 - up * 0.5))).normalized()
        L = rnd.uniform(0.03, 0.04) if small else rnd.uniform(0.045, 0.06)
        s = top + Vector((0, -0.006, 0))
        e = s + d * L
        v, f = branch(curve(s, e, Vector((0, 0.008, 0)), 11), 0.0042, 0.0011, 12, seed + 10 + i)
        trunk.add(v, f, BARK)
        tips.append(e)
        # 侧枝
        if rnd.random() < (0.35 if small else 0.85):
            m = s.lerp(e, 0.55)
            d2 = (d + Vector((rnd.uniform(-0.8, 0.8), 0.3, rnd.uniform(-0.8, 0.8)))).normalized()
            e2 = m + d2 * L * 0.6
            v, f = branch(curve(m, e2, Vector((0, 0.002, 0)), 6), 0.0026, 0.0009, 10, seed + 20 + i)
            trunk.add(v, f, BARK)
            tips.append(e2)
    tips.append(top + Vector((0, 0.022, 0)))
    v, f = branch(curve(top - Vector((0, 0.004, 0)), tips[-1], Vector((0.002, 0, 0.002)), 8), 0.004, 0.002, 12, seed + 99)
    trunk.add(v, f, BARK)
    # 枝头细枝：每个枝头再分出 3~4 根往外、往上翘的细枝（冬天落叶后才看得见，不然枝头又粗又钝）
    for ti, c in enumerate(tips):
        for k in range(4 if not small else 3):
            a = rnd.uniform(0, TAU)
            d = Vector((math.cos(a), rnd.uniform(0.3, 0.9), math.sin(a))).normalized()
            L2 = rnd.uniform(0.008, 0.014)
            e3 = c + d * L2
            v, f = branch(curve(c - d * 0.001, e3, Vector((0, 0.0015, 0)), 5), 0.0011, 0.0004, 7, seed + 200 + ti * 7 + k)
            trunk.add(v, f, BARK)
    # 叶团：每个枝头一团毛毡叶（叶柄朝向枝头中心，叶片往外散开）
    for ci, c in enumerate(tips):
        R = (0.016 if ci < len(tips) - 1 else 0.019) if small else (0.021 if ci < len(tips) - 1 else 0.025)
        n = 16 if small else 28
        for k in range(n):
            y = 1 - 2 * (k + 0.5) / n
            rr = math.sqrt(max(0.0, 1 - y * y)); a = k * 2.39996 + ci
            dvec = Vector((math.cos(a) * rr, y * 0.8 + 0.15, math.sin(a) * rr)).normalized()
            if dvec.y < -0.55: continue                       # 叶团底部少放（看得到枝）
            p = c + dvec * R * rnd.uniform(0.35, 0.75)
            out = (dvec + Vector((rnd.uniform(-0.3, 0.3), 0.25, rnd.uniform(-0.3, 0.3)))).normalized()
            L = rnd.uniform(0.013, 0.016) if small else rnd.uniform(0.014, 0.018)
            lv, lf = leaf(p, out, L, L * 0.62, 0.0022, rnd.uniform(0, TAU), (9, 6) if small else (12, 8))
            g = rnd.uniform(0.82, 1.08)
            leaves.add(lv, lf, (g, g, g))
        if fruit:
            for k in range(2 if small else 3):
                a = rnd.uniform(0, TAU)
                p = c + Vector((math.cos(a) * R * 0.75, -R * 0.55, math.sin(a) * R * 0.75))
                sv, sf = sphere(12, 9)
                r = rnd.uniform(0.0055, 0.0068)
                fruits.add([p + Vector((q.x * r, q.y * r * 0.92, q.z * r)) for q in sv], sf, (1, 1, 1))
    obs = [trunk.build(), leaves.build()]
    if fruit: obs.append(fruits.build())
    bpy.ops.object.select_all(action='DESELECT')
    for ob in obs: ob.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + '.fbx'), use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', object_types={'MESH'}, mesh_smooth_type='FACE', bake_space_transform=True, colors_type='SRGB')
    for ob in obs: bpy.data.objects.remove(ob)
    print('TREE', name, len(tips), 'clusters')


bpy.ops.wm.read_factory_settings(use_empty=True)
make_tree('TreeFruit', True, 3)
make_tree('TreeLeaf', False, 8)
for i, sd in enumerate((21, 34, 55)):
    make_tree('TreeSmall%d' % i, i == 2, sd, small=True)
print('TREES DONE')
