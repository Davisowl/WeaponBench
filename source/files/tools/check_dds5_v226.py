import struct, os
from PIL import Image
import numpy as np
d = r"WeaponBench\diagnostics\custom_skin_work\dds5_v226"
out = r"WeaponBench\diagnostics\custom_skin_work\dds_payload5_v226"
os.makedirs(out, exist_ok=True)
for n in ['forest_camo', 'desert_camo', 'snow_camo', 'sand_flat', 'blue_camo']:
    p = os.path.join(d, n + '.dds')
    b = open(p, 'rb').read()
    payload = b[128:]
    print(n, 'dds', len(b), 'fourcc', b[84:88], 'mips', struct.unpack_from('<I', b, 28)[0], 'payload', len(payload), 'ok', len(payload) == 2793472)
    open(os.path.join(out, n + '.bin'), 'wb').write(payload)
# QA for blue and sand decoded
for n in ['blue_camo', 'sand_flat']:
    im = Image.open(os.path.join(d, n + '.dds')).convert('RGB')
    a = np.asarray(im, dtype=np.int16)
    print(n, 'size', im.size, 'min', a.reshape(-1, 3).min(axis=0).tolist(), 'max', a.reshape(-1, 3).max(axis=0).tolist(), 'avg', tuple(round(float(x), 1) for x in a.reshape(-1, 3).mean(axis=0)))
    if n == 'blue_camo':
        print('  B>G>=R all:', bool(np.all(a[:, :, 2] > a[:, :, 1]) and np.all(a[:, :, 1] >= a[:, :, 0])))
    else:
        print('  unique colors:', len(set(map(tuple, a.reshape(-1, 3).astype(int)))))
