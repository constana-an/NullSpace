#!/usr/bin/env python3
"""Build an offline, single-file review page from a JSON manifest, then self-check it.

    python3 Tools/Visual12/review_page.py <manifest.json> [-o <out.html>]
    python3 Tools/Visual12/review_page.py --check <page.html>        # only the self-check

The page is one HTML file with inline CSS and JS. Images and videos are referenced by relative path (not
embedded, no network, no CDN); CSV tables are rendered into the HTML at build time and the CSV is linked.

Manifest (UTF-8 JSON). Every path is relative to the manifest file; the page rewrites it relative to the output.

{
  "output": "example.html",                    // default: <manifest name>.html next to the manifest
  "title": "NULL SPACE · V12 实机对照",          // <title> and header
  "date": "2026.12.12",                         // optional, header right
  "heading": "大标题", "lede": "导语，一段话",       // optional
  "compare": {                                  // optional: before/after shots of the same camera
    "before": "V11.3", "after": "V12",          // labels
    "start": 50,                                // initial split, % of the frame showing "before"
    "shots": [{"name": "小屋正面", "desc": "看哪里", "before": "a.jpg", "after": "b.jpg"}]
  },
  "videos": {                                   // optional: two recordings played in sync
    "before": "V11.3", "after": "V12",
    "routes": [{"name": "冰面", "desc": "看哪里", "before": "a.mp4", "after": "b.mp4",
                "poster_before": "a.jpg", "poster_after": "b.jpg"}]          // posters optional
  },
  "tables": [                                   // optional
    {"title": "切章", "csv": "timing.csv", "note": "说明",
     "mode": "summary",                         // "summary" (default) or "raw"
     "where": {"phase": ["advance"]},           // keep rows whose column is one of the values
     "group": ["build", "phase"],               // one table row per group
     "order": "runOrder",                       // sort inside a group (numbers numerically); default: file order
     "first": {"column": "isFirst", "value": "true"},   // which row is the first run; default: the first in order
     "metrics": {"firstFrameMs": "首帧 ms", "advanceMaxMs": "最长帧 ms"},  // column: label
     "worst": "max",                            // "max" (default) or "min"
     "raw_values": true},                       // also list every value in order (default true)
    {"title": "原始表", "csv": "x.csv", "mode": "raw", "columns": {"run": "运行", "valid": "有效"},
     "max_rows": 200}
  ],
  "links": [{"label": "完整记录", "href": "results.md"}]
}

Summary rows show: group values, n, first run, rerun median (the other rows), worst, and the raw values. Empty
cells are skipped; a group with one row has no rerun median.

The self-check (always run after building) parses the HTML, then fails on: any http(s):// or protocol-relative
URL in src/href/poster/srcset or in the JS data, any <script src> or <link rel=stylesheet>, a relative file that
does not exist, or an absolute file path. Exit code 0 = page written and checked.
"""
import argparse
import csv
import html
import json
import os
import re
import statistics
import sys
from html.parser import HTMLParser
from pathlib import Path

