"""C5M (W2 library, 3D books): the layout of the book atlas (gen_books.py) as blocks, for the compiler.

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/books_layout.py [-- --write]

Imports gen_books (nothing is drawn or written by it) and prints bpal.BOOK_BLOCKS: one list per atlas band of
(u0, u1, top, kind, base) along one BOOK_SPAN tile (u in metres from the tile's left edge; top / base as fractions of the
row: 0 the board, 1 the board above). kind 0 = an upright book or a bookend, 1 = a flat stack (one block, as tall as the
stack), 2 = a leaning group (no block: the texture on the cell's back shows it), 3 = a book laid on top of others (from
base to top). bshapes.book_blocks builds the near rows from it, so the geometry's books are the texture's books (same
widths, same heights). --write replaces the block between "# BOOK_BLOCKS begin / end" in bpal.py; rerun whenever
gen_books.py changes.
"""
import importlib.util
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("gen_books_layout", os.path.join(HERE, "gen_books.py"))
gb = importlib.util.module_from_spec(spec)
spec.loader.exec_module(gb)

bands = [gb.blocks(gb.layout(bi)) for bi in range(gb.NBANDS)]
for bi, bl in enumerate(bands):
    assert all(b <= gb.BOOK_SPAN + 1e-6 for (_, b, _, _, _) in bl), "a book wraps the tile seam"
    kinds = [k for (_, _, _, k, _) in bl]
    print(f"BAND {bi} {gb.BANDS[bi]['name']}: {len(bl)} blocks: {kinds.count(0)} upright, {kinds.count(1)} stacks, "
          f"{kinds.count(2)} lean groups, {kinds.count(3)} laid", file=sys.stderr)
lines = ["BOOK_BLOCKS = ["]
for bl in bands:
    lines.append("    [")
    for i in range(0, len(bl), 4):
        lines.append("        " + " ".join(f"{t}," for t in bl[i:i + 4]))
    lines.append("    ],")
lines.append("]")
text = "\n".join(lines)
print(text)
if "--write" in sys.argv:
    p = os.path.join(HERE, "bpal.py")
    s = open(p, encoding="utf-8").read()
    a, b = s.index("# BOOK_BLOCKS begin\n") + len("# BOOK_BLOCKS begin\n"), s.index("# BOOK_BLOCKS end")
    open(p, "w", encoding="utf-8").write(s[:a] + text + "\n" + s[b:])
    print("WROTE", p, file=sys.stderr)
