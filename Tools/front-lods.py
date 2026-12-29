"""Generate lower detail mesh sections for the Unity LOD groups."""
from pathlib import Path
import numpy as np
import struct
folder=Path(__file__).resolve().parents[1]/'Runner/Assets/Resources/Front'
for asset, cell in [('Infantry',.028),('Arms',.018),('Rifle',.008),('Trench',.095)]:
    with (folder/(asset+'.bytes')).open('rb') as src, (folder/(asset+'Low.bytes')).open('wb') as out:
        header=src.read(4)
        out.write(header)
        for section in range(int.from_bytes(header,'little')):
            surface,tint,count,length=struct.unpack('<4I',src.read(16))
            data=np.frombuffer(src.read(count*32),'<f4').reshape((-1,8))
            faces=np.frombuffer(src.read(length*4),'<u4').reshape((-1,3))
            # Preserve sharp edges and UV seams on timber. The large ground grid is already sparse.
            if surface in (0,1) and count>180:
                cells=np.round(data[:,:3]/cell)
                _,remap=np.unique(cells,axis=0,return_inverse=True)
                size=np.bincount(remap)
                vertices=np.stack([np.bincount(remap,weights=channel)/size for channel in data.T],axis=1)
                vertices[:,3:6]/=np.maximum(.00001,np.linalg.norm(vertices[:,3:6],axis=1,keepdims=True))
                triangles=remap[faces]
                a,b,c=triangles.T
                faces=triangles[(a!=b)&(a!=c)&(b!=c)]
                data=vertices
            out.write(struct.pack('<4I',surface,tint,len(data),faces.size))
            out.write(data.astype('<f4').tobytes())
            out.write(faces.astype('<u4').tobytes())