CSS = r"""
:root{--bg:#f6f2e9;--fg:#242c35;--muted:#59574f;--line:#beb7ac;--accent:#156353;--dark:#203a3e;--stage:#1a252f}
@media (prefers-color-scheme:dark){:root{--bg:#171c22;--fg:#e9e4da;--muted:#a9a397;--line:#3c4148;--accent:#7cc8b2;--dark:#2d5a60;--stage:#0c1116}}
*{box-sizing:border-box}html{-webkit-text-size-adjust:100%}
body{margin:0 auto;max-width:1340px;padding:26px 4vw 70px;background:var(--bg);color:var(--fg);font-family:-apple-system,BlinkMacSystemFont,"PingFang SC","Hiragino Sans GB","Microsoft YaHei",sans-serif;line-height:1.6;overflow-wrap:anywhere}
header,.bar,nav,.buttons,.controls{display:flex;gap:8px 14px;align-items:center;flex-wrap:wrap}
header,.bar,.controls{justify-content:space-between}
header{border-bottom:2px solid;padding:0 0 12px;font:600 14px ui-monospace,monospace;letter-spacing:.06em}
h1{font-size:clamp(26px,4vw,48px);letter-spacing:-.03em;margin:18px 0 0;line-height:1.28}
h2{font-size:clamp(22px,3vw,34px);line-height:1.35;margin:12px 0 10px}p{margin:10px 0 16px}
small{font-size:14px;color:var(--muted)}a{color:var(--accent);text-underline-offset:4px}
button{font:inherit;font-size:14px;font-weight:580;cursor:pointer;color:inherit;background:none;border:1px solid var(--line);border-radius:4px;padding:7px 13px}
button:hover{border-color:var(--accent)}button[aria-pressed=true]{background:var(--dark);border-color:var(--dark);color:#fff}
button:focus-visible,input:focus-visible{outline:3px solid #a55023;outline-offset:2px}
nav{gap:6px;margin:16px 0 12px}
.stage{--cut:50%;position:relative;overflow:hidden;aspect-ratio:16/9;background:var(--stage);border-radius:4px;isolation:isolate;touch-action:pan-y}
.stage img,.stage input{position:absolute;inset:0;width:100%;height:100%;object-fit:contain;margin:0}
.stage .before{clip-path:inset(0 calc(100% - var(--cut)) 0 0)}
.stage input{opacity:0;cursor:ew-resize;-webkit-appearance:none;appearance:none}
.stage:focus-within{outline:3px solid var(--accent)}
.line{position:absolute;top:0;bottom:0;left:var(--cut);border-left:2px solid #fff9eb;filter:drop-shadow(0 0 3px #0e132b88);pointer-events:none}
.line:after{content:'◀ ▶';position:absolute;top:50%;transform:translateY(-50%);left:-23px;color:#263641;background:#fff9e9;width:44px;text-align:center;font-size:11px;padding:5px 0;border-radius:18px}
.tag{position:absolute;bottom:12px;left:12px;background:#1c2533ed;color:#fff;padding:4px 10px;border-radius:3px;font-size:13px;pointer-events:none}.tag.r{left:auto;right:12px}
.full{position:absolute;right:10px;top:10px;border:1px solid #ffffff58;background:#1c2533dd;color:#fff;font-size:13px;padding:3px 10px;z-index:2}
.stage:fullscreen{border-radius:0;width:100vw;height:100vh;aspect-ratio:auto}
section{margin:44px 0 18px;padding-top:12px;border-top:1px solid var(--line)}
.grid{display:grid;gap:18px;grid-template-columns:1fr 1fr}
video{width:100%;display:block;aspect-ratio:16/9;background:var(--stage);border-radius:4px;margin-top:7px}
.overflow{overflow-x:auto;-webkit-overflow-scrolling:touch}
table{border-collapse:collapse;width:100%;white-space:nowrap;font-variant-numeric:tabular-nums;margin:14px 0}
td,th{text-align:right;padding:8px 10px;border-bottom:1px solid var(--line)}th{background:var(--dark);color:#fff;font-weight:600}
td.k,th.k{text-align:left}td.raw{color:var(--muted);font-size:13px}
footer{margin-top:42px;padding-top:16px;border-top:1px solid var(--line);display:flex;gap:8px 18px;flex-wrap:wrap;font-size:14px}
@media(max-width:760px){body{padding:16px 16px 50px}.grid{grid-template-columns:1fr}.tag{font-size:11px;bottom:6px;left:6px}.tag.r{right:6px}
nav button{flex:1 0 auto}button{padding:6px 10px}.buttons{width:100%}.buttons button{flex:1 1 0}section{margin-top:30px}header{font-size:12px}td,th{padding:6px 8px;font-size:13px}}
"""

