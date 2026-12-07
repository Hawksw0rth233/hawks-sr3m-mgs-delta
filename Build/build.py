"""Build standalone SPT prefabs from the local LOD0 meshes and native SPT item donors."""

from pathlib import Path
import hashlib, json, os, uuid
import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter
from scipy.spatial.transform import Rotation
import trimesh, UnityPy
from UnityPy.helpers.MeshHelper import MeshHandler

ROOT = Path(__file__).resolve().parents[1]
ASSETS = Path(os.environ["SR3M_ASSETS"])
SPT = Path(os.environ["SPT_RUNTIME"]).parent
BASE = SPT / "EscapeFromTarkov_Data/StreamingAssets/Windows"
PKG = ROOT / "Package"
db = SPT / "SPT_Runtime/SPT_Data/database"
items = json.loads((db / "templates/items.json").read_text("utf-8-sig"))
catalog = json.loads((BASE / "Windows.json").read_text("utf-8-sig"))
donors = {
    "wrapped": "57c450252459772d28133253",
    "bare": "57c450252459772d28133253",
    "grip": "57c44fa82459772d2d75e415",
    "rk0": "5c1bc4812e22164bef5cfde7",
}
donors.update(handguard="65144f546ddb773afa0e35e1", osprey="65144ff50e00edc79406836f")
donors["cover"] = "57c44f4f2459772d2c627113"
donors.update(
    mag20="57838f9f2459774a150289a0",
    mag30="5a9e81fba2750c00164f6b11",
    mount="67069c8cee8138ed2f05ad34",
)
donors["mag45_plain"] = donors["mag30"]
stock = "Sto_A_SI_107"
grip = "PisG_A_scorpius_069"
fore = "FroG_Pic_Zenit-RK0_011"
# glTF right-handed, stock pointing -Z; native mesh +Y is back, +Z is up.
AXES = np.array([[-1, 0, 0], [0, 0, -1], [0, 1, 0]])


def source(prefix, bare=False):
    path = (
        ASSETS / "Snake SR-3M stock - unwrapped.glb"
        if bare
        else next((ASSETS / "SR3M").glob(prefix + "*_1P.glb"))
    )
    (mesh,) = trimesh.load_scene(path, process=False).geometry.values()
    return mesh


def vec(x):
    return np.array([getattr(x, k) for k in "xyz"])


def xyz(x):
    return dict(zip("xyz", map(float, x)))


def osprey_exposed_metal(size):
    # Only the rear fitting protrudes behind the cloth sleeve. Protect the
    # complete sleeve, including printed texels and any shared UV boundaries.
    mesh = source("Muz_M-S_Osprey")
    uv = mesh.visual.uv * np.array([size[0], -size[1]]) + np.array([0, size[1]])
    fitting = Image.new("L", size)
    sleeve = Image.new("L", size)
    brushes = [ImageDraw.Draw(sleeve), ImageDraw.Draw(fitting)]
    for face in mesh.faces:
        rear = mesh.vertices[face, 2].max() < -0.0175
        brushes[int(rear)].polygon([tuple(p) for p in uv[face]], fill=255)
    return (np.asarray(fitting.filter(ImageFilter.MinFilter(5))) > 0) & (
        np.asarray(sleeve.filter(ImageFilter.MaxFilter(5))) == 0
    )


