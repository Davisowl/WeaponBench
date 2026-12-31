import struct, os, shutil

work = r"WeaponBench\diagnostics\custom_skin_work"
template_path = r"WeaponBench\diagnostics\reference_weapon_camo_desert\unpacked\StateOfDecay2\Content\Art\Weapons\Assault_Scar_H\m_assault_scar_h_fde_01_a.uasset"
payload_dir = os.path.join(work, "dds_payload5_v226")
stage = os.path.join(work, "final_pak_stage")
uasset_stage = os.path.join(work, "final_uassets")

OLD_FULL = "/Game/Art/Weapons/Assault_Scar_H/m_assault_scar_h_fde_01_a"
OLD_STEM = "m_assault_scar_h_fde_01_a"

# These are the five texture slots the game already loads.  The names include the
# complete package path used by UE4; the pak file path is derived from it.
TARGETS = [
    {
        "id": "forest", "payload": "forest_camo.bin",
        "path": "/Game/Art/Characters/Textures/Patterns/camo_03_p",
    },
    {
        "id": "desert", "payload": "desert_camo.bin",
        "path": "/Game/Art/Characters/Textures/Patterns/camo_01_p",
    },
    {
        "id": "sand", "payload": "sand_flat.bin",
        "path": "/Game/Art/Characters/Textures/Patterns/camo_06_a",
    },
    {
        "id": "snow", "payload": "snow_camo.bin",
        "path": "/Game/Art/Weapons/Rifle_Arctic_Warfare/rifle_arctic_warfare_a",
    },
    {
        "id": "blue", "payload": "blue_camo.bin",
        "path": "/Game/Art/Characters/Textures/Patterns/camo_04_a",
    },
]

def make_old_table():
    t = []
    for i in range(256):
        c = (i << 24) & 0xffffffff
        for _ in range(8):
            c = (((c << 1) ^ 0x04c11db7) if (c & 0x80000000) else (c << 1)) & 0xffffffff
        t.append(c)
    return t
OLD_TABLE = make_old_table()

def reverse_bits(x, n=32):
    r = 0
    for _ in range(n):
        r = (r << 1) | (x & 1)
        x >>= 1
    return r
def make_crc_table():
    poly = reverse_bits(0x04c11db7)
    t = []
    for i in range(256):
        c = i
        for _ in range(8):
            c = (c >> 1) ^ poly if c & 1 else c >> 1
        t.append(c & 0xffffffff)
    return t
CRC_TABLE = make_crc_table()

def strcrc32(s):
    crc = 0xffffffff
    for ch in s:
        for sh in (0, 8, 16, 24):
            b = (ord(ch) >> sh) & 0xff
            crc = (crc >> 8) ^ CRC_TABLE[(crc ^ b) & 0xff]
    return (~crc) & 0xffffffff

def strihash(s):
    h = 0
    for ch in s.upper():
        b = ord(ch) & 0xff
        h = ((h >> 8) & 0x00ffffff) ^ OLD_TABLE[(h ^ b) & 0xff]
    return h & 0xffffffff

def fname_bytes(name):
    # ASCII FNameEntrySerialized: int32 length (including trailing NUL), bytes, then
    # NonCasePreservingHash (u16) and CasePreservingHash (u16).
    raw = name.encode("ascii") + b"\0"
    nc = strihash(name) & 0xffff
    cp = strcrc32(name) & 0xffff
    return struct.pack("<i", len(raw)) + raw + struct.pack("<HH", nc, cp)

def fake_fname_bytes(name):
    raw = name.encode("ascii") + b"\0"
    nc = strihash(name) & 0xffff
    cp = strcrc32(name) & 0xffff
    return struct.pack("<i", len(raw)) + raw + struct.pack("<HH", nc, cp)

def parse_names(data, name_offset, name_count):
    names = []
    o = name_offset
    for _ in range(name_count):
        (length,) = struct.unpack_from("<i", data, o)
        if length < 0 or length > 1024:
            raise RuntimeError(f"bad name length {length} at {o:#x}")
        start = o
        s = data[o+4:o+4+length].split(b"\0", 1)[0].decode("ascii", "replace")
        o += 4 + length
        o += 4  # two uint16 name hashes
        names.append({"start": start, "end": o, "name": s})
    return names, o

orig = open(template_path, "rb").read()
# The reference uasset is 2,797,620 bytes: 4,144 bytes of package/export data,
# 2,793,472 bytes of 5-level DXT1 mips, then the 4-byte package footer tag.
META = 4144
PAYLOAD_SIZE = 2793472
if len(orig) != 2797620: raise RuntimeError("unexpected template size")
data0 = bytearray(orig[:META])
trailer = orig[META + PAYLOAD_SIZE:]
if trailer != bytes.fromhex("c1832a9e"):
    raise RuntimeError(f"unexpected package trailer: {trailer.hex()}")
name_count = struct.unpack_from("<i", data0, 0x29)[0]
name_offset = struct.unpack_from("<i", data0, 0x2d)[0]
gen_count = struct.unpack_from("<i", data0, 0x69)[0]
if (name_count, name_offset) != (19, 0xB9) or gen_count < 1:
    raise RuntimeError("unexpected template summary layout")
