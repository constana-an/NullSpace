#!/usr/bin/env python3
import array, csv, math, os, subprocess, sys, wave
from pathlib import Path
qa=Path(sys.argv[1])
root=Path(__file__).resolve().parent.parent
src=root/'Assets/ModelCityStitch/Resources/ModelCityFoley'
ff='/opt/homebrew/bin/ffmpeg'
ffprobe='/opt/homebrew/bin/ffprobe'
plan=[
 ("opening","movie-p3h",24.0),
 ("pair","movie-p3l-pair",50/3),
 ("paper","movie-fold",24.0),
 ("assembly","movie-p3n-hall",25.0),
 ("door","movie-p3p-door",25.0),
 ("outside","movie-p3n-outside",25.0),
 ("p3r-roof","movie-p3r-roof",16.0),
 ("p3r-desk","movie-p3r-desk",24.0),
 ("p3r-crossing","movie-p3r-crossing",24.0),
 ("p3s-north","movie-p3s-north",50/3),
 ("p3t-carry","movie-p3t-carry",24.0),
 ("p3t-r09","movie-p3t-r09",25.0),
 ("p3t-desk","movie-p3t-desk",25.0),
]
extras=[
 ("p3u-wood","movie-p3u-wood",24.0),
 ("p3u-stair","movie-p3u-stair",16.0),
 ("p3u-north-cross","movie-north",24.0),
]
if (qa/'movie-p3u-wood').is_dir():
 plan+=extras
if (qa/'movie-p3v-depth').is_dir():
 plan+=[("p3v-depth","movie-p3v-depth",24.0),("p3v-window","movie-p3v-high-window",50/3)]

variant_lv='--p4v-focus' in sys.argv[2:]
variant_lv0='--p4v-baseline' in sys.argv[2:]
variant_u='--p4u-focus' in sys.argv[2:]
variant_y='--p3y-focus' in sys.argv[2:]
variant_pt='--p4t-focus' in sys.argv[2:]
variant_z='--p3z-focus' in sys.argv[2:] or variant_pt
variant_p4='--p4a-focus' in sys.argv[2:]
variant_h='--p4h-focus' in sys.argv[2:] or '--p4r-focus' in sys.argv[2:]
variant_j='--p4j-focus' in sys.argv[2:]
variant_m='--p4m-focus' in sys.argv[2:]
variant_q='--p4q-focus' in sys.argv[2:]
variant_p='--p4p-focus' in sys.argv[2:] or variant_q
variant_o='--p4o-focus' in sys.argv[2:] or variant_p
variant_g='--p4g-focus' in sys.argv[2:]
variant_f='--p4f-focus' in sys.argv[2:]
variant_e='--p4e-focus' in sys.argv[2:]
variant_d='--p4d-focus' in sys.argv[2:]
variant_c='--p4c-focus' in sys.argv[2:]
variant_w='--p3w-focus' in sys.argv[2:]
focus='--p3v-focus' in sys.argv[2:]
if variant_w:
 plan=[("pair","movie-p3l-pair",50/3),("p3w-court","movie-p3w-court",50/3)]
if variant_y:
 plan=[('p3y-fold','movie-p3y-fold',50/3)]
if variant_z:
 plan=[(f'p3z-{tag}',f'movie-p3z-{tag}',50/3) for tag in ('transport','mount','room')]
if variant_pt:
 plan+=[('assembly','movie-p3n-hall',25.0)]
if variant_p4:
 plan=[('p3r-crossing','movie-p3r-crossing',24),('p3z-transport','movie-p3z-transport',50/3),('p3z-room','movie-p3z-room',50/3),('p3v-depth','movie-p3v-depth',24)]
if variant_c:
 plan=[('opening','movie-p3h',24),('p3v-depth','movie-p3v-depth',24)]
if variant_h:
 plan=[('p4h-rhythm','movie-p4h-rhythm',24)]
if variant_j:
 plan=[('p3w-court','movie-p3w-court',50/3)]
if variant_m:
 plan=[('opening','movie-p3h',24)]
if variant_o:
 plan=[('opening','movie-p3h',24),('pair','movie-p3l-pair',50/3)]
if variant_g:
 plan=[('opening','movie-p3h',24),('p3v-depth','movie-p3v-depth',24)]
if variant_f:
 plan=[('p3v-depth','movie-p3v-depth',24)]
if variant_e:
 plan=[('opening','movie-p3h',24),('door','movie-p3p-door',25),('p3v-depth','movie-p3v-depth',24)]
