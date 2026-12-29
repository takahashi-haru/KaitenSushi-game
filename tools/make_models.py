# 寿司ネタと客の手の 3D モデルを作る（Blender で実行する）
#   Blender -b -P tools/make_models.py -- <プロジェクトの場所>
#   最後にネタの名前（tamago など）を足すと、それだけを作り直す（見本の画像も作るときは catalog も足す）
# 出力: Assets/Resources/Sushi/*.fbx, Tex/*.png, materials.json と、見本の Models/sushi_catalog.png
import bpy, bmesh, json, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

ROOT = sys.argv[sys.argv.index("--") + 1]
OUT = os.path.join(ROOT, "Assets", "Resources", "Sushi")
TEX = os.path.join(OUT, "Tex")
MOD = os.path.join(ROOT, "Models")
for d in (OUT, TEX, MOD):
    os.makedirs(d, exist_ok=True)


# Unity の座標（y が上、左手系）から Blender の座標へ
def U(p):
    return (-p[0], -p[2], p[1])


# ---------------- 絵（テクスチャ） ----------------
_tables = {}


def noise(x, y, seed=0):
    if seed not in _tables:
        _tables[seed] = np.random.default_rng(seed + 7).random((256, 256))
    t = _tables[seed]
    x, y = np.asarray(x, float), np.asarray(y, float)
    xi, yi = np.floor(x).astype(int), np.floor(y).astype(int)
    fx, fy = x - xi, y - yi
    fx, fy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b = t[xi % 256, yi % 256], t[(xi + 1) % 256, yi % 256]
    c, d = t[xi % 256, (yi + 1) % 256], t[(xi + 1) % 256, (yi + 1) % 256]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def band(x, width):
    s = np.clip(1 - np.abs((x % 1.0) - 0.5) / width, 0, 1)
    return s * s * (3 - 2 * s)


def mix(a, b, t):
    a = np.asarray(a, float)
    b = np.asarray(b, float)
    t = np.clip(t, 0, 1)[..., None]
    return a * (1 - t) + b * t


def fiber(u, v):
    return noise((u + v * 0.5) * 7, (v - u * 0.35) * 70, 3)


def paint(name, fn, w=512, h=256):
    u, v = np.meshgrid((np.arange(w) + 0.5) / w, (np.arange(h) + 0.5) / h)
    rgb = np.clip(fn(u, v), 0, 1)
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = rgb
    img = bpy.data.images.new(name, w, h, alpha=True)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = os.path.join(TEX, name + ".png")
    img.file_format = "PNG"
    img.save()


def fish(dark, light, grain=0.14, streak=None, streak_amount=0.0):
    def fn(u, v):
        c = mix(dark, light, noise(u * 5, v * 4, 1))
        c = c * (1 - grain / 2 + fiber(u, v) * grain)[..., None]
        if streak is not None:
            s = band(u * 6 + v * 1.5 + noise(u * 4, v * 4, 2) * 0.7, 0.08)
            c = mix(c, streak, s * streak_amount * noise(u * 9, v * 3, 4) * 1.7)
        return c
    return fn


def salmon_fn(u, v):
    c = mix((0.93, 0.31, 0.06), (1.0, 0.49, 0.18), noise(u * 6, v * 5, 1))
    c = c * (0.95 + fiber(u, v) * 0.1)[..., None]
    x = u * 6 - np.abs(v - 0.45) * 2.2 + noise(u * 8, v * 8, 2) * 0.22
    c = mix(c, (1.0, 0.84, 0.70), band(x, 0.13) * 0.95)
    return mix(c, (1.0, 0.75, 0.56), band(x * 2 + 0.3, 0.09) * 0.45)


def aburi_fn(u, v):
    c = salmon_fn(u, v)
    c = mix(c, (1.0, 0.70, 0.42), np.full(u.shape, 0.3))
    burn = np.clip((noise(u * 11, v * 7, 5) * 0.65 + noise(u * 30, v * 18, 6) * 0.35 - 0.52) * 5, 0, 1)
    c = mix(c, (0.62, 0.26, 0.04), burn)
    return mix(c, (0.20, 0.08, 0.02), np.clip(burn * 2 - 1.3, 0, 1))


def hamachi_fn(u, v):
    c = fish((0.90, 0.74, 0.66), (0.98, 0.88, 0.80), 0.08, (1.0, 0.95, 0.92), 0.7)(u, v)
    edge = v + (noise(u * 7, v * 7, 2) - 0.5) * 0.1
    c = mix(c, (0.55, 0.16, 0.15), np.clip((0.30 - edge) * 9, 0, 1))
    return mix(c, (0.80, 0.45, 0.40), band((edge - 0.33) * 2 + 0.5, 0.12) * 0.6)


def ika_fn(u, v):
    return mix((0.87, 0.85, 0.81), (0.98, 0.97, 0.93), noise(u * 14, v * 14, 1))


def engawa_fn(u, v):
    c = mix((0.88, 0.83, 0.74), (0.97, 0.94, 0.86), noise(u * 8, v * 8, 1))
    return mix(c, (0.74, 0.66, 0.56), band(u * 16 + noise(u * 5, v * 9, 2) * 0.5, 0.18) * 0.6)


def aji_fn(u, v):
    c = fish((0.78, 0.40, 0.36), (0.90, 0.60, 0.52), 0.12)(u, v)
    silver = mix((0.60, 0.64, 0.66), (0.86, 0.88, 0.88), noise(u * 40, v * 25, 3))
    edge = v + (noise(u * 6, v * 6, 2) - 0.5) * 0.14
    c = mix(c, silver, np.clip((edge - 0.52) * 10, 0, 1))
    c = mix(c, (0.16, 0.20, 0.22), np.clip((edge - 0.80) * 9, 0, 1))
    return mix(c, (0.94, 0.94, 0.92), band((edge - 0.5) * 2 + 0.5, 0.06))