def maps(prefix):
    path = ASSETS / "SR3M/Textures"
    color, normal, mra = [
        Image.open(next(path.glob(prefix + "*_" + suffix + "_HD.png"))).convert("RGB")
        for suffix in ["C", "N", "MRA"]
    ]
    # Keep the previously graded diffuse RGB.
    color = ImageEnhance.Brightness(ImageEnhance.Color(color).enhance(1.10)).enhance(
        0.83
    )
    mr = np.asarray(mra, dtype=np.float32) / 255
    metal = mr[:, :, 0]
    smooth = 1 - mr[:, :, 1]
    # EFT reads reflection intensity from diffuse alpha and highlight shape
    # from gloss red. Reference ranges come from the VAL cover, RK-0 and shemagh.
    steel_alpha = 37 + 65 * smooth
    steel_gloss = 120 + 66 * smooth
    poly_alpha = 12 + 49 * smooth
    poly_gloss = 82 + 107 * smooth
    cloth_alpha = 18 + 28 * smooth
    cloth_gloss = 33 + 21 * smooth
    if prefix.startswith(("Rec_DMR", "Mou_VSS", "Mag_45")):
        base_alpha, base_gloss = steel_alpha, steel_gloss
    else:
        # Rough dielectric patches in the crossover atlas include the fabric wraps.
        fabric = (
            np.clip((mr[:, :, 1] - 0.55) / 0.22, 0, 1)
            if prefix.startswith(("Sto_", "PisG_", "Mag_9"))
            else 0.0
        )
        base_alpha = (1 - fabric) * poly_alpha + fabric * cloth_alpha
        base_gloss = (1 - fabric) * poly_gloss + fabric * cloth_gloss
    if prefix.startswith("Muz_M-S_Osprey"):
        metal = osprey_exposed_metal(color.size)
        base_alpha, base_gloss = cloth_alpha, cloth_gloss
    if prefix.startswith("Other_quickdraw"):
        base_alpha, base_gloss = cloth_alpha, cloth_gloss
    alpha = (1 - metal) * base_alpha + metal * steel_alpha
    gloss = (1 - metal) * base_gloss + metal * steel_gloss
    diffuse = color.convert("RGBA")
    diffuse.putalpha(Image.fromarray(np.rint(alpha).astype(np.uint8)))
    spec = Image.fromarray(np.rint(gloss).astype(np.uint8)).convert("RGBA")
    # Donor's normal map stores tangent X in alpha, tangent Y in green.
    n = np.asarray(normal)
    bump = np.empty((*n.shape[:2], 4), dtype=np.uint8)
    bump[:, :, 0] = 255
    bump[:, :, 1] = 255 - n[:, :, 1]
    bump[:, :, 2] = 127
    bump[:, :, 3] = n[:, :, 0]
    return [diffuse, Image.fromarray(bump), spec]


def resize_texture(image, size, diffuse):
    if diffuse:
        # Alpha stores reflectivity, not opacity. Resize the colour independently.
        rgb = (
            image.convert("RGB").resize(size, Image.Resampling.LANCZOS).convert("RGBA")
        )
        rgb.putalpha(image.getchannel("A").resize(size, Image.Resampling.LANCZOS))
        return rgb
    return image.resize(size, Image.Resampling.LANCZOS)


def native_mounts():
    f = BASE / items["651450ce0e00edc794068371"]["_props"]["Prefab"]["path"]
    e = UnityPy.load(str(f))
    out = {}
    for o in e.objects:
        if o.type.name != "Transform":
            continue
        t = o.read()
        name = t.m_GameObject.read().m_Name
        if name in ["mod_stock", "weapon_tochmash_sr3m_9x39_LOD0"]:
            out[name] = vec(t.m_LocalPosition)
        if name in ["mod_reciever", "mod_handguard", "mod_muzzle"]:
            out[name] = vec(t.m_LocalPosition)
    for o in e.objects:
        if o.type.name == "MonoBehaviour":
            tree = o.read_typetree()
            if tree.get("_bonePositions"):
                q = tree["_bonePositions"][0]["UnfoldedRotation"]
                out["unfolded"] = Rotation.from_quat([q[k] for k in "xyzw"]).as_matrix()
    return out


def native_mesh(f, name):
    e = UnityPy.load(str(f))
    o = next(o for o in e.objects if o.type.name == "Mesh" and o.peek_name() == name)
    h = MeshHandler(o.read())
    h.process()
    return np.asarray(h.m_Vertices)


mounts = native_mounts()
# Centre of the stock-seat front face, at the recessed back wall of the
# SPT receiver LOD0. The native rim projects behind this surface.
receiver_socket = np.array([-0.00065, -0.2885, -0.012])


