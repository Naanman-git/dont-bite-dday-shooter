"""Derive tileable normal and RGB occlusion/metallic/smoothness maps from the trench photographs."""
from pathlib import Path
import numpy as np
from PIL import Image, ImageFilter

folder = Path(__file__).resolve().parents[1] / 'Runner/Assets/Resources/Front'
for name in ('earth','post','wood','weave'):
    image = Image.open(folder / (name + ('.png' if name=='weave' else '.jpg'))).convert('L').resize((512,512))
    height = np.array(image,dtype=float) / 255
    local = np.array(image.filter(ImageFilter.GaussianBlur(5)),dtype=float)/255
    strength = 1.3 if name=='weave' else 3.5
    x = (np.roll(height,1,1)-np.roll(height,-1,1))*strength
    y = (np.roll(height,-1,0)-np.roll(height,1,0))*strength
    normal = np.stack([x,y,np.ones_like(x)],axis=-1)
    normal /= np.linalg.norm(normal,axis=-1,keepdims=True)
    Image.fromarray(((normal*.5+.5)*255).astype('uint8')).save(folder/(name+'Normal.png'))
    ao = np.clip(1+np.minimum(height-local,0)*2,.42,1)
    smooth = np.clip(.72-height*1.3,.16,.74) if name=='earth' else np.full_like(height,.21 if name=='weave' else .32)
    mask = np.stack([ao,np.zeros_like(ao),smooth],axis=-1)
    Image.fromarray((mask*255).astype("uint8")).convert("RGBA").save(folder/(name+'Mask.png'))
