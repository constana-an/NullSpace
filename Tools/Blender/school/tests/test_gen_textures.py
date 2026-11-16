"""Unit tests for procedural texture generator."""

import os
import sys
import tempfile
import unittest
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.abspath(os.path.join(os.path.dirname(__file__), "..")))
import gen_textures


class TestGenTextures(unittest.TestCase):
    """Test procedural textures for existence, determinism, seamlessness, and art-style metrics."""

    @classmethod
    def setUpClass(cls):
        cls.td1 = tempfile.TemporaryDirectory()
        cls.td2 = tempfile.TemporaryDirectory()
        cls.out1 = cls.td1.name
        cls.out2 = cls.td2.name
        gen_textures.generate_all(cls.out1, size=256)
        gen_textures.generate_all(cls.out2, size=256)
        cls.texture_names = [
            "TEX_School_Terrazzo.png",
            "TEX_School_Plaster.png",
            "TEX_School_DadoPaint.png",
            "TEX_School_FacadeTile.png",
            "TEX_School_Ceiling.png",
            "TEX_School_DeskWood.png",
            "TEX_School_Blackboard.png",
        ]

    @classmethod
    def tearDownClass(cls):
        cls.td1.cleanup()
        cls.td2.cleanup()

    def test_01_files_exist_and_format(self):
        """1. File exists, is RGB, size is 256 x 256 for all textures and sheet.png exists."""
        for name in self.texture_names:
            p = os.path.join(self.out1, name)
            self.assertTrue(os.path.isfile(p), f"{name} does not exist")
            with Image.open(p) as img:
                self.assertEqual(img.mode, "RGB", f"{name} mode is {img.mode}, expected RGB")
                self.assertEqual(img.size, (256, 256), f"{name} size is {img.size}, expected (256, 256)")
        sheet_p = os.path.join(self.out1, "sheet.png")
        self.assertTrue(os.path.isfile(sheet_p), "sheet.png does not exist")
        with Image.open(sheet_p) as sheet_img:
            self.assertEqual(sheet_img.mode, "RGB", f"sheet.png mode is {sheet_img.mode}, expected RGB")

    def test_02_determinism(self):
        """2. Determinism: generating twice gives byte-identical files."""
        all_files = self.texture_names + ["sheet.png"]
        for name in all_files:
            p1 = os.path.join(self.out1, name)
            p2 = os.path.join(self.out2, name)
            with open(p1, "rb") as f1, open(p2, "rb") as f2:
                self.assertEqual(f1.read(), f2.read(), f"{name} is not byte-identical across runs")

    def test_03_seamlessness(self):
        """3. Seamlessness: row/col boundary mean diff <= 1.6 * median interior diff + 1.0."""
        for name in self.texture_names:
            p = os.path.join(self.out1, name)
            with Image.open(p) as img:
                arr = np.asarray(img, dtype=np.float64)

            # Row seamlessness
            diff_rows = np.mean(np.abs(arr[1:, :, :] - arr[:-1, :, :]), axis=(1, 2))
            med_row = np.median(diff_rows)
            bnd_row = np.mean(np.abs(arr[-1, :, :] - arr[0, :, :]))
            thresh_row = 1.6 * med_row + 1.0
            self.assertLessEqual(
                bnd_row,
                thresh_row,
                f"{name} row seam discontinuity: boundary {bnd_row:.3f} > threshold {thresh_row:.3f}",
            )

            # Column seamlessness
            diff_cols = np.mean(np.abs(arr[:, 1:, :] - arr[:, :-1, :]), axis=(0, 2))
            med_col = np.median(diff_cols)
            bnd_col = np.mean(np.abs(arr[:, -1, :] - arr[:, 0, :]))
            thresh_col = 1.6 * med_col + 1.0
            self.assertLessEqual(
                bnd_col,
                thresh_col,
                f"{name} col seam discontinuity: boundary {bnd_col:.3f} > threshold {thresh_col:.3f}",
            )

    def test_04_mean_colours(self):
        """4. Mean colour is within specified tolerances of target colours."""
        # Terrazzo: within 25 of cement base (200, 197, 188)
        arr_t = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_Terrazzo.png")), dtype=np.float64)
        mean_t = np.mean(arr_t, axis=(0, 1))
        diff_t = np.abs(mean_t - np.array([200.0, 197.0, 188.0]))
        self.assertTrue(np.all(diff_t <= 25.0), f"Terrazzo mean colour diff {diff_t} > 25")

        # DadoPaint: mean luminance >= 229 and max |R-G|, |G-B| <= 1
        arr_dado = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_DadoPaint.png")), dtype=np.float64)
        mean_lum_dado = np.mean(arr_dado)
        mean_rgb_dado = np.mean(arr_dado, axis=(0, 1))
        self.assertGreaterEqual(mean_lum_dado, 229.0, f"DadoPaint mean luminance {mean_lum_dado:.2f} < 229")
        self.assertLessEqual(abs(mean_rgb_dado[0] - mean_rgb_dado[1]), 1.0, "DadoPaint |R-G| > 1")
        self.assertLessEqual(abs(mean_rgb_dado[1] - mean_rgb_dado[2]), 1.0, "DadoPaint |G-B| > 1")

        # FacadeTile: mean luminance between 205 and 245
        arr_facade = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_FacadeTile.png")), dtype=np.float64)
        mean_lum_facade = np.mean(arr_facade)
        self.assertTrue(205.0 <= mean_lum_facade <= 245.0, f"FacadeTile mean luminance {mean_lum_facade:.2f} not in [205, 245]")

        # Plaster: within 14 of (236, 233, 224)
        arr_plaster = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_Plaster.png")), dtype=np.float64)
        diff_plaster = np.abs(np.mean(arr_plaster, axis=(0, 1)) - np.array([236.0, 233.0, 224.0]))
        self.assertTrue(np.all(diff_plaster <= 14.0), f"Plaster mean colour diff {diff_plaster} > 14")

        # Ceiling: within 14 of (240, 240, 236)
        arr_ceiling = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_Ceiling.png")), dtype=np.float64)
        diff_ceiling = np.abs(np.mean(arr_ceiling, axis=(0, 1)) - np.array([240.0, 240.0, 236.0]))
        self.assertTrue(np.all(diff_ceiling <= 14.0), f"Ceiling mean colour diff {diff_ceiling} > 14")

        # DeskWood: within 14 of (226, 192, 140), light honey wood
        arr_wood = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_DeskWood.png")), dtype=np.float64)
        diff_wood = np.abs(np.mean(arr_wood, axis=(0, 1)) - np.array([226.0, 192.0, 140.0]))
        self.assertTrue(np.all(diff_wood <= 14.0), f"DeskWood mean colour diff {diff_wood} > 14")

        # Blackboard: within 14 of (40, 62, 50)
        arr_bb = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_Blackboard.png")), dtype=np.float64)
        diff_bb = np.abs(np.mean(arr_bb, axis=(0, 1)) - np.array([40.0, 62.0, 50.0]))
        self.assertTrue(np.all(diff_bb <= 14.0), f"Blackboard mean colour diff {diff_bb} > 14")

    def test_05_terrazzo_chips_fraction(self):
        """5. Terrazzo: fraction of pixels differing from cement base by >30 is between 0.25 and 0.50."""
        arr = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_Terrazzo.png")), dtype=np.float64)
        base = np.array([200.0, 197.0, 188.0])
        diff = np.max(np.abs(arr - base), axis=-1)
        frac = np.mean(diff > 30.0)
        self.assertTrue(0.25 <= frac <= 0.50, f"Terrazzo chip fraction {frac:.4f} not in [0.25, 0.50]")

    def test_06_plaster_luminance_std(self):
        """6. Plaster: luminance standard deviation < 0.025 * 255 (6.375)."""
        arr = np.asarray(Image.open(os.path.join(self.out1, "TEX_School_Plaster.png")), dtype=np.float64)
        lum = 0.299 * arr[:, :, 0] + 0.587 * arr[:, :, 1] + 0.114 * arr[:, :, 2]
        lum_std = np.std(lum)
        limit = 0.025 * 255.0
        self.assertLess(lum_std, limit, f"Plaster luminance std {lum_std:.4f} >= limit {limit:.4f}")


if __name__ == "__main__":
    unittest.main()
