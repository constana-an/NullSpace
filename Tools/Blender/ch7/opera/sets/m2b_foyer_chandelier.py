"""前厅东北侧的双层吊灯。"""
import math

from interiors import lathe
from sets.m2foh_architecture import GILT, PLASTER, rosette, tube


def build(buffers, room, config, origin, sources):
    shell, glow = buffers["shell"], buffers["glow"]
    x, bottom, depth = config["chandelierAnchor"]
    ceiling = room["size"]["y"]
    scale = .73

    def place(u, v, height):
        return (x + scale*u, depth + scale*v, bottom + scale*(height - 5.094))

    # 灯体按原双层比例收小，单独延长吊杆接顶。
    center = place(0, 0, 5.094)
    stem = [(place(0, 0, height)[2] - bottom, radius*scale) for height, radius in
            ((5.25,.041),(5.33,.123),(5.47,.155),(5.54,.25),(5.59,.23),
             (5.64,.174),(5.79,.139),(6.68,.085),(7.44,.065))]
    stem.extend(((ceiling - bottom - .075,.047),(ceiling - bottom + .012,.110)))
    lathe(shell, center, stem, GILT, sides=24)
    for height, radius in ((5.88,1.23),(6.54,.67)):
        section = [(-.056,-.076),(0,-.091),(.059,-.076),(.077,-.046),
                   (.077,.046),(.055,.067),(-.055,.067),(-.077,.046),(-.077,-.046)]
        sides = 56
        angles = [i*math.tau/sides for i in range(sides)]
        verts = [place((radius+r)*math.cos(a),(radius+r)*math.sin(a),height+z)
                 for r,z in section for a in angles]
        faces = []
        for j in range(len(section)):
            for i in range(sides):
                k, next_j = (i+1)%sides, (j+1)%len(section)
                faces.append((j*sides+i,j*sides+k,next_j*sides+k,next_j*sides+i))
        shell.part(verts, faces, GILT)
        for i in range(12):
            angle = i*math.tau/12
            c, s = math.cos(angle), math.sin(angle)

            def arm(r, h):
                return place(c*r, s*r, h)

            tube(shell, [arm(.17,height+.06),arm(radius*.42,height-.11),
                         arm(radius*.76,height-.09),arm(radius,height+.008),
                         arm(radius*1.11,height+.181)], .032*scale, GILT, 10)
            lathe(shell, arm(radius*1.11,height+.17),
                  [(z*scale,r*scale) for z,r in ((-.018,.041),(.034,.071),(.079,.102),(.114,.076))],
                  GILT, sides=16)
            lathe(glow, arm(radius*1.11,height+.268),
                  [(z*scale,r*scale) for z,r in ((0,.056),(.084,.084),(.203,.073),(.259,.037),(.272,.011))],
                  "LandingLamp", sides=12)
            lathe(shell, arm(radius,height-.152),
                  [(z*scale,r*scale) for z,r in ((-.038,.031),(.007,.056),(.058,.051),(.109,.035))],
                  "M2FohCutCrystal", sides=8)
    for i in range(12):
        angle = (i+.51)*math.tau/12
        c, s = math.cos(angle), math.sin(angle)
        tube(shell, [place(c*r,s*r,h) for r,h in
                     ((.15,7.32),(.35,6.94),(.63,6.63),(.93,6.26),(1.23,5.92))],
             .024*scale, GILT, 10)
    lathe(shell, center, [((z-5.094)*scale,r*scale) for z,r in
                         ((5.094,.028),(5.182,.099),(5.298,.067),(5.345,.042))],
          "M2FohCutCrystal", sides=12)
    rosette(shell, (x,depth,ceiling+.01), .46, PLASTER)
