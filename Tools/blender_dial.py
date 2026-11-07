"""四季转盘（Blender 里运行）：Blender -b -P Tools/blender_dial.py -- <输出 fbx>

几何按 Unity 本地坐标写（x 右、y 上、正面朝 -Z，半径 R = 0.068 m），最后统一换算成 Blender 坐标再导出。
部件（每个都是封闭流形，各自一个物体，便于 Unity 里单独高亮 / 转动）：
  Dial_Body     木头底盘：背板 + 倒角外缘 + 凸起的边沿圈 + 十字分隔木条 + 四季分界卡位刻痕
  Dial_Pad_0..3 四块毛毡软垫（春夏秋冬，中间鼓起像小枕头）
  Dial_Icon_0..3 奶油色毛毡贴花：五瓣花 / 太阳 / 枫叶 / 雪花（花心另有一颗黄色小珠）
  Dial_Pointer  叶片形木指针（绕中心转）
  Dial_Knob     中心钮：木头圆顶 + 黄铜圈
扇区方位（站在正面看）：春 左上、夏 右上、秋 右下、冬 左下 —— 顺时针依次是春夏秋冬。
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import proc_lib as P

OUT = sys.argv[sys.argv.index('--') + 1]
R = 0.068
FACE_Z = -0.0045          # 盘面（软垫底）
QUAD = {0: 135, 1: 45, 2: -45, 3: -135}    # 春夏秋冬扇区中心角（度，x 右为 0，逆时针为正）

P.reset()


def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1)
    return m


MATS = {
    'M_Wood': mat('M_Wood', (0.72, 0.52, 0.32)),
    'M_WoodDark': mat('M_WoodDark', (0.45, 0.29, 0.16)),
    'M_PadSpring': mat('M_PadSpring', (0.96, 0.62, 0.74)),
    'M_PadSummer': mat('M_PadSummer', (1.0, 0.8, 0.27)),
    'M_PadAutumn': mat('M_PadAutumn', (0.93, 0.5, 0.22)),
    'M_PadWinter': mat('M_PadWinter', (0.55, 0.8, 0.97)),
    'M_FeltCream': mat('M_FeltCream', (0.98, 0.95, 0.88)),
    'M_FeltYellow': mat('M_FeltYellow', (1.0, 0.82, 0.3)),
    'M_Brass': mat('M_Brass', (0.85, 0.66, 0.3)),
}
PAD_MAT = ['M_PadSpring', 'M_PadSummer', 'M_PadAutumn', 'M_PadWinter']


def to_unity_obj(bm, name, mats):
    """bm 里的坐标是 Unity 坐标 → 换算成 Blender 坐标（含镜像，重算法线）→ 建物体并挂材质（mats: [(材质名, 面筛选)]，默认全部第一个）"""
    for v in bm.verts:
        v.co = P.U(v.co.x, v.co.y, v.co.z)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me); bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(ob)
    for m in mats:
        me.materials.append(MATS[m])
    for p in me.polygons:
        p.use_smooth = True
    return ob


def lathe_z(profile, seg=96):
    """绕 Unity Z 轴车削（profile: [(r, z)]，首尾 r=0 → 封闭）。proc_lib.lathe 本来就是绕 bmesh 的 Z 轴，这里 bmesh 坐标即 Unity 坐标。"""
    return P.lathe(profile, seg)


# ───────── 底盘 ─────────
def body():
    prof = [(0.0, 0.0065), (R * 0.97, 0.0065), (R * 0.995, 0.0055), (R, 0.004), (R, -0.0035),
            (R * 0.995, -0.0068), (R * 0.985, -0.0086), (R * 0.955, -0.0089), (R * 0.935, -0.0078),
            (R * 0.925, FACE_Z - 0.0002), (R * 0.2, FACE_Z), (0.0, FACE_Z)]
    bm = lathe_z(prof, 128)
    # 十字分隔木条（四季分界：0°、90°、180°、270°）
    for k in range(4):
        a = math.radians(k * 90)
        d = Vector((math.cos(a), math.sin(a), 0)); n = Vector((-d.y, d.x, 0))
        r0, r1, w, h = R * 0.16, R * 0.93, 0.0032, 0.0052
        b2 = bmesh.new()
        bmesh.ops.create_cube(b2, size=1.0)
        bmesh.ops.bevel(b2, geom=b2.edges[:], offset=0.18, segments=2, affect='EDGES', profile=0.6)
        for v in b2.verts:
            p = v.co
            v.co = d * ((p.x + 0.5) * (r1 - r0) + r0) + n * (p.y * w) + Vector((0, 0, FACE_Z - h / 2 + p.z * h))
        P.merge(bm, b2)
    # 外圈四季分界处的卡位刻痕（深色小木珠，凸出在边沿外侧，手感像档位）
    for k in range(4):
        a = math.radians(k * 90)
        b2 = bmesh.new(); bmesh.ops.create_uvsphere(b2, u_segments=12, v_segments=8, radius=0.0042)
        for v in b2.verts: v.co = v.co + Vector((math.cos(a) * (R + 0.0005), math.sin(a) * (R + 0.0005), 0))
        P.merge(bm, b2)
    return to_unity_obj(bm, 'Dial_Body', ['M_Wood'])


# ───────── 四块毛毡软垫 ─────────
def pad(q):
    c = QUAD[q]
    a0, a1 = math.radians(c - 45 + 3.2), math.radians(c + 45 - 3.2)
    r0, r1 = R * 0.19, R * 0.9
    NA, NR = 40, 18
    bm = bmesh.new()
    top, bot = [], []
    for i in range(NR + 1):
        tr = i / NR
        rr = r0 + (r1 - r0) * tr
        rowT, rowB = [], []
        for j in range(NA + 1):
            ta = j / NA
            a = a0 + (a1 - a0) * ta
            # 软垫：中间鼓起，四边圆润地压下去
            puff = (math.sin(math.pi * tr) ** 0.45) * (math.sin(math.pi * ta) ** 0.45)
            h = 0.0011 + 0.0042 * puff
            rowT.append(bm.verts.new(Vector((math.cos(a) * rr, math.sin(a) * rr, FACE_Z - h))))
            rowB.append(bm.verts.new(Vector((math.cos(a) * rr, math.sin(a) * rr, FACE_Z + 0.0004))))
        top.append(rowT); bot.append(rowB)
    for i in range(NR):
        for j in range(NA):
            bm.faces.new((top[i][j], top[i][j + 1], top[i + 1][j + 1], top[i + 1][j]))
            bm.faces.new((bot[i][j], bot[i + 1][j], bot[i + 1][j + 1], bot[i][j + 1]))
    # 四周侧壁
    ring = [(i, 0) for i in range(NR)] + [(NR, j) for j in range(NA)] + [(i, NA) for i in range(NR, 0, -1)] + [(0, j) for j in range(NA, 0, -1)]
    for k in range(len(ring)):
        (i0, j0), (i1, j1) = ring[k], ring[(k + 1) % len(ring)]
        bm.faces.new((top[i0][j0], bot[i0][j0], bot[i1][j1], top[i1][j1]))
    return to_unity_obj(bm, f'Dial_Pad_{q}', [PAD_MAT[q]])


# ───────── 贴花 ─────────
def slab_unity(outline, thick, z_front, cx, cy, scale):
    """XY 轮廓（单位尺寸）→ 缩放平移 → 在 z_front 处朝前挤出 thick（边缘倒圆）"""
    pts = [(cx + x * scale, cy + y * scale) for x, y in outline]
    bm = bmesh.new()
    vt = [bm.verts.new(Vector((x, y, z_front))) for x, y in pts]
    vb = [bm.verts.new(Vector((x, y, z_front + thick))) for x, y in pts]
    bm.faces.new(vt[::-1]); bm.faces.new(vb)
    n = len(pts)
    for k in range(n):
        bm.faces.new((vt[k], vt[(k + 1) % n], vb[(k + 1) % n], vb[k]))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    try:
        bmesh.ops.bevel(bm, geom=[e for e in bm.edges if e.verts[0].co.z == z_front and e.verts[1].co.z == z_front],
                        offset=thick * 0.45, segments=2, affect='EDGES', profile=0.5, clamp_overlap=True)
    except Exception:
        pass
    return bm


def polar(rf, n=120):
    return [(math.cos(t) * rf(t), math.sin(t) * rf(t)) for t in (i / n * math.tau for i in range(n))]


def icons():
    obs = []
    rr = R * 0.53
    z = FACE_Z - 0.0055
    for q in range(4):
        a = math.radians(QUAD[q])
        cx, cy = math.cos(a) * rr, math.sin(a) * rr
        s = R * 0.2
        if q == 0:   # 春：五瓣花 + 黄色花心
            bm = slab_unity(polar(lambda t: 0.55 + 0.45 * abs(math.cos(2.5 * (t + math.pi / 2)))), 0.0016, z, cx, cy, s)
            c = bmesh.new(); bmesh.ops.create_uvsphere(c, u_segments=14, v_segments=8, radius=s * 0.24)
            for v in c.verts: v.co = Vector((v.co.x + cx, v.co.y + cy, v.co.z * 0.6 + z))
            obs.append(to_unity_obj(c, 'Dial_IconCore_0', ['M_FeltYellow']))
        elif q == 1:  # 夏：太阳（圆盘 + 8 道三角光芒）
            bm = slab_unity(polar(lambda t: 0.5, 64), 0.0016, z, cx, cy, s)
            for k in range(8):
                ang = k * math.pi / 4 + math.pi / 8
                d = (math.cos(ang), math.sin(ang)); n = (-d[1], d[0])
                ray = [(d[0] * 0.62 + n[0] * 0.13, d[1] * 0.62 + n[1] * 0.13), (d[0] * 0.98, d[1] * 0.98), (d[0] * 0.62 - n[0] * 0.13, d[1] * 0.62 - n[1] * 0.13)]
                P.merge(bm, slab_unity(ray, 0.0014, z, cx, cy, s))
        elif q == 2:  # 秋：经典五裂枫叶（叶尖朝上，带叶柄）
            right = [(0.00, 1.00), (0.10, 0.78), (0.27, 0.87), (0.22, 0.45), (0.49, 0.70), (0.56, 0.57), (0.81, 0.63), (0.72, 0.38),
                     (0.88, 0.30), (0.52, 0.04), (0.59, -0.11), (0.30, -0.06), (0.06, -0.22), (0.05, -0.62)]
            left = [(-x, y) for x, y in reversed(right)]          # 从左下叶柄回到叶尖
            leaf = right + left[:-1]                                 # 去掉重复的叶尖
            leaf = leaf[::-1]   # 逆时针
            bm = slab_unity([(x, y * 0.95 - 0.1) for x, y in leaf], 0.0016, z, cx, cy, s * 1.0)
        else:          # 冬：雪花（6 条主臂 + 每条两对小枝）
            bm = bmesh.new()
            for k in range(6):
                ang = k * math.pi / 3 + math.pi / 2
                d = (math.cos(ang), math.sin(ang)); n = (-d[1], d[0])
                w = 0.085
                arm = [(n[0] * w, n[1] * w), (d[0] + n[0] * w * 0.7, d[1] + n[1] * w * 0.7), (d[0] - n[0] * w * 0.7, d[1] - n[1] * w * 0.7), (-n[0] * w, -n[1] * w)]
                P.merge(bm, slab_unity(arm, 0.0016, z, cx, cy, s))
                for f in (0.45, 0.72):
                    for sg in (-1, 1):
                        ba = ang + sg * 0.75
                        bd = (math.cos(ba), math.sin(ba)); bn = (-bd[1], bd[0]); L = 0.32 - (f - 0.45) * 0.4
                        o = (d[0] * f, d[1] * f)
                        br = [(o[0] + bn[0] * 0.05, o[1] + bn[1] * 0.05), (o[0] + bd[0] * L + bn[0] * 0.04, o[1] + bd[1] * L + bn[1] * 0.04),
                              (o[0] + bd[0] * L - bn[0] * 0.04, o[1] + bd[1] * L - bn[1] * 0.04), (o[0] - bn[0] * 0.05, o[1] - bn[1] * 0.05)]
                        P.merge(bm, slab_unity(br, 0.0016, z, cx, cy, s))
            c = bmesh.new(); bmesh.ops.create_uvsphere(c, u_segments=12, v_segments=8, radius=s * 0.13)
            for v in c.verts: v.co = Vector((v.co.x + cx, v.co.y + cy, v.co.z * 0.5 + z))
            P.merge(bm, c)
        obs.append(to_unity_obj(bm, f'Dial_Icon_{q}', ['M_FeltCream']))
    return obs


# ───────── 指针与中心钮 ─────────
def pointer():
    # 叶片形木指针：沿 +X，从中心伸到 0.8R，中间厚、边缘薄
    L = R * 0.8
    pts = []
    for i in range(41):
        t = i / 40
        w = 0.0062 * math.sin(math.pi * min(1, t * 1.15)) ** 0.7 * (1 - 0.15 * t) + 0.0009
        pts.append((t * L, w))
    outline = pts + [(x, -y) for x, y in pts[::-1]]
    bm = slab_unity(outline, 0.0026, FACE_Z - 0.0105, 0, 0, 1)
    # 叶脉：一条细木棱
    b2 = bmesh.new(); bmesh.ops.create_cube(b2, size=1.0)
    for v in b2.verts: v.co = Vector(((v.co.x + 0.5) * L * 0.88, v.co.y * 0.0012, FACE_Z - 0.0112 + v.co.z * 0.0012))
    P.merge(bm, b2)
    return to_unity_obj(bm, 'Dial_Pointer', ['M_WoodDark'])


def knob():
    bm = lathe_z([(0.0, FACE_Z - 0.008), (0.0105, FACE_Z - 0.008), (0.0115, FACE_Z - 0.0105), (0.0098, FACE_Z - 0.0145), (0.006, FACE_Z - 0.0172), (0.0, FACE_Z - 0.0178)], 48)
    ring = P.torus(0.0112, 0.0016, 48, 10)
    for v in ring.verts: v.co.z += FACE_Z - 0.0098
    ob = to_unity_obj(bm, 'Dial_Knob', ['M_Wood'])
    ob2 = to_unity_obj(ring, 'Dial_KnobRing', ['M_Brass'])
    return [ob, ob2]


objs = [body()] + [pad(q) for q in range(4)] + icons() + [pointer()] + knob()
for ob in objs:
    bm = bmesh.new(); bm.from_mesh(ob.data); bmesh.ops.triangulate(bm, faces=bm.faces); bm.to_mesh(ob.data); bm.free()
bpy.ops.object.select_all(action='DESELECT')
for ob in objs: ob.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         axis_forward='-Z', axis_up='Y', object_types={'MESH'}, mesh_smooth_type='FACE', bake_space_transform=True)
print('DIAL OK', len(objs), 'objects ->', OUT)
