"""python3 -m unittest discover -s Tools/Visual12 -p test_ice_calibrate.py"""
from pathlib import Path
import tempfile
import unittest

import numpy as np

from ice_calibrate import L, T, check_mask, grid, md, outside, peak_masks, rim_trace, strafe_pixels


class CalibrationTests(unittest.TestCase):
    def test_mask_must_match_player_log(self):
        control = "rc=0 secs=28 args=-tourShots glaze.json -aa smaa-high"
        both = control + " -iceDiag 0xc00"
        applied = "[IceDiag] mask=3072 (0xC00)"
        check_mask(control, "")
        check_mask(control + " -iceDiag 0", "")
        check_mask(both, applied)
        for meta, log in ((both, ""), (control, applied), (both, "[IceDiag] mask=2048 (0x800)"),
                          (both, "[IceDiag] ignoring"), (both + " -iceDiag 0", applied)):
            with self.assertRaises(ValueError):
                check_mask(meta, log)

    def test_exact_area_edge_and_flash(self):
        # A static horizontal edge between pixel rows. Each half-pixel translation
        # leaves one row with exactly half coverage. No changes in illumination.
        x, y, keep = grid()
        mid = np.full((1080, 1920), 40, np.uint8)
        mid[500:] = 200
        prev, nxt = mid.copy(), mid.copy()
        prev[499] = nxt[500] = 120
        mid[450, 400:402] = [61, 60]
        mid[560, 400:402] = [179, 180]
        mid[540, 960] = 0  # reticle
        maps = [(x, y - .5), (x, y + .5)]
        bright, dark = peak_masks(prev, mid, nxt, *maps, keep)
        self.assertTrue(dark[499-T].all() and bright[500-T].all())
        strong = outside(prev, mid, nxt, maps, bright, dark)
        self.assertEqual(np.count_nonzero(strong), 2)
        self.assertTrue(strong[450-T, 400-L] and strong[560-T, 400-L])

    def test_rim_area_tracks_subpixel_shift(self):
        image = np.zeros((1080, 1920), np.uint8)
        y, x = np.mgrid[460:520, 1400:1710]
        reference = 481.65 + (x - 1400) * .03137
        for shift in (-.4, 0, .4):
            coverage = np.clip(y + .5 - (reference + shift), 0, 1)
            image[460:520, 1400:1710] = np.rint(40 + 140 * coverage)
            error, contrast = rim_trace(image, "still", 0)
            self.assertEqual(contrast, 140)
            np.testing.assert_allclose(error, shift, atol=.004)

    def test_near_rim_keeps_screen_direction_and_rejects_wrong_polarity(self):
        image = np.zeros((1080, 1920), np.uint8)
        y, x = np.mgrid[635:680, 1400:1710]
        reference = 651.25 + (x - 1410) * .04412
        for shift in (-.4, 0, .4):
            coverage = np.clip(reference + shift - y + .5, 0, 1)
            image[635:680, 1400:1710] = np.rint(40 + 140 * coverage)
            error, contrast = rim_trace(image, "still", 0, near=True)
            self.assertEqual(contrast, 140)
            np.testing.assert_allclose(error, shift, atol=.004)
            self.assertLess(rim_trace(255 - image, "still", 0, near=True)[1], 60)

    def test_translation(self):
        # Rightward camera shift moves the scene left, more at the near edge.
        far, near = strafe_pixels(np.array([470., 655.]), .273)
        self.assertAlmostEqual(far, 56, delta=1)
        self.assertAlmostEqual(near, 82, delta=1)

    def test_control_rejected_as_pan(self):
        with tempfile.TemporaryDirectory() as tmp:
            folder = Path(tmp) / "glaze"
            folder.mkdir()
            (folder / "still.png").touch()
            with self.assertRaisesRegex(ValueError, "wrong motion model"):
                md.locate(folder, [], md.ROUTES["glaze"][1])


if __name__ == "__main__":
    unittest.main()
