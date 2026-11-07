"""《刺猬的四季》道具（Blender 里运行）：Blender -b -P Tools/blender_props.py -- <输出目录> [名称...]

几何按 Unity 本地坐标写（x 右、y 上、z 前，米），最后统一换算成 Blender 坐标导出 FBX（每个道具一个文件，部件是独立物体）。
材质名 M_xxx 在 Unity 导入时自动映射到 Resources/Felt/xxx。每个部件都是封闭流形。

道具与枢轴约定：
  Bridge        吊桥桥面：铰链在原点，桥面沿 +Z 伸出 0.12，宽 0.075，顶面 y=0（Bridge_Deck / Bridge_Rope）
  WindmillSails 风车叶片：转轴在原点，绕本地 Z 转，半径 0.062
  Goose         折纸大雁：身体沿 +Z（头朝前），Goose_Body / Goose_WingL / Goose_WingR（翅膀枢轴在肩部，绕 Z 扇动）
  Perch         栖木：底面 y=0，横杆在 y≈0.05，沿 X 方向
  Log           原木：沿 Z，长 0.23，中心在原点
  Stones        三块踏脚石 Stone_0..2，各自底面 y=0
  Flower        Flower_Stem（单位高度 1，沿 Y，运行时缩放）/ Flower_Bud / Flower_Head（花盘，刺猬站在中心 y≈0.006）/ Flower_Leaf
  Dandelion     Dande_Stem（单位高度 1）/ Dande_Puff（绒球，中心在原点）/ Dande_Bloom（黄花）
  IceSteps      冰阶：高 0.11、宽 0.12，台阶朝 -Z 一级级退后，底面 y=0；Ice_Steps / Ice_Icicles
  TreeFruit     果树：Tree_Trunk（树干枝杈）/ Tree_Canopy（树冠，四季色）/ Tree_Blossom（春天小白花）/ Tree_Fruits（秋天熟红果）
  TreeLeaf      落叶树：同上，树冠更散
  Sapling       树苗：一根小枝 + 两片叶
  VineLeaf      一片藤叶（叶柄在原点，叶尖朝 +Z）
  Bee           蜜蜂：Bee_Body / Bee_Wings
  Berry         可收集的蓝紫色浆果串（三颗 + 一片叶）
  RedFruit      一颗红果（坡用，实例化）
  Snowball      雪球（半径 0.03）
  Jar           玻璃罩：Jar_Glass（半径 0.16）/ Jar_Rim / Jar_Knob
  HogLeg        刺猬的小短腿（顶端在原点，向下 0.011）
"""
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix, Quaternion, noise
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proc_lib as P

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
ONLY = set(argv[1:])
os.makedirs(OUT, exist_ok=True)
TAU = math.tau

_mats = {}
def M(name):
    if name not in _mats:
        _mats[name] = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    return _mats[name]


# ───────── 基本形体（Unity 坐标的 bmesh） ─────────
def ellipsoid(c, r, rot=None, seg=16, rings=10, bump=0.0, seed=0):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    q = rot or Quaternion()
    for v in bm.verts:
        n = v.co.normalized()
        k = 1 + bump * noise.noise(n * 2.3 + Vector((seed, seed * 0.7, 0)))
        p = Vector((v.co.x * r[0], v.co.y * r[1], v.co.z * r[2])) * k
        v.co = q @ p + Vector(c)
    return bm


def lathe_y(profile, seg=32, r_fn=None):
    """绕 Unity Y 轴车削：profile [(r, y)]，首尾 r=0 → 封闭"""
    bm = bmesh.new()
    rings = []
    for i, (r, y) in enumerate(profile):
        if r <= 1e-7:
            rings.append([bm.verts.new((0, y, 0))])
        else:
            ring = []
            for k in range(seg):
                a = k / seg * TAU
                rr = r * (r_fn(a, y) if r_fn else 1)
                ring.append(bm.verts.new((math.cos(a) * rr, y, math.sin(a) * rr)))
            rings.append(ring)
    for i in range(len(rings) - 1):
        A, B = rings[i], rings[i + 1]
        if len(A) == 1 and len(B) > 1:
            for k in range(seg): bm.faces.new((A[0], B[(k + 1) % seg], B[k]))
        elif len(B) == 1 and len(A) > 1:
            for k in range(seg): bm.faces.new((A[k], A[(k + 1) % seg], B[0]))
        elif len(A) > 1:
            for k in range(seg): bm.faces.new((A[k], A[(k + 1) % seg], B[(k + 1) % seg], B[k]))
    return bm


def tube(pts, r, seg=10, r_fn=None):
    """沿折线（Unity 坐标）扫圆截面，两端封顶"""
    return P.tube([Vector(p) for p in pts], r, seg, r_fn)