def stock_mesh(key):
    arm = source(stock, bare=(key == "bare"))
    seat = source("Other_vss-bufferadapter_015")
    arm_v = arm.vertices @ AXES.T
    seat_v = seat.vertices @ AXES.T
    tips = arm_v[
        (abs(arm_v[:, 0]) > 0.012) & (arm_v[:, 2] > 0.032) & (arm_v[:, 1] < 0.045)
    ]
    fork = (tips.min(0) + tips.max(0)) * 0.5
    # The two circular end rings share a centre in the seat's YZ plane.
    pin = seat_v[(abs(seat_v[:, 0] - 0.0169) < 0.00006) & (seat_v[:, 2] > 0.003)]
    pin_center = (pin.min(0) + pin.max(0)) * 0.5
    arm_v[:, 1:] += pin_center[1:] - fork[1:]
    vertices = (
        np.vstack([arm_v, seat_v]) + receiver_socket - mounts["mod_stock"]
    ) @ mounts["unfolded"]
    rotation = mounts["unfolded"].T @ AXES
    normals = np.vstack([arm.vertex_normals, seat.vertex_normals]) @ rotation.T
    faces = np.vstack([arm.faces, seat.faces + len(arm_v)])
    if np.linalg.det(rotation) < 0:
        faces = faces[:, ::-1]
    # Both source GLBs bind the same Sto_A_SI_107 material with native UVs.
    return (
        vertices,
        normals,
        np.vstack([arm.visual.uv, seat.visual.uv]),
        faces,
        maps(stock),
    )


# Both new meshes share the bore line. Register the handguard's rear edge
# against the native handguard, then preserve the original kit's barrel span.
guard_path = BASE / items[donors["handguard"]]["_props"]["Prefab"]["path"]
guard_back = native_mesh(guard_path, guard_path.stem + "_LOD0")[:, 1].max()
guard_world = mounts["mod_handguard"].copy()
guard_world[1] += guard_back
guard_world[2] = mounts["mod_muzzle"][2]
guard_offset = guard_world - mounts["mod_handguard"]
osprey_offset = (
    guard_world
    - mounts["mod_muzzle"]
    + np.array([0, -source("Bar_M-200").vertices[:, 2].max(), 0])
)
rail_env = UnityPy.load(str(BASE / items[donors["mount"]]["_props"]["Prefab"]["path"]))
rail_scope = next(
    t
    for t in (o.read() for o in rail_env.objects if o.type.name == "Transform")
    if t.m_GameObject.read().m_Name == "mod_scope"
)
rx, ry, rz = vec(rail_scope.m_LocalPosition)
rail_origin = np.array([rx, -rz, ry])


