import sys; sys.path.insert(0,sys.argv[1])
from PIL import Image, ImageDraw, ImageFont
RB=[('HeavyBot',2.4,'헤비봇'),('Walker',2.5,'워커'),('Titan',3.9,'타이탄'),('Drone',0.9,'드론'),('DrillBot',1.7,'드릴봇'),('RepairBot',1.9,'수리봇'),('SniperBot',2.7,'저격봇'),('FlameBot',2.7,'화염봇'),('Turret',2.7,'포탑'),('BombBot',1.4,'자폭봇'),('ShieldBot',2.6,'방패봇'),('ElectroBot',2.4,'전기봇'),('MissileBot',3.3,'미사일봇'),('SpiderBot',1.3,'거미봇'),('CryoBot',2.8,'냉각봇'),('GatlingBot',3.6,'개틀링봇'),('BladeBot',2.7,'블레이드봇'),('HackingBot',2.9,'해킹봇'),('AIOverlord',4.8,'AI 오버로드'),('DroneHangar',3.1,'드론 격납고'),('RobotTower',4.3,'로봇 타워'),('RobotCore',4.6,'로봇 코어')]
BS=[('Bear',2.4,'곰'),('Boar',2.3,'멧돼지'),('Wolf',2.1,'늑대'),('Rabbit',1.6,'토끼'),('Fox',1.7,'여우'),('Hyena',2.1,'하이에나'),('Eagle',3.0,'독수리'),('Rhino',2.4,'코뿔소'),('Totem',3.6,'토템'),('Turtle',2.2,'거북'),('Owl',2.0,'올빼미'),('Elephant',2.8,'코끼리'),('Snake',2.0,'뱀'),('Penguin',1.9,'펭귄'),('Leopard',1.9,'표범'),('BeastTower',4.7,'수인 타워'),('BeastCore',4.7,'수인 코어'),('Dragon',4.0,'드래곤'),('Bat',1.4,'박쥐'),('Wyvern',3.2,'와이번'),('IceDragon',4.1,'아이스 드래곤'),('ElderDragon',4.6,'고대룡')]
PX=100; G=30; font=ImageFont.truetype('C:/Windows/Fonts/malgunbd.ttf',22)
rows=[]
for U,view in ((RB,'front'),(RB,'34'),(BS,'front'),(BS,'34')):  # two rows per faction
    ims=[]
    for n,h,k in U:
        im=Image.open(f'asm/{n}_final_{view}.png').convert('RGBA'); bb=im.getbbox(); im=im.crop(bb)
        s=h*PX/im.height; ims.append((im.resize((max(1,int(im.width*s)),int(h*PX))),f'{k} {h}m'))
    rows.append(ims)
W=max(sum(i.width for i,_ in r)+G*(len(r)+1) for r in rows); RH=int(4.8*PX)+50
out=Image.new('RGB',(W,RH*len(rows)+20),'black'); d=ImageDraw.Draw(out)
for ri,r in enumerate(rows):
    x=G; base=ri*RH+10+int(4.8*PX)
    for im,lab in r:
        out.paste(im,(x,base-im.height),im)
        tw=d.textlength(lab,font=font); d.text((x+(im.width-tw)/2,base+8),lab,fill='white',font=font)
        x+=im.width+G
out.save(sys.argv[2]); print(out.size)
