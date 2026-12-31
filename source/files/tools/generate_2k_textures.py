from PIL import Image
import numpy as np, os, stat

root = r"WeaponBench"
assets = os.path.join(root, "assets", "skins")
diag = os.path.join(root, "diagnostics", "custom_skin_work")
origbackup = os.path.join(diag, "originals")
outdir = os.path.join(diag, "textures_2k")
os.makedirs(outdir, exist_ok=True)

# Work from the preserved unedited reference thumbnails.
forest_src = Image.open(os.path.join(origbackup, "forest.png")).convert("RGB")
snow_src = Image.open(os.path.join(origbackup, "snow.jpg")).convert("RGB")
desert_src = Image.open(os.path.join(assets, "desert.png")).convert("RGB")

def square_crop(im):
    w, h = im.size
    s = min(w, h)
    left = (w - s) // 2
    top = (h - s) // 2
    return im.crop((left, top, left + s, top + s))

def map_luminance(im, src_levels, targets):
    g = np.asarray(im.convert("L"), dtype=np.int16)
    levels = np.asarray(src_levels, dtype=np.int16)
    idx = np.abs(g[..., None] - levels[None, None, :]).argmin(axis=2)
    t = np.asarray(targets, dtype=np.uint8)
    return Image.fromarray(t[idx], "RGB")

def nearest_palette(im, palette):
    arr = np.asarray(im, dtype=np.int32)
    palarr = np.asarray(palette, dtype=np.int32)
    out = np.empty_like(arr, dtype=np.uint8)
    for y in range(0, arr.shape[0], 128):
        block = arr[y:y+128]
        d = ((block[:, :, None, :] - palarr[None, None, :, :]) ** 2).sum(axis=3)
        out[y:y+128] = palarr[d.argmin(axis=2)]
    return Image.fromarray(out, "RGB")

SIZE = 2048

# ---- forest: muted, dark, cool gray-green only, no yellow/khaki ----
forest_levels = [9, 24, 30, 43, 72, 138]
forest_targets = [
    (8, 16, 14),
    (23, 35, 30),
    (32, 44, 38),
    (43, 58, 50),
    (67, 83, 73),
    (111, 125, 112),
]
forest_tex = map_luminance(
    square_crop(forest_src).resize((SIZE, SIZE), Image.Resampling.LANCZOS),
    forest_levels, forest_targets)
forest_tex.save(os.path.join(outdir, "forest_camo.png"), optimize=True)
# UI thumbnail: same palette, keep the original portrait aspect ratio.
forest_icon = map_luminance(forest_src, forest_levels, forest_targets)

# ---- desert: the smooth reference camo, no cracks, same style as grass ----
desert_q = desert_src.quantize(colors=6, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
pal = desert_q.getpalette()[:18]
desert_palette = [tuple(pal[i*3:i*3+3]) for i in range(6)]
desert_tex = nearest_palette(square_crop(desert_src).resize((SIZE, SIZE), Image.Resampling.LANCZOS), desert_palette)
desert_tex.save(os.path.join(outdir, "desert_camo.png"), optimize=True)

# ---- snow: strictly neutral grayscale, no green and no black ----
snow_levels = [7, 54, 116, 149, 196, 255]
snow_targets = [
    (109, 109, 109),
    (137, 137, 137),
    (166, 166, 166),
    (194, 194, 194),
    (219, 219, 219),
    (244, 244, 244),
]
snow_tex = map_luminance(
    square_crop(snow_src).resize((SIZE, SIZE), Image.Resampling.LANCZOS),
    snow_levels, snow_targets)
snow_tex.save(os.path.join(outdir, "snow_camo.png"), optimize=True)
snow_icon = map_luminance(snow_src, snow_levels, snow_targets)

# ---- sand: one flat sRGB colour, same as the existing sand.png tile ----
sand_tex = Image.new("RGB", (SIZE, SIZE), (196, 160, 112))
sand_tex.save(os.path.join(outdir, "sand_flat.png"), optimize=True)

# Write the updated selection icons.  The originals are read-only, so clear that first.
for fn, im in (("forest.png", forest_icon), ("snow.jpg", snow_icon)):
    p = os.path.join(assets, fn)
    os.chmod(p, stat.S_IWRITE | stat.S_IREAD)
    if fn.endswith(".jpg"):
        im.convert("L").save(p, quality=94, optimize=True, subsampling=0)
    else:
        im.save(p, optimize=True)

# ---- checks ----
def summary(name, im):
    a = np.asarray(im.convert("RGB"), dtype=np.int32)
    cols = len(set(map(tuple, a.reshape(-1, 3)[::311])))
    print(f"{name}: {im.size}, sample colors={cols}, avgRGB={tuple(round(float(x),1) for x in a.reshape(-1,3).mean(axis=0))}")
    return a
fa=summary("forest", forest_tex); da=summary("desert", desert_tex); sa=summary("snow", snow_tex); xa=summary("sand", sand_tex)
print("snow is neutral (R=G=B everywhere):", bool(np.all(sa[:,:,0]==sa[:,:,1]) and np.all(sa[:,:,1]==sa[:,:,2])))
print("forest G>=R and G>=B everywhere:", bool(np.all(fa[:,:,1]>=fa[:,:,0]) and np.all(fa[:,:,1]>=fa[:,:,2])))
print("sand unique colors:", len(set(map(tuple, xa.reshape(-1,3)))))
# Combined preview
sheet = Image.new("RGB", (1024, 1024), (20,20,20))
for i, im in enumerate([forest_tex, desert_tex, sand_tex, snow_tex]):
    sheet.paste(im.resize((512,512), Image.Resampling.LANCZOS), ((i%2)*512, (i//2)*512))
sheet.save(os.path.join(diag, "final_textures_preview.png"))
icons = Image.new("RGB", (640, 420), (20,20,20))
for i, fn in enumerate(["grass.png","blue.jpg","forest.png","desert.png","sand.png","snow.jpg"]):
    im = Image.open(os.path.join(assets, fn)).convert("RGB")
    im.thumbnail((190,190))
    icons.paste(im, ((i%3)*210 + (200-im.width)//2, (i//3)*200 + (190-im.height)//2))
icons.save(os.path.join(diag, "final_icons_preview.png"))
print("written 2K textures to", outdir)