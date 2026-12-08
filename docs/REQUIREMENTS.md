# PesEdit – Requirements

Source: conversation about replacing a broken embroidery editor (`PesEdit.txt`, December 2026), plus answers
given at the start of the build. This document records the requirements, how each one was met, and its status.

Status key: **Done** · **Needs testing** · **Planned** (later phase)

## Background

- The client does machine embroidery with `.pes` files.
- Her editor, **Brother PE-Design 11**, stopped working after a Windows update.
- Her machine is a **Brother Innov-is M380D**.
- Goal: a simple desktop app for the edits she actually does, built in phases.

## Phase 1 – read, simple edits, save

| # | Requirement | Status | Notes |
|---|---|---|---|
| 1.1 | Open `.pes` files | Done | Any PES version: reads the PEC section, which all versions contain. Also opens by drag-and-drop or command-line path. |
| 1.2 | Show the stitches on screen | Done | Drawn in thread colours, centred in the chosen hoop, with a 10 mm grid. Zoom (wheel or buttons), pan (drag), fit (double-click). Jumps can be shown as dashed lines. Fabric colour (10 presets, remembered) to preview thread on different backgrounds. |
| 1.3 | List the colour changes | Done | Sewing order, thread name, Brother palette number, stitch count. Selecting a colour highlights it on the design. |
| 1.4 | Change thread colours | Done | Choose from the Brother thread colours the machine uses, shown with the **Brother thread numbers the machine displays** (e.g. 800 Red). Find a thread by number or name. All 61 thread numbers are confirmed. The 3 appliqué markers aren't offered as colours, but designs that use them are labelled and kept intact. |
| 1.5 | Resize the design | Done | Width/height percent, optional fixed proportions, shows the new size in mm and as a percentage of the original. Limits are judged against the **original** size, so several small resizes add up. |
| 1.5a | Handle stitches when shrinking a long way | Done (option 2 experimental) | Below 80% of the original, choose: **1.** remove stitches under 0.4 mm, keeping the 3 tie-in/tie-off stitches at each end of a run; **2.** thin dense fill/satin areas back to the original density by removing rows in pairs, then do option 1 (outlines untouched); **just resize**; or cancel. Above 120% asks yes/no. Tested on `38002.pes` at 50%: option 1 removed 147 stitches, option 2 about 3,400 (12,322 → ~8,900). Not yet test-sewn. |
| 1.6 | Rotate the design | Done | 90° either way, or any angle. |
| 1.7 | Mirror the design | Done | Left-right and top-bottom. |
| 1.8 | Delete colour blocks | Done | With confirmation. At least one colour must remain. |
| 1.9 | Reorder colour blocks (stitching sequence) | Done | Earlier/Later buttons. "Merge repeats" joins neighbouring blocks of the same thread. |
| 1.10 | Save a PES file that works on the machine | **Needs testing** | Writes a PES v1 header plus a full PEC section (stitches, colours, size, thumbnails). Checked against a real PE-Design file (`38002.pes`, 15 colours, 12,322 stitches): an unedited re-save reproduces PE-Design's PEC header and stitch data **byte for byte**, apart from the size fields (always the design size: PE-Design's hoop-sized values made the machine reject shrunk designs as too big) and the first jump when the design is moved so its top-left corner is at the origin (shrunk designs left away from the origin were also rejected as too big, and shown cut off). A read-save-read check of 100 designs from her USB stick keeps every stitch. Only the preview pictures are redrawn. **First machine test (8 Dec 2026): shrunk designs were rejected as too big. Both causes above are fixed; awaiting a retest.** |
| 1.11 | Keep backups of original files | Done | The first overwrite keeps `<name> (original).pes`. "Save as" suggests a new name. Saves go via a temporary file. Warns about unsaved changes on close. |
| 1.12 | Undo mistakes | Done | Undo/redo, up to 50 steps. |
| 1.13 | Check the design fits the hoop | Done | Hoop sizes selectable (default 100 × 100 mm). Shows a warning in the status bar, and asks before saving an oversized design. |
| 1.14 | Easy to use for a non-technical user | Done | Large text and buttons, plain-language labels and hints, tooltips, keyboard shortcuts. |

## Later phases (agreed)

| # | Requirement | Status |
|---|---|---|
| 2.1 | Combine designs (merge two `.pes` files) | Done (needs machine test) — see below |
| 2.2 | Add text / lettering | Planned |

### 2.1 Combine designs – how it works

Requested: import a design onto the open one, placed in the space around it, then moved into position. Keep it the
same size at first, and allow the import to be rejected if it doesn't look right.

- **Add design…** (toolbar) reads a second `.pes` file and places it to the right of or under the open design,
  whichever suits the selected hoop better, with a 5 mm gap. It keeps its real size.
- **Placing mode:** the new design is shown in full colour in a blue frame; the open design is faded. It can be dragged,
  moved with arrow buttons or keys (1 mm; Shift = 0.1 mm), and rotated, flipped or resized on its own (with the usual
  80%/120% checks and shrink options). The size and hoop check in the status bar cover both designs. Colour editing,
  saving and undo are paused until it's kept or cancelled.
- **Keep** adds its colours after the existing ones (one undo step). **Cancel** leaves the design as it was. Closing or
  opening another file while placing asks first.
- The preview always centres the combined design in the hoop, as the machine does.
- Size tracking is now per colour block, so a part shrunk before or during placing still counts towards the 80% limit
  later, and option 2 thins each part back to its own original density.
- When saving, the PEC size fields hold the design size (originally the file's values were kept, which got shrunk designs rejected by the machine as too big).
- Tested by combining `38002.pes` with a 50% copy of itself (option 2) in the 130 × 180 mm hoop: 30 colours,
  21,242 stitches, 94.9 × 172.3 mm, reads back correctly. Not yet sewn.

## Decisions made during Phase 1

These weren't specified. Each can be revisited.

- **Technology:** C# WPF on .NET 10, so it runs as a native Windows app. The PES reader/writer was written from the published format, with no third-party embroidery library.
- **Saved files contain the machine (PEC) data only**, not PE-Design's editable object data. This is sufficient for sewing. If full PE-Design compatibility is needed later, a full PES v6 writer can be added.
- **Thread colours are limited to the machine's 64-colour Brother chart.** That's all the machine can store, so names on screen match the machine.
- **Hoop default is 100 × 100 mm.** To confirm: which hoop(s) she uses with the M380D.
- **PES files and Brother thread numbers only.** Other thread brands (Madeira, Isacord…) and other machine makes/formats were discussed and left out for now (December 2026). The 64 Brother numbers apply to every Brother and Baby Lock PES machine.

## Open questions

- Confirm the hoop size(s) used with the M380D.
- More of her real `.pes` files, especially ones she saved herself in PE-Design 11 (one downloaded design has been tested so far).
- Result of the machine retest after the size and origin fixes (requirement 1.10).
- ~~Confirm two Brother thread numbers on the machine.~~ Done: position 34 Cream Yellow = 812, position 57 = 307 Linen (not a second Flesh Pink; position 42 Flesh Pink is 124).

## Candidate improvements

- ~~Adjustable preview background~~ Done: fabric colour choice in the toolbar
- Show the actual PE-Design thread colours (from the PES section) when available, not just the nearest Brother colour
- Move the design within the hoop (currently always centred)
- Print a colour/thread worksheet
- Simulated sewing preview (step through stitches)
- Installer and `.pes` file association
