# SPT_Launcher (v2)

*[Читать на русском](./README.md)*

An Avalonia launcher with the features of SPT_Launcher.exe: multiple servers, profiles
(login / create / delete / wipe / copy ID / statistics), mod pages,
auto-connect, advanced settings, diagnostics, tray icon, protection against a second instance.

## Build (Windows, requires .NET 9 SDK)

    dotnet publish -c Release -o out

Native libraries are embedded into the exe, so you can move just one file. Put the resulting `SPT_Launcher.exe` into `SPT_Runtime` next to `SPT.Server.exe`
(or into the game's root folder). Settings are stored in `SPT_Launcher.json` next to the exe.

## SPT Build
**Settings → Game → SPT Build**: parameters from the original launchers.
- `SPT 4.1.6 (21225a2)` — client mod `BepInEx\plugins\spt\spt-core.dll` (default);
- `SP-Tushonka 5.0.0` — `BepInEx\plugins\sptushonka\SPTushonka.Core.dll`.
The mod search path and the "Edition" label on the main screen depend on this choice.

## Main screen
Layout matches the BSG launcher: three banners (EFT → escapefromtarkov.com, SP-MOD → sp-mod.com, profile → profile selection),
the EFT logo, "Change theme" and "Settings", a "Game version / Edition / Server" panel and a "Play" button.
Player info is shown by clicking the avatar in the top right. The "Edition" label is stored in `SPT_Launcher.json` (`EditionText`).

## Look and feel
The design mirrors the Battlestate launcher (the palette was lifted from a screenshot). The logo and icon live in `assets/`
(`logo.png`, `icon.png`, `app.ico`) and are embedded into the exe. The background can be changed in **Settings → Background**
(your own picture + darkening, with a reset button). The window has a fixed size of 1426×757;
a background image is only accepted at exactly **1198×757 px** (the window minus the 228 px left sidebar). "Mod pages" open the server's address in a browser.

## Biohazard: offset from the steel frame
The logo and the "Servers" / "Profiles" entries on the left panel are shifted inward from the decorative steel frame `sidebar_steel.jpg`
(`AppTheme.SidebarPadLeft/Top/Bottom`), so they don't sit on the rivets or the edge.

## Biohazard theme
A toxic-green theme: background from `Biohazard_background.jpg`, a steel plate on the left (`background_steel.jpg`), logos and banners
`*_bio`. Hovering over green elements makes evaporating green smoke rise from them; clicking produces a splash and spatter,
and drops of slime occasionally fall from the header line (`src/UI/BioOverlay.cs`).

## Terragroup theme
A light theme in the style of the TerraGroup corporation from Escape from Tarkov (background and logos from supplied images). The launcher buttons are
"network" nodes: glowing lines with moving particles stretch between them; hovering makes a button's connections flash,
a card appears next to it, and clicking a node sends out a pulse. Enabled from **Settings → Interface theme** or via the "Change theme" button.

## Black Division theme
A static soldier on a black background (materials provided by the user), from which you can switch to your own picture
(**Settings → Background**, same as for any theme). Hovering the mouse over the soldier's silhouette makes dark smoke
rise and disperse behind him (`src/UI/SmokeOverlay.cs`) — not literally "behind his back" in a pixel-perfect sense
(the soldier is part of the flat background image), but as soft puffs around the exposed parts of the figure (head, legs),
the same way it already worked for the green vapor in Biohazard. Hovering over any launcher button makes a blue glow
light up around it (reuses `HoverGlow`, already proven on the "Play" button). The "Play"
button is a separate metal plate with the word PLAY/ИГРАТЬ (changes with the interface language), rather than a
standard gradient. In the bottom left there's the Black Division emblem, with its own "Servers"/"Profiles" icons and tab text.

## Themes
**Settings → Interface → Interface theme**: Standard, Orange, Blue, Black, White. The theme changes instantly,
and the default background is recolored to match it (a custom background from settings takes priority).

## Sounds
`queue_ready.wav` — plays when "Play" is clicked, `volume_check.wav` — plays when hovering over other buttons (Windows).
Volume for each: **Settings → Sounds** (0 = off).

## Cyrillic in the server log (fixing "garbled text")
The launcher now explicitly reads the output of `SPT.Server.exe` as UTF-8 (`StandardOutputEncoding`) instead of using the default console
encoding — otherwise Russian text turned into "garbled characters" on the "Server" page. In system console mode
the launcher itself switches its code page to UTF-8 (`chcp 65001`) before starting the server, for the same reason.

## "Server" tab
A new button at the top next to "Extensions". The mode is set in **Settings → Server window**:
- "Page in launcher" (default) — a live log of `SPT.Server.exe` styled to match the current theme;
- "System console" — a regular Windows console window; the launcher does not draw it or intercept its output,
  so in this mode the tab only shows a hint. Switching modes takes effect the next time the server starts.

## External program (e.g. Phoenix-DRX)
**Settings → External program**: path to the .exe, arguments, and launch mode (via button / on launcher startup /
before the game starts). If no path is set, the launcher looks for `phoenix-drx.exe` next to itself or in the `tools` folder.
When the program is found, its tab appears at the top.

## Black Division theme — polish to match the reference image (2.8.0)
A full rework of the theme based on the supplied reference screenshot:
- **Border around the entire window perimeter** (`FrameFx`) — a tiled steel frame on all four
  sides (`frame_bd_top/bottom/left/right.jpg`), not just top/bottom as before.
- **Compact sidebar** (`CompactSidebar`) — instead of wide rows with labels on the left, there are now square
  icon tiles (64×64) with a blue border on the selected one and on hover, as in the reference; the label is shown
  as a tooltip on hover.
- **The soldier is now a separate persistent layer**, rather than part of the background image: `bd_soldier.png` sits on top of the background
  on every launcher page (Game/Info/Server/Settings/Profiles) and doesn't disappear if you change the background in
  settings — the background (`bg_blackdivision.jpg`) is now "clean", without the soldier.
- **Black smoke** behind the soldier on hover: previously the particles flew out from three edges of a rectangle and
  visually formed the letter "П" — rewritten to emit evenly across the area of a soft ellipse around the
  figure, with no hint of rectangular edges.
- **Blue glow on all buttons and banners** (`GlowAllButtons`): added to the "Games" banners, the top
  tabs (Game/Info/Extensions/Server) and the square sidebar icons — previously the glow was only on
  some elements.
- The tab labels are kept as-is (ИГРА/ИНФО/РАСШИРЕНИЯ/СЕРВЕР), but for the Black Division theme they got a
  metallic engraved style (`MetalLabels` — a silvery gradient + shadow), as requested.
- The right column on the "Game" page now looks like the reference: one large banner on top
  ("UNTAR CONTROL") and two small square ones below ("SP MOD" and a photo of soldiers), instead of a row of three identical ones.
- Fixed a jittering letter "Р" on the "PLAY" button on hover — Fluent by default animates
  button properties on hover/press, which was jittering the text on the metal plate; the animation is disabled.
- The picture on the "Info" page has been replaced with the supplied one.

## Black Division 2.8.1 — frame, title, sidebar labels
- **The perimeter frame was thickened** (30px → 46px) and got a dark inner "seam" (a soft shadow at the
  junction with the background): previously the thin strip visually got lost against the dark background and it looked as if the background
  was "spilling out" past the frame. Now the border reads unambiguously, and the background is fully inside it.
- A large title **"BLACK DIVISION ESCAPE FROM TARKOV"** was added (engraved font with a slight
  worn effect) above the "UNTAR CONTROL" banner — previously this block didn't exist at all.
- The right column (title + banners + panel + "Play") has been shifted so nothing goes under
  the new, thicker frame.
- The square sidebar icons now have a label next to them ("Servers", "Profiles"), instead of bare icons with no text.

## Black Division 2.9.0 — the user's own frame, no distortion
A complete overhaul based on the exact frame file supplied by the user, with the soldier already built in:
- **The frame + soldier are now ONE user-supplied image** (`frame_bd_soldier.png`), used as-is,
  without stretching individual strips (which previously caused the bolt distortions) — only `Stretch.None` at
  its actual size. The transparent middle was obtained by replacing pure white with alpha=0 (without affecting
  the soldier himself — the replaced area strictly starts to the right of his silhouette, verified pixel by pixel).
- The soldier is **no longer a separate layer** — he's part of the frame, in exactly the size and pose the
  user sent, without scaling.
- The **supplied logo** "BLACK DIVISION ESCAPE FROM TARKOV" is used instead of the generated one.
- The title/banners/panel/"Play"/"Change theme"/"Settings" have been shifted into a narrow column **to the right
  of the armed soldier's silhouette** (in the supplied figure, the arm holding the weapon extends far to the right — measured
  pixel by pixel, so nothing overlaps the banners or gets clipped by the frame itself).
