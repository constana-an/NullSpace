#!/usr/bin/env python3
"""P4S tests coexistence of real landmarks and their measured sheet outside the actual door."""
from pathlib import Path
from PIL import Image,ImageChops
import sys
from ast import literal_eval

q=Path(sys.argv[1])
def metadata(file,header):
    return {s[0]:dict(zip(header,s[1:])) for s in (r.split('|') for r in (q/file).read_text().splitlines())}
def rash(k,r):
    return Image.open(q/f'p4s-exterior-{k}-{r}.jpg').convert('RGB')
def intk(thing,k):
    return int(thing[k])

d=metadata('p4s-exterior.txt',('body','eye','yaw','pitch','vellum','wall','door','table','roof','lamp','cut','realdoor','realdesk','chair','floor'))
a=d['old-first-chair-and-floor']
assert ImageChops.difference(rash('old-first-chair-and-floor',0),rash('old-first-chair-and-floor',1)).getbbox() is None
assert all(intk(a,k)==0 for k in ('vellum','wall','door','table','roof','lamp')) and intk(a,'chair')>12000 and intk(a,'floor')>33000,a
print('PASS: first scale cue raster identical with/without the print. No new cue before the chair and lower level.')
for k in ('old-second-look','center-still-outside-door','west-still-outside-door'):
    b=d[k]
    assert literal_eval(b['body'])[2]<169.0 and literal_eval(b['body'])[1]<4.1,b
    assert intk(b,'vellum')>7800 and intk(b,'wall')>430 and intk(b,'door')>38 and intk(b,'table')>27, b
    assert intk(b,'cut')>3300 and intk(b,'realdoor')>3100 and intk(b,'realdesk')>480,b
    print(f"PASS: {k} real foot {b['body']} still outside. On sheet wall/jamb/table {b['wall']}/{b['door']}/{b['table']} px; in actual same frame real cut/red door/workbench {b['cut']}/{b['realdoor']}/{b['realdesk']} px.")
assert literal_eval(d['inside-after-the-old-red-door']['body'])[2]>174.50
a,b=(d[k] for k in ('center-still-outside-door','west-still-outside-door'))
assert abs(literal_eval(a['body'])[0]-literal_eval(b['body'])[0])>.25, (a,b)
g=metadata('p4s-glass.txt',('body','eye','enabled','edge','installed','left','right'))
assert g['original-empty']['enabled']=='0' and g['incorrect-C']['enabled']=='0' and g['incorrect-C']['installed']=='False'
g=g['usual-installed-A-B'];assert g['installed']=='True' and g['enabled']=='1' and intk(g,'edge')>120,g
print(f"PASS: Q05 on actual A/B assembly the physical glass ends read ({g['edge']} px); empty and wrong C unchanged.")
p=metadata('p4s-fold.txt',('body','eye','crease','edge','floor','rotation'))
assert p['actual-flat']['floor']=='False' and p['wrong-still-no-floor']['floor']=='False' and p['old-solved-wall']['floor']=='True'
assert min(intk(p[k],'edge') for k in ('ordinary-crossing-cut-window','offset-crossing-cut-window'))>65,p
assert p['old-solved-wall']['crease']=='2' and abs(float(p['old-solved-wall']['rotation'])-float(p['actual-flat']['rotation'])-90)<.06,p
print(f"PASS: Q08 material cut stays on the original moving paper, only the true solved floor bears weight. Real walking eyes at the edge {p['ordinary-crossing-cut-window']['edge']}/{p['offset-crossing-cut-window']['edge']} px. No added clue or surface.")