JS = r"""
const $=id=>document.getElementById(id);
const DATA=JSON.parse($('data').textContent);
if(DATA.compare){
 const C=DATA.compare,stage=$('stage'),range=$('range');let cut=C.start;
 function slide(p){cut=Math.max(0,Math.min(100,Math.round(p)));stage.style.setProperty('--cut',cut+'%');range.value=cut;
  $('tagL').hidden=cut<15;$('tagR').hidden=cut>85;$('line').hidden=cut===0||cut===100;
  [['onlyBefore',cut===100],['onlyAfter',cut===0],['split',cut>0&&cut<100]].forEach(([b,on])=>$(b).setAttribute('aria-pressed',on))}
 function choose(i){const s=C.shots[i];$('imgB').src=s.before;$('imgA').src=s.after;$('imgB').alt=C.before+' · '+s.name;$('imgA').alt=C.after+' · '+s.name;
  $('desc').textContent=s.desc||'';[...$('shots').children].forEach((b,k)=>b.setAttribute('aria-pressed',i===k))}
 C.shots.forEach((s,i)=>{const b=document.createElement('button');b.textContent=s.name;b.onclick=()=>choose(i);$('shots').append(b)});
 range.oninput=e=>slide(+e.target.value);
 function drag(e){const r=stage.getBoundingClientRect();slide((e.clientX-r.left)*100/r.width)}
 range.onpointerdown=e=>{e.preventDefault();range.focus({preventScroll:true});range.setPointerCapture(e.pointerId);drag(e)};
 range.onpointermove=e=>{if(e.buttons)drag(e)};
 range.onkeydown=e=>{const step=e.shiftKey?10:2;
  if(e.key==='ArrowLeft'||e.key==='ArrowDown'){slide(cut-step);e.preventDefault()}
  else if(e.key==='ArrowRight'||e.key==='ArrowUp'){slide(cut+step);e.preventDefault()}
  else if(e.key==='Home'){slide(0);e.preventDefault()}else if(e.key==='End'){slide(100);e.preventDefault()}};
 $('onlyBefore').onclick=()=>slide(100);$('onlyAfter').onclick=()=>slide(0);$('split').onclick=()=>slide(50);
 if(document.fullscreenEnabled){const f=$('full');f.hidden=false;
  f.onclick=()=>document.fullscreenElement?document.exitFullscreen():stage.requestFullscreen();
  document.addEventListener('fullscreenchange',()=>{f.textContent=document.fullscreenElement?'退出全屏':'全屏';if(document.fullscreenElement)range.focus()})}
 choose(0);slide(cut);
}
if(DATA.videos){
 const V=DATA.videos,pair=[$('vB'),$('vA')];let rate=1,syncing=false;
 function stop(){syncing=false;pair.forEach(v=>v.pause())}
 function route(i){stop();const r=V.routes[i];
  [...$('routes').children].forEach((b,k)=>b.setAttribute('aria-pressed',i===k));
  [[pair[0],r.before,r.poster_before],[pair[1],r.after,r.poster_after]].forEach(([v,src,poster])=>{v.src=src;if(poster)v.poster=poster;else v.removeAttribute('poster');v.load();v.playbackRate=rate});
  $('routeDesc').textContent=r.desc||''}
 V.routes.forEach((r,i)=>{const b=document.createElement('button');b.textContent=r.name;b.onclick=()=>route(i);$('routes').append(b)});
 function follow(){if(!syncing)return;const[a,b]=pair;
  if(a.paused||b.paused||a.ended||b.ended){syncing=false;return}
  if(a.readyState>=3&&b.readyState>=3&&Math.abs(a.currentTime-b.currentTime)>.06)b.currentTime=a.currentTime;
  requestAnimationFrame(follow)}
 $('both').onclick=async()=>{stop();try{await Promise.all(pair.map(v=>{v.currentTime=0;v.playbackRate=rate;return v.play()}));syncing=true;requestAnimationFrame(follow)}
  catch(e){if(e.name!=='AbortError')$('routeDesc').textContent='浏览器拦截了自动播放：请分别点两个播放键。'}};
 $('pause').onclick=stop;
 $('slow').onclick=()=>{rate=rate===1?.5:1;pair.forEach(v=>v.playbackRate=rate);$('slow').setAttribute('aria-pressed',rate!==1);$('slow').textContent=rate===1?'切到 0.5×':'回到 1×'};
 pair.forEach(v=>v.addEventListener('ratechange',()=>{if(v.playbackRate!==rate)v.playbackRate=rate}));
 route(0);
}
"""


def e(text):
    return html.escape(str(text), quote=True)


def num(v):
    try:
        return float(v)
    except (TypeError, ValueError):
        return None


def fmt(v):
    if v is None:
        return ""
    return f"{v:,.2f}".rstrip("0").rstrip(".") if abs(v) < 1e6 else f"{v:.4g}"