if variant_d:
 plan=[('opening','movie-p3h',24),('pair','movie-p3l-pair',50/3),('p3w-court','movie-p3w-court',50/3),('p3v-depth','movie-p3v-depth',24)]
if focus:
 plan=[x for x in plan if x[0] in ('pair','door','p3v-depth','p3v-window')]
 assert len(plan)==4
if variant_u:
 plan=[("opening","movie-p3h",24.),("pair","movie-p3l-pair",50/3)]
 with (qa/'p4u-live-mix.csv').open() as f:recorded_gain=list(csv.DictReader(f))
if variant_lv or variant_lv0:
 plan=[("p3y-fold","movie-p3y-fold",50/3),("p3z-transport","movie-p3z-transport",50/3),
       ("p3z-mount","movie-p3z-mount",50/3),("assembly","movie-p3n-hall",25.)]
with (qa/'p3p-native-sound.tsv').open() as f:rows=list(csv.DictReader(f,delimiter='\t'))
wavs={}
for p in sorted(src.glob('*.wav')):
 with wave.open(str(p),'rb') as a:
  assert a.getframerate()==32000 and a.getnchannels()==1 and a.getsampwidth()==2
  y=array.array('h');y.frombytes(a.readframes(a.getnframes()))
  if sys.byteorder!='little':y.byteswap()
  wavs[p.stem]=y