- **The smoke is now behind the soldier**: the smoke layer sits below the frame+soldier image and above the background — only visible
  in the transparent areas, as if coming from behind him rather than on top of him. The color is black (it used to be smoke grenades
  specifically with black smoke), not gray.
- Nothing gets clipped — neither the frame nor the buttons: both the frame and the whole right block are fitted
  to sit entirely within the frame's transparent area.

## v2.9.1 — likely cause of the "jagged" tabs and clipped button + diagnostics
After 2.9.0, on a real build, two discrepancies with the mockup remained: large, uneven gaps between the
tab labels (ИГРА/ИНФО/РАСШИРЕНИЯ/СЕРВЕР) and a "PLAY" button clipped at the right edge. A check of the
layout code (tab grid, page canvas width, button coordinates) showed no errors — the numbers check out, and both the tabs and
the button should fit with room to spare. The likely real cause was found:
- **`app.manifest` had no DPI-awareness declared at all.** Without it, Windows treats the application as
  DPI-unaware and stretches the already-rendered window itself via bitmap scaling to match the screen's scale
  (125%/150%/175% — common on modern monitors). A stretched window stops matching the
  actual physical pixels: text gets rendered separately from everything else and "smears", and
  elements near the window edge get clipped because the stretched image doesn't line up with the window's real boundary — this
  alone plausibly explains BOTH symptoms at once, and has nothing to do with the layout code.
  **Fixed**: a `Per-Monitor-V2` DPI-awareness block was added to `app.manifest` — Windows no longer
  stretches the window itself, and Avalonia computes the scale and draws using real pixels.
- Removed an accidentally duplicated line `HoverGlow.Attach(cell, ...)` in `AddTab` (harmless but redundant).
- **A temporary diagnostic line was added**, small green text in the top-left corner of the window:
  screen scale, the declared and actual window size, the actual width of the tab grid and the
  page canvas. If the problem remains after this update — please send a screenshot that includes
  this line: it will immediately show whether it's the scaling or something else, without further guessing.

## v2.9.2 — the frame was rendered smaller than intended (a "frame within a frame" effect)
`_bdFrame` was rendered via `Stretch.None` without an explicit Width/Height — meaning "one file pixel =
one logical pixel", which is only true on a monitor at 100% scale. After the DPI-awareness fix in
2.9.1, Avalonia started honestly applying the monitor's actual scale (125%/150%/...), and the same file in "live"
pixels physically became smaller than our calculated 1168×652 — hence the empty black field on the left and the sense
of a "frame within a frame" (a small image with a frame floating inside a large empty page canvas).
**Fixed**: `_bdFrame` now has `Width=1168, Height=652` and `Stretch.Uniform` explicitly set — so the
image size is now always exactly 1168×652 logical pixels, regardless of the monitor's scale, as it
was when the safe column for banners/button was originally calculated.

## v2.9.3 — the frame now covers the ENTIRE window, not just the game page (a "frame within a frame")
The main rework, based on a new reference image: the reference shows that the metal frame with rivets is not
a decoration of one game page, but a frame for the **entire launcher**, and inside the user-supplied
file (`frame_bd_soldier.png`, 2752×1536) there is **already** a separate opaque panel on the left — exactly
where the "Servers"/"Profiles" sidebar buttons should sit. Previously the frame was fitted only to the game
canvas (below the sidebar, under the header), so this panel ended up in the wrong place — hanging in the middle
of the content as an empty dark field, and the frame itself looked like "a small picture inside the window".
- **The frame has been moved to the level of the whole window** (rather than only the "right" part after the sidebar): fitted without
  distortion to the window's height (`scale = 757/1536 ≈ 0.493` → 1356×757, from `Assets.BdFrameScale`), anchored at the top-left
  corner of the window (0,0); the file itself is used **without any processing** — exactly what
  the user sent, 1:1, without cropping or recoloring white to transparency (the alpha channel there is already correct).
- **The Black Division sidebar got wider** (264px instead of the usual 228 — `Assets.SidebarWidthBD`) —
  just enough so the "panel → transparent zone" boundary in the supplied file lines up with the right edge
  of the sidebar. The sidebar background for this theme has been made transparent, so the metal panel from the
  frame itself is visible, rather than a flat theme color on top of it.
- The game canvas (banners/"Play" button) for Black Division correspondingly also got narrower (1162×652 instead
  of 1198×652), and the safe column to the right of the soldier was recalculated based on new measurements (the armed soldier now
  reliably reaches up to x≈485 from the start of the canvas — measured pixel by pixel, not by eye).
- The content background image and the smoke were moved to the window-wide level (they used to be part of the "right"
  section) — otherwise, after moving the frame, they would end up ABOVE the frame in z-order and simply paint over it. For
  the other themes this changes nothing — their sidebar remains fully opaque and is still drawn over
  this layer as before.
- The smoke hover zone was shifted so it doesn't block clicks on the "GAME/INFO/..." tabs in the header.

## v2.9.4 — a third supplied frame (sized almost to the window itself) + small banners/button used as-is
The user sent a new version of the frame (`1420×756`, almost snug against the 1426×757 window) and banners/button
"Play" noticeably smaller, their "native" size — with an explicit request to use them as-is, without stretching.
- **The new frame is used 1:1, without scaling** (`Stretch.None`, `Assets.BdFrameW/H`), with an offset
  (3,1) for centering — previously it was fitted to the window's height with slight scaling; now this is no longer
  needed since the file is already made almost exactly to the window's size. Verified pixel by pixel (the alpha channel is already
  correct, no processing required): sidebar panel → transparent zone at x=277, the right interior edge —
  at x=1363, top/bottom of the interior — y=60/691.
- **The Black Division side bar is now 277px** (was 264) — exactly matching the new panel boundary in the file.
- **The banners (`banner_bd_eft.jpg` 296×166, `banner_bd_spmod.jpg`/`banner_bd_profile.jpg` 141×141) and the
  "Play" button (`play_ru.jpg`/`play_en.jpg` 190×105)** — replaced with the supplied files and now used at
  their native size, without upscaling or cropping.
- The tab labels "ИГРА/ИНФО/РАСШИРЕНИЯ/СЕРВЕР" have been shifted down — below the top strip of rivets on the frame, rather than
  centered in the header (previously they partially overlapped the rivets).
- The player nickname/avatar block in the header has been shifted left — so it doesn't draw over the right-side
  strip of rivets.
- The shield-logo in the sidebar is still centered horizontally (the code already did this) — it's just that previously
  the bar itself was the wrong width, which made the centering look off; it should correct itself along with
  the bar's width.

## v2.9.5 — title and banners raised closer to the top, as in the reference
Compared a screenshot of the real v2.9.4 build with the reference (`obrazes_BD_2l.jpg`), bringing both to the same scale of
the window width (1426px), and measured pixel by pixel: in the reference, the title "BLACK DIVISION ESCAPE FROM TARKOV"
starts almost at the very top of the window — level with the tabs and the player icon in the header, not noticeably lower with
a large gap, as it was before. The banners/squares are correspondingly also raised, flush against each other.
- The title has been raised and slightly enlarged (330px wide instead of 280) — it now starts ABOVE the page
  canvas itself (a negative Y), in the header zone — a `Canvas` doesn't clip its children by default, so this is
  safe; the slight overlap with the header zone there matches the reference itself (in it, the title and the player
  icon in the header are also partly at the same height).
- The "UNTAR CONTROL" banner and the "SP MOD"/profile squares were raised following the title, with the same small
  spacing between them as before.
