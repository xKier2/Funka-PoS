# 1:1 rules: match the Figma design system exactly

The designer reported that spacing was ignored. Every screen must line up with its Figma frame.
Within the code-style limits in ../SPEC.md, nothing is eyeballed: every number comes from `funka_spec.json`.

## Where the numbers come from
- `design/funka_spec.json`: every node has x, y, w, h (1x units), layout (auto-layout direction), gap, pad [top, right, bottom, left], r (radius),
  fill, stroke, font, text. Query nodes with node; do not read the whole file.
- **Padding order:** Figma `pad` is [top, right, bottom, left]. MAUI `Thickness` is "left, top, right, bottom".
  pad [22,20,14,20] → `Padding="20,22,20,14"`. Check every Padding you write.
- Auto-layout `gap` → `Spacing` (stack) or Row/ColumnSpacing (grid). A frame with no layout: place children by their x/y
  (Grid + Margin, or AbsoluteLayout-free: Grid cell + `Margin="x,y,0,0"` + HorizontalOptions/VerticalOptions="Start").
- Fixed-size nodes: use WidthRequest/HeightRequest = w/h from the spec. Text nodes: set the Label's HeightRequest to the node h
  when vertical rhythm depends on it (Poppins and the Windows fallback font have different line heights; Figma's line heights are
  Display 36, H1 30, H2 26, Title 24, Price 22, Body 21, Button 20, Caption 18, Badge 16).
- Font size and weight must be the Figma ones (`font: "Poppins SemiBold 16/24"`). Do NOT enlarge or shrink fonts to make
  the fallback font look closer: Poppins will be added later and must then match exactly.
- Design system components (`design/system/DS/04 Reusable Components.png`, `Interactive Order Controls (Separated).png`,
  `Product Option Controls (All Dishes).png`): icon buttons are 42×42, quantity stepper is 38 (regular) / 32 (compact),
  chips, badges, buttons and inputs as shown there. Use the measurements from the screens' spec nodes.

## MAUI on Windows: known traps
- **CollectionView GridItemsLayout/LinearItemsLayout spacing is applied on every side of every item on Windows**
  (a 12 gap becomes 24 between items and 12 around the edges). Use spacing 0, give the item template's root `Padding` = half
  the gap on each side, and give the CollectionView `Margin` = minus half the gap. Same for vertical spacing.
- A CollectionView inside a ScrollView needs an explicit HeightRequest; compute it from the real row height (spec h), not a guess.
- Border draws its stroke inside its size; a 1px stroke does not add to the size (same as Figma "inside" strokes).
- Shadows don't take space.
- Entry has built-in padding/min height on Windows; keep its container at the spec size and let the Entry fill it.

## How to check (repeat until it lines up)
1. Build your own copy:
   `dotnet build C:/Users/Admin/Documents/Funka/app/Funka.csproj -f net10.0-windows10.0.19041.0 -v q -nologo -p:IntermediateOutputPath=obj/<you>/ -p:OutputPath=bin/<you>/`
2. Capture a screen (opens the app for a few seconds, then closes it; uses its own temporary database):
   `powershell -NoProfile -ExecutionPolicy Bypass -File C:/Users/Admin/Documents/Funka/design/compare/capture.ps1 -Exe <bin/<you>/.../Funka.exe> -Screen "<screen>" -Out C:/Users/Admin/Documents/Funka/design/compare/<you>_<screen>.png -Wait 7`
   Screens: `home`, `home:Mains` (etc.), `sheet:Hot Pot` (any dish name), `active`, `confirm`, `confirm:cash`, `confirm:qr`,
   `confirm:success`, `receipt`. Your page's `DebugShow(string state)` (DEBUG only) must put the page in that state.
3. Compare: `sh C:/Users/Admin/Documents/Funka/design/compare/compare.sh <capture.png> "C:/Users/Admin/Documents/Funka/design/screens/<Frame>.png" <you>_<screen> [figma_y]`
   For sheets/popups smaller than the screen, pass figma_y = where the frame sits at 1x (sheet: 823-740 = 83;
   centered popup: (823 - h) / 2). Then look at `<you>_<screen>_side.png` and `<you>_<screen>_overlay.png` with the Read tool.
4. Fix and repeat. Done when edges, gaps and element positions line up within ~1px. The only accepted differences are glyph
   shapes and widths from the missing Poppins font (positions of the text boxes must still match).
