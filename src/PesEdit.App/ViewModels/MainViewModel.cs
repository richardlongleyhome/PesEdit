using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PesEdit.App.Services;
using PesEdit.Core;
using PesEdit.Core.Formats;
using PesEdit.Core.Model;

namespace PesEdit.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    private const int MaxUndo = 50;

    private readonly IDialogs _dialogs;
    private readonly Settings _settings;
    private readonly Stack<EmbPattern> _undo = new();
    private readonly Stack<EmbPattern> _redo = new();

    /// <summary>
    /// Files PesEdit has written in this session. Overwriting one of these needs no backup,
    /// because it isn't an original: the original is the file it was saved from.
    /// </summary>
    private readonly HashSet<string> _savedThisSession = new(StringComparer.OrdinalIgnoreCase);

    public MainViewModel(IDialogs dialogs, Settings settings)
    {
        _dialogs = dialogs;
        _settings = settings;
        _selectedHoop = Hoop.All.FirstOrDefault(h => h.Name == settings.HoopName) ?? Hoop.All[0];
        _showJumps = settings.ShowJumps;
        _selectedFabric = Fabric.All.FirstOrDefault(f => f.Name == settings.FabricName) ?? Fabric.All[0];
        // Appliqué markers aren't threads, so they aren't offered as colours.
        Palette = PecPalette.Threads.Where(t => !t.IsApplique).Select(t => new PaletteThreadViewModel(t)).ToList();
    }

    // ---------------------------------------------------------------- State

    /// <summary>The design being edited. Replaced (never mutated in place) so undo snapshots stay valid.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPattern), nameof(SizeText), nameof(StitchText), nameof(FitsHoop), nameof(HoopWarning))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(SaveAsCommand), nameof(RotateLeftCommand), nameof(RotateRightCommand),
        nameof(RotateCustomCommand), nameof(MirrorHorizontalCommand), nameof(MirrorVerticalCommand), nameof(ApplyScaleCommand),
        nameof(MergeColorsCommand), nameof(AddDesignCommand))]
    private EmbPattern? _pattern;

    /// <summary>
    /// A design being added, not yet part of <see cref="Pattern"/>. While it's set, moves and the
    /// rotate/flip/resize tools apply to it alone, until Keep or Cancel.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPlacing), nameof(IsNotPlacing), nameof(HasSelection), nameof(SizeText), nameof(StitchText), nameof(FitsHoop), nameof(HoopWarning),
        nameof(ScalePreview), nameof(ScaleWarning), nameof(RotateHeader), nameof(ResizeHeader), nameof(CanUndo), nameof(CanRedo))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand), nameof(SaveAsCommand), nameof(UndoCommand), nameof(RedoCommand),
        nameof(AddDesignCommand), nameof(KeepPlacementCommand), nameof(CancelPlacementCommand), nameof(NudgeCommand),
        nameof(MergeColorsCommand), nameof(MoveUpCommand), nameof(MoveDownCommand), nameof(DeleteBlockCommand), nameof(SetColorCommand))]
    private EmbPattern? _placing;

    /// <summary>Bumped whenever the design being added changes, so the canvas redraws.</summary>
    [ObservableProperty]
    private int _placingVersion;

    /// <summary>File name of the design being added.</summary>
    [ObservableProperty]
    private string _placingName = "";

    /// <summary>Bumped whenever the design changes, so the canvas redraws.</summary>
    [ObservableProperty]
    private int _version;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private string? _filePath;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private bool _isDirty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection), nameof(SelectedBlockIndex))]
    [NotifyCanExecuteChangedFor(nameof(MoveUpCommand), nameof(MoveDownCommand), nameof(DeleteBlockCommand), nameof(SetColorCommand))]
    private BlockViewModel? _selectedBlock;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FitsHoop), nameof(HoopWarning))]
    private Hoop _selectedHoop;

    [ObservableProperty]
    private bool _showJumps;

    /// <summary>Preview background, to see how the thread colours look on the fabric.</summary>
    [ObservableProperty]
    private Fabric _selectedFabric;

    [ObservableProperty]
    private string _status = "Open a .pes design to begin (File › Open, or drag a file onto this window).";

    // Scale inputs (percent)
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScalePreview), nameof(ScaleWarning))]
    private double _scaleX = 100;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ScalePreview), nameof(ScaleWarning))]
    private double _scaleY = 100;

    [ObservableProperty]
    private bool _lockAspect = true;

    [ObservableProperty]
    private double _customAngle = 45;

    /// <summary>Search text for the thread palette: a thread number or part of a name.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(VisiblePalette), nameof(PaletteSearchMessage))]
    private string _paletteSearch = "";

    public ObservableCollection<BlockViewModel> Blocks { get; } = [];
    public IReadOnlyList<PaletteThreadViewModel> Palette { get; }

    public IReadOnlyList<PaletteThreadViewModel> VisiblePalette =>
        Palette.Where(t => t.Matches(PaletteSearch)).ToList();

    public string PaletteSearchMessage =>
        PaletteSearch.Trim().Length > 0 && VisiblePalette.Count == 0
            ? "No Brother thread in the machine's chart matches that. The machine only knows these 61 colours."
            : "";
    public IReadOnlyList<Hoop> Hoops => Hoop.All;
    public IReadOnlyList<Fabric> Fabrics => Fabric.All;

    public bool HasPattern => Pattern is not null;
    public bool HasSelection => SelectedBlock is not null && !IsPlacing;
    public bool IsPlacing => Placing is not null;
    public bool IsNotPlacing => Placing is null;
    private bool CanSave => HasPattern && !IsPlacing;
    private bool CanAddDesign => HasPattern && !IsPlacing;
    private bool CanEditColours => HasPattern && !IsPlacing;

    /// <summary>What the rotate/flip/resize tools act on: the design being added, or the whole design.</summary>
    private EmbPattern? Target => Placing ?? Pattern;

    public string RotateHeader => IsPlacing ? "Rotate and flip the added design" : "Rotate and flip";
    public string ResizeHeader => IsPlacing ? "Resize the added design" : "Resize";

    /// <summary>Extent of the design plus any design being added: what the machine will sew.</summary>
    private Bounds CombinedBounds()
    {
        if (Pattern is null) return Bounds.Empty;
        var a = Pattern.GetBounds();
        if (Placing is null) return a;
        var b = Placing.GetBounds();
        return new Bounds(Math.Min(a.Left, b.Left), Math.Min(a.Top, b.Top), Math.Max(a.Right, b.Right), Math.Max(a.Bottom, b.Bottom));
    }
    public int SelectedBlockIndex => SelectedBlock?.Index ?? -1;

    /// <summary>
    /// Selects the colour at <paramref name="index"/>, or shows all colours again if it is already
    /// selected or the index is -1 (nothing there).
    /// </summary>
    public void ToggleBlock(int index)
    {
        if (IsPlacing) return;
        SelectedBlock = index >= 0 && index < Blocks.Count && index != SelectedBlockIndex ? Blocks[index] : null;
    }

    public string Title =>
        (FilePath is null ? "PesEdit" : $"{Path.GetFileName(FilePath)}{(IsDirty ? " *" : "")} – PesEdit");

    public string SizeText
    {
        get
        {
            if (Pattern is null) return "";
            var b = CombinedBounds();
            return $"{Mm(b.Width)} × {Mm(b.Height)} mm";
        }
    }

    /// <summary>Stitch and colour counts, including a design being added.</summary>
    public string StitchText
    {
        get
        {
            if (Pattern is null) return "";
            var stitches = Pattern.TotalSewnStitches + (Placing?.TotalSewnStitches ?? 0);
            var colours = Pattern.Blocks.Count + (Placing?.Blocks.Count ?? 0);
            return $"{stitches:N0} stitches · {colours} colour{(colours == 1 ? "" : "s")}";
        }
    }

    public bool FitsHoop
    {
        get
        {
            if (Pattern is null) return true;
            var b = CombinedBounds();
            return b.Width <= SelectedHoop.WidthMm * 10 && b.Height <= SelectedHoop.HeightMm * 10;
        }
    }

    public string HoopWarning => FitsHoop ? "" : "Too big for this hoop";

    public string ScalePreview
    {
        get
        {
            if (Target is not { } target) return "";
            var b = target.GetBounds();
            var (ox, oy) = Transforms.ScaleAfter(target, ScaleX / 100, ScaleY / 100);
            var (lx, ly) = Transforms.LargestScaleAfter(target, ScaleX / 100, ScaleY / 100);
            var ofOriginal = Math.Abs(ox - oy) < 0.0005
                ? $"{ox * 100:0}%"
                : $"{ox * 100:0}% × {oy * 100:0}%";
            // A combined design whose parts were resized differently: show the range.
            var mixed = Math.Abs(lx - ox) > 0.0005 || Math.Abs(ly - oy) > 0.0005;
            var ofLargest = Math.Abs(lx - ly) < 0.0005 ? $"{lx * 100:0}%" : $"{lx * 100:0}% × {ly * 100:0}%";
            return mixed
                ? $"New size: {Mm(b.Width * ScaleX / 100)} × {Mm(b.Height * ScaleY / 100)} mm (parts between {ofOriginal} and {ofLargest} of their original size)"
                : $"New size: {Mm(b.Width * ScaleX / 100)} × {Mm(b.Height * ScaleY / 100)} mm ({ofOriginal} of the original)";
        }
    }

    /// <summary>The resulting size relative to the original design, for the warning limits.</summary>
    private (double X, double Y) ScaleFromOriginalAfterResize =>
        Target is null ? (1, 1) : Transforms.ScaleAfter(Target, ScaleX / 100, ScaleY / 100);

    private bool ResizeShrinksTooFar =>
        ScaleFromOriginalAfterResize is var (x, y) && (x < Transforms.SafeScaleMin - 1e-9 || y < Transforms.SafeScaleMin - 1e-9);

    private bool ResizeEnlargesTooFar =>
        Target is not null &&
        Transforms.LargestScaleAfter(Target, ScaleX / 100, ScaleY / 100) is var (x, y) &&
        (x > Transforms.SafeScaleMax + 1e-9 || y > Transforms.SafeScaleMax + 1e-9);

    /// <summary>Warning shown under the resize box, judged against the original size (across several resizes).</summary>
    public string ScaleWarning =>
        ResizeShrinksTooFar
            ? "This takes the design below 80% of its original size. You'll be offered ways to reduce the stitches."
            : ResizeEnlargesTooFar
                ? "This takes the design above 120% of its original size. Stitches may be too loose. Test-sew first."
                : "";

    public bool CanUndo => _undo.Count > 0 && !IsPlacing;
    public bool CanRedo => _redo.Count > 0 && !IsPlacing;

    partial void OnSelectedHoopChanged(Hoop value)
    {
        _settings.HoopName = value.Name;
        _settings.Save();
    }

    partial void OnSelectedFabricChanged(Fabric value)
    {
        _settings.FabricName = value.Name;
        _settings.Save();
    }

    partial void OnShowJumpsChanged(bool value)
    {
        _settings.ShowJumps = value;
        _settings.Save();
    }

    partial void OnScaleXChanged(double value)
    {
        if (LockAspect && Math.Abs(ScaleY - value) > 0.0001) ScaleY = value;
    }

    partial void OnScaleYChanged(double value)
    {
        if (LockAspect && Math.Abs(ScaleX - value) > 0.0001) ScaleX = value;
    }

    // ---------------------------------------------------------------- Files

    [RelayCommand]
    private void Open()
    {
        if (!ConfirmDiscard()) return;
        var path = _dialogs.OpenPes();
        if (path is not null) Load(path);
    }

    /// <summary>Opens a file (also used for drag-and-drop and command-line arguments).</summary>
    public void Load(string path)
    {
        try
        {
            var pattern = PesReader.Read(path);
            if (pattern.Blocks.Count == 0)
            {
                _dialogs.Error("That file doesn't contain any stitches.");
                return;
            }

            _undo.Clear();
            _redo.Clear();
            Placing = null;
            FilePath = path;
            SetPattern(pattern, dirty: false);
            ResetScale();
            _settings.LastFolder = Path.GetDirectoryName(path);
            _settings.Save();
            Status = $"Opened {Path.GetFileName(path)}.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PesFormatException or EndOfStreamException)
        {
            _dialogs.Error($"Couldn't open the design.\n\n{ex.Message}");
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void Save()
    {
        if (FilePath is null) { SaveAs(); return; }
        WriteTo(FilePath, isOverwrite: true);
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private void SaveAs()
    {
        var suggested = FilePath is null
            ? Path.Combine(_settings.LastFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "design.pes")
            : Path.Combine(Path.GetDirectoryName(FilePath)!, Path.GetFileNameWithoutExtension(FilePath) + " (edited).pes");

        var path = _dialogs.SavePes(suggested);
        if (path is null) return;
        if (WriteTo(path, isOverwrite: string.Equals(path, FilePath, StringComparison.OrdinalIgnoreCase)))
            FilePath = path;
    }

    private bool WriteTo(string path, bool isOverwrite)
    {
        if (Pattern is null) return false;

        if (!FitsHoop && !_dialogs.Confirm(
                $"The design ({SizeText}) is bigger than the {SelectedHoop.Name} hoop.\n\nSave anyway?", "Design too big"))
            return false;

        try
        {
            // Keep the untouched original the first time a file she already had is overwritten.
            // Files PesEdit created this session (e.g. via Save as) aren't originals, so get no backup.
            string? backup = null;
            if (isOverwrite && File.Exists(path) && !_savedThisSession.Contains(path))
            {
                backup = Path.Combine(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path) + " (original).pes");
                if (!File.Exists(backup)) File.Copy(path, backup);
                else backup = null;
            }

            Pattern.Name = Path.GetFileNameWithoutExtension(path);
            PesWriter.Write(Pattern, path);
            _savedThisSession.Add(path);
            IsDirty = false;
            Status = backup is null
                ? $"Saved {Path.GetFileName(path)}."
                : $"Saved {Path.GetFileName(path)}. The original was kept as {Path.GetFileName(backup)}.";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            _dialogs.Error($"Couldn't save the design.\n\n{ex.Message}");
            return false;
        }
    }

    /// <summary>Asks about unsaved changes. Returns false if the user cancels.</summary>
    public bool ConfirmDiscard()
    {
        if (!IsDirty && !IsPlacing) return true;
        var message = IsPlacing
            ? "You're still placing an added design.\n\nKeep it and save your changes first?"
            : "Save your changes first?";
        var answer = _dialogs.YesNoCancel(message, "Unsaved changes");
        if (answer is null) return false;
        if (answer == true)
        {
            if (IsPlacing) KeepPlacement();
            Save();
            return !IsDirty;
        }
        Placing = null;
        return true;
    }

    // ---------------------------------------------------------------- Undo / redo

    [RelayCommand(CanExecute = nameof(CanUndo))]
    private void Undo()
    {
        if (_undo.Count == 0 || Pattern is null) return;
        _redo.Push(Pattern);
        SetPattern(_undo.Pop(), dirty: true);
        Status = "Undone.";
    }

    [RelayCommand(CanExecute = nameof(CanRedo))]
    private void Redo()
    {
        if (_redo.Count == 0 || Pattern is null) return;
        _undo.Push(Pattern);
        SetPattern(_redo.Pop(), dirty: true);
        Status = "Redone.";
    }

    /// <summary>Applies an edit to a copy of the design, keeping the previous version for undo.</summary>
    private void Edit(Action<EmbPattern> change, string status, int? selectAfter = null) =>
        Edit(p => { change(p); return status; }, selectAfter);

    /// <summary>As above, for edits that work out their own status message (e.g. counts of stitches removed).</summary>
    private void Edit(Func<EmbPattern, string> change, int? selectAfter = null)
    {
        if (Pattern is null) return;
        var next = Pattern.Clone();
        var status = change(next);

        _undo.Push(Pattern);
        if (_undo.Count > MaxUndo)
        {
            var keep = _undo.Take(MaxUndo).Reverse().ToList();
            _undo.Clear();
            foreach (var p in keep) _undo.Push(p);
        }
        _redo.Clear();

        SetPattern(next, dirty: true, selectAfter ?? SelectedBlockIndex);
        Status = status;
    }

    private void SetPattern(EmbPattern pattern, bool dirty, int selectIndex = -1)
    {
        Pattern = pattern;
        IsDirty = dirty;

        Blocks.Clear();
        for (var i = 0; i < pattern.Blocks.Count; i++)
            Blocks.Add(new BlockViewModel(i, pattern.Blocks[i]));
        SelectedBlock = selectIndex >= 0 && selectIndex < Blocks.Count ? Blocks[selectIndex] : null;

        Version++;
        OnPropertyChanged(nameof(SizeText));
        OnPropertyChanged(nameof(StitchText));
        OnPropertyChanged(nameof(FitsHoop));
        OnPropertyChanged(nameof(HoopWarning));
        OnPropertyChanged(nameof(ScalePreview));
        OnPropertyChanged(nameof(ScaleWarning));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        UndoCommand.NotifyCanExecuteChanged();
        RedoCommand.NotifyCanExecuteChanged();
    }

    // ---------------------------------------------------------------- Colour blocks

    /// <summary>
    /// Applies a rotate/flip/resize to whatever the tools currently act on: the design being added
    /// (no undo step until it's kept; Cancel discards it all), or the whole design (with undo).
    /// </summary>
    private void EditTarget(Func<EmbPattern, string> change)
    {
        if (Placing is null)
        {
            Edit(change);
            return;
        }
        var next = Placing.Clone();
        var status = change(next);
        Placing = next;
        PlacingVersion++;
        Status = $"Added design: {status}";
    }

    private void EditTarget(Action<EmbPattern> change, string status) =>
        EditTarget(p => { change(p); return status; });

    // ---------------------------------------------------------------- Adding a design

    [RelayCommand(CanExecute = nameof(CanAddDesign))]
    private void AddDesign()
    {
        var path = _dialogs.OpenPes();
        if (path is not null) AddDesign(path);
    }

    /// <summary>
    /// Reads another design and places it beside the current one, at the same size, ready to be
    /// moved into position. Nothing changes until Keep.
    /// </summary>
    public void AddDesign(string path)
    {
        if (Pattern is null || IsPlacing) return;
        try
        {
            var added = PesReader.Read(path);
            if (added.Blocks.Count == 0)
            {
                _dialogs.Error("That file doesn't contain any stitches.");
                return;
            }

            var (dx, dy) = Transforms.SuggestPlacement(Pattern, added, SelectedHoop.WidthMm * 10, SelectedHoop.HeightMm * 10);
            Transforms.Translate(added, dx, dy);

            SelectedBlock = null;
            PlacingName = Path.GetFileName(path);
            Placing = added;
            PlacingVersion++;
            ResetScale();
            Status = $"Placing {PlacingName}. Drag it into position, then press Keep (or Cancel if it doesn't look right).";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PesFormatException or EndOfStreamException)
        {
            _dialogs.Error($"Couldn't open the design to add.\n\n{ex.Message}");
        }
    }

    /// <summary>Moves the design being added, in 0.1 mm units. Rounded so stitch positions stay exact.</summary>
    public void MovePlacing(double dx, double dy)
    {
        if (Placing is null) return;
        dx = Math.Round(dx);
        dy = Math.Round(dy);
        if (dx == 0 && dy == 0) return;
        var next = Placing.Clone();
        Transforms.Translate(next, dx, dy);
        Placing = next;
        PlacingVersion++;
    }

    /// <summary>Arrow buttons and keys. Parameter "dx,dy" in 0.1 mm, e.g. "-10,0" = 1 mm left.</summary>
    [RelayCommand(CanExecute = nameof(IsPlacing))]
    private void Nudge(string? step)
    {
        if (step?.Split(',') is not [var xs, var ys] ||
            !double.TryParse(xs, NumberStyles.Float, CultureInfo.InvariantCulture, out var dx) ||
            !double.TryParse(ys, NumberStyles.Float, CultureInfo.InvariantCulture, out var dy))
            return;
        MovePlacing(dx, dy);
    }

    [RelayCommand(CanExecute = nameof(IsPlacing))]
    private void KeepPlacement()
    {
        if (Placing is not { } added) return;
        var name = PlacingName;
        Placing = null;
        Edit(p =>
        {
            var count = Transforms.Append(p, added);
            return $"Added {name} ({count} colour{(count == 1 ? "" : "s")}, sewn after the existing ones). Undo removes it.";
        }, selectAfter: -1);
        ResetScale();
    }

    [RelayCommand(CanExecute = nameof(IsPlacing))]
    private void CancelPlacement()
    {
        if (Placing is null) return;
        Placing = null;
        ResetScale();
        Status = $"Didn't add {PlacingName}.";
    }

    // ---------------------------------------------------------------- Colour blocks

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void SetColor(PaletteThreadViewModel? thread)
    {
        if (thread is null || SelectedBlock is not { } block) return;
        if (Pattern!.Blocks[block.Index].PecColorIndex == thread.Index) return;
        Edit(p => Transforms.SetColor(p, block.Index, thread.Index), $"Colour {block.Number} is now {thread.Thread.DisplayName}.");
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MoveUp()
    {
        if (SelectedBlock is not { Index: > 0 } block) return;
        Edit(p => Transforms.MoveBlock(p, block.Index, -1), $"Moved colour {block.Number} earlier.", block.Index - 1);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void MoveDown()
    {
        if (SelectedBlock is not { } block || block.Index >= Blocks.Count - 1) return;
        Edit(p => Transforms.MoveBlock(p, block.Index, +1), $"Moved colour {block.Number} later.", block.Index + 1);
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void DeleteBlock()
    {
        if (SelectedBlock is not { } block) return;
        if (Blocks.Count <= 1)
        {
            _dialogs.Error("A design must keep at least one colour.");
            return;
        }
        if (!_dialogs.Confirm($"Delete colour {block.Number} ({block.ThreadName}, {block.StitchCount:N0} stitches)?\n\nYou can undo this.", "Delete colour"))
            return;
        Edit(p => Transforms.DeleteBlock(p, block.Index), $"Deleted colour {block.Number}.", Math.Min(block.Index, Blocks.Count - 2));
    }

    [RelayCommand(CanExecute = nameof(CanEditColours))]
    private void MergeColors()
    {
        var test = Pattern!.Clone();
        var count = Transforms.MergeAdjacentSameColors(test);
        if (count == 0)
        {
            Status = "No neighbouring colours are the same, so there's nothing to merge.";
            return;
        }
        Edit(p => Transforms.MergeAdjacentSameColors(p), $"Merged {count} repeated colour change{(count == 1 ? "" : "s")}.", -1);
    }

    // ---------------------------------------------------------------- Whole-design transforms

    [RelayCommand(CanExecute = nameof(HasPattern))]
    private void RotateLeft() => EditTarget(p => Transforms.Rotate(p, -90), "Rotated 90° anticlockwise.");

    [RelayCommand(CanExecute = nameof(HasPattern))]
    private void RotateRight() => EditTarget(p => Transforms.Rotate(p, 90), "Rotated 90° clockwise.");

    [RelayCommand(CanExecute = nameof(HasPattern))]
    private void RotateCustom()
    {
        if (CustomAngle is 0 or < -360 or > 360) return;
        var angle = CustomAngle;
        EditTarget(p => Transforms.Rotate(p, angle), $"Rotated {angle.ToString("0.#", CultureInfo.CurrentCulture)}° clockwise.");
    }

    [RelayCommand(CanExecute = nameof(HasPattern))]
    private void MirrorHorizontal() => EditTarget(Transforms.MirrorHorizontal, "Flipped left to right.");

    [RelayCommand(CanExecute = nameof(HasPattern))]
    private void MirrorVertical() => EditTarget(Transforms.MirrorVertical, "Flipped top to bottom.");

    [RelayCommand(CanExecute = nameof(HasPattern))]
    private void ApplyScale()
    {
        if (ScaleX is < 10 or > 500 || ScaleY is < 10 or > 500)
        {
            _dialogs.Error("Enter a size between 10% and 500%.");
            return;
        }
        if (Math.Abs(ScaleX - 100) < 0.001 && Math.Abs(ScaleY - 100) < 0.001) return;

        // Warnings are judged against the original size, so several small shrinks add up.
        var option = ShrinkOption.ResizeOnly;
        if (ResizeShrinksTooFar)
        {
            var (ox, oy) = ScaleFromOriginalAfterResize;
            if (_dialogs.AskShrinkOption(Math.Min(ox, oy) * 100) is not { } chosen) return;
            option = chosen;
        }
        else if (ResizeEnlargesTooFar && !_dialogs.Confirm(ScaleWarning + "\n\nResize anyway?", "Resize"))
        {
            return;
        }

        var (sx, sy) = (ScaleX / 100, ScaleY / 100);
        var label = $"Resized to {ScaleX:0.#}% × {ScaleY:0.#}%";
        EditTarget(p =>
        {
            var before = p.TotalSewnStitches;
            Transforms.Scale(p, sx, sy);

            switch (option)
            {
                case ShrinkOption.RemoveShortStitches:
                    StitchOptimizer.RemoveShortStitches(p);
                    break;
                case ShrinkOption.ThinOut:
                    StitchOptimizer.RestoreOriginalDensity(p);
                    StitchOptimizer.RemoveShortStitches(p);
                    break;
            }

            var after = p.TotalSewnStitches;
            return option == ShrinkOption.ResizeOnly
                ? $"{label}."
                : $"{label}. Stitches: {before:N0} → {after:N0} ({before - after:N0} removed). Sew a test piece before using it.";
        });
        ResetScale();
    }

    private void ResetScale()
    {
        ScaleX = 100;
        ScaleY = 100;
        OnPropertyChanged(nameof(ScalePreview));
    }

    private static string Mm(double tenthsOfMm) => (tenthsOfMm / 10).ToString("0.0", CultureInfo.CurrentCulture);
}
