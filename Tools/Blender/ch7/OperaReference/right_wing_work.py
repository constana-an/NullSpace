"""Prompt-book printing and practical light for the right-wing workstation."""

import numpy as np

from room_finish import FONT


FINISHES = {"RightWingDeskPrint": ("E5D5BE", 0, .78, "RightWingDeskPrint", 0)}


def write_line(page, caption, x, y, scale, ink):
    for i, character in enumerate(caption):
        for row, bits in enumerate(FONT[character]):
            for column in range(5):
                if bits & (1 << (4-column)):
                    u = x+(i*6+column)*scale
                    v = y+(6-row)*scale
                    page[v:v+scale,u:u+scale] = ink


def maps(write):
    size = 256
    atlas = np.empty((size*4,size*4,3))
    rng = np.random.default_rng(638)
    rows,cols = np.mgrid[:size,:size]
    ink = (.155,.193,.153)
    rust = (.442,.155,.108)
    headings = (
        "ACT II / MOON", "RIGHT WING", "RUN SHEET", "CAST CALL",
        "HOUSE", "CURTAIN", "MOON", "FLY",
        "STAGE MANAGER", "SPARE GELS", "CUE CARDS", "RETURN",
        "LIGHTING", "SCENERY", "RUNNING COPY", "STAGE RIGHT",
    )
    for i,heading in enumerate(headings):
        r,c = divmod(i,4)
        base = (.836,.787,.673) if i not in (3,8,9,13) else (.733,.766,.640)
        grain = rng.normal(0,.008,(size,size))+.004*np.sin(cols*.77+rows*.21)
        page = np.array(base)[None,None,:]+grain[...,None]
        if i<4:
            write_line(page,heading,21,209,3,ink)
            write_line(page,"CUE / NOTE",25,179,2,rust)
            for y in (43,64,85,106,127,148,169):
                page[y:y+1,22:235] = (.498,.444,.353)
            page[43:169,65:66] = (.433,.391,.299)
            page[43:169,195:196] = (.433,.391,.299)
            cues = (("OPEN MASK","HOLD","MOON UP","CROSS","FADE","CLEAR") if i==0 else
                    ("STAND BY","TAKE CUE","WAIT","PLACES","GO","RESET"))
            for j,cue in enumerate(cues):
                y = 151-j*21
                write_line(page,f"{21+j}",29,y,2,ink)
                write_line(page,cue,73,y,2,ink)
            for j in range(29):
                x = 201+j
                y = 84+int(.31*j+3*np.sin(j*.45))
                page[y:y+2,x] = rust
            write_line(page,"WORKING COPY",54,21,2,ink)
        else:
            for seam in (13,19):
                border = ((cols==seam)|(cols==size-1-seam)|(rows==seam)|(rows==size-1-seam))
                page[border&(cols>=seam)&(cols<size-seam)&(rows>=seam)&(rows<size-seam)] = ink
            scale = min(4,(size-32)//(len(heading)*6))
            write_line(page,heading,(size-len(heading)*6*scale)//2,126,scale,ink)
            tag = f"{i-3:02}" if i<8 else "RIGHT WING"
            write_line(page,tag,(size-len(tag)*12)//2,68,2,rust)
        atlas[r*size:(r+1)*size,c*size:(c+1)*size] = page
    write("RightWingDeskPrint",atlas)


def lights(light):
    # The work key is just below the lamp head and points past the levers to the open score.
    light("RightWorkspaceDeskKey",(11.357,52.356,2.398),23,(1,.902,.783),.24,1.41,
          target=(11.527,52.332,2.105),unity=.52,angle=89)
    light("RightWorkspaceShelfBounce",(10.117,53.255,2.739),38,(1,.878,.735),.66,3.09,
          target=(11.214,52.555,1.239),unity=.83,angle=86)
    light("RightWorkspaceThresholdJoin",(8.792,52.114,3.17),39,(1,.909,.797),.67,2.99,
          target=(9.151,50.951,1.069),unity=.88,angle=90)
    light("RightWorkspaceStageReturn",(9.777,48.874,3.380),46,(.772,.844,.953),.87,4.2,
          target=(9.108,50.413,1.430),unity=1.07,angle=96)
