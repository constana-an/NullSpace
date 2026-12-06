# NULL SPACE · Steam Library kit

| Use | File | Notes |
|---|---|---|
| Library Capsule | LibraryCapsule/NULL_SPACE_LibraryCapsule_600x900.png | A portrait composition for the library, not a stretched storefront crop. |
| Library Header | Header/NULL_SPACE_Library_Header_920x430.png | Same approved art direction as the selected Store Header. |
| Library Hero | Hero/NULL_SPACE_Library_Hero_3840x1240.png | Text-free; door perimeter projects inside the 860×380 safe frame. |
| Library Logo | Logo/NULL_SPACE_Library_Logo_1280x146.png | Original title glyphs on alpha. Lower-left placement suggested. |

[Valve’s Steam Library asset requirements](https://partner.steamgames.com/doc/store/assets/libraryassets) checked 2026-12-04. The review images illustrate the safe crop and layered logo. They are not upload assets. No uploads were made. The illustrations are not gameplay screenshots.

The Hero and portrait Cycles sources pack their matching hall-image pass. The logo Blender file keeps the original glyph mesh. The header source remains one directory above at FormatVariants/Header. Render from background Blender using --python-exit-code 7 -P render_library_art.py -- <new output directory> <Hero|LibraryCapsule>. Render the transparent logo with --python-exit-code 7 -P render_library_logo.py -- <path to selected storefront Vertical .blend> <new Logo directory>.
