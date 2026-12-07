# Application branding

Place the supplied original `ProWrestlingRevolution.ico` and `Border.webp` in this directory, along with `Border.png`, a lossless PNG conversion of the WebP that preserves alpha transparency.

The project automatically embeds the ICO as its executable icon and WPF window icon, and the PNG as the shared frame. No extra image package is required. The original WebP is retained as the editable source and is not loaded directly by WPF.

The frame is displayed at its original logical dimensions (1672 × 941). All screens share the centered 1500 × 750 interface canvas. The frame scales uniformly with the window and cannot intercept clicks. Native Windows title bar controls remain available.

The files are optional during development so that a clone without the branding binaries still compiles. To complete branding, commit the supplied assets in this directory and rebuild. Do not substitute a generated logo or border.
