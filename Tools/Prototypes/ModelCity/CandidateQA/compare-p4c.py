from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import sys
a,b,next_,dst=map(Path,sys.argv[1:])
def font(n):return ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n)
out=Image.new('RGB',(1552,1882),'#252724');d=ImageDraw.Draw(out)
def writ(x,y,s,n=20,c='#ddd2b9'):d.text((x,y),s,font=font(n),fill=c)
writ(32,24,'窗还开着 / P4C  Mac 实机',39,'#efdcb3')
writ(34,80,'四处同一原游戏相机。跨过红门前后风景变大，最后回头才知道那是真正的同一间工坊。',23)
writ(33,122,'P4B  上一版',23); writ(790,122,'P4C  本轮',23)
rows=[
 (a/'movie-p3h/0000.jpg',next_/'p3h-p4c-start-window.jpg','开场：原窗框没动。近屋瓦、中间背墙和远屋脊替换旧的平板背景。'),
 (a/'p3h-paper-entry-native.jpg',next_/'p3h-paper-entry-native.jpg','过红门：从窄檐下第一眼仍看不到放大的小窗。'),
 (a/'p3h-city-native.jpg',next_/'p3h-p4c-restored-yard.jpg','出檐：视线沿着原灯与原折尺，右侧同一扇小窗已放大五十倍。'),
 (b/'p3v-05-the-opening-desk-through-the-original-door.jpg',next_/'p3v-05-the-opening-desk-through-the-original-door.jpg','尾声：回看同一扇门，窗和屋瓦仍在起点的位置。不是另一处被换掉的布景。')]
for i,(left,right,n) in enumerate(rows):
 y=151+i*430
 for x,p in ((32,left),(790,right)):
  im=Image.open(p).convert('RGB');assert im.size==(900,506),p
  out.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 writ(33,y+410,n,18)
out.save(dst,quality=94,subsampling=0,optimize=True)