class Paths:
    """Resolve manifest-relative paths; return them relative to the output page."""

    def __init__(self, manifest, out):
        self.base, self.out_dir, self.used = manifest.parent, out.parent, []

    def __call__(self, p):
        if p is None or p == "":
            return None
        if re.match(r"^[a-z][a-z0-9+.-]*:|^//", p, re.I):
            raise ValueError(f"只允许本地相对路径：{p}")
        src = (self.base / p).resolve()
        if not src.exists():
            raise ValueError(f"清单里的文件不存在：{p}（{src}）")
        self.used.append(src)
        return os.path.relpath(src, self.out_dir).replace(os.sep, "/")


def read_rows(path, where):
    with open(path, encoding="utf-8-sig", newline="") as f:
        rows = list(csv.DictReader(f))
    for col, allowed in (where or {}).items():
        allowed = allowed if isinstance(allowed, list) else [allowed]
        rows = [r for r in rows if r.get(col) in [str(a) for a in allowed]]
    return rows


def summary_table(spec, rows):
    group = spec.get("group", [])
    metrics = spec["metrics"]
    order = spec.get("order")
    first_rule = spec.get("first")
    worst = max if spec.get("worst", "max") == "max" else min
    show_raw = spec.get("raw_values", True)
    groups = {}
    for i, r in enumerate(rows):
        groups.setdefault(tuple(r.get(g, "") for g in group), []).append((i, r))
    head = [f'<th class="k">{e(g)}</th>' for g in group] + ['<th class="k">指标</th>', "<th>n</th>", "<th>首跑</th>",
                                                            "<th>复跑中位数</th>", "<th>最差值</th>"]
    if show_raw:
        head.append('<th class="k">逐次原始值</th>')
    body = []
    for key, items in groups.items():
        if order:
            items.sort(key=lambda t: (num(t[1].get(order)) is None, num(t[1].get(order)) or 0, t[1].get(order, ""), t[0]))
        ordered = [r for _, r in items]
        if first_rule:
            firsts = [r for r in ordered if r.get(first_rule["column"]) == str(first_rule["value"])]
            others = [r for r in ordered if r not in firsts]
        else:
            firsts, others = ordered[:1], ordered[1:]
        for col, label in metrics.items():
            fv = [num(r.get(col)) for r in firsts if num(r.get(col)) is not None]
            ov = [num(r.get(col)) for r in others if num(r.get(col)) is not None]
            allv = [num(r.get(col)) for r in ordered if num(r.get(col)) is not None]
            if not allv:
                continue
            cells = [f'<td class="k">{e(k)}</td>' for k in key] + [
                f'<td class="k">{e(label)}</td>', f"<td>{len(allv)}</td>",
                f"<td>{e(' / '.join(fmt(v) for v in fv))}</td>",
                f"<td>{e(fmt(statistics.median(ov)) if ov else '')}</td>",
                f"<td>{e(fmt(worst(allv)))}</td>"]
            if show_raw:
                cells.append(f'<td class="k raw">{e("  ".join(fmt(v) for v in allv))}</td>')
            body.append("<tr>" + "".join(cells) + "</tr>")
    return head, body


def raw_table(spec, rows):
    cols = spec.get("columns") or {c: c for c in (rows[0].keys() if rows else [])}
    limit = spec.get("max_rows", 200)
    head = [f'<th class="k">{e(label)}</th>' for label in cols.values()]
    body = ["<tr>" + "".join(f'<td class="k">{e(r.get(c, ""))}</td>' for c in cols) + "</tr>" for r in rows[:limit]]
    return head, body, len(rows) > limit