def rbox(c, s, bevel=0.15, rot=None):
    """圆角盒：中心 c、尺寸 s（Unity 坐标），倒角比例 bevel"""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel * 0.5, segments=2, affect='EDGES', profile=0.6, clamp_overlap=True)
    q = rot or Quaternion()
    for v in bm.verts:
        v.co = q @ Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2])) + Vector(c)
    return bm


def slab_xz(outline, y0, thick):
    """XZ 平面轮廓（逆时针，从上往下看）挤出成薄片，底面 y0"""
    bm = bmesh.new()
    lo = [bm.verts.new((x, y0, z)) for x, z in outline]
    hi = [bm.verts.new((x, y0 + thick, z)) for x, z in outline]
    bm.faces.new(lo); bm.faces.new(hi[::-1])
    n = len(outline)
    for k in range(n): bm.faces.new((lo[k], hi[k], hi[(k + 1) % n], lo[(k + 1) % n]))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    return bm


def merge(*bms):
    out = bmesh.new()
    for b in bms: P.merge(out, b)
    return out


def xform(bm, mat):
    for v in bm.verts: v.co = mat @ v.co
    return bm


def obj(bm, name, mat_name, smooth=True):
    """Unity 坐标的 bmesh → Blender 物体"""
    for v in bm.verts: v.co = P.U(v.co.x, v.co.y, v.co.z)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(ob)
    me.materials.append(M(mat_name))
    for p in me.polygons: p.use_smooth = smooth
    # 白色顶点色（alpha=1）：毛毡材质乘顶点色不变色；绒毛壳靠 alpha 判断哪里长毛
    if not me.color_attributes:
        ca = me.color_attributes.new('Col', 'BYTE_COLOR', 'POINT')
        for d in ca.data: d.color_srgb = (1, 1, 1, 1)
    return ob


def export(name, objs):
    for ob in objs:
        bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
    bpy.ops.object.select_all(action='DESELECT')
    for ob in objs: ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    path = os.path.join(OUT, name + '.fbx')
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                             axis_forward='-Z', axis_up='Y', object_types={'MESH'}, mesh_smooth_type='FACE', bake_space_transform=True)
    for ob in objs: bpy.data.objects.remove(ob)
    print('PROP', name, len(objs))


def want(n): return not ONLY or n in ONLY


# ───────── 吊桥 ─────────
def bridge():
    L, W = 0.12, 0.075
    planks = bmesh.new()
    n = 7
    for i in range(n):
        z0 = i * L / n + 0.0012
        z1 = (i + 1) * L / n - 0.0012
        jit = (random.random() - 0.5) * 0.004
        P.merge(planks, rbox(((random.random() - 0.5) * 0.002, -0.003 + jit * 0.2, (z0 + z1) / 2), (W + jit, 0.006, z1 - z0), 0.35,
                             Quaternion((0, 1, 0), (random.random() - 0.5) * 0.04)))
    # 两根托梁
    for sx in (-1, 1):
        P.merge(planks, rbox((sx * W * 0.36, -0.0075, L / 2), (0.007, 0.005, L), 0.3))
    deck = obj(planks, 'Bridge_Deck', 'M_Wood')
    # 小立柱 + 麻绳扶手（下垂一点）
    rope = bmesh.new()
    for sx in (-1, 1):
        for z in (0.004, L - 0.004):
            P.merge(rope, rbox((sx * W * 0.47, 0.012, z), (0.005, 0.03, 0.005), 0.4))
        pts = []
        for k in range(17):
            t = k / 16
            pts.append((sx * W * 0.47, 0.024 - 0.006 * 4 * t * (1 - t), 0.004 + (L - 0.008) * t))
        P.merge(rope, tube(pts, 0.0016, 6))
    ropes = obj(rope, 'Bridge_Rope', 'M_Rope')
    nails = bmesh.new()
    for i in range(n):
        z = (i + 0.5) * L / n
        for sx in (-1, 1):
            P.merge(nails, ellipsoid((sx * W * 0.36, 0.0002, z), (0.0012, 0.0006, 0.0012), seg=8, rings=4))
    export('Bridge', [deck, ropes, obj(nails, 'Bridge_Nails', 'M_Iron')])


