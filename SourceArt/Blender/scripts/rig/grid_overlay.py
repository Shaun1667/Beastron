"""grid_overlay: draw a 10 cm grid with labels on inspect_unit renders. args: outdir tag"""
import sys,json,os
from PIL import Image,ImageDraw,ImageFont
out,tag=sys.argv[1],sys.argv[2]; V=json.load(open(os.path.join(out,f'{tag}_view.json'))); c,half,R=V['c'],V['half'],V['R']; f=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',15)
ims=[]
for nm,hc,sg in (('front',0,1),('side',1,1),('back',0,-1)):
    im=Image.open(os.path.join(out,f'{tag}_{nm}.png')).convert('RGB'); d=ImageDraw.Draw(im)
    px=lambda h: R/2+sg*(h-c[hc])/half*R/2; pz=lambda z: R/2-(z-c[2])/half*R/2
    k=int((c[hc]-half)*10)-1
    while k/10<c[hc]+half:
        x=px(k/10); d.line([(x,0),(x,R)],fill=(255,60,60) if k%5==0 else (120,120,120),width=1)
        if k%2==0: d.text((x+2,2),'%.1f'%(k/10),fill='yellow',font=f)
        k+=1
    k=int((c[2]-half)*10)-1
    while k/10<c[2]+half:
        y=pz(k/10); d.line([(0,y),(R,y)],fill=(255,60,60) if k%5==0 else (120,120,120),width=1)
        if k%2==0: d.text((2,y+1),'%.1f'%(k/10),fill='yellow',font=f)
        k+=1
    d.text((R/2-40,R-22),nm+(' x' if hc==0 else ' y'),fill='white',font=f); ims.append(im)
W=Image.new('RGB',(R*len(ims),R))
for i,im in enumerate(ims): W.paste(im,(i*R,0))
W.save(os.path.join(out,f'{tag}_grid.png'))