assert len(wavs)==51
sr=32000
report=["Stereo preview uses identical original PCM assets and event gain/pan/pitch recorded by the instrumented Mac player. Actual picture output from real native moving camera. Audio is offline-synchronized to native frame timestamps rather than recorded from real speakers. No microphone or player recording."]
joined=[]
summary={}
for key,folder,nfps in plan:
 files=sorted((qa/folder).glob('*.jpg'))
 assert len(files)>=30, (key,len(files))
 take=[x for x in rows if x['window']==key]
 ends=[x for x in take if x['category']=='end']
 if variant_o and key=='pair':
  assert len(ends)==1
  audio_frames=round(float(ends[0]['seconds'])*nfps)
  assert 0<audio_frames<=len(files) and len(files)-audio_frames<75,(audio_frames,len(files))
  # The later, explicitly silent reverse-view spot check stays in the stills.
  # Do not invent ambience to extend the audio-supported gameplay take.
  files=files[:audio_frames]
 assert len(ends)==1 and abs(float(ends[0]['seconds'])-len(files)/nfps)<.035,(key,ends,len(files),nfps)
 count=round(sr*len(files)/nfps)
 left=array.array('f',[0])*count; right=array.array('f',[0])*count
 def pan(p):return math.sqrt((1.0-p)/2),math.sqrt((1.0+p)/2)
 marks=sorted((x for x in take if x['category']=='bed'),key=lambda q:float(q['seconds']))
 if variant_u and key=="pair":
  channels=['workshop','street','glass','optical','assembly','outer']
  basis=[wavs['room_'+k] for k in channels]
  on_frame={}
  for a in recorded_gain:
   if a['window']==key:
    j=round(float(a['frame_time'])*nfps)
    on_frame[j]=[float(a[k]) for k in channels]
  assert set(range(len(files)-1))<=set(on_frame), (len(files),len(on_frame))
  last=on_frame[0];g=[]
  for j in range(len(files)+1):
   last=on_frame.get(j,last)
   g.append(last)
  for i in range(count):
   t=i*nfps/sr;j=min(len(g)-2,int(t));u=t-j
   a,b=g[j],g[j+1];running=0
   for k,y in enumerate(basis):
    v=a[k]+(b[k]-a[k])*u
    if v>0:running+=v*y[(i+(18817 if k==5 else 0))%len(y)]/32768
   left[i]+=running*.70710678;right[i]+=running*.70710678
 elif marks:
  state={};fade=.112/sr;bed_names={q['clip'] for q in marks}
  data={name:wavs[name] for name in bed_names}
  idx=0;target=None;targetGain=0
  for i in range(count):
   while idx<len(marks) and round(float(marks[idx]['seconds'])*sr)<=i:
    m=marks[idx];idx+=1
    target=m['clip'];targetGain=float(m['gain'])
    if m['cause']=='continuous':state[target]=targetGain
   running=0
   for name,y in data.items():
    old=state.get(name,0);v=targetGain if target==name else 0
    a=max(old-fade,min(old+fade,v));state[name]=a
    if a>0:running+=a*y[(i+(18817 if 'outer' in name else 0))%len(y)]/32768
   left[i]+=running*.70710678;right[i]+=running*.70710678
 for m in take:
  if m['category'] not in ('foot','action'):continue
  if m['clip'] not in wavs:raise ValueError(m)
  clip=wavs[m['clip']];start=round(float(m['seconds'])*sr)
  gain=float(m['gain']);p=min(.99,max(-.99,float(m['pan'])));ratio=float(m['pitch'])
  assert 0<gain<=1 and .65<ratio<1.5
  pl,pr=pan(p)
  next_stop=next((round(float(e['seconds'])*sr) for e in take if e['category']=='stop' and e['clip']==m['clip'] and float(e['seconds'])>=float(m['seconds'])),count)
  for i in range(max(0,min(count-start,next_stop-start,math.ceil((len(clip)-1)/ratio)))):
   u=i*ratio;j=int(u);y=((1-u+j)*clip[j]+(u-j)*clip[j+1])/32768*gain
   left[start+i]+=pl*y; right[start+i]+=pr*y
 tail=round(.035*sr)
 peak=0;energy=0
 frames=array.array('h')
 for i in range(count):
  a=left[i];b=right[i];dip=min(1,(count-i-1)/max(1,tail))
  a*=dip;b*=dip;peak=max(peak,abs(a),abs(b));energy+=a*a+b*b
  frames.extend((round(max(-1,min(1,a))*32767),round(max(-1,min(1,b))*32767)))
 assert (.012 if key in ('p3s-north','p3t-r09','p3v-window') else .03)<peak<.83,(key,peak)
 if sys.byteorder!='little':frames.byteswap()
 wav=qa/f'folio-{key}.wav'
 with wave.open(str(wav),'wb') as c:
  c.setframerate(sr);c.setnchannels(2);c.setsampwidth(2);c.writeframes(frames.tobytes())
 fps="50/3" if key in ("pair","p3s-north","p3v-window","p3w-court","p3y-fold","p3z-transport","p3z-mount","p3z-room") else str(int(nfps))
 movie=qa/f'with-sound-{key}.mp4'
 subprocess.run((ff,'-hide_banner','-loglevel','error','-y','-framerate',fps,'-i',str(qa/folder/'%04d.jpg'),'-i',str(wav),
   '-vf','scale=900:506,setsar=1,fps=24,format=yuv420p','-c:v','libx264','-preset','fast','-crf','18','-c:a','aac','-ar','48000','-b:a','144k',
   '-movflags','+faststart','-shortest',str(movie)),check=True)
 joined.append(movie)
 stat=f"{key}: {len(files)} frames / {nfps:.4f} fps, {sum(x['category']=='foot' for x in take)} real grounded contacts, {sum(x['category']=='action' for x in take)} accepted contacts, stereo peak {20*math.log10(peak):.2f} dBFS, RMS {10*math.log10(energy/(2*count)):.2f} dBFS."
 report.append(stat);summary[key]=take
if variant_y:
 actions=[x['clip'] for x in summary['p3y-fold'] if x['category']=='action' and x['clip'].startswith('paper_')]
 assert actions==['paper_fold','paper_unfold','paper_fold'],actions
 assert any(x['category']=='foot' and 'New walkable floor' in x['cause'] for x in summary['p3y-fold'])
 report.append('P3Y: original wrong, flatten, correct action order and true supported footstep; window, outside paper and camera turn have no synthetic audio.')
if variant_z:
 source=summary['p3z-transport'];mount=summary['p3z-mount'];room=summary['p3z-room']
 assert sum(x['clip']=='press_run' for x in source)==1 and not any(x['category']=='foot' for x in source)
 assert any(x['clip']=='cargo_arrive' for x in mount) and not any(x['category']=='foot' for x in mount)
 assert any(x['category']=='foot' and x['cause'].startswith(('wood:L2 continuous','stone:L2 continuous','paper:L2 continuous')) for x in room)
 report.append('P3Z: sole original press action, independently seated cue, no invented footsteps at rest; camera has real footfalls only when moving inside the original room.')
if variant_pt:
 a=summary['assembly']
 hinge=[float(x['seconds']) for x in a if x['clip']=='threshold_held']
 assert len(hinge)==1 and any(x['category']=='foot' and float(x['seconds'])>hinge[0] for x in a),hinge
 report.append('P4T: the original actual Connect action is audible once, then grounded feet cross the existing frame; no artificial sound attached to the new material sections.')