# ───────── 风车叶片 ─────────
def sails():
    arms = bmesh.new(); cloth = bmesh.new()
    R = 0.062
    for k in range(4):
        a = k * TAU / 4 + 0.35
        d = Vector((math.cos(a), math.sin(a), 0)); n = Vector((-d.y, d.x, 0))
        rot = Quaternion((0, 0, 1), a)
        # 主臂
        P.merge(arms, rbox(tuple(d * R * 0.52), (R * 1.0, 0.0035, 0.0035), 0.3, rot))
        # 格栅横条
        for f in (0.32, 0.5, 0.68, 0.86):
            P.merge(arms, rbox(tuple(d * R * f + n * 0.0085 + Vector((0, 0, -0.001))), (0.0022, 0.019, 0.0022), 0.3, rot))
        # 毛毡布帆（鼓起一点）
        bm = bmesh.new()
        NI, NJ = 10, 5
        grid = []
        for i in range(NI + 1):
            row = []
            for j in range(NJ + 1):
                u, v = i / NI, j / NJ
                bulge = math.sin(math.pi * u) * math.sin(math.pi * v) * 0.0035
                p = d * R * (0.28 + 0.66 * u) + n * (0.002 + 0.016 * v) + Vector((0, 0, -0.0035 - bulge))
                row.append(p)
            grid.append(row)
        top = [[bm.verts.new(p) for p in row] for row in grid]
        bot = [[bm.verts.new(p + Vector((0, 0, 0.0012))) for p in row] for row in grid]
        for i in range(NI):
            for j in range(NJ):
                bm.faces.new((top[i][j], top[i + 1][j], top[i + 1][j + 1], top[i][j + 1]))
                bm.faces.new((bot[i][j], bot[i][j + 1], bot[i + 1][j + 1], bot[i + 1][j]))
        edge = [(i, 0) for i in range(NI)] + [(NI, j) for j in range(NJ)] + [(i, NJ) for i in range(NI, 0, -1)] + [(0, j) for j in range(NJ, 0, -1)]
        for e in range(len(edge)):
            (i0, j0), (i1, j1) = edge[e], edge[(e + 1) % len(edge)]
            bm.faces.new((top[i0][j0], bot[i0][j0], bot[i1][j1], top[i1][j1]))
        P.merge(cloth, bm)
    hub = lathe_y([(0, -0.006), (0.007, -0.006), (0.0075, 0.0), (0.005, 0.004), (0, 0.0045)], 24)
    xform(hub, Matrix.Rotation(math.pi / 2, 4, 'X'))
    export('WindmillSails', [obj(arms, 'Sails_Frame', 'M_Wood'), obj(cloth, 'Sails_Cloth', 'M_FeltCream'), obj(hub, 'Sails_Hub', 'M_WoodDark')])