def meshdata(key, donor_vertices):
    if key in ("mag20", "mag30", "mag45_plain"):
        prefix = "Mag_9-39-20R" if key == "mag20" else "Mag_45-30R"
        path = next((ASSETS / "SR3M").glob(prefix + "*_1P.glb"))
        parts = list(trimesh.load_scene(path, process=False).geometry.values())
        # The 20-round GLB binds the _01 texture to the first primitive, not the second.
        layers = [
            maps(s)
            for s in (
                [
                    "Mag_9-39-20R_VSSLarge_042_01_HP23H_BU",
                    "Mag_9-39-20R_VSSLarge_042_HP23H_BU",
                ]
                if key == "mag20"
                else [prefix]
            )
        ]
        if key == "mag30":
            # Delta blueprint 10020010089: child 4 (quickdraw) on child 3 (VSS 45).
            # MagBass_point on Bone001, converted from the UE socket into glTF space.
            pull = source("Other_quickdraw76239_088").copy()
            socket = Rotation.from_euler("x", -28.656311, degrees=True).as_matrix()
            transform = trimesh.transformations.translation_matrix(
                [0, -0.16667, 0.03560]
            )
            transform[:3, :3] = socket
            pull.apply_transform(transform)
            parts.append(pull)
            layers.append(maps("Other_quickdraw76239_088"))
        assert len(parts) == len(layers)
        uvs = []
        faces = []
        offset = 0
        for i, part in enumerate(parts):
            uv = np.asarray(part.visual.uv).copy()
            uv[:, 0] = (uv[:, 0] + i) / len(parts)
            uvs.append(uv)
            faces.append(part.faces[:, ::-1] + offset)
            offset += len(part.vertices)
        atlas = []
        for idx, channel in enumerate(zip(*layers)):
            side = max(im.width for im in channel)
            merged = Image.new("RGBA", (side * len(channel), side))
            for i, im in enumerate(channel):
                merged.paste(resize_texture(im, (side, side), idx == 0), (i * side, 0))
            atlas.append(merged)
        v = np.vstack([p.vertices for p in parts]) @ AXES.T
        # Preserve the native cartridge anchors. Register the matching upper round
        # at the top of the source stack against the donor's first cartridge.
        donor_env = UnityPy.load(
            str(BASE / items[donors[key]]["_props"]["Prefab"]["path"])
        )
        first = next(
            t
            for t in (o.read() for o in donor_env.objects if o.type.name == "Transform")
            if t.m_GameObject.read().m_Name == "patron_001"
        )
        x, y, z = vec(first.m_LocalPosition)
        import struct

        raw = path.read_bytes()
        doc = json.loads(raw[20 : 20 + struct.unpack_from("<I", raw, 12)[0]])
        point = next(
            n["translation"] for n in doc["nodes"] if n.get("name") == "bullet_03_point"
        )
        v += np.array([x, -z, y]) - AXES @ point
        return (
            v,
            np.vstack([p.vertex_normals for p in parts]) @ AXES.T,
            np.vstack(uvs),
            np.vstack(faces),
            atlas,
        )
    if key == "mount":
        mesh = source("Mou_VSSMount_009")
        return (
            mesh.vertices @ AXES.T + rail_origin,
            mesh.vertex_normals @ AXES.T,
            mesh.visual.uv,
            mesh.faces[:, ::-1],
            maps("Mou_VSSMount_009"),
        )
    if key == "cover":
        (mesh,) = trimesh.load_scene(
            ASSETS / "Snake SR-3M - dust cover.glb", process=False
        ).geometry.values()
        v = mesh.vertices @ AXES.T
        # Fit the front and rear seating edges without altering rib width.
        scale = np.array([1.0, np.ptp(donor_vertices[:, 1]) / np.ptp(v[:, 1]), 1.0])
        v *= scale
        v[:, 1] += donor_vertices[:, 1].min() - v[:, 1].min()
        v[:, 2] += donor_vertices[:, 2].max() - v[:, 2].max()
        n = (mesh.vertex_normals @ AXES.T) / scale
        n /= np.linalg.norm(n, axis=1)[:, None]
        return v, n, mesh.visual.uv, mesh.faces[:, ::-1], maps("Rec_DMR_VSS_041")
    if key in ("handguard", "osprey"):
        prefix, offset = (
            ("Han_SR3M", guard_offset)
            if key == "handguard"
            else ("Muz_M-S_Osprey", osprey_offset)
        )
        mesh = source(prefix)
        return (
            mesh.vertices @ AXES.T + offset,
            mesh.vertex_normals @ AXES.T,
            np.asarray(mesh.visual.uv),
            mesh.faces[:, ::-1],
            maps(prefix),
        )
    if key in ("wrapped", "bare"):
        return stock_mesh(key)
    part = {"grip": grip, "rk0": fore}[key]
    mesh = source(part)
    if key == "grip":
        rot = AXES
        vertices = mesh.vertices @ rot.T
        a = vertices[vertices[:, 2] > vertices[:, 2].max() - 0.003]
        b = donor_vertices[donor_vertices[:, 2] > donor_vertices[:, 2].max() - 0.003]
    else:
        # Rail-mounted RK-0 donor is flipped relative to the dedicated factory foregrip.
        rot = np.diag([-1, 1, -1]) @ AXES
        vertices = mesh.vertices @ rot.T
        a = vertices[vertices[:, 2] < vertices[:, 2].min() + 0.003]
        b = donor_vertices[donor_vertices[:, 2] < donor_vertices[:, 2].min() + 0.003]
    vertices += (b.min(0) + b.max(0) - a.min(0) - a.max(0)) * 0.5
    faces = mesh.faces[:, ::-1] if np.linalg.det(rot) < 0 else mesh.faces.copy()
    return vertices, mesh.vertex_normals @ rot.T, mesh.visual.uv, faces, maps(part)


