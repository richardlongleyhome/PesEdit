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
| 1.2 | Show the stitches on screen | Done | Drawn in thread colours, centred in the chosen hoop, with a 10 mm grid. Zoom (wheel or buttons), pan (drag), fit (double-click). Jumps can be shown as dashed lines. |
| 1.3 | List the colour changes | Done | Sewing order, thread name, Brother palette number, stitch count. Selecting a colour highlights it on the design. |
| 1.4 | Change thread colours | Done | Choose from the Brother thread colours the machine uses, shown with the **Brother thread numbers the machine displays** (e.g. 800 Red). Find a thread by number or name. Two numbers are unconfirmed (see Open questions). |
| 1.5 | Resize the design | Done | Width/height percent, optional fixed proportions, shows the new size in mm. Warns when outside ±20% (stitch density isn't recalculated). |
| 1.6 | Rotate the design | Done | 90° either way, or any angle. |
| 1.7 | Mirror the design | Done | Left-right and top-bottom. |
| 1.8 | Delete colour blocks | Done | With confirmation. At least one colour must remain. |
| 1.9 | Reorder colour blocks (stitching sequence) | Done | Earlier/Later buttons. "Merge repeats" joins neighbouring blocks of the same thread. |
| 1.10 | Save a PES file that works on the machine | **Needs testing** | Writes a PES v1 header plus a full PEC section (stitches, colours, size, thumbnails). Checked against a real PE-Design file (`38002.pes`, 15 colours, 12,322 stitches): an unedited re-save reproduces PE-Design's PEC header and stitch data **byte for byte**. Only the preview pictures are redrawn. **Not yet tried on the M380D.** |
| 1.11 | Keep backups of original files | Done | The first overwrite keeps `<name> (original).pes`. "Save as" suggests a new name. Saves go via a temporary file. Warns about unsaved changes on close. |
| 1.12 | Undo mistakes | Done | Undo/redo, up to 50 steps. |
| 1.13 | Check the design fits the hoop | Done | Hoop sizes selectable (default 100 × 100 mm). Shows a warning in the status bar, and asks before saving an oversized design. |
| 1.14 | Easy to use for a non-technical user | Done | Large text and buttons, plain-language labels and hints, tooltips, keyboard shortcuts. |

## Later phases (agreed)

| # | Requirement | Status |
|---|---|---|
| 2.1 | Combine designs (merge two `.pes` files) | Planned |
| 2.2 | Add text / lettering | Planned |

## Decisions made during Phase 1

These weren't specified. Each can be revisited.

- **Technology:** C# WPF on .NET 10, so it runs as a native Windows app. The PES reader/writer was written from the published format, with no third-party embroidery library.
- **Saved files contain the machine (PEC) data only**, not PE-Design's editable object data. This is sufficient for sewing. If full PE-Design compatibility is needed later, a full PES v6 writer can be added.
- **Thread colours are limited to the machine's 64-colour Brother chart.** That's all the machine can store, so names on screen match the machine.
- **Hoop default is 100 × 100 mm.** To confirm: which hoop(s) she uses with the M380D.

## Open questions

- Confirm the hoop size(s) used with the M380D.
- More of her real `.pes` files, especially ones she saved herself in PE-Design 11 (one downloaded design has been tested so far).
- Result of the first machine test (requirement 1.10).
- Confirm two Brother thread numbers on the machine. A .pes file stores a chart position (1–64), and the machine shows the matching Brother number:
  - **Position 57 ("Flesh Pink"):** probably 124 or 307 (Linen). Check the number the machine shows for colour 10 of `38002.pes`, which uses this position.
  - **Position 34 ("Cream Yellow"):** possibly 812.

## Candidate improvements

- Adjustable preview background (white thread is hard to see on the cream fabric colour)
- Show the actual PE-Design thread colours (from the PES section) when available, not just the nearest Brother colour
- Move the design within the hoop (currently always centred)
- Print a colour/thread worksheet
- Simulated sewing preview (step through stitches)
- Installer and `.pes` file association