# ───────── 毛毡大雁（翅膀是独立部件，枢轴在肩部，Unity 里绕本地 Z 扇动） ─────────
def goose():
    def shaped(c, r, fn, seg=24, rings=16):
        """椭球 + 逐顶点变形 fn(p)（Unity 坐标）"""
        bm = ellipsoid(c, r, None, seg, rings)
        for v in bm.verts: v.co = fn(Vector(v.co))
        return bm

    def body_fn(p):
        # 尾部收窄上翘，胸口饱满
        t = max(0.0, -p.z / 0.026)
        p.x *= 1 - 0.45 * t * t; p.y = p.y * (1 - 0.35 * t * t) + 0.006 * t * t
        if p.z > 0: p.y -= 0.002 * (p.z / 0.026) ** 2
        return p
    body = shaped((0, 0, 0), (0.0125, 0.0105, 0.026), body_fn)
    belly = shaped((0, -0.0028, 0.006), (0.0105, 0.0078, 0.019), body_fn, 20, 14)
    # 脖子（黑）：从胸口往前上方弯
    neck = tube([(0, 0.004, 0.019), (0, 0.011, 0.028), (0, 0.019, 0.033), (0, 0.024, 0.036)], 0.0042, 14, lambda u: 1 - 0.22 * u)
    head = ellipsoid((0, 0.0262, 0.0395), (0.0048, 0.0052, 0.0072), Quaternion((1, 0, 0), -0.25), 18, 12)
    beak = ellipsoid((0, 0.0248, 0.0478), (0.0024, 0.0017, 0.0042), Quaternion((1, 0, 0), 0.15), 12, 8)
    tail = ellipsoid((0, 0.0075, -0.0262), (0.0068, 0.0018, 0.007), Quaternion((1, 0, 0), 0.35), 14, 8)
    cheeks = bmesh.new(); eyes = bmesh.new()
    for sx in (-1, 1):
        P.merge(cheeks, ellipsoid((sx * 0.0036, 0.0245, 0.0385), (0.0016, 0.0032, 0.0034), None, 12, 8))   # 白色腮斑（加拿大雁）
        P.merge(eyes, ellipsoid((sx * 0.0041, 0.0278, 0.0418), (0.0011, 0.0011, 0.0011), None, 10, 6))
    objs = [obj(body, 'Goose_Body', 'M_GooseBody'), obj(belly, 'Goose_Belly', 'M_FeltCream'), obj(merge(neck, head, tail), 'Goose_Neck', 'M_GooseDark'),
            obj(beak, 'Goose_Beak', 'M_GooseDark'), obj(cheeks, 'Goose_Cheeks', 'M_FeltWhite'), obj(eyes, 'Goose_Eyes', 'M_HogEye')]
    # 翅膀：沿翼展收窄、往后掠的毛毡翼面 + 翼尖四根深色初级飞羽（第二个材质）；枢轴在肩部
    SPAN = 0.044
    for side, sx in (('L', -1), ('R', 1)):
        sh = Vector((sx * 0.0085, 0.0068, 0.006))
        wing = ellipsoid((0, 0, 0), (1, 1, 1), None, 28, 16)
        for v in wing.verts:
            x, y, z = v.co.x, v.co.y, v.co.z
            t = (x * sx + 1) * 0.5                          # 0 翅根 → 1 翅尖
            chord = 0.021 * (1 - 0.5 * t) * (0.75 + 0.25 * math.sqrt(max(0.0, 1 - (2 * t - 1) ** 2)))
            th = 0.0032 * (1 - 0.5 * t)
            zc = 0.002 - 0.007 * t ** 1.4                   # 往后掠
            arch = 0.0016 * math.sin(math.pi * t) + 0.0012 * (z * 0.5 + 0.5)   # 翼面微拱，前缘略厚高
            v.co = Vector((sh.x + sx * t * SPAN * 0.82, sh.y + 0.001 + y * th + arch, sh.z + zc + z * chord * 0.5))
        n_main = len(wing.faces)
        tips = bmesh.new()
        for k in range(4):
            a = 0.25 + k * 0.22                             # 飞羽往后张开
            base = Vector((sh.x + sx * SPAN * (0.64 + 0.04 * k), sh.y + 0.0012, sh.z - 0.004 - 0.0015 * k))
            d = Vector((sx * math.cos(a), 0.0, -math.sin(a)))
            L = 0.013 - 0.0012 * k
            f = ellipsoid((0, 0, 0), (0.0022, 0.0007, L * 0.5), None, 12, 6)
            q = Vector((0, 0, 1)).rotation_difference(d)
            for v in f.verts: v.co = q @ v.co + base + d * L * 0.45
            P.merge(tips, f)
        wo = obj(merge(wing, tips), f'Goose_Wing{side}', 'M_GooseBody')
        wo.data.materials.append(M('M_GooseDark'))
        for pi, poly in enumerate(wo.data.polygons): poly.material_index = 0 if pi < n_main else 1
        off = P.U(sh.x, sh.y, sh.z)
        for v in wo.data.vertices: v.co = v.co - off
        wo.location = off
        objs.append(wo)
    export('Goose', objs)


# ───────── 栖木 ─────────
def perch():
    """毛毡树枝栖木：两根分叉的支脚（脚下张开）+ 一根微弯的横杆（带节疤）+ 两片小叶；底面 y=0，横杆沿 X"""
    def lumpy(pts, r, seg, taper=0.3, seed=0):
        return tube(pts, r, seg, lambda u: (1 - taper * u) * (1 + 0.08 * math.sin(u * 17 + seed)))
    bm = bmesh.new()
    for sx in (-1, 1):
        x = sx * 0.034
        P.merge(bm, lumpy([(x, -0.001, 0.0), (x - sx * 0.0015, 0.018, 0.001), (x, 0.036, 0.0), (x + sx * 0.002, 0.047, -0.001)], 0.0042, 12, 0.3, sx))
        P.merge(bm, lumpy([(x - sx * 0.0005, 0.03, 0.0), (x - sx * 0.008, 0.042, 0.003), (x - sx * 0.011, 0.05, 0.004)], 0.0022, 10, 0.45, 2 + sx))   # 分叉
        for a in (0.6, 2.4, 4.3):   # 脚下三条小根
            d = Vector((math.cos(a + sx), 0, math.sin(a + sx)))
            P.merge(bm, tube([Vector((x, 0.004, 0)), Vector((x, 0.0012, 0)) + d * 0.006, Vector((x, -0.0006, 0)) + d * 0.0095], 0.0022, 8, lambda u: 1 - 0.6 * u))
    P.merge(bm, lumpy([(-0.05, 0.0478, 0.0), (-0.02, 0.0496, 0.001), (0.01, 0.0492, -0.001), (0.05, 0.048, 0.0)], 0.0034, 12, 0.15, 5))
    P.merge(bm, ellipsoid((0.006, 0.0512, 0.0), (0.0032, 0.0022, 0.0032), None, 10, 6))     # 节疤
    leaves = bmesh.new()
    for x, a in ((-0.03, 0.5), (0.018, -0.4)):
        lf = ellipsoid((0, 0, 0.0045), (0.0032, 0.0011, 0.0055), None, 14, 8)
        for v in lf.verts: v.co.y += 0.25 * 0.0032 * (v.co.x / 0.0032) ** 2 * 0.004 / 0.0011
        q = Quaternion((0, 1, 0), a) @ Quaternion((1, 0, 0), -0.6)
        for v in lf.verts: v.co = q @ v.co + Vector((x, 0.0515, 0.0))
        P.merge(leaves, lf)
    export('Perch', [obj(bm, 'Perch_Wood', 'M_Bark'), obj(leaves, 'Perch_Leaves', 'M_Stem')])