def saba_fn(u, v):
    c = mix((0.83, 0.72, 0.62), (0.93, 0.84, 0.74), noise(u * 9, v * 9, 1))
    silver = mix((0.50, 0.58, 0.66), (0.80, 0.84, 0.88), noise(u * 30, v * 20, 3))
    edge = v + (noise(u * 6, v * 6, 2) - 0.5) * 0.1
    c = mix(c, silver, np.clip((edge - 0.45) * 12, 0, 1))
    wave = band(u * 9 + np.sin(v * 22) * 0.22 + noise(u * 12, v * 12, 4) * 0.5, 0.2)
    return mix(c, (0.08, 0.14, 0.24), wave * np.clip((edge - 0.60) * 8, 0, 1))


def anago_fn(u, v):
    c = mix((0.55, 0.30, 0.10), (0.80, 0.55, 0.25), noise(u * 7, v * 6, 1))
    c = mix(c, (0.93, 0.78, 0.52), band(u * 8 + noise(u * 6, v * 6, 2) * 0.6, 0.12) * 0.55)
    return mix(c, (0.25, 0.09, 0.02), np.clip((noise(u * 14, v * 10, 5) - 0.55) * 3.5, 0, 1) * 0.75)


def ebi_fn(u, v):
    c = mix((0.98, 0.80, 0.68), (1.0, 0.91, 0.83), noise(u * 9, v * 9, 1))
    x = u * 7 - np.abs(v - 0.5) * 1.3 + noise(u * 6, v * 6, 2) * 0.25
    c = mix(c, (0.93, 0.28, 0.07), band(x, 0.3) * (0.75 + noise(u * 20, v * 20, 3) * 0.35))
    return mix(c, (0.86, 0.34, 0.16), np.clip(1 - np.abs(v - 0.5) * 40, 0, 1) * 0.6)


def akaebi_fn(u, v):
    c = mix((0.95, 0.66, 0.60), (0.99, 0.84, 0.78), noise(u * 8, v * 8, 1))
    x = u * 5 - np.abs(v - 0.5) * 1.6 + noise(u * 7, v * 7, 2) * 0.4
    c = mix(c, (0.90, 0.22, 0.18), band(x, 0.22) * 0.55)
    return mix(c, (0.88, 0.16, 0.10), np.clip((u - 0.72) * 4, 0, 1))


def tamago_fn(u, v):
    """玉子焼き。絵の上 7 割は上の面、下 3 割は横から見える、くるくる巻いた層"""
    egg = mix((1.0, 0.80, 0.20), (1.0, 0.89, 0.36), noise(u * 7, v * 7, 1))
    # 上の面：うすい焼き色のまだらと、巻き終わりのすじ
    top = mix(egg, (0.86, 0.52, 0.12), np.clip((noise(u * 7, v * 9, 5) - 0.56) * 3.0, 0, 1) * 0.55)
    # 横の面：黄色い層の間に、細い焼き色の線
    t = v / 0.3 + (noise(u * 9, v * 3, 7) - 0.5) * 0.10
    line = band(t * 4.0, 0.10)
    side = mix(egg, (0.80, 0.47, 0.10), line * 0.75)
    c = np.where((v < 0.3)[..., None], side, top)
    return c * (0.96 + noise(u * 60, v * 30, 3) * 0.08)[..., None]


def hokki_fn(u, v):
    c = mix((0.93, 0.87, 0.74), (0.98, 0.94, 0.85), noise(u * 9, v * 9, 1))
    t = u + (noise(u * 6, v * 9, 2) - 0.5) * 0.25
    c = mix(c, (0.93, 0.36, 0.22), np.clip((t - 0.52) * 4, 0, 1))
    return mix(c, (0.70, 0.10, 0.12), np.clip((t - 0.80) * 6, 0, 1))


def akagai_fn(u, v):
    c = mix((0.93, 0.33, 0.08), (0.99, 0.58, 0.22), noise(u * 5, v * 7, 1))
    c = mix(c, (0.99, 0.80, 0.55), np.clip((0.45 - u) * 2.5, 0, 1))
    return c * (0.86 + band(v * 14 + noise(u * 6, v * 4, 2) * 0.6, 0.35) * 0.2)[..., None]


def batter_fn(u, v):
    c = mix((0.93, 0.66, 0.20), (1.0, 0.85, 0.42), noise(u * 22, v * 14, 1))
    return mix(c, (0.78, 0.44, 0.08), np.clip((noise(u * 45, v * 30, 2) - 0.6) * 3, 0, 1))


def patty_fn(u, v):
    c = mix((0.24, 0.09, 0.03), (0.46, 0.21, 0.08), noise(u * 18, v * 12, 1))
    return mix(c, (0.12, 0.04, 0.01), np.clip((noise(u * 8, v * 6, 2) - 0.55) * 4, 0, 1))


def nori_fn(u, v):
    k = noise(u * 40, v * 20, 1) * noise(u * 9, v * 5, 2) * 1.6
    return mix((0.012, 0.035, 0.022), (0.075, 0.135, 0.075), k)


def skin_fn(u, v):
    c = mix((0.93, 0.70, 0.60), (0.97, 0.78, 0.68), noise(u * 10, v * 10, 1))
    c = mix(c, (0.90, 0.55, 0.50), np.clip((noise(u * 5, v * 5, 2) - 0.55) * 2.5, 0, 1) * 0.45)
    return c * (0.975 + noise(u * 90, v * 90, 3) * 0.05)[..., None]


def cloth_fn(u, v):
    k = noise(u * 120, v * 120, 1) * 0.5 + noise(u * 8, v * 8, 2) * 0.5
    return mix((0.09, 0.11, 0.17), (0.17, 0.20, 0.30), k)


# ---------------- 材質（Unity にも同じ内容を渡す） ----------------
MATS = {}


def mat(key, color=(1, 1, 1), smooth=0.5, tex=None, inner=0.0, bump=""):
    MATS[key] = dict(key=key, r=color[0], g=color[1], b=color[2], smooth=smooth, tex=tex or "", inner=inner, bump=bump)