if variant_p4:
 cross=[x for x in summary['p3r-crossing'] if x['category']=='foot']
 assert any(x['cause'].startswith('wood:SM_MC_L1_Q04_Pencil_') for x in cross)
 assert any(x['clip']=='press_run' for x in summary['p3z-transport'])
 assert any(x['category']=='foot' and 'L2 continuous fixed floor' in x['cause'] for x in summary['p3z-room'])
 assert any(x['category']=='foot' and x['cause'].startswith('mat:') for x in summary['p3v-depth'])
 report.append('P4A true original pencil support, original carriage drive, steps on R09 original floor and actual outer worktable. No made-up cue on the drawing.')
if variant_c:
 assert any(x['clip']=='latch_held' for x in summary['opening'])
 assert any(x['category']=='foot' and x['cause'].startswith('mat:') for x in summary['p3v-depth'])
 report.append('P4C: actual old red scale door and floor footsteps in the same studio; sound remains the unchanged footstep and foley assets.')
if variant_d:
 assert any(x['clip']=='latch_held' for x in summary['opening'])
 pair=summary['pair'];lock=[float(x['seconds']) for x in pair if x['clip']=='glass_lock']
 dial=[float(x['seconds']) for x in pair if x['clip']=='dial_travel']
 pins=[float(x['seconds']) for x in pair if x['clip']=='pin_drop']
 assert len(lock)==1 and len(dial)==len(pins)==2 and min(pins)>max(dial) and min(dial)>lock[0],(lock,dial,pins)
 assert any(x['category']=='foot' for x in summary['p3w-court'])
 assert not any(x['category']=='action' for x in summary['p3w-court'])
 assert any(x['category']=='foot' and x['cause'].startswith('mat:') for x in summary['p3v-depth'])
 report.append('P4D: actual latch, accepted glass, original dial and seated pins, real North hall and table mat footsteps. No new sound assets, speaker recording, or narration.')
if variant_e:
 assert sum(x['clip']=='latch_held' for x in summary['opening'])==1
 assert any(x['clip']=='threshold_open' for x in summary['door']) and any(x['clip']=='threshold_held' for x in summary['door'])
 assert all(x['category']!='foot' for x in summary['door'])
 assert any(x['category']=='foot' and x['cause'].startswith('mat:') for x in summary['p3v-depth'])
 report.append('P4E: actual existing first E and real final hinge, no invented footsteps during stationary latch or synthetic sound cues. Same native sound bank.')
if variant_f:
 assert any(x['category']=='foot' and x['cause'].startswith('mat:') for x in summary['p3v-depth'])
 assert all(x['category']!='action' for x in summary['p3v-depth'])
 report.append('P4F first look: ordinary existing door, board and working mat route with real supported footsteps. Exact recorded native events, no guided audio, music, or speaker recording.')
if variant_g:
 assert sum(x['clip']=='latch_held' for x in summary['opening'])==1
 assert any(x['category']=='foot' and x['cause'].startswith('mat:') for x in summary['p3v-depth'])
 assert all(x['category']!='action' for x in summary['p3v-depth'])
 report.append('P4G: authentic original opening latch and native footsteps for the outside approach and turn. No voiceover, new sound effects or artificially played sound on the lantern or cutout.')
if variant_h:
 fig=summary['p4h-rhythm']
 assert sum(x['category']=='foot' and x['cause'].startswith('mat:') for x in fig)>=5
 assert not any(x['category']=='action' for x in fig)
 report.append('P4H: actual matched mat-foot contacts from one continuous held-and-turned walking sequence, no synthetic seam gesture or added cue.')
if variant_j:
 fig=summary['p3w-court']
 assert any(x['category']=='foot' for x in fig)
 assert all(x['category']!='action' for x in fig)
 report.append('Northern hall: same recorded grounded step events and original sounds only. No added timing on the rail or ceiling, no artificial audiovisual cue.')
if variant_m:
 fig=summary['opening']
 assert sum(x['clip']=='latch_held' for x in fig)==1
 assert any(x['category']=='foot' for x in fig)
 report.append('One actual first-E latch with the existing wood-and-floor foot events. No new audio cue or implied automatic camera.')