# ───────── 原木 ─────────
def log():
    L, r = 0.23, 0.0135
    def rf(a, y):
        return 1 + 0.06 * noise.noise(Vector((math.cos(a) * 2, math.sin(a) * 2, y * 60))) + 0.03 * math.sin(a * 9)
    body = lathe_y([(0, -L / 2), (r * 0.8, -L / 2), (r, -L / 2 + 0.003)] + [(r, -L / 2 + 0.003 + (L - 0.006) * k / 12) for k in range(1, 12)] +
                   [(r, L / 2 - 0.003), (r * 0.8, L / 2), (0, L / 2)], 20, rf)
    xform(body, Matrix.Rotation(math.pi / 2, 4, 'X'))
    ends = bmesh.new()
    for zz in (-L / 2, L / 2):
        e = lathe_y([(0, -0.0006), (r * 0.82, -0.0006), (r * 0.82, 0.0006), (0, 0.0006)], 20)
        xform(e, Matrix.Translation((0, 0, zz)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
        P.merge(ends, e)
    knot = ellipsoid((r * 0.95, 0.002, 0.04), (0.003, 0.004, 0.004), seg=10, rings=6)
    export('Log', [obj(merge(body, knot), 'Log_Bark', 'M_Bark'), obj(ends, 'Log_Ends', 'M_Wood')])


# ───────── 踏脚石 ─────────
def stones():
    objs = []
    for i in range(3):
        bm = ellipsoid((0, 0.008, 0), (0.022 - i * 0.002, 0.0095, 0.018 + i * 0.002), Quaternion((0, 1, 0), i * 1.1), 20, 12, bump=0.12, seed=i * 3.1)
        for v in bm.verts:
            if v.co.y < 0: v.co.y = 0
        objs.append(obj(bm, f'Stone_{i}', 'M_Stone'))
    export('Stones', objs)


# ───────── 花朵电梯 ─────────
def flower():
    stem = tube([(0, 0, 0), (0.002, 0.33, 0.001), (-0.001, 0.66, -0.001), (0, 1.0, 0)], 0.0045, 10)
    for v in stem.verts:  # 单位高度：半径不随缩放变粗，运行时只缩放 Y
        pass
    bud = lathe_y([(0, 0.0), (0.008, 0.004), (0.0125, 0.013), (0.011, 0.024), (0.006, 0.032), (0, 0.037)], 24,
                  lambda a, y: 1 + 0.08 * math.cos(a * 5))
    sepals = bmesh.new()
    for k in range(5):
        a = k * TAU / 5
        P.merge(sepals, ellipsoid((math.cos(a) * 0.006, 0.006, math.sin(a) * 0.006), (0.0045, 0.0085, 0.0018), Quaternion((-math.sin(a), 0, math.cos(a)), 0.5) @ Quaternion((0, 1, 0), -a), 10, 6))
    head = bmesh.new()
    for k in range(8):
        a = k * TAU / 8
        q = Quaternion((0, 1, 0), -a) @ Quaternion((0, 0, 1), 0.18)
        P.merge(head, ellipsoid((math.cos(a) * 0.023, 0.002, math.sin(a) * 0.023), (0.019, 0.0028, 0.011), q, 16, 8))
    for k in range(8):   # 第二层小花瓣
        a = k * TAU / 8 + TAU / 16
        q = Quaternion((0, 1, 0), -a) @ Quaternion((0, 0, 1), 0.32)
        P.merge(head, ellipsoid((math.cos(a) * 0.016, 0.0045, math.sin(a) * 0.016), (0.012, 0.0024, 0.008), q, 14, 8))
    core = ellipsoid((0, 0.0045, 0), (0.0125, 0.0035, 0.0125), None, 20, 10, bump=0.05)
    leaf = ellipsoid((0.016, 0.0, 0), (0.016, 0.0022, 0.0065), Quaternion((0, 0, 1), 0.35), 14, 8)
    export('Flower', [obj(stem, 'Flower_Stem', 'M_Stem'), obj(bud, 'Flower_Bud', 'M_Petal'), obj(sepals, 'Flower_Sepals', 'M_Stem'),
                      obj(head, 'Flower_Head', 'M_Petal'), obj(core, 'Flower_Core', 'M_FeltYellow'), obj(leaf, 'Flower_Leaf', 'M_Stem')])


# ───────── 蒲公英 ─────────
def dandelion():
    stem = tube([(0, 0, 0), (0.003, 0.5, 0), (0, 1.0, 0)], 0.0016, 8)
    puff = bmesh.new()
    core = ellipsoid((0, 0, 0), (0.004, 0.004, 0.004), None, 10, 6)
    P.merge(puff, core)
    golden = math.pi * (3 - math.sqrt(5))
    N = 70
    for i in range(N):
        y = 1 - (i + 0.5) / N * 2
        rr = math.sqrt(1 - y * y); a = golden * i
        d = Vector((math.cos(a) * rr, y, math.sin(a) * rr))
        if d.y < -0.6: continue
        P.merge(puff, tube([tuple(d * 0.003), tuple(d * 0.013)], 0.00035, 3))
        P.merge(puff, ellipsoid(tuple(d * 0.0145), (0.0017, 0.0017, 0.0017), None, 6, 4))
    bloom = bmesh.new()
    for k in range(18):
        a = k * TAU / 18
        P.merge(bloom, ellipsoid((math.cos(a) * 0.006, 0.001, math.sin(a) * 0.006), (0.0055, 0.0012, 0.0016), Quaternion((0, 1, 0), -a), 8, 5))
    P.merge(bloom, ellipsoid((0, 0.002, 0), (0.004, 0.003, 0.004), None, 10, 6))
    export('Dandelion', [obj(stem, 'Dande_Stem', 'M_Stem'), obj(puff, 'Dande_Puff', 'M_Fluff'), obj(bloom, 'Dande_Bloom', 'M_FeltYellow')])


# ───────── 冰阶 ─────────
def icesteps():
    H, W, n = 0.11, 0.12, 4
    bm = bmesh.new()
    for i in range(n):
        d = 0.014 * (n - i)
        P.merge(bm, rbox((0, H * (i + 0.5) / n, -d / 2), (W * (0.96 - i * 0.04), H / n * 1.02, d), 0.25,
                         Quaternion((0, 1, 0), (random.random() - 0.5) * 0.04)))
    # 冰柱挂在最上面一级的前沿下（逐个平移）
    ic2 = bmesh.new()
    for k in range(7):
        x = (k - 3) * W / 7.5
        L = 0.012 + (k * 37 % 10) / 10 * 0.016
        b = lathe_y([(0, -L), (0.0012, -L * 0.6), (0.0028, -0.001), (0.0032, 0.0), (0, 0.0005)], 8)
        xform(b, Matrix.Translation((x, H - 0.001, -0.014 * 1 - 0.002)))
        P.merge(ic2, b)
    export('IceSteps', [obj(bm, 'Ice_Steps', 'M_Ice'), obj(ic2, 'Ice_Icicles', 'M_Ice')])


# ───────── 树 ─────────
def tree(name, trunk_h, canopy, spread, fruits):
    rnd = random.Random(hash(name) & 0xffff)
    trunk = tube([(0, 0, 0), (0.002, trunk_h * 0.5, 0.001), (-0.002, trunk_h, 0)], 0.0085, 10, lambda u: 1 - 0.35 * u)
    root = lathe_y([(0, 0.0), (0.016, 0.0), (0.011, 0.004), (0.0085, 0.01), (0, 0.012)], 14, lambda a, y: 1 + 0.25 * math.cos(a * 4))
    P.merge(trunk, root)
    for k in range(5):
        a = k * TAU / 5 + rnd.random()
        p0 = Vector((0, trunk_h * (0.72 + 0.05 * k), 0))
        p1 = p0 + Vector((math.cos(a) * spread * 0.55, 0.02 + rnd.random() * 0.02, math.sin(a) * spread * 0.55))
        P.merge(trunk, tube([tuple(p0), tuple(p0.lerp(p1, 0.5) + Vector((0, 0.006, 0))), tuple(p1)], 0.003, 6, lambda u: 1 - 0.6 * u))
    can = bmesh.new()
    blobs = []
    for k in range(canopy):
        a = rnd.random() * TAU; rr = spread * (0.15 + 0.6 * rnd.random()); h = trunk_h + 0.012 + rnd.random() * spread * 0.7
        r = spread * (0.42 + 0.22 * rnd.random())
        blobs.append((Vector((math.cos(a) * rr, h, math.sin(a) * rr)), r))
        P.merge(can, ellipsoid((math.cos(a) * rr, h, math.sin(a) * rr), (r, r * 0.86, r), None, 28, 18, bump=0.07, seed=k))
    blossom = bmesh.new(); fr = bmesh.new()
    for i in range(60):
        c, r = blobs[i % len(blobs)]
        d = Vector((rnd.random() - 0.5, rnd.random() * 0.9 - 0.2, rnd.random() - 0.5)).normalized()
        p = c + d * r * 0.98
        P.merge(blossom, ellipsoid(tuple(p), (0.0042, 0.0024, 0.0042), None, 8, 5))
    for i in range(fruits):
        c, r = blobs[i % len(blobs)]
        d = Vector((rnd.random() - 0.5, -rnd.random() * 0.5, rnd.random() - 0.5)).normalized()
        p = c + d * r * 0.96
        P.merge(fr, ellipsoid(tuple(p), (0.0068, 0.0068, 0.0068), None, 16, 10))
    objs = [obj(trunk, 'Tree_Trunk', 'M_Bark'), obj(can, 'Tree_Canopy', 'M_Foliage'), obj(blossom, 'Tree_Blossom', 'M_FeltWhite')]
    if fruits: objs.append(obj(fr, 'Tree_Fruits', 'M_RedFruit'))
    export(name, objs)


def sapling():
    st = tube([(0, 0, 0), (0.001, 0.02, 0), (-0.001, 0.04, 0.001)], 0.0022, 8, lambda u: 1 - 0.4 * u)
    lv = bmesh.new()
    for s in (-1, 1):
        P.merge(lv, ellipsoid((s * 0.007, 0.034, 0), (0.007, 0.0012, 0.0035), Quaternion((0, 0, 1), s * -0.5), 12, 6))
    export('Sapling', [obj(st, 'Sapling_Stem', 'M_Bark'), obj(lv, 'Sapling_Leaves', 'M_Foliage')])


# ───────── 小件 ─────────
def vineleaf():
    """一片毛毡藤叶：厚实的心形叶（叶基两个圆耳、钝尖头、中间鼓边缘薄、叶脉压一道浅沟、两边略往上卷）+ 短叶柄；叶柄在原点，叶尖朝 +Z（Unity 坐标）"""
    L, W, T = 0.013, 0.0052, 0.0011
    bm = ellipsoid((0, 0, 0), (1, 1, 1), None, 24, 16)
    for v in bm.verts:
        x, y, z = v.co.x, v.co.y, v.co.z            # 单位球（Unity 坐标）：z 叶长方向，y 厚度
        u = (z + 1) * 0.5                           # 0 叶基 → 1 叶尖
        lobe = 1 + 0.45 * math.exp(-((u - 0.2) / 0.13) ** 2)                 # 叶基两个圆耳
        w = W * (math.sin(math.pi * min(1.0, u)) ** 0.55) * (1 - 0.3 * u) * lobe
        t = T * (0.45 + 0.55 * math.sin(math.pi * u))
        notch = 0.0016 * math.exp(-(x / 0.3) ** 2) * math.exp(-(u / 0.1) ** 2)  # 叶基中间的凹口
        vein = 0.00035 * math.exp(-(x / 0.12) ** 2) * (1 if y > 0 else 0)       # 叶面中脉压一道浅沟
        v.co = Vector((x * w, y * t - vein + 0.22 * W * x * x, u * L + notch))
    stem = tube([(0, 0.0, -0.0035), (0, 0.0002, 0.0012)], 0.0006, 8)
    export('VineLeaf', [obj(merge(bm, stem), 'VineLeaf', 'M_Stem')])


def puff():
    """蒲公英绒球：一团白羊毛小绒球（表面一簇簇鼓包），底部一点绿色花托；枢轴在球心。Unity 里再罩一层长绒毛壳"""
    core = ellipsoid((0, 0, 0), (0.014, 0.014, 0.014), None, 40, 28, bump=0.0, seed=2)
    for v in core.verts:
        n = v.co.normalized()
        k = 1 + 0.10 * noise.noise(n * 5.0) + 0.05 * noise.noise(n * 11.0 + Vector((3, 1, 2)))
        v.co = n * 0.014 * k
    cup = ellipsoid((0, -0.0128, 0), (0.0035, 0.002, 0.0035), None, 12, 8)
    export('DandelionPuff', [obj(core, 'Puff_Wool', 'M_Fluff'), obj(cup, 'Puff_Cup', 'M_Stem')])


def bee():
    body = ellipsoid((0, 0, 0), (0.0042, 0.0038, 0.0058), None, 14, 10)
    stripes = bmesh.new()
    for z in (-0.0016, 0.0016):
        P.merge(stripes, ellipsoid((0, 0, z), (0.0044, 0.004, 0.0009), None, 14, 6))
    P.merge(stripes, ellipsoid((0, 0.0005, 0.0058), (0.0025, 0.0025, 0.0022), None, 10, 6))
    wings = bmesh.new()
    for s in (-1, 1):
        P.merge(wings, ellipsoid((s * 0.004, 0.0045, -0.0005), (0.004, 0.0004, 0.0026), Quaternion((0, 0, 1), s * 0.4), 10, 6))
    export('Bee', [obj(body, 'Bee_Body', 'M_BeeYellow'), obj(stripes, 'Bee_Stripes', 'M_BeeBlack'), obj(wings, 'Bee_Wings', 'M_Wing')])


def berry():
    b = bmesh.new()
    for i, (x, z, r) in enumerate([(0.0, 0.0, 0.0075), (0.008, 0.004, 0.0065), (-0.006, 0.006, 0.006)]):
        P.merge(b, ellipsoid((x, r, z), (r, r, r), None, 14, 10))
        P.merge(b, ellipsoid((x, r * 2 - 0.0005, z), (r * 0.35, r * 0.15, r * 0.35), None, 8, 4))   # 果顶的小冠
    lf = ellipsoid((0.0, 0.016, -0.004), (0.0085, 0.0013, 0.004), Quaternion((1, 0, 0), 0.3), 12, 6)
    export('Berry', [obj(b, 'Berry_Fruits', 'M_Berry'), obj(lf, 'Berry_Leaf', 'M_Stem')])


def redfruit():
    export('RedFruit', [obj(ellipsoid((0, 0, 0), (0.0085, 0.008, 0.0085), None, 16, 10, bump=0.04), 'RedFruit', 'M_RedFruit')])


def snowball():
    export('Snowball', [obj(ellipsoid((0, 0.03, 0), (0.03, 0.03, 0.03), None, 40, 28, bump=0.06, seed=4), 'Snowball_Wool', 'M_FeltWhite')])   # 枢轴在底部


def jar():
    R = 0.16
    glass = lathe_y([(0, R * 1.04), (R * 0.12, R * 1.035), (R * 0.45, R * 0.95), (R * 0.75, R * 0.76), (R * 0.93, R * 0.48), (R * 0.995, R * 0.15), (R, 0.0),
                     (R * 0.985, 0.0), (R * 0.98, R * 0.15), (R * 0.915, R * 0.48), (R * 0.735, R * 0.75), (R * 0.44, R * 0.935), (R * 0.12, R * 1.02), (0, R * 1.025)], 64)
    rim = P.torus(R * 1.005, 0.008, 64, 12)
    xform(rim, Matrix.Rotation(-math.pi / 2, 4, 'X') @ Matrix.Translation((0, 0, 0)))
    for v in rim.verts: v.co.y = v.co.y * 0.8 + 0.004
    # 车削轮廓首尾不在轴上 → 自己闭合成环（lathe_y 不会封顶），补两个端环面
    knob = lathe_y([(0, R * 1.03), (0.012, R * 1.03), (0.016, R * 1.05), (0.013, R * 1.08), (0, R * 1.09)], 24)
    export('Jar', [obj(glass, 'Jar_Glass', 'M_Glass'), obj(rim, 'Jar_Rim', 'M_Wood'), obj(knob, 'Jar_Knob', 'M_WoodDark')])


def hogleg():
    leg = lathe_y([(0, 0.0), (0.0042, -0.0005), (0.0046, -0.006), (0.0044, -0.0095), (0.0032, -0.0112), (0, -0.0115)], 14)
    export('HogLeg', [obj(leg, 'HogLeg', 'M_HogFace')])


P.reset()
random.seed(7)
for n, f in [('Bridge', bridge), ('WindmillSails', sails), ('Goose', goose), ('Perch', perch), ('Log', log), ('Stones', stones),
             ('Flower', flower), ('Dandelion', dandelion), ('IceSteps', icesteps), ('Sapling', sapling), ('VineLeaf', vineleaf),
             ('Bee', bee), ('DandelionPuff', puff), ('Berry', berry), ('RedFruit', redfruit), ('Snowball', snowball), ('Jar', jar), ('HogLeg', hogleg)]:
    if want(n): f()
if want('TreeFruit'): tree('TreeFruit', 0.075, 9, 0.05, 10)
if want('TreeLeaf'): tree('TreeLeaf', 0.07, 8, 0.045, 0)
print('PROPS DONE')
