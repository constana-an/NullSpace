from pathlib import Path
for name in ['build.py','check.py','render.py']:
    f=Path(__file__).resolve().parent/name
    exec(compile(f.read_text(),str(f),'exec'),{'__file__':str(f),'__name__':'__main__'})
