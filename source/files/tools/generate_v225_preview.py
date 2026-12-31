from PIL import Image, ImageDraw
import numpy as np, os
root=r"WeaponBench"; assets=os.path.join(root,"assets","skins"); diag=os.path.join(root,"diagnostics","custom_skin_work"); orig=os.path.join(diag,"originals")
out=os.path.join(diag,"textures_2k_v225"); preview=os.path.join(diag,"v225_preview")
os.makedirs(out,exist_ok=True); os.makedirs(preview,exist_ok=True)
blue_src=Image.open(os.path.join(orig,"blue.jpg")).convert("RGB")
# Preserve the source's six camo colour regions and remap each region to a blue-family target.
q=blue_src.quantize(colors=6,method=Image.Quantize.MEDIANCUT,dither=Image.Dither.NONE)
pal=list(q.getpalette()[:18])
src_palette=[tuple(pal[i*3:i*3+3]) for i in range(6)]
# Sort source clusters by luminance. These are the six dark->light regions of blue.jpg.
order=sorted(range(6), key=lambda i: (0.2126*src_palette[i][0]+0.7152*src_palette[i][1]+0.0722*src_palette[i][2]))
targets_by_order=[
    (16,42,67),      # deep navy
    (58,83,105),     # blue-gray
    (28,84,142),     # deep blue
    (35,122,188),    # strong blue
    (82,183,219),    # cyan-blue
    (160,212,240),   # light blue
]
print("source palette sorted by luminance:", [src_palette[i] for i in order])
print("targets:", targets_by_order)
# Source-colour -> target-colour map
target_for_src={src_palette[i]: targets_by_order[pos] for pos,i in enumerate(order)}
# Icon: replace each palette entry in the indexed image.
icon_pal=[]
for rgb in src_palette:
    icon_pal.extend(target_for_src[rgb])
icon=q.copy(); icon.putpalette(icon_pal)
# Convert to RGB and save JPEG for the UI
blue_icon=icon.convert("RGB")
blue_icon.save(os.path.join(preview,"blue_icon_v225.jpg"),quality=95,optimize=True,subsampling=0)
# High-res texture: upscale the quantized source, then snap each pixel back to one of the
# six source regions and use its blue-family target. This keeps edges smooth without grain.
q_rgb=Image.fromarray(np.asarray(icon.convert("RGB")), "RGB") # target colors already
# Use the source quantized RGB (actual source palette) for smooth upscaling.
src_q_rgb=Image.fromarray(np.asarray(q.convert("RGB")), "RGB")
up=src_q_rgb.resize((2048,2048),Image.Resampling.LANCZOS)
arr=np.asarray(up,dtype=np.int32)
srcarr=np.asarray(src_palette,dtype=np.int32)
# nearest source palette color (chunked for memory)
outarr=np.empty_like(arr,dtype=np.uint8)
for y in range(0,arr.shape[0],128):
    block=arr[y:y+128]
    d=((block[:,:,None,:]-srcarr[None,None,:,:])**2).sum(axis=3)
    idx=d.argmin(axis=2)
    # map each source palette index to its target
    tmap=np.zeros((6,3),dtype=np.uint8)
    for si in range(6):
        tmap[si]=target_for_src[src_palette[si]]
    outarr[y:y+128]=tmap[idx]
blue_tex=Image.fromarray(outarr,"RGB")
blue_tex.save(os.path.join(out,"blue_camo.png"),optimize=True)
# Darker sand
SAND=(166,134,96)
sand=Image.new("RGB",(2048,2048),SAND); sand.save(os.path.join(out,"sand_flat.png"),optimize=True)
sand_icon=Image.new("RGB",(320,240),SAND); sand_icon.save(os.path.join(preview,"sand_icon_v225.png"),optimize=True)
# Validation
a=np.asarray(blue_tex,dtype=np.int16)
print("blue unique colors:", len(set(map(tuple,a.reshape(-1,3)))), "all B>G>=R:", bool(np.all(a[:,:,2]>a[:,:,1]) and np.all(a[:,:,1]>=a[:,:,0])))
print("blue avg RGB:", tuple(round(float(x),1) for x in a.reshape(-1,3).mean(axis=0)))
# icon palette coverage
ia=np.asarray(blue_icon,dtype=np.int16)
print("icon mean:", tuple(round(float(x),1) for x in ia.reshape(-1,3).mean(axis=0)))
# Preview sheet
sheet=Image.new("RGB",(1024,760),(20,20,20))
sheet.paste(blue_tex.resize((512,512),Image.Resampling.LANCZOS),(0,0))
sheet.paste(sand.resize((512,512),Image.Resampling.LANCZOS),(512,0))
d=ImageDraw.Draw(sheet)
d.text((20,530),"blue v2.2.5 texture",fill=(255,255,255))
d.text((532,530),"sand v2.2.5 (166,134,96)",fill=(255,255,255))
# icon row
x=20
for label,im in [("blue new icon",blue_icon),("sand new icon",sand_icon),("blue old icon",Image.open(os.path.join(orig,"blue.jpg")).convert("RGB")),("sand old icon",Image.open(os.path.join(orig,"sand.png")).convert("RGB"))]:
    im2=im.copy(); im2.thumbnail((220,160))
    sheet.paste(im2,(x,575)); d.text((x,742),label,fill=(255,255,255)); x+=250
sheet.save(os.path.join(preview,"v225_preview_sheet.png"))
print("saved preview", os.path.join(preview,"v225_preview_sheet.png"))