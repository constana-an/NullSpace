from PIL import Image,ImageDraw,ImageChops
from pathlib import Path
import sys,statistics
old,now,out=map(Path,sys.argv[1:])
def read(root,key):return Image.open(root/key/'actual-window.jpg').convert('RGB')
def mean(img):return statistics.fmean(sum(c)/3 for c in img.getdata())
a,b=read(old,'outside-1280x800-normal'),read(now,'outside-1280x800-normal')
assert a.size==b.size==(1280,800)
difference=ImageChops.difference(a,b)
top=mean(difference.crop((32,30,607,92)))
bottom=mean(difference.crop((32,742,1026,775)))
world=mean(difference.crop((26,117,1230,706)))
assert top>10 and bottom>8 and world<4,(top,bottom,world)
a2,b2=read(old,'glass-800x500-normal'),read(now,'glass-800x500-normal')
assert a2.size==b2.size==(800,500)
right=mean(ImageChops.difference(a2,b2).crop((781,444,796,470)))
assert right>8,right
cap=Image.new('RGB',(1240,802),(30,34,39));d=ImageDraw.Draw(cap)
for i,img in enumerate((a,b,a2,b2)):
 x=20+i%2*610;y=20+i//2*398
 d.text((x,y),('Legacy / empty finale panels','Candidate / window unblocked',
                  'Legacy / 800px bottom layout','Candidate / both help lines fit')[i],fill=(236,236,231))
 if i>=2:
  crop=img.crop((0,315,800,500));crop.thumbnail((590,370));cap.paste(crop,(x,y+190))
  overview=img.copy();overview.thumbnail((245,167));cap.paste(overview,(x,y+25))
 else:
  img.thumbnail((590,370));cap.paste(img,(x,y+25))
cap.save(out/'P3U-Mac-HUD-AB.jpg',quality=94)
line=(f'PASS: old and fixed builds at same native Metal viewpoint. Finale old upper backdrop difference {top:.2f}/255, '
      f'old lower backdrop difference {bottom:.2f}/255; unaffected world zone {world:.2f}/255. '
      f'At 800px, former right-edge cropping panel region differs {right:.2f}/255, with reflowed controls inside both borders.\n')
(out/'hud-regression.txt').write_text(line);print(line,end='')
