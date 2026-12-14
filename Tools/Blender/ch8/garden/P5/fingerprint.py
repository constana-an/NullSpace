"""Compare generated scene geometry without relying on Unity's transient file IDs."""
import sys,re,hashlib
from pathlib import Path

def fingerprint(path):
    objects, transforms, parents, boxes = {}, {}, {}, []
    def field(key):
        return re.search('^  m_'+key+': (.*)$',body,re.M)[1]
    def ref(key):
        return field(key).split(': ')[1].split('}')[0]
    for block in Path(path).read_text().split('--- !u!')[1:]:
        head,body=block.split('\n',1)
        if 'stripped' in head:continue
        kind,ident=head.split(' &')
        if kind=='1': objects[ident]=field('Name'),field('IsActive'),field('Layer')
        if kind=='4':
            go=ref('GameObject')
            transforms[ident]=go
            parents[go]=(ref('Father'),[field('Local'+k) for k in ('Position','Rotation','Scale')])
        if kind=='65':
            boxes.append((ref('GameObject'),[field(k) for k in ('Center','Size','Enabled','IsTrigger','Material')]))
    result=[]
    for go,props in boxes:
        chain=[]
        while go:
            father,values=parents[go]
            chain.append((objects[go],values))
            go=transforms.get(father)
        result.append('/'.join(p[0][0] for p in reversed(chain))+'\t'+repr((chain,props)))
    return '\n'.join(sorted(result))+'\n'
if __name__=='__main__':
    result=fingerprint(sys.argv[1])
    Path(sys.argv[2]).write_text(result)
    print(result.count('\n'),hashlib.sha256(result.encode()).hexdigest())
