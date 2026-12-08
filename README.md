# PesEdit

A simple Windows editor for Brother `.pes` embroidery designs: change thread colours, resize,
rotate, flip, reorder and delete colours, combine two designs, then save a file the machine can sew.

Built for a Brother Innov-is M380D, as a replacement for PE-Design 11 for everyday edits.
Requirements and their status: [docs/REQUIREMENTS.md](docs/REQUIREMENTS.md).

## Running

Open `PesEdit.slnx` in Visual Studio and run **PesEdit.App**, or:

```
dotnet run --project src/PesEdit.App
```

A `.pes` file can be opened from the toolbar, by dragging it onto the window, or by passing its path on the command line.

To make a standalone copy for another PC (no .NET install needed):

```
dotnet publish src/PesEdit.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o publish
```

Copy `publish\PesEdit.exe` to the other PC.

## Projects

| Project | Purpose |
|---|---|
| `src/PesEdit.Core` | File format and edits, no UI. `Formats/PesReader`, `Formats/PesWriter`, `Transforms`, `Model/` |
| `src/PesEdit.App` | WPF desktop app (MVVM with CommunityToolkit.Mvvm). Preview control in `Controls/StitchCanvas.cs` |
| `tests/PesEdit.Tests` | Unit tests for the format (byte layout, round trips) and the edits |

`dotnet test` runs the tests. One test writes `sample.pes` into the test output folder for manual testing.

To check real designs as well, without adding them to the repository, point the tests at a folder of `.pes` files:

```powershell
$env:PESEDIT_SAMPLES = "C:\path\to\designs"; dotnet test
```

For each file, an unedited re-save must reproduce the original PEC header and stitch data byte for byte, apart from the two size fields (always the design size; see below).

## About the file format

A `.pes` file has two parts:

- **PES section:** editable objects for PE-Design. Layout varies by version.
- **PEC section:** what the **machine** reads: stitches, thread colours (indices into Brother's fixed 64-colour chart), design size, and the small preview pictures shown on the machine's screen.

**Reading:** works with any PES version, because every version contains a PEC section.

**Saving:** writes a short version-1 PES header that points straight at a full PEC section. That is everything
the machine needs. The PE-Design object data isn't written, so if PE-Design is used again later, it treats a
saved file as stitches rather than editable shapes. To protect originals:

- The first time you save over a file you already had, the original is kept alongside it as `<name> (original).pes`.
  Files PesEdit itself created during the session (e.g. with "Save as") aren't originals, so they're overwritten without a backup.
- "Save as" opens in the original's folder and suggests `<name> (edited).pes`.
- Files are written to a temporary file first, so a failed save never damages a design.

Other details:

- **Thread colours:** a .pes file stores a position (1–64) in Brother's fixed colour chart, and the machine shows the matching Brother thread number (e.g. 800 Red). The app shows those numbers. The table is in `Model/PecPalette.cs`, with its sources; the two ambiguous numbers were confirmed on the machine. Positions 62–64 are appliqué markers, not threads: they aren't offered as colours, but designs using them are labelled and saved intact. Screen colours are approximate.
- **The writer follows PE-Design's encoding**: per-axis short/long stitch records, a zero-length jump after each colour change and spaces in the header. An unedited PE-Design design re-saves with byte-identical stitch data (apart from the first jump, if the design is moved to the origin: see below).
- **The PEC size fields always hold the design size.** PE-Design writes the hoop size there (e.g. 1300 × 1800 for 130 × 180 mm), but the machine checks them against its hoop: a design shrunk to fit 100 × 100 mm that kept 1300 × 1800 was rejected as too big.
- **The design is saved with its top-left corner at the origin** (where the stitch data starts). Every design the machine accepts is laid out this way: it measures and places the design from the origin. Resizing works about the centre, so a shrunk design was left away from the origin and rejected as too big (a 60% copy of a 56.9 × 158.4 mm design reached 126.7 mm from the origin) and shown cut off on the machine's screen.
- **Each colour block starts with a jump.** If an edit leaves a block starting with a sewn stitch, a trimmed jump is added, so reordering or deleting colours can't leave a long sewn stitch across the design.
- **Resizing** moves stitches; it doesn't re-digitise. The limits (80%–120%) are judged against the size of the design as opened, so several small resizes add up. Shrinking below 80% offers a choice (`Core/StitchOptimizer.cs`):
  1. Remove stitches under 0.4 mm, keeping the tie-in/tie-off stitches at each end of a run.
  2. Experimental: find back-and-forth areas (fill rows, satin zig-zags), drop rows in pairs to restore the original density, then do option 1. Outlines and running stitches aren't touched.
  3. Just resize.

  Enlarging above 120% asks yes/no.

- **Adding a design** (toolbar **Add design…**) places a second `.pes` file beside or under the open one (whichever suits
  the hoop better), 5 mm apart and at its own size. While it's being placed it can be dragged, nudged (arrows; Shift for
  0.1 mm), rotated, flipped and resized on its own; the open design is faded and colour editing is paused. **Keep** adds
  its colours to the end of the sewing order (one undo step); **Cancel** discards it. The preview always centres the
  combined design in the hoop, as the machine does. Size tracking is kept per colour, so a part that was shrunk still
  triggers the 80% warning, and option 2 thins each part back to its own original density.

## Important: test on the machine

The writer has been checked against a real PE-Design file (`38002.pes`). Re-saving it unchanged reproduces
PE-Design's PEC header and stitch data byte for byte; only the preview pictures are redrawn. It has **not yet
been tested on the M380D**. Before relying on it:

1. Open one of the existing designs and save it unchanged with "Save as".
2. Load that copy on the machine: check the preview, size and colour list, and sew a test piece.
3. Then try an edited design (e.g. one colour changed).
