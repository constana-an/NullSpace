"""Boat-lock planning model. Stable states only, not a Unity physics test."""
from collections import deque
from itertools import product

def moves(s):
    h,free,dock,p,ladder=s
    if p=='台':
        if h>0: yield '接泄水井，降一档',(h-1,free,dock,p,ladder)
        if h<2: yield '接高池，升一档',(h+1,free,dock,p,ladder)
        if h==0: yield '走下左阶',(h,free,dock,'拱',ladder)
        if h==1 and free and not dock: yield '牵上导轨',(h,free,1,p,ladder)
        if h==1 and dock: yield '跨浮排登船',(h,free,dock,'船',ladder)
        if ladder: yield '从梯子上楼',(h,free,dock,'仓',ladder)
    if p=='拱':
        if not free: yield '解短缆',(h,1,dock,p,ladder)
        yield '回闸台',(h,free,dock,'台',ladder)
    if p=='船':
        if h==1:
            yield '拉长链升水',(2,free,dock,p,ladder)
            yield '退回浮排',(h,free,dock,'台',ladder)
        if h==2:
            yield '拉短链降水',(1,free,dock,p,ladder)
            yield '走翻板上仓库',(h,free,dock,'仓',ladder)
    if p=='仓':
        if not ladder: yield '放下回程梯',(h,free,dock,p,1)
        if ladder: yield '沿梯返回',(h,free,dock,'台',ladder)
        if h==2 and dock: yield '从栈台回船',(h,free,dock,'船',ladder)
def graph(start):
    seen={start:[]}; todo=deque([start])
    while todo:
        s=todo.popleft()
        for act,t in moves(s):
            if t not in seen:
                seen[t]=seen[s]+[act]; todo.append(t)
    return seen
start=(1,0,0,'台',0)
states=graph(start)
goal=(2,1,1,'仓',1)
assert goal in states
for s in states:
    h,f,d,p,l=s
    assert not d or f
    assert p!='拱' or h==0
    assert p!='船' or (d and h>=1)
    assert p!='仓' or (f and d)
    nxt=graph(s)
    assert goal in nxt and any(t[3]=='台' for t in nxt)
print(len(states),sum(len(list(moves(s))) for s in states),len(states[goal]))
print(' → '.join(states[goal]))