def build(manifest_path, out=None):
    manifest_path = Path(manifest_path).resolve()
    m = json.loads(manifest_path.read_text(encoding="utf-8"))
    out = Path(out).resolve() if out else (manifest_path.parent / m.get("output", manifest_path.stem + ".html")).resolve()
    rel = Paths(manifest_path, out)
    data = {}
    parts = [f'<header><b>{e(m.get("title", "NULL SPACE"))}</b><span>{e(m.get("date", ""))}</span></header><main>']
    if m.get("heading"):
        parts.append(f"<h1>{e(m['heading'])}</h1>")
    if m.get("lede"):
        parts.append(f"<p>{e(m['lede'])}</p>")

    if m.get("compare"):
        c = m["compare"]
        shots = [{"name": s["name"], "desc": s.get("desc", ""), "before": rel(s["before"]), "after": rel(s["after"])}
                 for s in c["shots"]]
        if not shots:
            raise ValueError("compare.shots 为空")
        start = int(c.get("start", 50))
        data["compare"] = {"before": c.get("before", "旧版"), "after": c.get("after", "新版"), "start": start, "shots": shots}
        parts.append(f"""<section><h2>{e(c.get('title', '同机位对照'))}</h2>
<p>{e(c.get('note', '拖动白线，或聚焦画面后按左右方向键（Shift 加速）。'))}</p>
<nav id="shots" aria-label="机位"></nav>
<figure style="margin:0"><div class="stage" id="stage" style="--cut:{start}%">
<img class="after" id="imgA" alt="" src="{e(shots[0]['after'])}"><img class="before" id="imgB" alt="" src="{e(shots[0]['before'])}">
<span class="tag" id="tagL">{e(data['compare']['before'])}</span><span class="tag r" id="tagR">{e(data['compare']['after'])}</span>
<div class="line" id="line"></div>
<input type="range" id="range" min="0" max="100" value="{start}" aria-label="{e(data['compare']['before'])} 画面占比">
<button class="full" id="full" hidden>全屏</button></div>
<figcaption class="bar"><p id="desc" aria-live="polite"></p><div class="buttons">
<button id="onlyBefore">只看 {e(data['compare']['before'])}</button><button id="split">左右对照</button><button id="onlyAfter">只看 {e(data['compare']['after'])}</button></div></figcaption></figure></section>""")

    if m.get("videos"):
        v = m["videos"]
        routes = [{"name": r["name"], "desc": r.get("desc", ""), "before": rel(r["before"]), "after": rel(r["after"]),
                   "poster_before": rel(r.get("poster_before")), "poster_after": rel(r.get("poster_after"))}
                  for r in v["routes"]]
        if not routes:
            raise ValueError("videos.routes 为空")
        data["videos"] = {"before": v.get("before", "旧版"), "after": v.get("after", "新版"), "routes": routes}
        parts.append(f"""<section><h2>{e(v.get('title', '同步录像'))}</h2><p>{e(v.get('note', '两段录像从头同步播放，后一段跟随前一段的时间。'))}</p>
<nav id="routes" aria-label="路线"></nav>
<div class="grid"><div><b>{e(data['videos']['before'])}</b><video id="vB" playsinline muted controls preload="metadata"></video></div>
<div><b>{e(data['videos']['after'])}</b><video id="vA" playsinline muted controls preload="metadata"></video></div></div>
<div class="controls" style="margin-top:14px"><div class="buttons"><button id="both">两版从头同步播放</button><button id="pause">全部暂停</button>
<button id="slow" aria-pressed="false">切到 0.5×</button></div><small id="routeDesc" aria-live="polite"></small></div></section>""")

    for spec in m.get("tables", []):
        src = rel(spec["csv"])
        rows = read_rows((manifest_path.parent / spec["csv"]).resolve(), spec.get("where"))
        more = False
        if spec.get("mode", "summary") == "raw":
            head, body, more = raw_table(spec, rows)
        else:
            head, body = summary_table(spec, rows)
        if not body:
            raise ValueError(f"表格「{spec.get('title')}」没有数据（检查 where / metrics）")
        parts.append(f"""<section><h2>{e(spec.get('title', Path(spec['csv']).name))}</h2>{f"<p>{e(spec['note'])}</p>" if spec.get('note') else ''}
<div class="overflow"><table><thead><tr>{''.join(head)}</tr></thead><tbody>{''.join(body)}</tbody></table></div>
<small>{'只显示前 ' + str(spec.get('max_rows', 200)) + ' 行。' if more else ''}数据：<a href="{e(src)}">{e(Path(spec['csv']).name)}</a></small></section>""")

    parts.append("</main>")
    links = [f'<a href="{e(rel(l["href"]))}">{e(l["label"])}</a>' for l in m.get("links", [])]
    if links:
        parts.append("<footer>" + "".join(links) + "</footer>")
    payload = json.dumps(data, ensure_ascii=False).replace("</", "<\\/")
    page = f"""<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>{e(m.get('title', 'NULL SPACE'))}</title><link rel="icon" href="data:,"><style>{CSS}</style></head>
<body>{''.join(parts)}
<script type="application/json" id="data">{payload}</script>
<script>{JS}</script></body></html>
"""
    out.parent.mkdir(parents=True, exist_ok=True)
    out.write_text(page, encoding="utf-8")
    return out


