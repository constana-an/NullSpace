"""Pair tour shots of control/candidate (and optional control2 for run-to-run noise); write diff stats and a review page.
usage: python compare.py <outdir>   (needs Pillow + NumPy)"""
import sys, json, html
from pathlib import Path
import numpy as np
from PIL import Image

end = Path(sys.argv[1])
rows, stats = [], []
for route in sorted(p for p in end.iterdir() if p.is_dir()):
    c, n, c2 = route/"control", route/"candidate", route/"control2"
    for shot in sorted(c.glob("*.png")):
        other = n/shot.name
        if not other.exists():
            stats.append(dict(route=route.name, shot=shot.stem, missing=True)); continue
        a = np.asarray(Image.open(shot).convert("RGB"), np.float32)
        b = np.asarray(Image.open(other).convert("RGB"), np.float32)
        d = np.abs(a-b).mean(2)
        rec = dict(route=route.name, shot=shot.stem, mean=float(d.mean()), p99=float(np.percentile(d,99)),
                   over16=float((d>16).mean()*100))
        if (c2/shot.name).exists():
            e = np.abs(a-np.asarray(Image.open(c2/shot.name).convert("RGB"), np.float32)).mean(2)
            rec.update(noiseMean=float(e.mean()), noiseP99=float(np.percentile(e,99)))
        stats.append(rec)
        diff = Image.fromarray(np.clip(d*4,0,255).astype(np.uint8)).convert("RGB")
        dp = route/"diff"; dp.mkdir(exist_ok=True); diff.save(dp/shot.name)
        rows.append((route.name, shot.name, rec))
(end/"stats.json").write_text(json.dumps(stats, indent=1))
cells = "".join(
    f"<tr><td>{html.escape(r)}/{html.escape(s)}<br>平均差 {x['mean']:.2f}<br>p99 {x['p99']:.1f}<br>&gt;16 占 {x['over16']:.2f}%"
    + (f"<br>同包复跑 {x['noiseMean']:.2f} / p99 {x['noiseP99']:.1f}" if 'noiseMean' in x else "")
    + f"</td><td><img src='{r}/control/{s}'></td><td><img src='{r}/candidate/{s}'></td><td><img src='{r}/diff/{s}'></td></tr>"
    for r, s, x in rows)
(end/"index.html").write_text(
    "<meta charset=utf-8><title>歌剧院光照图集重排 · 同机位对照</title><style>body{background:#111;color:#ddd;font:13px sans-serif}"
    "img{width:31vw}td{vertical-align:top;padding:4px}</style><h1>歌剧院光照图集重排：P28（左）· 重排（中）· 差 ×4（右）</h1>"
    f"<table>{cells}</table>")
for x in stats:
    if x.get("missing"): print("MISSING", x["route"], x["shot"]); continue
print(f"{len(rows)} pairs; worst mean {max(x['mean'] for _,_,x in rows):.2f}; worst p99 {max(x['p99'] for _,_,x in rows):.1f}")
