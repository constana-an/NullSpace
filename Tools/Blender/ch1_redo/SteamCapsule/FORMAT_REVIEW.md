# NULL SPACE storefront capsule formats — offline review

Reference composition: Direction B (steel-blue tool shed in the dusk courtyard, warm oversized hall behind its portal). Header, Small and Vertical variants are rendered with their own camera framing, correctly matched portal plate and logo placement rather than stretching the main image.

| Format | Exact image | Review emphasis |
| --- | --- | --- |
| Main | 1232 × 706 | Reference concept; existing Direction B render. |
| Header | 920 × 430 | Leave enough space for the portal geometry and title. |
| Small | 462 × 174 | Two clear title lines; check at 120 px wide. |
| Vertical | 748 × 896 | Show the full portal threshold without narrowing the wordmark or pushing it into the building. |

Reference: [Steamworks Store Graphical Assets](https://partner.steamgames.com/doc/store/assets/standard). Use game logo and artwork only. Illustration renders are not gameplay screenshots and have not been uploaded. Steam's store screenshot requirement is separate; use actual gameplay captures for that.

**Selected local files:** DirectionB/ (Main) and FormatVariants/{Small,Header,Vertical}/. The selected Header variant leaves the whole threshold visible; Header_Initial/ stores the more tightly cropped alternate. Each selectable .blend packs its matching door-view EXR and uses a relative PNG output path. Reproduction script: FormatVariants/render_capsule_formats.py; invoke in background with arguments -- <new output folder> <Header|Small|Vertical>.
