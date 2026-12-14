"""The two players share only a private save. Keep the original on disk too."""
from pathlib import Path
import sys,shutil,re
from device import start,ensure,write
exe,d=map(lambda s:Path(s).resolve(),sys.argv[1:])
profile=d/'profile'
profile.mkdir(parents=True)
for mode in ('menu','resume25'):
    r=d/mode
    r.mkdir()
    args=[str(exe),'-operaCandidateProfile',str(profile),'-tour',mode,'-tourChapter','3',
        '-tourOut',str(r),'-logFile',str(r/'run.log'),'-screen-fullscreen','0','-screen-width','1920',
        '-screen-height','1080','-monitor','1','-aa','smaa-high','-frametimes','-v25Probe','-v25Default']
    write(r/'args.json',args)
    start(r,args)
    log=(r/'run.log').read_text()
    ensure('[Tour] PASS' in log and not re.search(r'focus=False|focus=lost|^Shader error|Exception:|^ERROR:',log,re.M),mode)
    shutil.copy2(profile/'progress-tour.json',r/'progress-tour.json')
    for shot in (['menu_ch3'] if mode=='menu' else ['continue','loaded']):
        ensure((r/(shot+'.png')).stat().st_size>3000,shot)
    print([s for s in log.splitlines() if s.startswith(('[Tour] install','[Resume25]','[Tour] PASS'))])
