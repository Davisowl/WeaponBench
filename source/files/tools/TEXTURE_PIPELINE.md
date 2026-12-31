# Companion skin pak — texture pipeline

The companion pak contains five Texture2D `.uasset` files and `StateOfDecay2/info.txt`:

| target | UASSET package path | visual |
|---|---|---|
| blue | `/Game/Art/Characters/Textures/Patterns/camo_04_a` | blue camo (v2.2.6 darkened targets) |
| forest | `/Game/Art/Characters/Textures/Patterns/camo_03_p` | low-saturation forest camo |
| desert | `/Game/Art/Characters/Textures/Patterns/camo_01_p` | brown/beige camo |
| sand | `/Game/Art/Characters/Textures/Patterns/camo_06_a` | solid RGB(125,101,72) |
| snow | `/Game/Art/Weapons/Rifle_Arctic_Warfare/rifle_arctic_warfare_a` | gray/white camo |

## UASSET layout

- 2048x2048, BC1/DXT1, 5 mips.
- Texture payload: 2,793,472 bytes, starting at byte offset `0x1030` (4144).
- Complete UASSET: 2,797,620 bytes (4,144 metadata + 2,793,472 payload + 4-byte trailer `c1832a9e`).
- `build_uassets.py` rewrites the package/object name table of a reference UASSET template and writes the target path layout.

## Build

With the workspace layout expected by the scripts:

```
python generate_2k_textures.py
python generate_v226_preview.py
python check_dds5_v226.py
python build_uassets.py
```

Then pack the stage root (the directory that contains `StateOfDecay2/`, not `StateOfDecay2` itself):

```
repak.exe pack --version V3 --compression Zlib -m ../../../ final_pak_stage out.pak
```

Verify the result has six entries and that every path starts with `StateOfDecay2/Content/...` or `StateOfDecay2/info.txt`:

```
repak.exe list out.pak
repak.exe info out.pak
```

The game loads player paks from `%LOCALAPPDATA%\StateOfDecay2\Saved\Paks\999-WeaponBenchSkins_P.pak`; a pak placed in the game's `Content\Paks` was not loaded by this build of State of Decay 2.