def textured(key, fn, smooth, inner=0.09, bump="fiber", w=512, h=256):
    paint(key, fn, w, h)
    mat(key, smooth=smooth, tex=key, inner=inner, bump=bump)


def make_materials():
    textured("maguro", fish((0.64, 0.02, 0.07), (0.90, 0.16, 0.20), 0.14, (0.96, 0.52, 0.52), 0.45), 0.82)
    textured("bincho", fish((0.86, 0.62, 0.52), (0.95, 0.76, 0.64), 0.10, (0.99, 0.90, 0.84), 0.6), 0.80)
    textured("salmon", salmon_fn, 0.82)
    textured("aburi", aburi_fn, 0.84)
    textured("hamachi", hamachi_fn, 0.82)
    textured("ika", ika_fn, 0.88, 0.07, "score", 256, 256)
    textured("engawa", engawa_fn, 0.86, 0.08)
    textured("aji", aji_fn, 0.86, 0.07)
    textured("saba", saba_fn, 0.86, 0.06)
    textured("anago", anago_fn, 0.90, 0.05, "grain")
    textured("ebi", ebi_fn, 0.80, 0.08)
    textured("akaebi", akaebi_fn, 0.86, 0.10)
    textured("tamago", tamago_fn, 0.55, 0.07, "grain")
    textured("hokki", hokki_fn, 0.82, 0.08)
    textured("akagai", akagai_fn, 0.82, 0.09)
    textured("batter", batter_fn, 0.45, 0.06, "grain")
    textured("patty", patty_fn, 0.62, 0.02, "grain")
    textured("nori", nori_fn, 0.42, 0.0, "grain", 256, 128)
    textured("skin", skin_fn, 0.36, 0.05, "", 512, 512)
    textured("cloth", cloth_fn, 0.12, 0.0, "", 256, 256)
    mat("rice", (0.90, 0.87, 0.79), 0.45, inner=0.05, bump="grain")
    mat("grain", (0.96, 0.94, 0.87), 0.70, inner=0.07)
    mat("grain2", (0.91, 0.88, 0.78), 0.76, inner=0.05)
    mat("onion", (0.95, 0.95, 0.88), 0.82, inner=0.10)
    mat("scallion", (0.34, 0.62, 0.14), 0.65, inner=0.05)
    mat("ginger", (0.96, 0.78, 0.30), 0.65, inner=0.07)
    mat("avocado", (0.72, 0.82, 0.30), 0.68, inner=0.08)
    mat("avoskin", (0.22, 0.40, 0.08), 0.55)
    mat("mayo", (0.99, 0.94, 0.72), 0.80, inner=0.10)
    mat("tare", (0.22, 0.07, 0.015), 0.93)
    mat("shiso", (0.20, 0.46, 0.10), 0.45, inner=0.04, bump="grain")
    mat("tail", (0.92, 0.22, 0.05), 0.78, inner=0.12, bump="fiber")
    mat("roe", (1.0, 0.27, 0.01), 0.97, inner=0.32)
    mat("yolk", (0.72, 0.06, 0.0), 0.97, inner=0.3)
    mat("cucumber", (0.62, 0.84, 0.40), 0.70, inner=0.07, bump="grain")
    mat("peel", (0.09, 0.30, 0.05), 0.70)
    mat("nail", (0.96, 0.66, 0.62), 0.80, inner=0.05)


# ---------------- 形（Unity の座標で考える） ----------------
class Model:
    def __init__(self):
        self.parts = {}

    def add(self, key, verts, faces, uvs=None):
        p = self.parts.setdefault(key, ([], [], []))
        base = len(p[0])
        verts = [tuple(float(c) for c in v) for v in verts]
        p[0].extend(verts)
        if uvs is None:
            uvs = [(v[0] + v[2] * 0.3, v[1] + v[2] * 0.7) for v in verts]
        p[2].extend(uvs)
        p[1].extend([tuple(base + i for i in f) for f in faces])

    def objects(self, suffix=""):
        out = []
        for key, (verts, faces, uvs) in self.parts.items():
            me = bpy.data.meshes.new(key + suffix)
            me.from_pydata([U(v) for v in verts], [], faces)
            layer = me.uv_layers.new(name="UVMap")
            for poly in me.polygons:
                for li in poly.loop_indices:
                    layer.data[li].uv = uvs[me.loops[li].vertex_index]
            bm = bmesh.new()
            bm.from_mesh(me)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(me)
            bm.free()
            for poly in me.polygons:
                poly.use_smooth = True
            me.materials.append(blender_material(key))
            ob = bpy.data.objects.new(key + suffix, me)
            bpy.context.scene.collection.objects.link(ob)
            out.append(ob)
        return out


