from PIL import Image, ImageDraw
import numpy as np, os

root = r"WeaponBench"
assets = os.path.join(root, "assets", "skins")
diag = os.path.join(root, "diagnostics", "custom_skin_work")
orig = os.path.join(diag, "originals")
out = os.path.join(diag, "textures_2k_v226")
preview = os.path.join(diag, "v226_preview")
os.makedirs(out, exist_ok=True)
os.makedirs(preview, exist_ok=True)

def dim25(c):
    # Integer round-half-up of each channel multiplied by 0.75.
    return tuple((int(v) * 3 + 2) // 4 for v in c)

blue_src = Image.open(os.path.join(orig, "blue.jpg")).convert("RGB")
q = blue_src.quantize(colors=6, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
pal = list(q.getpalette()[:18])
src_palette = [tuple(pal[i * 3:i * 3 + 3]) for i in range(6)]
order = sorted(range(6), key=lambda i: 0.2126 * src_palette[i][0] + 0.7152 * src_palette[i][1] + 0.0722 * src_palette[i][2])
v225_targets = [
    (16, 42, 67),      # deep navy
    (58, 83, 105),     # blue-gray
    (28, 84, 142),     # deep blue
    (35, 122, 188),    # strong blue
    (82, 183, 219),    # cyan-blue
    (160, 212, 240),   # light blue
]
targets = [dim25(c) for c in v225_targets]
print("source palette sorted by luminance:", [src_palette[i] for i in order])
print("v2.2.5 targets:", v225_targets)
print("v2.2.6 targets (-25%):", targets)

target_for_src = {src_palette[i]: targets[pos] for pos, i in enumerate(order)}
icon_pal = []
for rgb in src_palette:
    icon_pal.extend(target_for_src[rgb])
icon = q.copy()
icon.putpalette(icon_pal)
blue_icon = icon.convert("RGB")
blue_icon.save(os.path.join(preview, "blue_icon_v226.jpg"), quality=95, optimize=True, subsampling=0)

# Upscale the quantized source, then snap back to the six color regions.
src_q_rgb = Image.fromarray(np.asarray(q.convert("RGB")), "RGB")
up = src_q_rgb.resize((2048, 2048), Image.Resampling.LANCZOS)
arr = np.asarray(up, dtype=np.int32)
srcarr = np.asarray(src_palette, dtype=np.int32)
outarr = np.empty_like(arr, dtype=np.uint8)
tmap = np.zeros((6, 3), dtype=np.uint8)
for si in range(6):
    tmap[si] = target_for_src[src_palette[si]]
for y in range(0, arr.shape[0], 128):
    block = arr[y:y + 128]
    d = ((block[:, :, None, :] - srcarr[None, None, :, :]) ** 2).sum(axis=3)
    idx = d.argmin(axis=2)
    outarr[y:y + 128] = tmap[idx]
blue_tex = Image.fromarray(outarr, "RGB")
blue_tex.save(os.path.join(out, "blue_camo.png"), optimize=True)

# Sand: v2.2.5 RGB(166,134,96) -> 25% darker.
SAND_V225 = (166, 134, 96)
SAND = dim25(SAND_V225)
print("sand v2.2.5:", SAND_V225, "v2.2.6:", SAND)
sand = Image.new("RGB", (2048, 2048), SAND)
sand.save(os.path.join(out, "sand_flat.png"), optimize=True)
sand_icon = Image.new("RGB", (320, 240), SAND)
sand_icon.save(os.path.join(preview, "sand_icon_v226.png"), optimize=True)

# Validation
a = np.asarray(blue_tex, dtype=np.int16)
print("blue unique colors:", len(set(map(tuple, a.reshape(-1, 3)))))
print("blue all B>G>=R:", bool(np.all(a[:, :, 2] > a[:, :, 1]) and np.all(a[:, :, 1] >= a[:, :, 0])))
print("blue avg RGB:", tuple(round(float(x), 1) for x in a.reshape(-1, 3).mean(axis=0)))
print("blue min:", tuple(a.reshape(-1, 3).min(axis=0).tolist()), "max:", tuple(a.reshape(-1, 3).max(axis=0).tolist()))
sa = np.asarray(sand, dtype=np.int16)
print("sand unique colors:", len(set(map(tuple, sa.reshape(-1, 3)))))

# Preview sheet (new textures plus new-vs-v2.2.5 icon comparison)
sheet = Image.new("RGB", (1024, 760), (20, 20, 20))
sheet.paste(blue_tex.resize((512, 512), Image.Resampling.LANCZOS), (0, 0))
sheet.paste(sand.resize((512, 512), Image.Resampling.LANCZOS), (512, 0))
d = ImageDraw.Draw(sheet)
d.text((20, 530), "blue v2.2.6: 25% darker source colors", fill=(255, 255, 255))
d.text((532, 530), "sand v2.2.6: RGB(125,101,72)", fill=(255, 255, 255))
old_blue = Image.open(os.path.join(diag, "v225_preview", "blue_icon_v225.jpg")).convert("RGB")
old_sand = Image.open(os.path.join(diag, "v225_preview", "sand_icon_v225.png")).convert("RGB")
x = 20
for label, im in [
    ("blue v2.2.6", blue_icon),
    ("sand v2.2.6", sand_icon),
    ("blue v2.2.5", old_blue),
    ("sand v2.2.5", old_sand),
]:
    im2 = im.copy()
    im2.thumbnail((220, 160))
    sheet.paste(im2, (x, 575))
    d.text((x, 742), label, fill=(255, 255, 255))
    x += 250
sheet.save(os.path.join(preview, "v226_preview_sheet.png"))
print("saved", out, preview)
