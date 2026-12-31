import hashlib
t=open(r"WeaponBench\diagnostics\reference_weapon_camo_desert\unpacked\StateOfDecay2\Content\Art\Weapons\Assault_Scar_H\m_assault_scar_h_fde_01_a.uasset",'rb').read()
for n in ['forest','desert','sand','snow','blue']:
    a=open(rf"WeaponBench\diagnostics\custom_skin_work\final_uassets\{n}.uasset",'rb').read()
    # export-table/texture serialization region 0x25c..0x1030 (except name table is before 0x25c) must match template
    same = a[0x25c:0x1030] == t[0x25c:0x1030]
    # mip payload length at 0x1030 and footer
    print(n, 'size',len(a), 'export-data-identical',same, 'payload_len',len(a)-0x1030-4, 'footer',a[-4:].hex())
