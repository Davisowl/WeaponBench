import hashlib,os
w=r"WeaponBench\diagnostics\custom_skin_work"
for n in ['forest','desert','snow','blue','sand']:
    a=open(os.path.join(w,'final_uassets',n+'.uasset'),'rb').read()
    # the correct payload is at 0x1030 and has a fixed length
    pay=a[0x1030:-4]
    orig=open(os.path.join(w,'dds_payload5_v226', {'forest':'forest_camo.bin','desert':'desert_camo.bin','snow':'snow_camo.bin','blue':'blue_camo.bin','sand':'sand_flat.bin'}[n]),'rb').read()
    print(n,'asset_size',len(a),'payload_len',len(pay),'payload_sha_ok',hashlib.sha256(pay).hexdigest()==hashlib.sha256(orig).hexdigest(),'footer',a[-4:].hex())
