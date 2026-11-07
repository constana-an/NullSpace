import random, sys, collections
import os; sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from connect_solver import Level
random.seed(int(sys.argv[1]))
rooms=['H','A','B','C','D','X']
def gen():
    n={'H':random.choice([1,2]),'A':random.choice([1,2]),'B':random.choice([1,2]),'C':random.choice([1,2]),'D':random.choice([1,2]),'X':random.choice([1,2])}
    socks={}
    for r in rooms:
        for i in range(n[r]):
            socks[f"{r.lower()}{i+1}"]=(r,'red', random.random()<0.6)   # 40% arrival-only
    socks['h1']=('H','red',True)
    ids=list(socks)
    links=[('h1',random.choice([s for s in ids if socks[s][0]=='A']))]
    sees={}
    for r in rooms:
        if r=='X': continue
        k=random.choice([1,1,2])
        cand=[s for s in ids if socks[s][0]!=r]
        sees[r]=set(random.sample(cand,min(k,len(cand))))
    xs=[s for s in ids if socks[s][0]=='X']
    for r in sees: sees[r]-=set(xs)
    sees[random.choice(['A','B','C','D'])].add(random.choice(xs))
    return Level(rooms,socks,links,sees,'H','X'),links,sees
best=[];stats=[]
for i in range(5000):
    L,links,sees=gen(); res=L.solve()
    if not res['solvable']: continue
    nc=res['n_connect']; na=len(res['best']); dp=100*res['dead']/res['states']
    stats.append((nc,round(dp)//10*10))
    if 4<=nc<=6 and 8<=na<=16 and 15<=dp<=65 and res['states']<2500:
        best.append((dp,na,nc,res['states'],links,{k:sorted(v) for k,v in sees.items()},{s:v[1:] for s,v in L.sockets.items()},{s:v[0] for s,v in L.sockets.items()},res['best']))
print('solvable',len(stats),collections.Counter(x[0] for x in stats),collections.Counter(x[1] for x in stats))
print('good',len(best))
best.sort(key=lambda x:-x[0])
for b in best[:4]: print(b[:8]); print('   ',b[8])