def blender_material(key):
    m = bpy.data.materials.get(key)
    if m:
        return m
    d = MATS[key]
    m = bpy.data.materials.new(key)
    m.use_nodes = True
    nodes = m.node_tree.nodes
    bsdf = next(n for n in nodes if n.type == "BSDF_PRINCIPLED")
    lin = lambda c: c ** 2.2
    bsdf.inputs["Base Color"].default_value = (lin(d["r"]), lin(d["g"]), lin(d["b"]), 1)
    bsdf.inputs["Roughness"].default_value = max(0.05, 1 - d["smooth"])
    if d["tex"]:
        tx = nodes.new("ShaderNodeTexImage")
        tx.image = bpy.data.images.load(os.path.join(TEX, d["tex"] + ".png"), check_existing=True)
        m.node_tree.links.new(tx.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def grid_faces(rows, cols):
    f = []
    for i in range(rows):
        for j in range(cols):
            a = i * (cols + 1) + j
            b = a + cols + 1
            f.append((a, a + 1, b + 1, b))
    return f


def spow(a, e):
    return math.copysign(abs(a) ** e, a)


def superellipsoid(m, key, half, center=(0, 0, 0), e1=1.0, e2=1.0, lat=16, lon=24, rot=None, lumpy=0.0, seed=0):
    verts, uvs = [], []
    rot = rot or Matrix.Identity(3)
    for i in range(lat + 1):
        v = math.pi * i / lat - math.pi / 2
        for j in range(lon + 1):
            u = 2 * math.pi * j / lon - math.pi
            p = Vector((half[0] * spow(math.cos(v), e1) * spow(math.cos(u), e2),
                        half[1] * spow(math.sin(v), e1),
                        half[2] * spow(math.cos(v), e1) * spow(math.sin(u), e2)))
            uv = (p.x / (2 * half[0]) + 0.5, p.z / (2 * half[2]) + 0.5)
            if lumpy:
                n = float(noise(p.x * 17 + 9 + seed, p.z * 17 + p.y * 11, 8) + noise(p.y * 31, p.x * 31 + p.z * 23, 9)) - 1.0
                p *= 1 + n * lumpy
            p = rot @ p
            verts.append((p.x + center[0], p.y + center[1], p.z + center[2]))
            uvs.append(uv)
    m.add(key, verts, grid_faces(lat, lon), uvs)


def tube(m, key, points, radii, sides=10):
    pts = [Vector(p) for p in points]
    path, rad = [], []
    first = (pts[0] - pts[1]).normalized()
    last = (pts[-1] - pts[-2]).normalized()
    cap = 3
    for i in range(cap, 0, -1):
        a = math.pi / 2 * i / cap
        path.append(pts[0] + first * radii[0] * math.sin(a))
        rad.append(radii[0] * math.cos(a) + 1e-4)
    path += pts
    rad += list(radii)
    for i in range(1, cap + 1):
        a = math.pi / 2 * i / cap
        path.append(pts[-1] + last * radii[-1] * math.sin(a))
        rad.append(radii[-1] * math.cos(a) + 1e-4)
    verts, uvs = [], []
    side = None
    for i, p in enumerate(path):
        d = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
        if side is None:
            side = d.cross(Vector((1, 0, 0)) if abs(d.y) > 0.9 else Vector((0, 1, 0))).normalized()
        side = (side - d * side.dot(d)).normalized()
        up = d.cross(side)
        for j in range(sides + 1):
            a = 2 * math.pi * j / sides
            verts.append(tuple(p + (side * math.cos(a) + up * math.sin(a)) * rad[i]))
            uvs.append((j / sides, i / (len(path) - 1)))
    m.add(key, verts, grid_faces(len(path) - 1, sides), uvs)


def neta(m, key, length, wid, thick, droop, center, seed=0, taper=0.0, groove=0.0, ridge=0.0, yaw=0.0, nu=40, nv=20):
    """切り身。長さ(半分)・幅(半分)・厚み・両はしのたれ。taper で片はしを細くする"""
    ca, sa = math.cos(yaw), math.sin(yaw)

    def point(u, v, top):
        end = max(0.0, 1 - abs(u) ** 6) ** 0.22
        w = wid * max(0.12, end) * (1 + (float(noise(u * 2 + seed, 0.5, 11)) - 0.5) * 0.14)
        w *= 1 - taper * max(0.0, u) ** 1.5
        t = thick * max(0.0, 1 - v ** 4) ** 0.5 * max(0.0, 1 - abs(u) ** 8) ** 0.4
        t *= 1 - taper * 0.35 * max(0.0, u)
        x = length * u + v * 0.07 * u * u
        c = -droop * abs(u) ** 2.6 - droop * 0.35 * v * v + (float(noise(u * 3 + seed, v * 3, 12)) - 0.5) * 0.03
        y = c + (t if top else -t * 0.3)
        if top:
            y -= groove * math.exp(-(v / 0.12) ** 2) * (t / max(thick, 1e-3))
            y += ridge * abs(math.sin(v * 17)) * (t / max(thick, 1e-3))
        z = v * w
        return (center[0] + x * ca - z * sa, center[1] + y, center[2] + x * sa + z * ca)

    for top in (True, False):
        verts, uvs = [], []
        for i in range(nv + 1):
            for j in range(nu + 1):
                u, v = j * 2 / nu - 1, i * 2 / nv - 1
                verts.append(point(u, v, top))
                uvs.append((u * 0.5 + 0.5, v * 0.5 + 0.5))
        m.add(key, verts, grid_faces(nv, nu), uvs)


RICE = (0.47, 0.20, 0.26)
TOP = RICE[1] * 2  # しゃりの上の高さ


def grain_shape():
    g = Model()
    superellipsoid(g, "g", (0.055, 0.026, 0.029), lat=3, lon=5)
    v, f, _ = g.parts["g"]
    return np.array(v), f


GRAIN_V, GRAIN_F = None, None


def rice(m, center=(0, 0, 0), half=RICE, count=420, seed=1, squash=1.0):
    """しゃり。下の面が center の高さになる。米つぶを1つずつ並べる"""
    rng = np.random.default_rng(seed)
    c = (center[0], center[1] + half[1] * squash, center[2])
    superellipsoid(m, "rice", (half[0] * 0.93, half[1] * 0.93 * squash, half[2] * 0.93), c, 0.7, 0.75, 16, 28)
    e1, e2 = 0.7, 0.75
    for i in range(count):
        t = (i + 0.5) / count
        v = math.asin(2 * t - 1)
        u = ((i * 2.39996 + math.pi) % (2 * math.pi)) - math.pi
        p = Vector((half[0] * spow(math.cos(v), e1) * spow(math.cos(u), e2),
                    half[1] * spow(math.sin(v), e1),
                    half[2] * spow(math.cos(v), e1) * spow(math.sin(u), e2)))
        n = Vector((p.x / half[0] ** 2, p.y / half[1] ** 2, p.z / half[2] ** 2)).normalized()
        q = Vector((0, 1, 0)).rotation_difference(n).to_matrix()
        r = q @ Matrix.Rotation(rng.uniform(0, 6.28), 3, "Y") @ Matrix.Rotation(rng.uniform(-0.3, 0.3), 3, "X")
        p = p + n * rng.uniform(-0.012, 0.014)
        p.y *= squash
        s = 1 + rng.uniform(-0.14, 0.14)
        verts = GRAIN_V @ np.array(r).T * s + np.array((p.x + c[0], p.y + c[1], p.z + c[2]))
        m.add("grain" if i % 5 else "grain2", verts, GRAIN_F)


def tail(m, at, color_key="tail", size=1.0):
    for s in (-1, 1):
        neta(m, color_key, 0.14 * size, 0.075 * size, 0.022, -0.035,
             (at[0] + 0.10 * size, at[1] + 0.015, at[2] + 0.06 * s * size), seed=20 + s, yaw=0.42 * s, nu=20, nv=10, taper=-0.35)


def onions(m, center, seed=3):
    rng = np.random.default_rng(seed)
    for i in range(46):
        a0 = rng.uniform(0, 6.28)
        r = rng.uniform(0.06, 0.12)
        cx = center[0] + rng.uniform(-0.17, 0.17)
        cz = center[2] + rng.uniform(-0.07, 0.07)
        h = center[1] + rng.uniform(0.0, 0.08) * (1 - abs(cx - center[0]) * 3)
        pts = [(cx + math.cos(a0 + k * 0.45) * r, h + math.sin(k * 0.8) * 0.014, cz + math.sin(a0 + k * 0.45) * r * 0.6) for k in range(5)]
        tube(m, "onion", pts, [0.008, 0.013, 0.014, 0.013, 0.008], 6)


def scallion(m, center, count=12, seed=4):
    rng = np.random.default_rng(seed)
    for i in range(count):
        p = Vector((center[0] + rng.uniform(-0.09, 0.09), center[1] + rng.uniform(0, 0.035), center[2] + rng.uniform(-0.07, 0.07)))
        d = Vector((rng.uniform(-1, 1), rng.uniform(-0.3, 1), rng.uniform(-1, 1))).normalized() * 0.016
        tube(m, "scallion", [tuple(p - d), tuple(p + d)], [0.024, 0.024], 8)


def zigzag(m, key, y_at, length, amp, r=0.018, turns=5):
    pts = []
    n = turns * 6
    for i in range(n + 1):
        t = i / n * 2 - 1
        x = t * length
        z = math.asin(math.sin(t * turns * math.pi)) / (math.pi / 2) * amp
        pts.append((x, y_at(x) + r * 0.5, z))
    tube(m, key, pts, [r] * len(pts), 8)


# 切り身の上の面の高さ（たれに合わせる）
def surface(y0, length, thick, droop):
    return lambda x: y0 + thick * max(0.0, 1 - abs(x / length) ** 8) ** 0.4 - droop * abs(x / length) ** 2.6


def nigiri(m, key, length=0.66, wid=0.285, thick=0.085, droop=0.20, seed=0, **kw):
    rice(m, seed=seed + 1)
    neta(m, key, length, wid, thick, droop, (0, TOP + 0.015, 0), seed=seed, **kw)


def omelet(m, y0, length=0.60, wid=0.275, thick=0.17, droop=0.05):
    """厚い四角い玉子焼き。角だけ丸い"""
    bend = lambda x: -droop * abs(x / length) ** 2.4
    n = 56
    ring = []
    for j in range(n + 1):
        a = 2 * math.pi * j / n
        ring.append((length * spow(math.cos(a), 0.28), wid * spow(math.sin(a), 0.28)))
    # 横の面（下から上へ）
    wall = [(0.95, 0.0), (0.99, 0.05), (1.0, 0.18), (1.0, 0.78), (0.985, 0.92), (0.95, 0.985)]
    verts, uvs = [], []
    for r, h in wall:
        for j, (x, z) in enumerate(ring):
            shrink = 1 - (1 - r) * 0.6
            verts.append((x * shrink, y0 + thick * h + bend(x * shrink), z * r))
            uvs.append((j / n * 2, 0.02 + 0.26 * h))
    m.add("tamago", verts, grid_faces(len(wall) - 1, n), uvs)
    # 上の面。まん中が少しふくらむ
    verts, uvs = [], []
    rings = [1.0, 0.94, 0.8, 0.55, 0.28, 0.001]
    for r in rings:
        for x, z in ring:
            px, pz = x * r * 0.97, z * r * 0.95
            verts.append((px, y0 + thick * (0.985 + 0.10 * (1 - r ** 3)) + bend(px), pz))
            uvs.append((px / length * 0.48 + 0.5, 0.66 + pz / wid * 0.32))
    m.add("tamago", verts, grid_faces(len(rings) - 1, n), uvs)


def nori_belt(m, top, half=0.105, wid_rice=0.305, wid_top=0.292):
    """ネタとしゃりを、まん中でぐるっと巻く海苔の帯"""
    pts = [(-0.18, 0.004), (-wid_rice + 0.03, 0.02), (-wid_rice, 0.09), (-wid_rice, 0.30), (-wid_top, top - 0.05), (-wid_top + 0.035, top + 0.004),
           (-0.10, top + 0.020), (0.10, top + 0.020),
           (wid_top - 0.035, top + 0.004), (wid_top, top - 0.05), (wid_rice, 0.30), (wid_rice, 0.09), (wid_rice - 0.03, 0.02), (0.18, 0.004)]
    for _ in range(2):   # 角をなめらかにする
        soft = [pts[0]]
        for a, b in zip(pts, pts[1:]):
            soft += [(a[0] * 0.75 + b[0] * 0.25, a[1] * 0.75 + b[1] * 0.25), (a[0] * 0.25 + b[0] * 0.75, a[1] * 0.25 + b[1] * 0.75)]
        pts = soft + [pts[-1]]
    mid = (0.0, top * 0.5)
    verts, uvs = [], []
    # 帯のはしは内側へ少し折って、厚みがあるように見せる
    for x, r, v in ((-half, 0.955, 0.0), (-half, 0.995, 0.04), (-half + 0.008, 1.0, 0.08), (half - 0.008, 1.0, 0.92), (half, 0.995, 0.96), (half, 0.955, 1.0)):
        for j, (z, y) in enumerate(pts):
            wave = 0.004 * math.sin(j * 1.7) if abs(x) == half else 0.0
            verts.append((x + wave, mid[1] + (y - mid[1]) * r, z * r))
            uvs.append((j / (len(pts) - 1) * 2, v))
    m.add("nori", verts, grid_faces(5, len(pts) - 1), uvs)


def build(kind):
    m = Model()
    y = TOP + 0.015
    if kind == "maguro":
        nigiri(m, "maguro", thick=0.095, seed=1)
    elif kind == "bincho":
        nigiri(m, "bincho", seed=2)
    elif kind == "salmon":
        nigiri(m, "salmon", seed=3)
    elif kind == "aburi":
        nigiri(m, "aburi", seed=4)
        zigzag(m, "mayo", surface(y, 0.66, 0.085, 0.20), 0.45, 0.07, 0.012)
    elif kind == "onion":
        nigiri(m, "salmon", seed=5)
        onions(m, (0, y + 0.10, 0))
    elif kind == "avocado":
        nigiri(m, "salmon", seed=6)
        for i, x in enumerate((-0.17, 0.02, 0.21)):
            h = surface(y, 0.66, 0.085, 0.20)(x)
            neta(m, "avocado", 0.23, 0.065, 0.028, 0.045, (x, h + 0.02 + i * 0.006, 0), seed=30 + i, yaw=1.15, nu=24, nv=10)
            neta(m, "avoskin", 0.235, 0.02, 0.022, 0.045, (x + 0.055, h + 0.012 + i * 0.006, 0.0), seed=30 + i, yaw=1.15, nu=24, nv=6)
        zigzag(m, "mayo", lambda x: surface(y, 0.66, 0.085, 0.20)(x) + 0.06, 0.22, 0.09, 0.013, 4)
    elif kind == "hamachi":
        nigiri(m, "hamachi", thick=0.095, seed=7)
    elif kind == "ika":
        nigiri(m, "ika", thick=0.07, seed=8)
    elif kind == "engawa":
        rice(m, seed=9)
        superellipsoid_leaf(m, (0.02, TOP - 0.005, 0))
        neta(m, "engawa", 0.62, 0.24, 0.07, 0.19, (0, y + 0.025, 0), seed=9, ridge=0.012)
    elif kind == "aji":
        nigiri(m, "aji", thick=0.075, seed=10, taper=0.35)
        scallion(m, (-0.08, y + 0.11, 0), 10)
        superellipsoid(m, "ginger", (0.055, 0.035, 0.05), (-0.08, y + 0.14, 0), lat=8, lon=10, lumpy=0.18)
    elif kind == "saba":
        nigiri(m, "saba", thick=0.09, seed=11)
    elif kind == "anago":
        nigiri(m, "anago", length=0.76, wid=0.27, thick=0.075, droop=0.22, seed=12, taper=0.3)
        zigzag(m, "tare", surface(y, 0.76, 0.06, 0.22), 0.52, 0.10, 0.012, 3)
    elif kind == "ebi":
        nigiri(m, "ebi", length=0.60, wid=0.27, thick=0.11, droop=0.17, seed=13, taper=0.45, groove=0.03)
        tail(m, (0.60, y - 0.17, 0))
    elif kind == "akaebi":
        nigiri(m, "akaebi", length=0.58, wid=0.245, thick=0.10, droop=0.16, seed=14, taper=0.4)
        tail(m, (0.58, y - 0.16, 0), "tail", 1.25)
    elif kind == "tamago":
        rice(m, seed=15)
        omelet(m, TOP - 0.012)
        nori_belt(m, TOP - 0.012 + 0.17 * 1.085)
    elif kind == "hokki":
        nigiri(m, "hokki", length=0.62, wid=0.29, thick=0.09, seed=16, taper=0.6)
    elif kind == "akagai":
        nigiri(m, "akagai", length=0.60, wid=0.30, thick=0.08, seed=17, taper=0.3, ridge=0.014)
    elif kind == "ebiten":
        rice(m, seed=18)
        superellipsoid(m, "batter", (0.56, 0.13, 0.22), (0, y + 0.07, 0), 0.85, 0.8, 40, 64, lumpy=0.17)
        rng = np.random.default_rng(5)
        for i in range(90):
            x, z = rng.uniform(-0.5, 0.5), rng.uniform(-0.2, 0.2)
            top = y + 0.07 + 0.13 * math.sqrt(max(0.0, 1 - (x / 0.58) ** 2 - (z / 0.24) ** 2))
            superellipsoid(m, "batter", (0.04, 0.026, 0.03), (x, top, z), lat=5, lon=7, lumpy=0.3, seed=i)
        tail(m, (0.54, y + 0.07, 0), "tail", 1.3)
    elif kind == "hamburg":
        rice(m, seed=19)
        superellipsoid(m, "patty", (0.45, 0.13, 0.27), (0, y + 0.085, 0), 0.8, 0.85, 36, 48, lumpy=0.07)
        dome = lambda x: y + 0.085 + 0.13 * max(0.0, 1 - (x / 0.45) ** 2) ** 0.4
        zigzag(m, "mayo", dome, 0.36, 0.16, 0.017, 4)
    elif kind in ("ikura", "kappa"):
        ikura = kind == "ikura"
        rx, rz = (0.43, 0.29) if ikura else (0.30, 0.30)
        h = 0.42 if ikura else 0.50
        profile = [(0.0, 0.0), (0.95, 0.0), (1.0, 0.05), (1.015, h * 0.5), (1.0, h - 0.015), (0.93, h), (0.90, h - 0.03)]
        verts, uvs = [], []
        for i, (r, py) in enumerate(profile):
            for j in range(49):
                a = 2 * math.pi * j / 48
                verts.append((math.cos(a) * r * rx, py, math.sin(a) * r * rz))
                uvs.append((j / 48 * 2, i / (len(profile) - 1)))
        m.add("nori", verts, grid_faces(len(profile) - 1, 48), uvs)
        rice(m, (0, h - 0.15, 0), (rx * 0.76, 0.06, rz * 0.76), 150, 21)
        if ikura:
            rng = np.random.default_rng(6)
            for i in range(34):
                a, d = i * 2.39996, math.sqrt((i + 0.5) / 34)
                p = (math.cos(a) * d * rx * 0.82, h + 0.01 + (1 - d) * 0.13 + rng.uniform(0, 0.02), math.sin(a) * d * rz * 0.82)
                superellipsoid(m, "roe", (0.068, 0.064, 0.068), p, lat=10, lon=14)
                superellipsoid(m, "yolk", (0.022, 0.016, 0.022), (p[0] + 0.012, p[1] + 0.052, p[2] - 0.02), lat=6, lon=8)
        else:
            superellipsoid(m, "peel", (0.115, 0.045, 0.115), (0, h, 0), 0.3, 0.55)
            superellipsoid(m, "cucumber", (0.094, 0.05, 0.094), (0, h + 0.008, 0), 0.3, 0.55)
    return m


def superellipsoid_leaf(m, c):
    """大葉。ぎざぎざの葉っぱ"""
    rings, seg = 6, 48
    verts, uvs = [], []
    for i in range(rings + 1):
        t = i / rings
        for j in range(seg + 1):
            a = 2 * math.pi * j / seg
            teeth = 1 + (0.09 if j % 3 == 0 else -0.03) * t * t
            x = math.cos(a) * 0.62 * t * teeth
            z = math.sin(a) * 0.37 * t * teeth
            vein = 0.008 * abs(math.sin(a * 7)) * t
            verts.append((c[0] + x, c[1] + 0.02 - 0.17 * t ** 4 + vein, c[2] + z))
            uvs.append((x + 0.5, z + 0.5))
    m.add("shiso", verts, grid_faces(rings, seg), uvs)


KINDS = [
    ("maguro", "まぐろ"), ("bincho", "びん長まぐろ"), ("salmon", "サーモン"), ("aburi", "炙りサーモン"),
    ("onion", "オニオンサーモン"), ("avocado", "アボカドサーモン"), ("hamachi", "はまち"), ("ika", "いか"),
    ("engawa", "大葉えんがわ"), ("aji", "あじ"), ("saba", "しめさば"), ("anago", "煮穴子"),
    ("ebi", "えび"), ("akaebi", "赤えび"), ("tamago", "玉子"), ("hokki", "ほっき貝"),
    ("akagai", "赤貝"), ("ebiten", "えび天"), ("hamburg", "ハンバーグ"), ("ikura", "いくら"), ("kappa", "かっぱ巻き"),
]


# ---------------- 手（指と手のひらがつながった、なめらかな1つの形） ----------------
FINGERS = [
    [(-0.33, 1.04, 0.02), (-0.36, 0.99, -0.40), (-0.34, 0.70, -0.66), (-0.30, 0.38, -0.69)],
    [(-0.11, 1.06, 0.00), (-0.12, 1.00, -0.46), (-0.12, 0.69, -0.73), (-0.12, 0.40, -0.76)],
    [(0.12, 1.04, 0.02), (0.14, 0.93, -0.38), (0.14, 0.63, -0.53), (0.13, 0.39, -0.46)],
    [(0.33, 1.00, 0.09), (0.39, 0.89, -0.22), (0.40, 0.66, -0.36), (0.39, 0.47, -0.32)],
]
THUMB = [(-0.24, 1.00, 0.52), (-0.55, 0.87, 0.25), (-0.60, 0.58, -0.01), (-0.45, 0.33, -0.17)]


def hand_parts():
    caps = []
    for f, finger in enumerate(FINGERS):
        base = finger[0]
        caps.append(((base[0] * 0.55, 1.06, 0.58), 0.19, base, 0.135 if f < 3 else 0.12))
        r = [0.132, 0.116, 0.100, 0.082]
        if f == 3:
            r = [x * 0.86 for x in r]
        for i in range(3):
            caps.append((finger[i], r[i], finger[i + 1], r[i + 1]))
        # 関節のふくらみ
        caps.append((finger[1], r[1] * 1.07, finger[1], r[1] * 1.07))
        caps.append((finger[2], r[2] * 1.05, finger[2], r[2] * 1.05))
    r = [0.21, 0.155, 0.118, 0.092]
    for i in range(3):
        caps.append((THUMB[i], r[i], THUMB[i + 1], r[i + 1]))
    caps.append((THUMB[2], r[2] * 1.06, THUMB[2], r[2] * 1.06))
    # 親指と人さし指の間の水かき、手首、腕
    caps.append(((-0.30, 1.00, 0.38), 0.14, (-0.40, 0.98, 0.06), 0.085))
    caps.append(((-0.10, 1.05, 0.50), 0.24, (0.12, 1.05, 0.50), 0.22))
    caps.append(((0.0, 1.07, 0.60), 0.25, (0.0, 1.50, 1.36), 0.27))
    caps.append(((0.0, 1.50, 1.36), 0.27, (0.0, 2.10, 2.28), 0.32))
    return caps


def make_hand():
    bm = bmesh.new()
    for p0, r0, p1, r1 in hand_parts():
        a, b = Vector(p0), Vector(p1)
        n = max(1, int((b - a).length / (min(r0, r1) * 0.22)) + 1)
        for i in range(n + 1):
            t = i / n
            p = a.lerp(b, t)
            bmesh.ops.create_icosphere(bm, subdivisions=2, radius=r0 + (r1 - r0) * t,
                                       matrix=Matrix.Translation(U(p)))
    me = bpy.data.meshes.new("skin")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new("skin", me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)

    def apply(kind, **settings):
        mod = ob.modifiers.new(kind, kind)
        for k, v in settings.items():
            setattr(mod, k, v)
        bpy.ops.object.modifier_apply(modifier=mod.name)

    apply("REMESH", mode="VOXEL", voxel_size=0.024)   # 重なった玉を1つの皮にする
    apply("SMOOTH", factor=0.6, iterations=9)
    apply("DECIMATE", ratio=0.3)
    me = ob.data
    layer = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        poly.use_smooth = True
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            layer.data[li].uv = ((co.x + co.y * 0.4) * 0.5, (co.z + co.y * 0.6) * 0.5)
    me.materials.clear()
    me.materials.append(blender_material("skin"))

    m = Model()
    for finger, r in [(f, 0.082 if i < 3 else 0.070) for i, f in enumerate(FINGERS)] + [(THUMB, 0.092)]:
        a, b = Vector(finger[2]), Vector(finger[3])
        d = (b - a).normalized()
        out = Vector((-0.55, 0.1, 0.3)) if finger is THUMB else Vector((0, 0, -1))
        nrm = (out - d * out.dot(d)).normalized()
        side = d.cross(nrm)
        rot = Matrix((side, d, nrm)).transposed()
        p = b - d * 0.045 + nrm * r * 0.80
        superellipsoid(m, "nail", (r * 0.66, r * 1.05, r * 0.30), tuple(p), 0.9, 0.9, 12, 16, rot=rot)
    sleeve = [(0.0, 1.95, 2.05), (0.0, 3.1, 3.8), (0.0, 5.4, 7.4), (0.0, 7.4, 11.0)]
    tube(m, "cloth", sleeve, [0.43, 0.56, 0.72, 0.85], 32)
    tube(m, "cloth", [(0.0, 1.93, 2.02), (0.0, 2.07, 2.23)], [0.455, 0.47], 32)  # そで口
    return [ob] + m.objects()


# ---------------- 書き出し ----------------
def clear_objects():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for me in list(bpy.data.meshes):
        bpy.data.meshes.remove(me)


def export(name, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             apply_scale_options="FBX_SCALE_ALL", path_mode="STRIP", add_leaf_bones=False, bake_anim=False)


def catalog():
    """全部を白い台に並べて、一覧の画像を作る"""
    clear_objects()
    cols = 6
    spots = []
    items = KINDS + [("hand", "お客さんの手")]
    for i, (kind, label) in enumerate(items):
        cx, cz = (i % cols) * 1.85, -(i // cols) * 1.9
        if kind == "hand":
            for ob in make_hand():
                if ob.name.startswith("cloth"):
                    bpy.data.objects.remove(ob, do_unlink=True)
                    continue
                ob.scale = (0.55, 0.55, 0.55)
                ob.rotation_euler = (0, 0, math.radians(-55))
                ob.location = Vector(U((cx, -0.15, cz + 0.25)))
        else:
            model = build(kind)
            for piece in (-1, 1):
                for ob in model.objects("_%s_%d" % (kind, piece)):
                    ob.rotation_euler = (0, 0, math.radians(-52))
                    ob.location = Vector(U((cx + 0.30 * piece, 0, cz - 0.12 * piece)))
        spots.append((cx, cz, label))

    sc = bpy.context.scene
    world = bpy.data.worlds.new("w")
    sc.world = world
    world.use_nodes = True
    bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs["Color"].default_value = (1, 0.98, 0.95, 1)
    bg.inputs["Strength"].default_value = 0.55
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 2.2
    sun.data.angle = 0.6
    sun.rotation_euler = (math.radians(35), math.radians(-28), 0)
    sc.collection.objects.link(sun)
    floor = bpy.data.meshes.new("floor")
    floor.from_pydata([(-30, -30, -0.02), (30, -30, -0.02), (30, 30, -0.02), (-30, 30, -0.02)], [], [(0, 1, 2, 3)])
    fm = bpy.data.materials.new("white")
    fm.use_nodes = True
    next(n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.86, 0.84, 0.80, 1)
    floor.materials.append(fm)
    sc.collection.objects.link(bpy.data.objects.new("floor", floor))

    rows = math.ceil(len(items) / cols)
    mid = ((cols - 1) * 1.85 / 2, -(rows - 1) * 1.9 / 2)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = cols * 1.85 + 0.2
    target = Vector(U((mid[0], 0.2, mid[1])))
    offset = Vector(U((0, 10, -8)))
    cam.location = target + offset
    cam.rotation_euler = (-offset).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(cam)
    sc.camera = cam
    sc.render.engine = "CYCLES"
    sc.cycles.samples = 48
    sc.render.resolution_x = 1800
    sc.render.resolution_y = int(1800 * (rows * 1.9 * 0.82 + 0.5) / (cols * 1.85 + 0.2))
    sc.view_settings.view_transform = "Standard"
    sc.render.filepath = os.path.join(MOD, "sushi_catalog.png")

    from bpy_extras.object_utils import world_to_camera_view
    bpy.context.view_layer.update()
    labels = []
    for cx, cz, label in spots:
        p = world_to_camera_view(sc, cam, Vector(U((cx, 0, cz - 0.72))))
        labels.append((p.x, 1 - p.y, label))
    json.dump(labels, open(os.path.join(MOD, "labels.json"), "w"), ensure_ascii=False)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(MOD, "sushi.blend"))
    bpy.ops.render.render(write_still=True)


def main():
    global GRAIN_V, GRAIN_F
    bpy.ops.wm.read_factory_settings(use_empty=True)
    GRAIN_V, GRAIN_F = grain_shape()
    make_materials()
    json.dump({"mats": list(MATS.values())}, open(os.path.join(OUT, "materials.json"), "w"))
    only = sys.argv[sys.argv.index("--") + 2:]
    for kind, _ in KINDS:
        if only and kind not in only:
            continue
        clear_objects()
        export(kind, build(kind).objects())
        print("MODEL", kind)
    if only:
        if "catalog" in only:
            catalog()
        return
    clear_objects()
    export("hand", make_hand())
    print("MODEL hand")
    catalog()
    print("DONE")


main()