class Collector(HTMLParser):
    def __init__(self):
        super().__init__()
        self.refs, self.problems, self.scripts, self._in, self.ids = [], [], [], None, set()

    def handle_starttag(self, tag, attrs):
        a = dict(attrs)
        if "id" in a:
            if a["id"] in self.ids:
                self.problems.append(f"重复 id {a['id']}")
            self.ids.add(a["id"])
        for k in ("src", "href", "poster"):
            if a.get(k):
                self.refs.append((tag, k, a[k]))
        if a.get("srcset"):
            self.refs += [(tag, "srcset", s.split()[0]) for s in a["srcset"].split(",")]
        if tag == "script":
            if a.get("src"):
                self.problems.append(f"外部脚本 {a['src']}")
            self._in = a.get("type", "")
            self.scripts.append([a.get("type", ""), ""])
        if tag == "link" and "stylesheet" in (a.get("rel") or ""):
            self.problems.append(f"外部样式 {a.get('href')}")

    def handle_endtag(self, tag):
        if tag == "script":
            self._in = None

    def handle_data(self, d):
        if self._in is not None:
            self.scripts[-1][1] += d


def check(page):
    page = Path(page).resolve()
    text = page.read_text(encoding="utf-8")
    p = Collector()
    p.feed(text)
    p.close()
    problems = list(p.problems)
    refs = list(p.refs)
    for kind, body in p.scripts:
        if kind == "application/json":
            data = json.loads(body)
            items = [("shot", s) for s in (data.get("compare") or {}).get("shots", [])]
            items += [("video", r) for r in (data.get("videos") or {}).get("routes", [])]
            for kind_, item in items:
                for k in ("before", "after", "poster_before", "poster_after"):
                    if item.get(k):
                        refs.append((kind_, k, item[k]))
            blob = json.dumps(data, ensure_ascii=False)
            if re.search(r"https?://|(?<![\w:])//\w", blob):
                problems.append("内嵌数据里出现网络地址")
        elif re.search(r"https?://|//cdn|import\s*\(|fetch\s*\(", body):
            problems.append("内联脚本里出现网络地址或 fetch/import")
    if re.search(r"""(?:src|href|url)\s*[=(]\s*["']?\s*(?:https?:)?//""", text, re.I):
        problems.append("页面里有网络地址")
    checked = 0
    for tag, attr, ref in refs:
        if ref.startswith("data:") or ref.startswith("#"):
            continue
        if re.match(r"^[a-z][a-z0-9+.-]*:|^//", ref, re.I):
            problems.append(f"非本地链接 {tag}[{attr}]={ref}")
            continue
        if ref.startswith("/"):
            problems.append(f"绝对路径 {ref}")
            continue
        target = (page.parent / ref.split("#")[0].split("?")[0]).resolve()
        checked += 1
        if not target.exists():
            problems.append(f"缺文件 {tag}[{attr}]={ref}")
    for need in ("<!doctype html>", 'name="viewport"', 'lang="zh-CN"'):
        if need not in text:
            problems.append(f"缺少 {need}")
    return checked, problems


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("manifest", nargs="?")
    ap.add_argument("-o", "--output")
    ap.add_argument("--check", metavar="PAGE", help="只检查已有页面")
    a = ap.parse_args()
    try:
        page = Path(a.check) if a.check else build(a.manifest, a.output) if a.manifest else ap.error("需要清单或 --check")
    except (OSError, ValueError, KeyError, json.JSONDecodeError) as err:
        ap.exit(1, f"{err}\n")
    checked, problems = check(page)
    for x in problems:
        print("FAIL", x)
    print(f"{page}: {checked} 个本地引用，{len(problems)} 个问题，{page.stat().st_size:,} 字节")
    sys.exit(1 if problems else 0)


if __name__ == "__main__":
    main()