def tangents(v, n, u, tr):
    i, j, k = tr.T
    p, q = v[j] - v[i], v[k] - v[i]
    a, b = u[j] - u[i], u[k] - u[i]
    det = a[:, 0] * b[:, 1] - a[:, 1] * b[:, 0]
    inv = np.divide(1.0, det, out=np.zeros_like(det), where=np.abs(det) > 1e-10)[
        :, None
    ]
    t = np.zeros_like(v)
    bit = np.zeros_like(v)
    for ix in (i, j, k):
        np.add.at(t, ix, (p * b[:, 1, None] - q * a[:, 1, None]) * inv)
        np.add.at(bit, ix, (q * a[:, 0, None] - p * b[:, 0, None]) * inv)
    t -= n * np.sum(n * t, axis=1)[:, None]
    bad = np.linalg.norm(t, axis=1) < 1e-8
    t[bad] = np.cross(n[bad], np.eye(3)[np.argmin(np.abs(n[bad]), axis=1)])
    t /= np.maximum(np.linalg.norm(t, axis=1)[:, None], 1e-10)
    return np.column_stack(
        (t, np.where(np.sum(np.cross(n, t) * bit, axis=1) < 0, -1, 1))
    )


def set_mesh(o, v, n, u, tr):
    t = o.read_typetree()
    ch = t["m_VertexData"]["m_Channels"]
    for x in ch:
        x.update(stream=0, offset=0, format=0, dimension=0)
    for i, off, d in [(0, 0, 3), (1, 12, 3), (2, 24, 4), (4, 40, 2)]:
        ch[i].update(offset=off, dimension=d)
    t["m_StreamData"] = {"offset": 0, "size": 0, "path": ""}
    t["m_VertexData"].update(
        m_VertexCount=len(v),
        m_DataSize=np.column_stack((v, n, tangents(v, n, u, tr), u))
        .astype("<f4")
        .tobytes(),
    )
    box = {
        "m_Center": xyz((v.max(0) + v.min(0)) / 2),
        "m_Extent": xyz((v.max(0) - v.min(0)) / 2),
    }
    t.update(
        m_IndexFormat=0,
        m_IndexBuffer=tr.astype("<u2").tobytes(),
        m_LocalAABB=box,
        m_SubMeshes=[
            dict(
                firstByte=0,
                indexCount=tr.size,
                topology=0,
                baseVertex=0,
                firstVertex=0,
                vertexCount=len(v),
                localAABB=box,
            )
        ],
    )
    o.save_typetree(t)