generation_name_count_offset = 0x71  # GenerationCount at 0x69, ExportCount at 0x6d, NameCount at 0x71
names, name_end = parse_names(data0, name_offset, name_count)
if name_end != 0x25C: raise RuntimeError("name table end mismatch")
if names[0]["name"] != OLD_FULL or names[11]["name"] != OLD_STEM:
    raise RuntimeError("template name table changed")
old_table_size = name_end - name_offset

if os.path.isdir(stage): shutil.rmtree(stage)
if os.path.isdir(uasset_stage): shutil.rmtree(uasset_stage)
os.makedirs(stage); os.makedirs(uasset_stage)

manifest = []
for target in TARGETS:
    tpath = target["path"]
    stem = tpath.rsplit("/", 1)[1]
    payload = open(os.path.join(payload_dir, target["payload"]), "rb").read()
    if len(payload) != PAYLOAD_SIZE or len(payload) % 8 != 0:
        raise RuntimeError(f"unexpected payload size for {target['id']}: {len(payload)}")
    # Rebuild the name table with replacement strings and (if needed) one unused
    # padding name so the total name-table length and every existing offset stay
    # exactly the same as the template.
    new_names = [n["name"] for n in names]
    new_names[0] = tpath
    new_names[11] = stem
    raw_table = b"".join(fname_bytes(n) for n in new_names)
    delta = len(raw_table) - old_table_size
    added_name = None
    if delta > 0:
        raise RuntimeError(f"target {tpath} would lengthen the name table by {delta}; adjusting offsets is not supported by this builder")
    if delta < 0:
        padding = -delta
        if padding < 10:
            raise RuntimeError(f"target {tpath} needs only {padding} bytes of padding (minimum 10)")
        store_len = padding - 8      # 4-byte string length + 4-byte hash
        chars = store_len - 1        # trailing NUL
        dummy = "wbpad_" + target["id"] + "_" + str(padding)
        dummy = (dummy + "x" * chars)[:chars]
        if len(dummy) != chars:
            raise RuntimeError("could not construct padding name")
        added_name = dummy
        raw_table += fname_bytes(dummy)
    if len(raw_table) != old_table_size:
        raise RuntimeError(f"name table size mismatch for {tpath}: {len(raw_table)} vs {old_table_size}")
    new_count = len(new_names) + (1 if added_name else 0)
    meta = bytearray(data0)
    meta[name_offset:name_end] = raw_table
    struct.pack_into("<i", meta, 0x29, new_count)
    struct.pack_into("<i", meta, generation_name_count_offset, new_count)
    # Ensure the generator's name-count field did not move.
    if struct.unpack_from("<i", meta, 0x29)[0] != new_count:
        raise RuntimeError("name count patch failed")
    out_bytes = bytes(meta) + payload + trailer
    if len(out_bytes) != 2797620:
        raise RuntimeError("output size changed")
    # Validate the rebuilt name table round-trip.
    reparsed, end2 = parse_names(meta, name_offset, new_count)
    if end2 != name_end or reparsed[0]["name"] != tpath or reparsed[11]["name"] != stem:
        raise RuntimeError("name table round-trip failed")
    # Validate the full name table still ends at the import table and the old tail
    # of the summary is untouched except for the two count fields.
    left = bytes(meta[:name_offset])
    # Both the summary NameCount (0x29) and the first generation's NameCount (0x71)
    # live in the header before the name table; nothing else in the header may change.
    expected_left2 = bytearray(data0[:name_offset])
    struct.pack_into("<i", expected_left2, 0x29, new_count)
    struct.pack_into("<i", expected_left2, generation_name_count_offset, new_count)
    if bytes(left) != bytes(expected_left2):
        raise RuntimeError("summary bytes before name table changed unexpectedly (2)")
    if bytes(meta[name_end:]) != bytes(data0[name_end:]):
        raise RuntimeError("summary bytes after name table changed unexpectedly")
    # Write asset under the pak path layout.
    rel = tpath[len("/Game/"):]
    game_rel = os.path.join("StateOfDecay2", "Content", *rel.split("/")) + ".uasset"
    out_asset = os.path.join(stage, game_rel)
    os.makedirs(os.path.dirname(out_asset), exist_ok=True)
    open(out_asset, "wb").write(out_bytes)
    open(os.path.join(uasset_stage, target["id"] + ".uasset"), "wb").write(out_bytes)
    manifest.append((target["id"], tpath, added_name, len(out_bytes), game_rel))
    print(f"{target['id']:6s} -> {tpath}  nameCount={new_count} nameTable=419 padName={added_name!r} assetSize={len(out_bytes)}")

# info file mirrors the reference mod layout (not used by the mod backend).
info = os.path.join(stage, "StateOfDecay2", "info.txt")
open(info, "w", encoding="utf-8", newline="\r\n").write(
    "WeaponBench skins pak\n"
    "Custom diffuse textures for WeaponBench v2.2.6.\n")
open(os.path.join(work, "final_asset_manifest.txt"), "w", encoding="utf-8").write(
    "\n".join("\t".join(map(str, row)) for row in manifest) + "\n")
print("stage:", stage)