if variant_o:
 assert sum(x['clip']=='latch_held' for x in summary['opening'])==1
 pair=summary['pair']
 action=[float(x['seconds']) for x in pair if x['clip']=='dial_travel']
 pins=[float(x['seconds']) for x in pair if x['clip']=='pin_drop']
 steps=[float(x['seconds']) for x in pair if x['category']=='foot' and float(x['seconds'])>max(pins)]
 assert len(action)==len(pins)==2 and min(pins)>max(action) and len(steps)>=4,(action,pins,steps)
 # Cut only between independent, actual segments; turn, lock, walking and far look-back are in order in one Q06 take.
 start=max(0,min(action)-1.02)
 original=qa/'with-sound-pair.mp4'
 focused=qa/'with-sound-p4o-disc-to-bridge.mp4'
 subprocess.run((ff,'-hide_banner','-loglevel','error','-y','-ss',f'{start:.4f}','-i',str(original),
    '-c:v','libx264','-preset','fast','-crf','18','-pix_fmt','yuv420p','-c:a','aac','-ar','48000','-b:a','144k',
    '-movflags','+faststart',str(focused)),check=True)
 joined[-1]=focused
 report.append(f'{"P4Q" if variant_q else "P4P" if variant_p else "P4O"} opens with one original latch, then a single continuous native Q06 excerpt from {start:.3f}s in the original paired take: actual two detent moves, both real pin drops, and at least four measured grounded contacts after seat. No script-added sound or view in normal play.')
if variant_u:
 report.append('P4U paired take replays the exact measured live native per-frame bed envelope with the same original loops. Offline synchronized to original cue positions; PCM waveform phase may differ from a live listener.')
if variant_lv:
 pickup=summary['p3z-transport'];mount=summary['p3z-mount'];paper=summary['p3y-fold']
 assert sum(x['clip']=='press_run' for x in pickup)==1
 assert not any(x['clip']=='press_run' for x in mount)
 assert any(x['clip']=='sample_seat' and x['cause'].startswith("hand-placed shell") for x in mount)
 assert sum(x['clip']=='wood_seat' and x['category']=='action' for x in paper)==1
 assert sum(x['clip']=='threshold_held' for x in summary['assembly'])==1
 report.append('P4V: a dry contact on actual paper support, only original source motor, a quiet hand seat, and only genuine moving gate. Footsteps and mechanical events use the existing PCM bank and experimentally captured gain/pan/pitch.')
if variant_lv0:
 assert len([v for v in summary['p3z-mount'] if v['clip']=='press_run'])==1
 assert not any(v['clip']=='wood_seat' and v['category']=='action' for v in summary['p3y-fold'])
 report.append('Signed original P4U baseline for late cue A/B. Same footage and native time markers, published PCM bank unchanged.')
