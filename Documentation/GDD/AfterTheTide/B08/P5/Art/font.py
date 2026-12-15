from pathlib import Path
from fontTools import subset
from fontTools.ttLib import TTFont
import sys
base=Path(sys.argv[1])
directory=Path(sys.argv[2])
corpus=set(range(32,127))
for name in [directory/'Words.txt', *(directory.parent/'P4').glob('*.cs'), *(directory.parent/'P3').glob('*.cs'),directory.parent/'ATTLock.cs']:
 corpus.update(ord(c) for c in name.read_text() if ord(c)>127 and not c.isspace())
font=TTFont(base/'LocalFonts/NotoSansSC/instances/NotoSansSC-Regular.ttf')
assert not corpus-set(font.getBestCmap()),corpus-set(font.getBestCmap())
options=subset.Options()
options.name_IDs=[0,1,2,3,4,5,6,13,14,16,17]
options.recalc_timestamp=False
subsetter=subset.Subsetter(options=options)
subsetter.populate(unicodes=corpus);subsetter.subset(font)
for i,value in {1:"Meridian SC",2:"Regular",3:"MeridianSC-Regular",4:"Meridian SC Regular",6:"MeridianSC-Regular",16:"Meridian SC",17:"Regular"}.items():
 font["name"].setName(value,i,3,1,0x409)
target=directory/'MeridianSC-Regular.ttf'
font.save(target)
assert corpus <= set(TTFont(target).getBestCmap())
print("ATT_P5_FONT PASS",len(corpus),target.stat().st_size)