def build(key):
    path = items[donors[key]]["_props"]["Prefab"]["path"]
    stem = Path(path).stem
    name = "hawks_sr3m_snake_" + key
    dest = name + ".bundle"
    env = UnityPy.load(str(BASE / path))
    bundle = next(iter(env.files.values()))
    cab = next(n for n in bundle.files if n.startswith("CAB-") and "." not in n)
    newcab = "CAB-" + uuid.uuid5(uuid.NAMESPACE_URL, name).hex
    prefab = next(
        o.read_typetree()["m_Container"][0][0]
        for o in env.objects
        if o.type.name == "AssetBundle"
    )
    stem = Path(prefab).stem
    v, n, u, tr, atlas = meshdata(key, native_mesh(BASE / path, stem + "_LOD0"))
    assert tr.max() < 65536
    for o in env.objects:
        if o.type.name == "Mesh":
            set_mesh(o, v, n, u, tr)
        elif o.type.name == "Texture2D":
            tex = o.read()
            s = tex.m_Name
            idx = (
                0
                if s.endswith("_diff")
                else 1
                if s.endswith("_nrm")
                else 2
                if s.endswith("_gloss")
                else None
            )
            if idx is None:
                raise ValueError(s)
            im = atlas[idx]
            im = (
                resize_texture(im, (im.width // 2, im.height // 2), idx == 0)
                if "LOD1" in s
                else im
            )
            tex.set_image(im, target_format=12, mipmap_count=10)
            tex.save()
        elif (
            key == "rk0"
            and o.type.name == "Material"
            and o.peek_name().endswith("_LOD1")
        ):
            # Native RK-0 normally shares the RK series atlas. These UVs require
            # the crossover atlas at both distances; its mipmaps cover the far LOD.
            d = o.read_typetree()
            main = next(
                entry
                for prop, entry in d["m_SavedProperties"]["m_TexEnvs"]
                if prop == "_MainTex"
            )
            diffuse = next(
                obj
                for obj in env.objects
                if obj.type.name == "Texture2D"
                and obj.peek_name().endswith("_LOD0_diff")
            )
            main["m_Texture"] = {"m_FileID": 0, "m_PathID": diffuse.path_id}
            o.save_typetree(d)
        elif o.type.name == "GameObject" and o.peek_name() == stem:
            d = o.read_typetree()
            d["m_Name"] = name
            o.save_typetree(d)
        elif (
            key == "handguard"
            and o.type.name == "GameObject"
            and o.peek_name() == "mod_mount"
        ):
            d = o.read_typetree()
            d["m_Name"] = "mod_foregrip"
            o.save_typetree(d)
        elif o.type.name == "Transform" and key in ("handguard", "osprey"):
            t = o.read()
            child = t.m_GameObject.read().m_Name
            d = o.read_typetree()
            if key == "handguard" and child in ("mod_mount", "mod_foregrip"):
                # Source For_point, converted from mesh coordinates to prefab root.
                x, y, z = guard_offset
                d["m_LocalPosition"] = xyz((x, z - 0.02340, 0.08732 - y))
                d["m_LocalRotation"] = dict(x=0.0, y=2**-0.5, z=-(2**-0.5), w=0.0)
                o.save_typetree(d)
            elif key == "osprey" and child == "muzzleflash_000":
                x, y, z = osprey_offset
                d["m_LocalPosition"] = xyz(
                    (x, z, source("Muz_M-S_Osprey").vertices[:, 2].max() - y)
                )
                o.save_typetree(d)
        elif o.type.name == "AssetBundle":
            d = o.read_typetree()
            d["m_Name"] = d["m_AssetBundleName"] = dest
            d["m_Container"] = [(a.replace(stem, name), b) for a, b in d["m_Container"]]
            o.save_typetree(d)
    bundle.files = {k.replace(cab, newcab): v for k, v in bundle.files.items()}
    out = PKG / "bundles" / dest
    out.write_bytes(bundle.save(packer="lz4"))
    # Round-trip through Unity serialization, including every LOD and all texture streams.
    loaded = UnityPy.load(str(out))
    cnt = 0
    for obj in loaded.objects:
        if obj.type.name == "Mesh":
            mh = MeshHandler(obj.read())
            mh.process()
            assert np.allclose(mh.m_Vertices, v, atol=2e-6) and len(
                mh.get_triangles()[0]
            ) == len(tr)
            cnt += 1
        elif obj.type.name == "Texture2D":
            assert obj.read().image.width >= 256
    assert cnt >= 2
    print(key, len(tr), "tris", cnt, "LODs")
    return {"key": dest, "dependencyKeys": catalog[path]["Dependencies"]}


if __name__ == "__main__":
    (PKG / "bundles").mkdir(parents=True, exist_ok=True)
    manifest = [build(k) for k in donors]
    (PKG / "bundles.json").write_text(
        json.dumps({"manifest": manifest}, indent=2) + "\n", "utf8"
    )
