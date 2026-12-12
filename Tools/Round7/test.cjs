#!/usr/bin/env node
// Offline contract tests. Fixture input and fake launchers never run Unity or read player saves.
"use strict";
const fs=require("node:fs"), path=require("node:path"),os=require("node:os"),vm=require("node:vm"),assert=require("node:assert/strict");
const {spawnSync}=require("node:child_process");
const repo=path.resolve(__dirname,"../..");
const html=fs.readFileSync(path.join(repo,"Documentation/Testing/Round7/Observer.html"),"utf8");
const scripts=Array.from(html.matchAll(/<script[^>]*>([\s\S]*?)<\/script>/g),m=>m[1]);
assert.equal(scripts.length,2);
for(const script of scripts)new vm.Script(script);
const api=vm.runInNewContext(scripts[0]+"\n({blank,check,summary,newBook,parseLog,restore,rev,sheet})");
const {blank,check,summary,newBook,parseLog,restore,rev,sheet}=api;
for(const part of ["A","B"]){
 const trace=fs.readFileSync(path.join(repo,"Documentation/Testing/Round7/qa-"+part+".tsv"),"utf8");
 assert.throws(()=>parseLog(trace));
 // Exercise the wire format on private fixture copies only, never in the observation notebook.
 const test=trace.replace("NS7/1\tQA\t","NS7/1\tP04\t");
 const events=parseLog(test).events;
 if(part==="A"){
  assert.equal(events.filter(e=>e[2]==="level_complete").map(e=>e[1]).join(","),"1-01,1-02,1-03,1-04");
  assert(events.some(e=>e[2]==="first_stop"));
 }else{
  const milestones=events.filter(e=>e[5]==="ok"&&(e[2]==="go"||(e[2]==="traverse"&&e[3]==="STAGE_Paint")));
  assert.equal(milestones.map(e=>e[2]==="go"?"go":e[4]).join(","),"go,FOY_Main,go,STREET_S");
 }
}
const book=newBook();
assert.equal(summary(book).done.length,0);
assert.equal(summary(book).pass,null);
function observed(){
 const p=blank();p.phase=2;p.fresh=p.agreed=true;
 for(let i=0;i<6;i++){
  p["s"+i]=1;p["t"+i]="1:23";p["n"+i]="action";
  if(i>3){p["q"+i]="evidence";p["m"+i]=2}
 }
 return p;
}
for(const id of Object.keys(book))book[id]=observed();
book.P01.phase=3;book.P01.block="stopped";book.P01.s5=4;book.P01.m5=6;
assert.equal(summary(book).totals.join("/"),"4/3/3");
assert.equal(summary(book).nodes[5].join("/"),"3/0/0/1");
assert.equal(summary(book).pass,true);
book.P02.s3=2;book.P02.hint="A 1:23 hint";
assert.equal(summary(book).totals.join("/"),"3/3/2");
assert.equal(summary(book).pass,false);
book.P03.m5=4;assert.equal(summary(book).pass,null);
book.P03.m5=3;assert(check(book.P03).length>0);
book.P03.m5=1;book.P03.n4="";assert(check(book.P03).length>0);
book.P03=observed();book.P03.fresh=false;assert(check(book.P03).length>0);
book.P03=observed();book.P03.agreed=false;assert(check(book.P03).length>0);
book.P03=observed();book.P01.k3=book.P02.k3=true;book.P02.block="one issue";
assert.equal(summary(book).repeated[0][1].join(" "),"P01 P02");
book.P02.other='=danger,"hello"\nnew';
assert(sheet(book).includes("'=danger,"));
assert.equal(sheet(book).split(/\r\n/).length,26);
assert.throws(()=>restore('{"rev":"stale"}'));
assert.equal(restore(JSON.stringify({rev,book})).P02.other,book.P02.other);
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),"ns7-fixtures-"));
function write(file,s,mode=0o644){
 fs.mkdirSync(path.dirname(file),{recursive:true});
 fs.writeFileSync(file,s,{mode});
}
function run(command,args,input){
 return spawnSync(command,args,{cwd:tmp,input,encoding:"utf8",env:{PATH:"/usr/bin:/bin:/usr/sbin:/sbin",HOME:tmp,LC_ALL:"C"}});
}
const stub=path.join(tmp,"运行文件/NullSpace.app/Contents/MacOS/NULL SPACE");
const awk=path.join(tmp,"运行文件/events.awk");
try{
 fs.mkdirSync(path.dirname(stub),{recursive:true});
 fs.copyFileSync(path.join(__dirname,"events.awk"),awk);
 write(stub,[
 "#!/bin/zsh","set -eu","[[ $1 == -operaCandidateProfile && $2 == $HOME/* && -d $2 && ! -e $2/progress.json && $3 == -level ]] || exit 99",
 'print -r -- "$2" >> "$HOME/paths"','print ok > "$2/progress.json"','level="$4"','shift 4','out=','traced=0',
 'while (( $# )); do case "$1" in -openingTrace) traced=1 ;; -logFile) out="$2"; shift ;; -frametimes) ;; *) exit 42 ;; esac; shift; done',
 'if [[ "$out" == /dev/null ]]; then print only > "$HOME/opted-out";exit 0; fi',
 '[[ ( $level == Level_01_Entry && $traced == 1 ) || ( $level == Level_C7_Opera && $traced == 0 ) ]] || exit 98',
 'print "[Playtest] level_start level=$level comfort=Smooth" > "$out"',
 'print "[FrameTimes] sec=4 frames=60" >> "$out"',
 'print "[Playtest] input key=Z pos=private" >> "$out"',
 'print "[Playtest] connect level=$level source=H_01 target=- result=rejected reason=private" >> "$out"',
 'if (( traced )); then print "[Opening] first_rejection level=$level room=Room_H t=4.12 x=-2.00 y=0.01 z=0.00 yaw=90 reason=X" >> "$out"; fi',
 'if (( !traced )); then print "[Playtest] cue level=$level event=go lever=Go_Desk result=ok" >> "$out"; print "[Playtest] traverse level=$level source=STAGE_Paint target=FOY_Main result=ok" >> "$out"; fi'
 ].join("\n"),0o755);
 const launcher=fs.readFileSync(path.join(__dirname,"player.command"),"utf8");
 for(const id of Object.keys(book)){
  write(path.join(tmp,id+".command"),launcher,0o755);
  let res=run("/bin/zsh",[id+".command"],"y\n\n\n");
  assert.equal(res.status,0,res.stderr);
  const dir=path.join(tmp,"NullSpace-R7/回收",id);
  const files=fs.readdirSync(dir);
  assert.equal(files.length,2,res.stdout+" "+res.stderr);
  for(const file of files){
   const text=fs.readFileSync(path.join(dir,file),"utf8");
   assert(!text.includes("private")&&!text.includes(tmp));
   const data=parseLog(text);
   assert.equal(data.id,id);assert.equal(data.part,file.charAt(4));
   assert.equal(data.events[1][0],"5");
   assert.equal(data.events.at(-1)[2],data.part==="A"?"first_rejection":"traverse");
   assert.throws(()=>parseLog(text.replace("END","ERR")));
   assert.throws(()=>parseLog(text.replace(id,"QA")));
   book[id][data.part]=text;
  }
 }
 assert.equal(new Set(fs.readFileSync(path.join(tmp,"paths"),"utf8").trim().split("\n")).size,8);
 let res=run("/bin/zsh",["P01.command"],"n\n2\n");assert.equal(res.status,0,res.stderr);
 assert(fs.existsSync(path.join(tmp,"opted-out")));
 const dir=path.join(tmp,"NullSpace-R7/回收/P01");
 assert.equal(fs.readdirSync(dir).length,2);
 res=run("/bin/zsh",["P01.command"],"y\n2\n");assert.equal(res.status,0,res.stderr);
 assert.equal(fs.readdirSync(dir).length,3);
 const bot="[Playtest] level_start level=Level_01_Entry comfort=Smooth\n[Autoplay] PASS\n";
 assert.equal(run("/usr/bin/awk",["-v","who=P01","-v","part=A","-v","ticket=A-12345678","-f",awk],bot).status,2);
 assert.equal(restore(JSON.stringify({rev,book})).P01.A,book.P01.A);
 book.P02.A=book.P01.A;
 assert.throws(()=>restore(JSON.stringify({rev,book})));
 console.log("PASS: 4 codes x 2 parts, separate profiles, opt-out, reruns, redaction, QA exclusion, imports, backups, decisions, CSV.");
}finally{fs.rmSync(tmp,{recursive:true,force:true})}
