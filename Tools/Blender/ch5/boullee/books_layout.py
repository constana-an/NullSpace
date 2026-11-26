"""C5M (W2 library, 3D books): the layout of the book-row texture (gen_books.py variant 1) as blocks, for the compiler.

  Blender -b --factory-startup -P Tools/Blender/ch5/boullee/books_layout.py

Runs gen_books.make() with its drawing functions wrapped (nothing is written to disk) and prints the line to paste into
bpal.py as BOOK_BLOCKS: [(u0, u1, height fraction, kind)] along one BOOK_SPAN tile (u in metres from the tile's left
edge, height as a fraction of the row: v = 0 the board, 1 the board above). kind 0 = an upright book, 1 = a flat stack
(one block, as tall as the stack), 2 = a leaning group (no block: the texture at the back of the cell shows it).
bshapes.book_blocks builds the near rows from it, so the geometry's books are the texture's books (same widths, same
heights): rerun this and paste the result whenever gen_books.py changes.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
src = open(os.path.join(HERE, "gen_books.py"), encoding="utf-8").read()
src = src[:src.rindex("\nmain()")]          # the module ends by calling main(): leave it out (no files written)
ns = {"__name__": "gen_books_layout", "__file__": os.path.join(HERE, "gen_books.py")}
exec(compile(src, "gen_books.py", "exec"), ns)

W, PXM = ns["W"], ns["W"] / ns["BOOK_SPAN"]
blocks = []
_up, _flat, _lean = ns["_draw_upright_book"], ns["_draw_flat_stack"], ns["_draw_leaning_group"]


def up(col, height, ao, rough, x, w, h_frac, *a, **k):
    if w > 0:
        blocks.append((x, x + w, min(1.0, round(h_frac * ns["H"]) / ns["H"]), 0))
    return _up(col, height, ao, rough, x, w, h_frac, *a, **k)


def flat(col, height, ao, rough, x, w_max_px, n_flat, rng, family, px_m):
    before = height.copy()
    sw = _flat(col, height, ao, rough, x, w_max_px, n_flat, rng, family, px_m)
    rows = (height != before).any(axis=1).nonzero()[0]
    top = (rows.max() + 1) / ns["H"] if len(rows) else 0.0
    blocks.append((x, x + sw, top, 1))
    return sw


def lean(col, height, ao, rough, lean_left, wall_x, books_spec, theta_deg, back_c):
    before = height.copy()
    r = _lean(col, height, ao, rough, lean_left, wall_x, books_spec, theta_deg, back_c)
    cols = (height != before).any(axis=0).nonzero()[0]
    if len(cols):
        blocks.append((int(cols.min()), int(cols.max()) + 1, 0.0, 2))
    return r


ns["_draw_upright_book"], ns["_draw_flat_stack"], ns["_draw_leaning_group"] = up, flat, lean
import numpy as np  # noqa: E402

ns["make"](np.random.default_rng(20261125), variant=1)
blocks.sort()
out = [(round(float(a) / PXM, 4), round(float(b) / PXM, 4), round(float(h), 3), int(k)) for (a, b, h, k) in blocks]
assert all(b <= W / PXM + 1e-6 for (_, b, _, _) in out), "a book wraps the tile seam"
print("BOOK_BLOCKS =", out)
print("BOOKS", len(out), "blocks:", sum(1 for o in out if o[3] == 0), "upright,", sum(1 for o in out if o[3] == 1), "stacks,",
      sum(1 for o in out if o[3] == 2), "lean groups", file=sys.stderr)
