# Certificate assets

- `saso-logo.svg` – official SASO logo (source).
- `saso-logo.png` – the same logo rendered at 4x (1150 × 320 px, transparent background). The result certificate
  draws this file at the top right of its header; the build copies it to the output folder.

The PDF library (SkiaSharp) cannot read SVG, so after changing the SVG, re-render the PNG, e.g. with headless Edge:
`msedge --headless=new --default-background-color=00000000 --window-size=1150,320 --screenshot=saso-logo.png logo.html`
(where `logo.html` holds the SVG scaled to 1150 × 320). Without the PNG the header is drawn without a logo.
