"""comp: merge npz pieces, dilate, write PNG textures. args: prefix out_prefix"""
import bpy,sys,glob,numpy as np
a=sys.argv[sys.argv.index('--')+1:]; Z=[np.load(f) for f in glob.glob(a[0])]
cov=sum(z['cov'] for z in Z); m0=cov>0; print('CHK pieces',len(Z),'coverage %.3f'%m0.mean(),'overlap px',int(sum((z['cov']>0).astype(int) for z in Z).__gt__(1).sum()))
for k in ('color','orm','normal'):
    v=sum(z[k] for z in Z)/np.maximum(cov,1)[...,None]
    if k=='normal': n=v*2-1; n/=np.maximum(np.linalg.norm(n,axis=2,keepdims=True),1e-6); v=n*.5+.5; bk=(v[...,2]<.5)&m0; print('CHK normal pointing inward px %.4f'%(bk.sum()/m0.sum()))
    if k=='color': v=np.where(v<.0031308,v*12.92,1.055*np.maximum(v,1e-9)**(1/2.4)-.055)
    m=m0.copy()
    for it in range(12 if cov.shape[0]<4096 else 20):
        s=np.zeros_like(v); c=np.zeros(m.shape,np.float32)
        for dy in (-1,0,1):
            for dx in (-1,0,1):
                r=np.roll(m,(dy,dx),(0,1)); s+=np.roll(v,(dy,dx),(0,1))*r[...,None]; c+=r
        f=(~m)&(c>0); v[f]=s[f]/c[f][:,None]; m|=f
    v[~m]={'color':v[m0].mean(0),'orm':(1,.6,.3),'normal':(.5,.5,1)}[k]
    h=v.shape[0]; im=bpy.data.images.new(k,h,h); im.colorspace_settings.name='Non-Color' if k!='color' else 'sRGB'
    if h>=4096:
        v2=v.reshape(h//2,2,h//2,2,3)
        lin=np.where(v2<.04045,v2/12.92,((v2+.055)/1.055)**2.4) if k=='color' else v2
        lin=lin.mean((1,3)); lin=np.where(lin<.0031308,lin*12.92,1.055*np.maximum(lin,1e-9)**(1/2.4)-.055) if k=='color' else lin
        i2=bpy.data.images.new(k+'2',h//2,h//2); i2.colorspace_settings.name=im.colorspace_settings.name; i2.pixels.foreach_set(np.dstack([np.clip(lin,0,1),np.ones((h//2,h//2))]).astype(np.float32).ravel()); i2.filepath_raw=a[1]+'_'+k+'_2k.png'; i2.file_format='PNG'; i2.save()
    im.pixels.foreach_set(np.dstack([np.clip(v,0,1),np.ones((h,h))]).astype(np.float32).ravel()); im.filepath_raw=a[1]+'_'+k+'.png'; im.file_format='PNG'; im.save()
