# Texture pipeline tools (site appendix)

These scripts are the development tools used to build the five Texture2D UASSETs and the companion pak. They were copied from `WeaponBench/diagnostics/custom_skin_work/` and are included on the site for transparency. They are not part of the official clean-source ZIP.

The scripts expect the development workspace layout:

```
WeaponBench/
  assets/skins/
  diagnostics/custom_skin_work/
    originals/            # reference images
    base_textures/ ...
    dds5_v226/ ...
  diagnostics/reference_weapon_camo_desert/unpacked/  # UASSET template
```

The final five UASSETs and `999-WeaponBenchSkins_P.pak` are already included in the clean-source package. Rebuilding the textures from scratch requires your own reference images and a compatible 2048x2048 DXT1 UASSET template; see `TEXTURE_PIPELINE.md`.