if not variant_lv and not variant_lv0 and not variant_u and not variant_o and not variant_m and not variant_j and not variant_h and not variant_g and not variant_f and not variant_e and not variant_d and not variant_c and not focus and not variant_w and not variant_y and not variant_z and not variant_p4:
 assert any(x['clip']=='latch_held' for x in summary['opening'])
 pair=summary['pair'];lock=[float(x['seconds']) for x in pair if x['clip']=='glass_lock']
 dial=[float(x['seconds']) for x in pair if x['clip']=='dial_travel']
 keys=[float(x['seconds']) for x in pair if x['clip']=='pin_drop']
 assert len(lock)==1 and len(dial)==2 and len(keys)==2 and min(keys)>max(dial) and min(dial)>lock[0],(lock,dial,keys)
 paper=[x['clip'] for x in summary['paper'] if x['category']=='action']
 assert paper.count('paper_fold')==2 and paper.count('paper_unfold')==1,paper
 assert not any(x['category']=='foot' for x in summary['door']),"the filmed stationary door openings must not produce fake footsteps"
 assert any(x['clip']=='threshold_open' for x in summary['door']) and any(x['clip']=='threshold_held' for x in summary['door'])
 assert any(x['cause'].startswith('mat:') for x in summary['outside'])
 report.append('Causal timeline checked: one actual glass joint, two dial moves followed by the two real seating sounds; fold wrong, flatten, fold right; hinge starts and stops while standing still and never produces footsteps; outside-mat contacts exist.')
 assert any(x['clip']=='roof_slide' for x in summary['p3r-roof'])
 assert sum(x['clip']=='clip_pair' for x in summary['p3r-desk'])==1
 assert not any(x['category']=='foot' for x in summary['p3r-desk'])
 cross=[x for x in summary['p3r-crossing'] if x['category']=='foot']
 # The original controller emits a footfall about every 1.48 m. Prove material order and the absence of
 # phantom steps during the stationary look-back rather than require a speculative count at this camera speed.
 assert len(cross)>=7 and cross[0]['cause'].startswith('stone:SM_MC_L1_S13_WLab')
 assert all(x['cause'].startswith('wood:SM_MC_L1_Q04_Pencil_') for x in cross[1:-1])
 assert cross[-1]['cause'].startswith('stone:SM_MC_L1_S13_ELab')
 assert float(cross[-1]['seconds'])<5.0
 report.append('P3R: actual west stone to installed pencil wood to east stone, then stationary turn with no invented steps; roof slide and real clamp have one contact each.')
 high=summary['p3s-north']
 # Each short look-out sidestep is shorter than the normal 1.48 m acoustic stride; the original
 # room bed should be present, but it must not force a fake footstep or action in the quiet holds.
 assert any(x['category']=='bed' for x in high)
 assert not any(x['category']=='action' for x in high)
 assert sum(x['category']=='foot' for x in high)<=2
 report.append('P3S: original dial trips and settled pins remain timed as played. The high outlook retains the original room tone without invented lamp action or extra footsteps.')
 late=summary['p3t-desk']
 assert any(x['category']=='bed' for x in late)
 assert sum(x['category']=='foot' for x in late)>=4
 assert all(x['category']!='action' for x in late)
 carry=summary['p3t-carry']
 assert sum(x['clip']=='press_run' for x in carry)==1
 assert not any(x['category']=='foot' for x in carry)
 r09=summary['p3t-r09']
 assert any(x['category']=='bed' for x in r09)
 assert not any(x['category']=='action' for x in r09)
 report.append('P3T: real hinge remains in the stationary door cue. Final outside footage has authentic mat/paper footfalls with no added narration or interaction sounds. Returning R09 room retains original bed.')
elif focus:
 pair=summary['pair']
 moves=[float(x['seconds']) for x in pair if x['clip']=='dial_travel']
 pins=[float(x['seconds']) for x in pair if x['clip']=='pin_drop']
 assert len(moves)==len(pins)==2 and min(pins)>max(moves)
 assert any(x['clip']=='threshold_open' for x in summary['door'])
 assert not any(x['category']=='foot' for x in summary['door'])
 report.append('P3V focused review: two real detent moves before both pin sounds; authentic stationary hinge without fabricated steps.')
if variant_w:
 assert sum(x['category']=='foot' for x in summary['p3w-court'])>=2
 assert not any(x['category']=='action' for x in summary['p3w-court'])
 a=[float(x['seconds']) for x in summary['pair'] if x['clip']=='dial_travel']
 b=[float(x['seconds']) for x in summary['pair'] if x['clip']=='pin_drop']
 assert len(a)==len(b)==2 and min(b)>max(a)
 report.append('P3W: original mechanical detents and seating cues, and real continuous supported footsteps across Q07. No synthetic extra actions during the lookout.')
if 'p3u-wood' in summary:
 for key,clip,count in (('p3u-wood','wood_seat',1),('p3u-stair','bench_notch',3)):
  assert sum(m['clip']==clip for m in summary[key])==count,(key,clip)
  assert not any(m['category']=='foot' for m in summary[key]),key
 assert sum(m['category']=='foot' for m in summary['p3u-north-cross'])>=4
 report.append('Candidate cut: one seated wood bridge, three stair jig contacts without phantom feet, and physical feet across the Q07 supported bridge.')
if 'p3v-depth' in summary:
 assert sum(m['category']=='foot' for m in summary['p3v-depth'])>=10
 assert not any(m['category']=='action' for m in summary['p3v-depth'])
 if 'p3v-window' in summary:
  assert any(m['category']=='bed' for m in summary['p3v-window'])
 report.append('P3V: measured physical footsteps across the old tabletop with original room tones; no simulated door action in the already-open passage, no new voice or music.')
lst=qa/'p3p-sound-order.txt'  ;lst.write_text(''.join(f"file '{p.name}'\n" for p in joined))
output=qa/'movie-p3p-with-sound.mp4'
subprocess.run((ff,'-hide_banner','-loglevel','error','-y','-f','concat','-safe','0','-i',str(lst),'-c','copy','-movflags','+faststart',str(output)),check=True)
assert output.stat().st_size>1500000
(qa/'p3p-film-audio-levels.txt').write_text('\n'.join(report)+'\n')