- The version/edition/server panel and the "Play" button are left in their previous place at the bottom — the reference has
  no such panel at all (probably it just didn't make it into the promotional shot), but this is working launcher information
  that can't be removed; its position near the bottom of the frame already matches the reference closely.

## v2.9.6 — the whole right-hand block repositioned to match the reference's pixels
Last time (v2.9.5), the title/banners were raised, but their X coordinate (`BdX=460`) stayed
the old one — it had been picked "by eye" before it became clear that in the reference, the whole block
(title, banners, panel, "Play" button) sits in a separate column pushed against the RIGHT edge
of the frame, rather than next to the soldier. Because of this, the placement didn't match the reference, even though the order
of the elements was correct.

Redone from scratch, with precise measurements:
1. The reference `obrazes_BD_2l.jpg` (1440×804) and the real build screenshot were marked up with a grid via PIL/numpy,
   locating the inner (bezel-free) area of the reference: left edge x=277, top y=58, right edge x=1388,
   bottom y=752 (width 1111×694 px).
2. For each element (title, UNTAR banner, SP MOD/profile squares, version panel, "Play"
   button, "Change theme"/"Settings" links, player icon in the header), exact pixel
   bounds were taken from the reference.
3. These coordinates were rescaled to the scale of OUR frame using the formula
   `canvasX = (abs_X_of_reference − 277) × 0.9775`, `canvasY = (abs_Y_of_reference − 58) × 0.9107 − 45`
   (0.9775/0.9107 — the ratio of the interior area of our frame, 1086×632 px, to the interior area
   of the reference), and plugged into `GamePage.cs`/`MainWindow.cs` in place of the old shared constant `BdX=460`.
- The whole right-hand block (title, UNTAR CONTROL, SP MOD/profile, panel, "Play") has been shifted significantly
  to the right — it should sit at the right edge of the frame, not next to the soldier.
- The version/edition/server panel and the "Play" button have been moved up (they were almost at the very bottom of the window) and
  shifted left, so they don't go past the frame's right edge with the row's increased width.
- The player icon (avatar + nickname) in the header has been moved from the window's right edge to the middle of the header — right
  after the "GAME/INFO/..." tabs, as in the reference, instead of being in the corner next to the game title.
- The indent of the tab labels from the left edge has been reduced (26→14px) — in the reference they sit almost flush against
  the frame border.
- Checked with a mockup (overlaying placeholder rectangles on the real frame file, without compiling) — the
  column structure visually matched the reference before building on Windows.

## v2.9.7 — aligned banners/"Play" button, centered the sidebar
Two targeted fixes based on screenshots of the real v2.9.6 build:

1. **The right-hand column.** SP MOD, the profile square, and the "Play" button were each at their own X, picked
   separately — because of this the right edge of the column "wandered" (the UNTAR CONTROL banner ended in one place,
   the squares in another, and the "Play" button in a third). Now all three are tied to the same
   reference column — the edges of the UNTAR CONTROL banner (`escapefromtarkov_bd`): SP MOD and the profile
   square are aligned to its left edge, and the "Play" button — to its right edge. The version/edition/server panel is shifted
   left exactly enough that it doesn't overlap the "Play" button.
2. **Sidebar.** The "Servers"/"Profiles" buttons were pressed against the left edge of the panel (`HorizontalAlignment.Left`
   in `SideBadge`) — this was left over from the regular themes with a narrow (228px) panel, but the Black Division panel is wider
   (277px, to fit the entire supplied frame), leaving a lot of empty space on the left. Fixed:
   - The buttons are now centered (`HorizontalAlignment.Center`) within the panel, like the logo
     "SINGLE PLAYER TARKOV" above them.
   - The `_sidePad` margin (which was previously only on the left, `SidebarPadLeft=54`, with no mirrored margin
     on the right) is now mirrored on the right as well for Black Division — otherwise even with `Center`, the
     calculated center would not be the middle of the panel itself, but the middle of an area narrowed on the left.
   - The shield-logo at the bottom (`_sideBottom`) was already at a symmetric margin (28/28) from the full width
     of the panel — it didn't need to be touched.

## v2.9.8 — new shield-logo image
Replaced `assets/scorpio_badge.png` with the supplied file (150×151, already with an alpha channel). The file was already
registered in `.csproj`, so it was just overwritten — no code changes were needed: the icon was already
centered (`HorizontalAlignment.Center`) at the bottom of the left panel, in `MainWindow.cs`.

## v2.9.9 — fixed the actual sidebar center
The user marked the center themselves with a green line on a real screenshot — and it turned out to be noticeably to the right
of the geometric center of the entire 277-pixel sidebar strip (138px). The reason: the outer ~47px on the left are
the riveted frame (drawn inside the same image, as a decorative edge), not part of the "useful"
area of the panel, and by the user's perception the center is calculated WITHOUT it: the middle of the zone [47..277] = 162px.
The previous fix (v2.9.6, mirroring the `_sidePad` margin evenly left/right) gave exactly the
"wrong" center of 138 — it has been reverted.
- `_sidePad.Margin` and `_sideBottom.Margin` (the shield-logo) for Black Division now use a left
  margin = 47 (the frame's width) and right = 0, instead of an equal margin on both sides — then Center
  alignment for the logo, the "Servers"/"Profiles" buttons, and the shield centers them exactly at the user's
  mark (162px), rather than at the center of the entire strip.
- Checked with a mockup: overlaid a green line at x=162 on top of the actual frame file — the shield landed exactly
  under it.

## v3.0.0 — release build (Black Division theme approved, diagnostics removed)
The Black Division look was confirmed by the user as final (frame covering the whole window, right-column
layout, sidebar centered on the user's mark — see v2.9.3–v2.9.9 above). The temporary layout diagnostics
(`_diag`, the green text in the window's top-left corner and the `Opened`/`LayoutUpdated` handlers that
updated it) have been removed from the build — it was only needed to catch the
DPI bug (see v2.9.1) and to pick the coordinates; now that the layout is confirmed, it has no place in the release.

## v3.0.1 — fixed settings/scrolling (the smoke hotspot was blocking clicks on other pages)
The user reported that on the "Settings" page, the SPT build, game folder, server path,
and interface language could no longer be selected; the "Background" section, sound sliders, and "External program" stopped working,
and the mouse wheel scrolled only "every other time" — and not only in settings. The cause was found in `_bdSmokeHotspot`
(an invisible 452×586 px zone meant to catch the mouse hovering over the soldier's silhouette for the Black
Division smoke, see v2.9.3): it didn't have `IsHitTestVisible = false`, and it sits at the `host` level —
ABOVE `main`, i.e. above ANY page (Settings, Servers, Profiles — not just "Game"). Because of
this, while the Black Division theme is enabled, this rectangle was swallowing clicks and wheel scrolling over
anything underneath it on any page — hence the "every other time" (it depended on whether the cursor
landed in this zone) and "can't be selected" (if the dropdown/slider was inside it).
- The hover zone is now active (visible and clickable) only when the "Game" page is actually open
  (`_tab == "game"`), rather than always while the theme is enabled — it's updated in `Navigate()` on every transition
  between pages, not only when the theme changes.

## v3.1.0 — button effects: wave, glitch, lightning (Settings → Effects)
Three new optional effects layered over all of the launcher's buttons, each toggled independently,
plus a shared color (presets or "match the theme"):
- **Wave** — a soft glow continuously sweeps across all buttons from left to right.
- **Glitch** — a random button momentarily "breaks up" into shifted horizontal bands (once every
  1.6–4.8 seconds, for about 0.2 seconds).
- **Lightning** — a random button momentarily flashes with a branching discharge (once every 2.2–6.2 seconds).

Technically — a new layer `ButtonFxOverlay.cs` on top of the window (like the already-existing `NetworkOverlay`/
`BioOverlay`). It reuses the list of buttons already registered in `NetworkOverlay` (its new
`Anchors` property) — that list is already populated on every page for the "network" between buttons,
so there was no need to separately register the same buttons for the new layer; nothing changed on the pages
themselves. The settings (`Settings.FxWave/FxGlitch/FxLightning/FxColor`) apply instantly, without a
restart — `MainWindow.ApplyButtonFx()` is called both on a theme change and on toggling the switches/
color in settings.

## v3.2.0 — button hover style: pulse / wave / glitch / lightning
Previously, hovering the mouse over a button always simply pulsed with a glow (`HoverGlow`). Now, in
Settings → Effects → "Button hover style" you can choose one of four styles — applied
instantly on the fly, without reattaching handlers:
- **Pulse** — as before, a steady breathing glow.
- **Wave** — the glow shimmers, shifting left and right and back.
- **Glitch** — a steady idle glow that every so often, for a split second, stutters with a short
  jerk of the button itself shifting slightly.
- **Lightning** — a steady idle glow that every so often is interrupted by a sharp bright flash
  (briefly brightening almost to white and flaring up).

Technically everything is still done through `Effect` (DropShadowEffect) and one `RenderTransform`
(TranslateTransform) on the element — no new layers/overlays: only `HoverGlow.cs` was rewritten so
that on each animation tick it reads the current style and plugs in the corresponding offset/blur/opacity.
The glow color is the same `FxColor` from Settings → Effects (color swatches) used by the wave/glitch/
lightning overlay from v3.1.0; if it isn't set, the current theme's accent color is used, as before.

## v3.3.0 — Black Division visuals + "Disable all effects" button + "Mods" tab
- **The logo above the banners** (Black Division) was replaced with the supplied `logo_EFT_BD.png`
  ("BLACK DIVISION — ESCAPE FROM TARKOV" with a scorpion); the proportions in `GamePage.cs` were recalculated to match
  its real aspect ratio (295×160), so it doesn't get squashed when displayed.
- **The shield-logo in the sidebar** (Black Division) raised by ~1 cm (38px): `SidebarPadTop` for the theme
  was reduced from 60 to 22 (`AppTheme.cs`) — this is the shared top margin for the shield/divider/nav
  buttons; it affects only Black Division, other themes untouched.
- **Settings → Effects**: added a "Disable all effects" button — instantly turns off the wave/glitch/
  lightning (`FxWave/FxGlitch/FxLightning`), reverts the hover style to "Pulse", and resets the effects color
  to the theme color; all toggles in the section visually switch to the off state
  (via their `ToggleSwitch`, see the new `out ToggleSwitch` on the private `SettingsPage.Toggle`).
- **Servers → new "Mods" sub-tab** (`ModsPage.cs`): shows server mods separately
  (folders with `package.json` in `user/mods` on a local `SPT.Server.exe`, name/version/author read from
  `package.json`) and client mods (`*.dll` in the game's `BepInEx/plugins` folder), each with an
  on/off toggle. The server list is just addresses (host:port), so the mod
  list is shown only for what is actually installed on this computer (local server via
  `ServerManager.FindExe`, game via `Settings.ResolveGameDir`), not for an arbitrary
  server selected in the list. Enabling/disabling doesn't touch the mod itself: a server mod
  is moved between `user/mods` and a neighboring `user/mods.disabled` (the server only scans
  `user/mods`), and a client mod is renamed `Plugin.dll` ⇆ `Plugin.dll.disabled` (BepInEx only loads
  `*.dll`).

## v3.3.1 — fix: raised the wrong logo + a real global switch for all effects
- **The shield-logo** turns out to be a different one than what was raised in v3.3.0 (the upper `logo_bd.png` near the nav
  buttons): the one meant is the bottom emblem of the Black Division theme (`SidebarBadge = scorpio_badge.png`,
  drawn in `_sideBottom`, anchored to the bottom of the sidebar). Reverted `SidebarPadTop` back to 60,
  and instead increased `SidebarPadBottom` from 36 to 74 (`AppTheme.cs`) — `_sideBottom` hangs from the bottom,
  so increasing the bottom margin raises the emblem by the same ~38px (1cm).
- **"Disable all effects"** wasn't actually about the right thing — it only turned off the wave/glitch/lightning overlay.
  Now it's a real global switch (`Settings.EffectsAllOff`) that turns off literally all
  visual effects of the launcher at once, in any theme:
  - the glow on hover for any button **and banner** (`HoverGlow` — checked in one spot,
    `Attach()`, covering all call sites at once; plus the separate banner-frame glow in `GamePage.Banner`);
  - Black Division smoke (`SmokeOverlay`), Biohazard vapor (`BioOverlay`), the "network" connection
    glow (`NetworkOverlay`) — via `MainWindow.ApplyThemeColors()`;
  - the wave/glitch/lightning (`ButtonFxOverlay`) — via `ApplyButtonFx()`.

  Made as a toggle, not a one-off button: turning it on makes everything go dark instantly, without
  a restart or page change; turning it off brings everything back exactly as it was configured (the settings
  `FxWave/FxGlitch/FxLightning/HoverStyle/FxColor` themselves are not reset while the
  switch is on — the other toggles in the section are simply blocked, so as not to confuse).

## v3.4.0 — the "Server" tab glows red on a log error
While the server is running in hidden mode (not system console), the launcher itself reads its output line by line
(`ServerManager.Append`). Now every line is checked with a simple regex for `error|exception|fatal`
(case-insensitive) — as soon as a match is found, `ServerManager.HasError` becomes `true` and
the **"SERVER"** tab in the header (not "Servers" in the sidebar — specifically the top tab with the log) starts
breathing with a red glow. The glow turns off by itself as soon as the user opens that tab
(`ShowServerLog()` calls `ServerManager.ClearError()`), and it's also reset every time the
server is started anew — an old error from a past session shouldn't glow forever.

Technically, the glow is a separate transparent `Border` behind the tab label (`MainWindow.AddTab` →
`AttachErrorGlow`), rather than `cell.Effect` directly: this same `cell` already uses `Effect` for the usual
hover glow (`HoverGlow`), and if both layers shared the same property they would
constantly overwrite each other. This way, the hover glow and the red warning don't interfere
with each other and can both be lit at the same time. This warning is not turned off by the "Disable all effects" button
(Settings → Effects) — it's not a decorative effect, but an indicator of a real problem.

## v3.4.1 — fix: server crashed with exit code 1 in system console mode
A real bug: when launched in "system console" mode (a separate cmd window, not the hidden mode with
output capture), `SPT.Server.exe` would immediately crash with exit code 1.

The cause — in `ServerManager.EnsureRunningAsync`: the command for `cmd.exe /c` was built via
`ArgumentList`. .NET itself wraps each `ArgumentList` element in its own quotes following the
Win32/CommandLineToArgvW rules and escapes quotes inside as `\"` — but our string already had its own
quotes around the path to `SPT.Server.exe`. In total, one argument ended up with 4 quotes instead
of the 2 that cmd.exe expects. `cmd.exe` has an old documented rule for `/c`: if the rest of the
string after `/c` starts and ends with a quote, but the number of quotes isn't exactly two —
cmd cuts off the first character (the opening quote) and **the last quote in the entire string, wherever it is**,
not necessarily the last character. Because of this, the tail of the exe path was cut off, turning the path into
something like `\D:\...\SPT.Server.exe\` (with an extra trailing backslash instead of a
closing quote) — such a "path" couldn't be found, cmd.exe immediately exited with code 1, and the launcher showed
"Server crashed on startup".

Fix: the command string is now built manually and put into `Arguments` (a plain string), rather than
`ArgumentList` — then .NET doesn't touch it or add its own quotes on top of ours, and cmd.exe
ends up with exactly one pair of quotes where it's needed (around the path to the exe). The hidden console
mode (`RedirectStandardOutput`, without `cmd.exe`) never had this problem in the first place, which is why the bug
went unnoticed earlier — it only affected "system console" mode.

## v3.4.2 — the log window on the "Server" tab was overlapping the frame (Black Division)
The "Server" page (`ServerLogPage.cs`) drew the log card at the full width of `_content`, which is
wider than the safe zone inside the Black Division frame — further to the right, the frame itself has a
decorative opaque strip with rivets drawn on it (see `obrazes_BD_2l.jpg`/`frame_bd_soldier.png`,
the right interior edge at x≈1360 + the frame's offset). The card was going under this strip.

Added named constants in `Assets.cs` for this boundary (`BdFrameInnerRightX`,
`ContentSafeWidthBD`) and limited the width of the log card to them for the Black Division theme — the card became
narrower exactly enough not to reach the decorative strip. Other themes (without a frame) are untouched.

## v3.4.3 — fix: the error detector on the "Server" tab didn't see Russian messages
The user caught a real error (a mod incompatible with the SPT version, the server writes "Ошибки были
обнаружены в модах, МОДЫ НЕ БУДУТ ЗАГРУЖЕНЫ" / "Errors were found in mods, MODS WILL NOT BE LOADED"), but the "SERVER" tab
did not light up red. The cause — `ServerManager.ErrorLine` (v3.4.0) only looked for the English `error`/`exception`/`fatal`,
while the SPT server writes some of its messages in Russian, and the word "ошибки" ("errors") didn't match the pattern. Added the Russian
roots `ошибк`/`исключени`/`критическ` (ignoring word endings and case) — it now catches such lines too.

## v3.4.4 — "SERVER" red highlight: by ANSI red color + fixed rendering
Two fixes at once:
- **The trigger was changed to color, not only words.** The user specifically asked for this: "it would light up
  if there are lines in red". The SPT server itself colors error lines with an ANSI code (`\x1b[31m`/
  `\x1b[91m`) — this is visible in its own console window. `ServerManager.ErrorLine` now primarily
  looks for this code (language-independent), while the keywords `error/ошибк/...` are kept as a
  fallback in case the color somehow doesn't make it through the output capture uncolored.
- **The glow itself wasn't visible.** The effect (`DropShadowEffect`) was hanging on a separate empty transparent
  `Border` — but there was nothing to cast a shadow from; Avalonia draws a shadow from the already-rendered pixels
  of an element, not "out of thin air". Moved the effect onto the `holder` itself (the frame with the tab text) — it
  has real pixels of the letters "СЕРВЕР" ("SERVER"), and the red glow lights up around them. `cell.Effect`
  (the usual hover glow, HoverGlow) isn't used here, so the effects don't interfere with
  each other and can both be lit at the same time.

## v3.4.5
The "Play" button on the main screen: while the game is running — it shows "Launched"/"Запущено" (images
`launched_ru.jpg`/`launched_en.jpg`, supplied by the user, 190×105 — the same size as
`play_ru.jpg`/`play_en.jpg`, for themes with `PlayPlate`; for regular themes just the button text changes) and
becomes disabled (`IsEnabled = false`, normal cursor, 0.6 opacity) — a second launch of the
client while the first one hasn't closed yet is impossible. It returns to its original state by itself as soon as
the game process exits — without having to leave and re-enter the "Game" tab.

Technically: `MainWindow._gameRunning` (previously set/cleared directly in `StartGameAsync`) is now wrapped in
`SetGameRunning(bool)`, which also now raises a new public event
`MainWindow.GameRunningChanged` (plus a `GameRunning` getter). `GamePage` subscribes to this event
for the lifetime of the button (unsubscribing in `DetachedFromVisualTree`, as with other live indicators in
the project) and calls `UpdatePlayVisual()`, which switches the image/text/`IsEnabled`.

## v3.4.6
Black Division: previously, content only overlapped the frame's right decorative strip (rivets) on the
server log page — that was fixed separately (`Assets.ContentSafeWidthBD`, v3.4.2). The user showed that the same
thing happens on the "Mods" page (toggles flush against the rivets) — and, by request, on
"literally every window", not just that one. Fixing each page individually
(there are already 6: Servers, Mods, Settings, Profiles, Profile, Server log) made no sense — instead
the constraint was moved onto the shared page container `MainWindow._content` itself: for themes with `FrameFx`
(Black Division) it's now aligned to the left edge and clipped to the width `Assets.ContentSafeWidthBD`
(`ApplyThemeColors`), while regular themes still stretch across the whole window. Any page inside a
`ScrollViewer` (which is how all of them are built, except "Game") automatically stays within the safe zone, including
future ones. "Game" is unaffected by this change — it has its own fixed-width `Canvas` with
manually fitted element coordinates already; an explicit `Canvas` size isn't constrained by the parent `MaxWidth`.

## v3.4.7
The same thing as in v3.4.6, but vertically: for Black Division, long pages (for example, "Settings",
when scrolled all the way to the bottom) went under the BOTTOM decorative rivet strip of the frame, symmetric to
the right one. Added `Assets.ContentSafeHeightBD` (105 — header height, up to 691 — the bottom interior edge
of the frame, the same numbers already visually verified on the smoke hover zone `_bdSmokeHotspot`), and it's applied
just like the width was last time, to the shared page container `_content` (`VerticalAlignment.Top` +
`MaxHeight`) in `ApplyThemeColors` — one change for all pages at once, rather than individually.

## v3.5.0
A new "Game settings" page (a button next to "Change theme"/"Settings" on the main screen) —
edits directly the files that EFT itself writes when saving from its own settings menu:
`user\sptSettings\{Graphics,Sound,PostFx,Game,Control}.ini` (the .ini extension, but plain
JSON inside; the path was confirmed by the user on their installation — `SPT-5.0-BE\SPT_Runtime\user\sptSettings`).

The approach is deliberately generic rather than "hardcoded to specific fields": these files have dozens of settings
(DLSS/FSR upscalers, render post-effects, etc.), some of them string enums whose exact
valid values differ across EFT builds and may simply be unknown to me. So instead
of guessing specific choices, `GameSettingsPage` parses each file as JSON
(`System.Text.Json.Nodes.JsonObject`) and for every TOP-level field that is a simple
value (bool/number/string — not a nested object/array), draws a toggle/number
field/text field with its current value; changing it updates only that field, and the rest of the JSON
(including nested structures — e.g. `axisBindings` with key bindings in Control.ini, or
`Stored`/`DisplaySettings` with screen resolution in Graphics.ini) is written back unchanged.
The `Version` field (the file's internal schema number) is explicitly excluded from editing — it must not be touched. A full
key-binding editor is a separate, more complex feature, not part of this pass
(nested arrays are simply not shown).

Saving happens immediately on field change (like the rest of the launcher's settings), with a success toast;
before the first edit of each file, a backup is created next to it (`<file>.ini.bak`), if one doesn't already exist.
If the file doesn't exist (the game has never saved settings) — the section shows a hint to run the game
once and save something in its menu.

The button was added as a third one in a row with "Change theme"/"Settings" on the "Game" screen — there wasn't
room for a second row there in terms of height (the frame's bottom decorative strip for Black Division starts right
below the existing row, see v3.4.7), but there is plenty of room horizontally (the row itself isn't
pressed against the width of the narrow 300px panel, and below it there's open canvas up to the safe right edge).

## v3.5.1
The user's question: "Game settings" (v3.5.0) showed "file not found" for as long as the game hadn't
saved its sptSettings files even once — meaning the page was useless before the first launch,
even though someone might want to configure everything in advance, without having launched the game yet.

Fix: the launcher now has built-in templates for all five files (`assets/default_game_settings/*.ini`,
EmbeddedResource with `LogicalName` `gs_Game.ini`/`gs_Graphics.ini`/`gs_Sound.ini`/`gs_PostFx.ini`/
`gs_Control.ini`, read through a new `Assets.GetText`) — valid JSON in exactly the format
the game already knows how to read and write (this is a real file from the testing user's machine, not
invented from scratch — a guaranteed working structure, unlike trying to guess it from nothing).
If the file doesn't exist — the section, instead of a list of fields, shows a "Create template" button: it copies
the built-in template to `user\sptSettings\`, after which the page immediately shows the normal editor.
The next time settings are saved in the game itself, it will, as usual, overwrite the file with its own
values — the template only exists to have something to edit and start from before that point.

## v3.5.2
The user asked why everything in "Game settings" was in English — field names were drawn as-is from the
JSON keys (`VSync`, `ShadowsQuality`, `GameFramerate`...), without translation. This was
intentional: we don't know for certain the VALID VALUES of many string fields (for example, what exactly can
`CloudsQuality` or `AntiAliasing` be) and didn't want to guess — but the NAMES of the
fields themselves are ordinary terms from EFT's graphics/sound/control menus, and those can be translated confidently.
Added a `GameSettingsPage.KnownFields` dictionary (~70 fields across all five files, ru/en) — labels
are now shown in the launcher's language; the values of string fields (the options themselves) still aren't translated or
validated. For a field that's not in the dictionary (for example, a new one in a future SPT version) — the page doesn't
break, it just shows the name as before (split into words at case boundaries).

## v3.5.3
Removed 2 fields at the user's request: "SelectedMemberCategory" (account/edition category — doesn't actually
change from here) and "InApplyDisplaySettingsProcess" (an internal flag for the display-settings-apply
process, not a user setting). `GameSettingsPage` now filters not only "Version", but the entire
`ExcludedFields` (an extensible list for the future).

The user also asked for ready-made choices (a dropdown) for string fields instead of
free text. Checked: this build's Assembly-CSharp.dll is IL2CPP (`il2cpp_data` in
EscapeFromTarkov_Data, no regular managed assembly with types/enums readable via reflection),
so it wasn't possible to safely pull the exact valid strings from the game's own code — meaning this can't be done
without guessing the exact string spelling. Guessing is risky: a typo in the spelling and the
setting simply won't apply, and this can't be checked by eye through the JSON file. It stays as-is
(free text) until we figure out how to get the exact values (the most reliable option is to
open the relevant dropdown once in the game itself and send a screenshot with the options).

## v3.5.4
The user sent ~30 screenshots of real dropdown menus from their game (RU client) — cloud/shadow
quality, anti-aliasing, volumetric light, SSR, DLSS/FSR2/FSR3, anisotropic filtering, HUD element
visibility, colorblind modes, ~28 named color filters, etc. Matched the shown entries against the
current values in the user's own JSON file (wherever a string from the file matched an entry selected in
the menu — a solid match, not a guess) and built `GameSettingsPage.KnownOptions` — a dictionary of
ready-made options per field. Now for these fields, instead of free text — a `ComboBox` (`EnumRow`) with
ready-made entries in the launcher's language; selecting one immediately writes the correct English string to the file. If
the file's current value isn't in the list (for example, a future game version adds an option) — it is
added as the first entry as-is, rather than silently lost.

## v3.5.5
At the user's request, three fields were removed from "Game settings" in `Game.ini`: "Notification type"
(`NotificationTransportType`), "Connection type" (`ConnectionType`), and "Item highlight scope"
(`HighlightScope`) — added to `ExcludedFields`, their translations in `KnownFields` removed as dead code.
"Quest item notification" (`QuestItemNotificationMode`) and "Quest item search" (`QuestItemSearchMode`) are now
shown as a regular toggle (like "Weapon malfunction indication"), rather than a dropdown — visually a `ToggleSwitch`,
but the JSON still gets the string `"Enabled"`/`"Disabled"` written (this isn't a true bool in the game's file,
so a separate `KnownToggles` + `ToggleOptionRow` was made, rather than the regular `BoolRow`).

"Interface style" (`EnvironmentUiType`) is left as a text field for now: in the supplied screenshots,
some of the entry names are cut off by the window's width, and either there isn't an exact match for the current
value in the file, or the meaning of the values isn't clear — didn't want to guess. If you send a wider/zoomed-in
screenshot of this list — I'll add ready-made options for it too, just like the other fields.

## v3.6.0
Built in an on-screen FPS counter overlaid on the game. `PresentMon-2.6.1-x64.exe` (an official
Intel release, GitHub: GameTechDev/PresentMon) is embedded inside the launcher as an embedded
resource — the first time the counter is enabled, it's extracted into a `tools` folder next to `SPT_Launcher.json`
(once only; re-extracted only if the size of the embedded file changes in a new launcher version).

How it works: when the game starts, the launcher launches `PresentMon.exe --process_id <pid>
--output_stdout --no_csv --no_console_stats --terminate_on_proc_exit`, targeting specifically the
`EscapeFromTarkov.exe` process, and reads CSV with a `MsBetweenPresents` column line by line from its stdout —
the new `FpsMonitor` (`src/Core/FpsMonitor.cs`) itself computes a smoothed FPS over a 1-second
sliding window and updates a small separate window `FpsOverlayWindow` (borderless, transparent, Topmost,
in a corner of the screen) up to 5 times per second. PresentMon exits on its own as soon as the game closes
(`--terminate_on_proc_exit`), and is additionally force-stopped by the launcher both when
the game exits and when the launcher itself closes.

Enabled in **Settings → FPS counter** (checkbox + choice of screen corner: TL/TR/BL/BR) — in place of
the old "External program" section, which nobody was using (the actual `ToolService` functionality in
the code wasn't touched, it was just removed from the settings interface).

Important limitations, mentioned directly in the hint on the settings page:
- For ETW frame tracing, PresentMon needs administrator rights OR membership in the Windows
  "Performance Log Users" group — without it, it doesn't return a single frame line. If after 3 seconds
  there's still no data since the start — the launcher itself shows a toast explaining this (`fpsAdminHint`); this isn't a bug,
  but a heuristic (in that case PresentMon itself simply writes nothing silently, with no error code).
- The window is a regular Windows window, so it draws over the game in windowed and borderless
  fullscreen mode, but not over true exclusive fullscreen DirectX — the same
  limitation as Steam/Discord overlays without a separate render hook.

## v3.6.1
The user sent a video: the counter periodically showed unreal values (3492, 4558 instead of
a stable ~220-230 FPS). The cause — PresentMon occasionally returns a technical frame with a near-zero
`MsBetweenPresents` (a duplicate buffer flip with no actual new render; especially noticeable in
windowed mode/on desktop composition — the test was recorded against the desktop). The sliding-window average was
dragged into the thousands by a single such value. Added a filter in `FpsMonitor.HandleLine`:
frames with an interval under 1ms (that's more than 1000 frames/sec for a single presented frame — EFT doesn't
output that many even in a menu) are now simply discarded, not included in the averaging. Plus, just in case,
a visual cap of 999 when rendering the number.

Also, as requested, added to Settings → FPS counter: font size (slider), font (a choice of several
system ones), text color, and background color/opacity (swatches + a slider, the same visual
style as the button effects' color picker). If the counter is already shown (the game is running) — the changes
apply instantly, without restarting the game (`MainWindow.ApplyFpsOverlayStyle`).

## v3.6.2
The user reported: the FPS window appears, but freezes on "--" or on an old number. The cause —
PresentMon can stop returning frames MID-SESSION (it quietly exits on its own, or its
ETW trace gets interrupted, for example on a screen mode change when entering a raid — the process
remains hanging around, it just stops writing anything to stdout), and FpsMonitor previously had no way to notice
this and simply stopped receiving new data forever.

Added a watchdog timer (`FpsMonitor.WatchdogTick`, ticking once every 2s): if no frames arrive
for more than 6 seconds while the game itself is still alive — PresentMon is restarted automatically (`StartInternal`),
up to 5 times in a row; if that doesn't help either — the counter disables itself until the next game launch with an
understandable toast (`fpsCrashedHint`), rather than just silently hanging. If there were no frames at all since the
launch (usually a lack of permissions — see v3.6.0, `fpsAdminHint`) — the watchdog doesn't restart anything,
this isn't fixed by restarting.

## v3.6.3
The user sent screenshots taken right during a raid: the counter stood the whole raid on the literal "FPS: --" —
meaning PresentMon never returned a single frame (not "froze mid-game", but never started at all).
This is the same lack-of-administrator-rights / "Performance Log Users" group case from v3.6.0, but
the toast hint (`fpsAdminHint`) only lives for 3.5 seconds — it's easy to miss during combat, and the
window itself hung indefinitely on "--", indistinguishable from "hasn't finished loading yet".

Now on any failure (`FpsMonitor.Failed` — no rights, PresentMon.exe not found, counter disabled
after a series of hangs) the window itself, instead of a permanent "--", shows "FPS: ?" plus the full reason text
in a tooltip on hover (`FpsOverlayWindow.OnFailed`) — visible even if the toast was
missed. As soon as data starts coming in (or after the auto-restart from v3.6.2) — the text reverts to
a normal number by itself.

## v3.6.4
The user reported that even after launching as administrator the window still sits on "--" (even without
the "?" from v3.6.3) — meaning `FpsMonitor.Failed` never fired anywhere it could be seen,
and two real causes were found in the code:

1. **A subscription race.** In MainWindow.StartFpsOverlay the window (FpsOverlayWindow, which subscribes
   to FpsMonitor.Failed) was created AFTER FpsMonitor.Start(...). If Start fails immediately,
   synchronously (for example, failed to extract or launch PresentMon.exe itself) — the single Failed event
   goes nowhere, since the window doesn't exist yet. Swapped the order: the window is now created and
   subscribes before Start.
2. **A possible deadlock on stderr.** PresentMon was launched with RedirectStandardError=true, but this stream
   was never read anywhere. If PresentMon writes something there (a warning, an error) — the pipe
   fills up, and the process hangs trying to write to stderr, which looks exactly like "it's hanging and doing
   nothing" — precisely the described symptom. Added PumpErrAsync, which reads stderr and writes it
   to the launcher's log.

Also added logging to `SPT_Launcher-error.log` (next to the exe) at each significant step of launching
PresentMon (path to the exe, exit code on early termination, the fact of "3s without frames") — if the problem
remains, this file will show exactly at which step things went wrong.

## v3.6.5
The logging from v3.6.4 immediately found the real cause — the user sent `SPT_Launcher-error.log`:
```
PresentMon stderr: error: a trace session named "PresentMon" is already running. Use --stop_existing_session
FpsMonitor: PresentMon завершился сам за первые 3с, код выхода 6, данных не было.
```
It wasn't about permissions at all. While testing the counter, PresentMon was repeatedly force-killed
(`Process.Kill`, restarts, launcher crashes) — and its ETW trace lives at the Windows kernel level
and isn't closed by a plain process Kill. A named session called "PresentMon" was left hanging, and
EVERY subsequent launch failed against it with exit code 6, tracing nothing — hence the perpetual "--" even
when run as administrator.

Added `--stop_existing_session` to the launch arguments — PresentMon now kills such a hung
session itself before starting a new one. Also removed `--no_csv`: PresentMon itself complained in stderr
that it can't be combined with `--output_stdout` (not critical, but it cluttered the log).

## v3.6.6
The user noticed: in the very first version the counter honestly accounted for NVIDIA Smooth Motion (which was
the reason for those "unreal" spikes to 3492/4558 from v3.6.1) — and after I added the "discard frames with
an interval < 1ms as a technical glitch" filter in v3.6.1, it threw out the extra Smooth Motion frames right
along with that glitch. Confirmed directly: the user's other program, on the same
PresentMon-2.6.1-x64, shows numbers accounting for frame generation, meaning cutting short intervals was a mistake
specifically in my code, not something inherent to PresentMon itself — Smooth Motion (driver-side, not game-side
generation) still goes through regular Present events, which PresentMon sees as-is, just
not at a perfectly even cadence.

Removed that threshold filter entirely. Instead, for the 1-second smoothing window, the
MEDIAN of inter-frame intervals is now used, rather than the arithmetic mean — it is inherently
resistant to a single real glitch (trace artifact), but doesn't cut out generated frames, which make up roughly
half of the stream rather than being rare outliers, as with the old filter.

## v3.6.7
The user sent a screenshot of a loading/scene-transition screen (the SKYBOX dev texture is visible): the counter
showed 999 (the display cap). The cause — at the boundary of a loading screen, PresentMon sometimes catches
isolated degenerate intervals, and while fewer than 4 samples have accumulated in the sliding window, a median
of 1-2 values is essentially the same "treating one number as statistics" issue that was behind
v3.6.6. Now the readout simply doesn't update until at least 4 frames have accumulated in the window — the screen
holds the last normal number instead of a brief spike on degenerate data.

## v3.6.8
The user sent another screenshot — this time right in a raid (the 0:29:55 timer is visible, not a loading screen) —
and the discrepancy with the other program was the same: 270 on theirs, 999 on ours. So the issue wasn't the rare samples
on the loading screen (v3.6.7 wasn't the cause here), but the measured quantity itself.

`MsBetweenPresents` is the rate at which the game itself calls Present(). `MsBetweenDisplayChange` is the time
between ACTUAL changes of the picture on screen, physically limited by the monitor's refresh rate. This is
the officially recommended metric specifically for frame-generation scenarios (Smooth Motion/DLSS FG):
generated frames are actually shown on screen and honestly counted in it, while extra Present() calls
that never make it to the screen (for example, if the game calls them faster than the monitor can display)
are not counted in it — unlike MsBetweenPresents, which we were using before.

Switched `FpsMonitor.HandleLine` to `MsBetweenDisplayChange` (falling back to `MsBetweenPresents`
if that column is somehow missing from this version of PresentMon's output). The rest of the logic (median over the window,
the Dropped filter, minimum of 4 samples) wasn't changed.

Where there was no screenshot or the match wasn't 100% certain (the middle entry `ItemQuickUseMode`,
the edge entries `AnisotropicFiltering`, a possibly incomplete `ColorFilterType` list — the list might have been
scrolled not all the way to the end) — this is explicitly marked with a comment in the code; the values there are either
the best careful guess based on the meaning of the menu entry, or the list may be incomplete. Fields with no
screenshots at all (`NVidiaReflex`, `Ssao`, `SuperSampling`, `Language`, `HealthColor` and others) remain
plain text — as before, better to honestly say "don't know for sure" than a broken value with no explanation why.

## v3.7.0
The user brought the GiveUI mod (`user/mods/GiveUI`), which has buttons for changing the season
("Winter" = chat command `itsonlysnowalan`, "Summer" = `givemesunshine`) — and complained that for them (and
apparently many others, judging by the forums) it doesn't work.

Investigated by decompiling `SPTarkov.Server.Core.dll` (dnfile + dncil, since there's no source for the new .NET
SPT server): the "itsonlysnowalan"/"givemesunshine" commands set the field
`WeatherConfig.OverrideSeason` on the fly IN THE SERVER'S RUNTIME MEMORY — `GetActiveWeatherSeason()` honestly
plugs this field into the weather of any raid, so the mechanism itself does work. But:
- the server only reads `configs/weather.json` once at startup, so a value set via the chat command
  only lives until the next server restart;
- bot appearance and traders' seasonal stock are applied once at startup
  (`PostDbLoadService`), and the chat command doesn't recalculate this at all, no matter which raid you enter it in.

Hence "it doesn't work for anyone" — either the effect isn't visible (only the weather gets recalculated), or
it disappears after the very first restart.

Instead of the chat command, the launcher edits the same `configs/weather.json` file (the `overrideSeason` key) directly
— the same spot the server reads at startup, except now it's actually saved and also updates
both bots and traders. A new "Season" section in Settings: Summer / Autumn / Winter / Spring
/ Early Spring / Storm (all SeasonType values confirmed via decompilation — this is the same thing
used by `ForceSnowMessageHandler`/`ForceSummerMessageHandler` inside the server) and "Auto" (revert to
auto-detection by date), plus a "Restart server" button nearby — needed so the new season
gets fully picked up (as noted, the server only reads the file at startup).

## v3.7.2
Tried adding control of the third-party PPES mod (seasonal events) directly into the launcher — removed this
idea again: the "Season" section (editing `configs/weather.json`, see v3.7.0) stays in the launcher
as-is and for the future, in case someone makes a proper visual fix under IL2CPP; but tying things
to a specific third-party mod with its own `config.json` was deemed excessive — it could break on
a mod update and doesn't suit everyone. The full seasons feature is cancelled for now.

The "Extensions" menu item has been renamed to "(ИЦС)" (English "(SIC)") — the same window with the list of mods
(user/mods), just a new name.

The server log window now colors lines the same way the original SPT.Server.exe console does —
ANSI color codes (`\x1b[...m`), which the server writes to its stdout, are parsed and applied as text
color in the launcher's log, instead of being output as garbage characters or stripped of color.

## v3.7.3
In the previous version, colors still didn't match the original console (a user screenshot showed a pink/
purple banner border in the real console and blue/white text instead in the launcher). The cause: the
server doesn't color the console with simple 16-color codes (`\x1b[31m` etc.), but via Serilog with
24-bit truecolor — `\x1b[38;2;R;G;Bm` (one composite code made of 5 numbers separated by `;`).
The first version of the parser read the numbers one at a time, so 38/2/R/G/B got lost individually and
the launcher theme's color was substituted instead. Rewrote the parsing to read such composite
SGR sequences as a single unit (including the 256-color `\x1b[38;5;Nm`), while keeping the old
16-color codes as a fallback. The colors in the launcher's log should now match the real
SPT.Server.exe console.

## v3.7.4
The color still didn't match (a screenshot showed a green border instead of pink) — but the cause turned out to be
deeper than the parser. Read the recorded log (`SPT_Launcher-server.log`) byte by byte: it contains
no ANSI control characters (`\x1b`) at all — the server wasn't sending color in the first place. The server colors
its console via the Spectre.Console library, which by default fully disables ANSI codes as
soon as it detects that its stdout is redirected to a pipe rather than connected to a real terminal — which is
exactly our case, since the launcher intercepts its output to show it in its own window. So
the server was sending us already-colorless text, and no parser could have helped here.

Solution — an exception documented by Spectre.Console itself: if the child process has the environment
variable `GITHUB_ACTIONS=true` set (this is how Spectre plays along with GitHub Actions runners, whose
output is also redirected but whose terminal does support color), the library force-enables
ANSI/truecolor even with redirected output. The launcher now sets this variable for the server
process (only for it, only in hidden-window mode) — there's of course no real GitHub Actions here,
this is simply the only officially supported way to bypass Spectre.Console's check. Now
the server really does send colored ANSI codes, and the parser from v3.7.3 renders them.

## v3.7.5
The server log window is now framed with a user-supplied image (`assets/frame_console.png`
— a thin metal border with a transparent middle). The log window's background and default text color have been
made black/light-gray (like a real console), rather than the launcher's current theme colors — lines
with ANSI color (v3.7.4) are still painted on top as before, with uncolored ones staying gray-white on black.

## v3.8.0
Looked into why, when creating a character, the server always forces you into a raid on Ground Zero ("Tutorial" / "Ознакомление")
and doesn't let you pick another map. Disassembled `SPTarkov.Server.Core.dll` and the server's
database: when a profile is created, the server itself starts the player on a quest whose ID is stored in
`globals.json` → `config.Tutorial.TutorAutoStartQuestId`; its completion condition is to exit a raid
(by any means: killed, extracted, MIA, etc.) on Sandbox_start/Sandbox/Sandbox_high/Interchange.
Until that quest is closed, other maps are unavailable — there's no separate "list of unlocked maps" in the
profile; availability is checked purely by that quest's status. The rewards unlock Shoreline and two
traders.

Added a **"Skip 'Tutorial' (Ground Zero)"** button in the Profile (under the statistics) — it
marks this quest as completed directly in the profile file (as if the raid had already been completed) and sets
the trader unlock flags that the quest grants as a reward — the same thing a normal exit
from the raid would do. The quest ID and conditions aren't hardcoded, but read from the server's database on every
click — so it doesn't break when SPT updates. Before editing, the profile file is backed up
(`<profile>.json.before-tutorial-skip.bak`). Requires the server to be stopped — otherwise the edit might be
overwritten and lost; afterward, the server needs to be restarted and the profile logged into again.

## v3.8.1
Next to the Tutorial-skip button, added a **"Stop server"** button — the edit itself
requires the server to be stopped (otherwise it's lost), and going to the "Server" tab separately for this was
an unnecessary extra step.

## v3.8.2
Skipping the "Tutorial" from v3.8.0 didn't work — the game still loaded the intro raid. Found the
cause: the decision of "load the tutorial or not" is made by the server not based on the quest status (which I was
editing), but on a separate top-level profile flag — `profile.spt.tutorialCompleted` (seen from the disassembled
HTTP handler `ProfileCallbacks.GetTutorGameCheck`: it responds `LaunchTutorGame = !tutorialCompleted`).
I hadn't touched this flag — hence it not working. Now the button sets it too; the quest status and
trader unlocks remain as before (that's still done by the same method, still needed).

## v3.9.0
The FPS counter (Settings → FPS counter) became more flexible:
- **Manual position.** The list of corners is now just a starting point — the window can be dragged with the mouse by
  its background to any place on screen, and the position is remembered. To move it without launching the game, there's
  a "Show window for dragging" button (a window with a demo value "FPS: 144"); "Reset
  position" returns it to the chosen corner. Choosing a corner from the list also resets the manual position.
- **Manual color entry.** Next to the ready-made text-color and background-color swatches, a field was added for
  a hex code (`#RRGGBB`) — for a precise color that isn't among the presets.
- **Background edge effect**, three options: off / pulsing (a steady breathing of brightness along the edge) /
  running strip (a short bright segment runs around the perimeter of the background). The effect's color is its own
  preset + hex field, or "match the text color".

## v3.9.1
Build fix for v3.9.0: `FpsOverlayWindow.cs` was missing `using Avalonia.Input;` (previously
`Avalonia.Media`/`Avalonia.Controls` had been enough) — hence `CS0246`/`CS0103` on `Cursor` and
`StandardCursorType` while dragging the window with the mouse. Added the using statement, no logic changes.

## v3.9.2
Added a **background frame** to Settings → FPS counter — three user-supplied ready-made
frame image variants (techno blue-orange / riveted metal / metal with glow) plus "No
frame", chosen by clicking a thumbnail. The frame is drawn on top of the background and the edge effect, stretched
to the full size of the counter window.

## v3.9.3
The FPS counter (and with it, the new frame) popped up on screen the exact instant the launcher started
the game process — that is, tens of seconds before the game could even render anything, and all that
time it hung there empty showing "FPS: --". Now the window only appears once the first real FPS value arrives
(or an explicit error) — and if there's no data at all for some reason, there's a fallback 8-second timer so it
doesn't look like the feature is silently not working.

## v3.9.4
For the FPS counter to read frames (ETW trace via PresentMon), it needs administrator rights or
membership in the Windows "Performance Log Users" group — manually this is set up via `lusrmgr.msc`,
an unpleasant quest for an ordinary player. Added a **"Set up permissions in one click"** button to
Settings → FPS counter — with a single command (`net localgroup *S-1-5-32-559 <name> /add`, by SID — works on
any Windows localization) it adds the current user to this group, with a single UAC prompt. After
it, you need to log out of Windows once (or reboot) — after that the FPS counter should just
work, without manual group changes or launching the launcher as administrator.

## v3.9.5
Fix for v3.9.4: when adding the "Set up permissions in one click" button, the line
`Dialogs.Labeled(fpsCorner)` was accidentally duplicated — the same `ComboBox` tried to be added to the
settings section twice, which Avalonia crashes on (the element already has a visual parent), causing the
"Settings" page to stop opening at all. Removed the duplicate.

## v3.9.6
The FPS counter window (and therefore the frame) still popped up before the actual game — not because of the
timing of showing the window itself (fixed in v3.9.3), but because `FpsMonitor` decided too early (3 seconds
after the process started) that since there were no frames yet, it must be a lack of permissions, and immediately
reported an error ("FPS: ?"), even though in reality the game was simply still being patched by BepInEx/IL2CPP, and it
can take much longer than 3 seconds to get to the first rendered frame. Now that check polls for
up to 45 seconds (and exits the loop immediately as soon as frames actually start arriving) — the permissions
error is only shown if there were still no frames after all 45s. Also raised the window's own fallback show
timer in FpsOverlayWindow from 8s to 50s, so it doesn't pop up ahead of that check.

## v3.9.7
Found together with the user: the "Server" tab would falsely light up red (error) because of
lines from the SVM mod like "...Ignoring; Not an error, don't report it." — the text itself says "this is not
an error", but it literally contains the substring "error", which the simple check reacted to.
Added a dedicated exception (`ServerManager.NotActuallyAnError`) for such self-describing "non-errors"
(English "not an error" / Russian "не ошибка") — now they don't trigger the glow.

## v3.9.8
Updated the "SPT" build (the regular one, not SP-Tushonka) to match the released pre-release patch: version 4.1.6 → 4.1.7,
build/commit now `40743-2ef1a5a`. The build name in Settings, the "Version/commit" hint, and the
"Edition" label on the main screen (`SPT-4.1.7-40743-2ef1a5a`) have been updated.

## v3.9.9
The "Edition" label on the main screen is no longer hardcoded in the launcher's code and now pulls itself —
on every server connection, the launcher asks the server for `/launcher/v2/version` and saves the response as
`EditionText`. That is, the next time SPT releases a patch, after the server is updated the launcher's
label will update itself, without needing a launcher patch or reinstall.

## Structure
- `src/Core` — settings, the /launcher/v2 client, starting the server and the game, state
- `src/UI`   — window, pages (servers, profiles, profile, settings, info), dialogs, tray icon
- `src/Core/Loc.cs` — ru/en strings

## Not carried over from SPT_Launcher.exe
Bundle downloads and file patching, Linux/Proton settings, the background image.
