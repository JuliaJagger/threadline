using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Threadline.Prototype;

public partial class MainWindow : Window
{
    private const uint WdaExcludeFromCapture = 0x00000011;
    private const int MaxImageBytes = 8 * 1024 * 1024;
    private const int MaxNoteBytes = 32 * 1024 * 1024;
    private const int MaxImagePixels = 16_000_000;
    private readonly string dataDirectory = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Threadline", "Prototype");
    private string NotePath => Path.Combine(dataDirectory, "scratchpad.json");
    private readonly DispatcherTimer saveTimer = new() { Interval = TimeSpan.FromMilliseconds(900) };
    private bool isReady, dirty, storageReadFailed;

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowDisplayAffinity(IntPtr hwnd, uint dwAffinity);
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowDisplayAffinity(IntPtr hwnd, out uint dwAffinity);

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ApplyPrivacy();
        Loaded += (_, _) => { ApplyPrivacy(); Editor.Focus(); };
        saveTimer.Tick += (_, _) => { saveTimer.Stop(); if (dirty) SaveNote(); };
        DataObject.AddPastingHandler(Editor, OnPasting);
        LoadNote();
        isReady = true;
        Closing += OnClosing;
    }

    private void ApplyPrivacy()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        bool requestOk = hwnd != IntPtr.Zero && SetWindowDisplayAffinity(hwnd, WdaExcludeFromCapture);
        int error = requestOk ? 0 : Marshal.GetLastWin32Error();
        bool readBack = requestOk && GetWindowDisplayAffinity(hwnd, out uint affinity)
            && affinity == WdaExcludeFromCapture;
        PrivacyStatus.Text = readBack
            ? "Capture exclusion requested and confirmed by Windows. Meeting software still needs testing."
            : $"Capture exclusion not verified (Windows error {error}). Hide this window or share only the intended application.";
        PrivacyStatus.Foreground = new SolidColorBrush(Color.FromRgb(121, 86, 33));
    }

    private void PinChanged(object sender, RoutedEventArgs e)
    { if (sender is CheckBox check) Topmost = check.IsChecked == true; }
    private void Recheck_Click(object sender, RoutedEventArgs e) => ApplyPrivacy();
    private void Hide_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Save_Click(object sender, RoutedEventArgs e) => SaveNote();
    private void PasteImage_Click(object sender, RoutedEventArgs e) => PasteImage();

    private void Editor_Changed(object sender, TextChangedEventArgs e)
    {
        if (!isReady || storageReadFailed) return;
        dirty = true;
        SaveStatus.Text = "Unsaved changes…";
        saveTimer.Stop();
        saveTimer.Start();
    }

    // Accept only text or explicitly copied images, not arbitrary XAML/RTF clipboard objects.
    private void Editor_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.V && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
        {
            try
            {
                if (Clipboard.ContainsImage())
                {
                    e.Handled = true;
                    PasteImage();
                }
            }
            catch (ExternalException) { e.Handled = true; SaveStatus.Text = "Clipboard busy. Try again."; }
        }
    }

    private void OnPasting(object sender, DataObjectPastingEventArgs e)
    {
        if (storageReadFailed) { e.CancelCommand(); return; }
        try
        {
            if (Clipboard.ContainsImage()) { e.CancelCommand(); PasteImage(); return; }
            if (e.DataObject.GetDataPresent(DataFormats.UnicodeText))
                e.FormatToApply = DataFormats.UnicodeText;
            else if (e.DataObject.GetDataPresent(DataFormats.Text))
                e.FormatToApply = DataFormats.Text;
            else e.CancelCommand();
        }
        catch (ExternalException) { e.CancelCommand(); SaveStatus.Text = "Clipboard busy. Try again."; }
    }

    private void PasteImage()
    {
        if (storageReadFailed) return;
        try
        {
            var bitmap = Clipboard.GetImage();
            if (bitmap is null) { SaveStatus.Text = "No image found on clipboard."; return; }
            if ((long)bitmap.PixelWidth * bitmap.PixelHeight > MaxImagePixels)
            { SaveStatus.Text = "Image too large for prototype. Use a smaller fictional screenshot."; return; }
            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = new MemoryStream();
            encoder.Save(stream);
            if (stream.Length > MaxImageBytes)
            { SaveStatus.Text = "Image exceeds the 8 MB prototype limit."; return; }
            var bytes = stream.ToArray();
            var image = CreateImage(bytes);
            Editor.Selection.Text = "";
            var insertion = Editor.CaretPosition.GetInsertionPosition(LogicalDirection.Forward);
            var container = new InlineUIContainer(image, insertion);
            Editor.CaretPosition = container.ElementEnd.GetInsertionPosition(LogicalDirection.Forward);
            Editor.Focus();
            dirty = true;
            SaveNote();
        }
        catch (Exception ex) when (ex is ExternalException or InvalidOperationException or ArgumentException
            or IOException or NotSupportedException)
        {
            SaveStatus.Text = "Could not paste image. Try a smaller synthetic screenshot.";
        }
    }

    private static Image CreateImage(byte[] png)
    {
        if (png.Length > MaxImageBytes) throw new InvalidDataException("Image too large.");
        using var stream = new MemoryStream(png, writable: false);
        var bitmap = new BitmapImage();
        bitmap.BeginInit();
        bitmap.CacheOption = BitmapCacheOption.OnLoad;
        bitmap.StreamSource = stream;
        bitmap.EndInit();
        if ((long)bitmap.PixelWidth * bitmap.PixelHeight > MaxImagePixels)
            throw new InvalidDataException("Image dimensions too large.");
        bitmap.Freeze();
        return new Image
        {
            Source = bitmap, Tag = png, Width = Math.Min(245, bitmap.Width),
            Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(2, 4, 2, 4), ToolTip = "Pasted screenshot",
        };
    }

    // Persist only typed text/image data, never load arbitrary XAML from the file.
    private sealed class Note
    {
        public Note() { }
        public int Version { get; set; } = 1;
        public List<List<Part>> Paragraphs { get; set; } = new();
    }
    private sealed class Part
    {
        public Part() { }
        public string Kind { get; set; } = "text";
        public string? Text { get; set; }
        public byte[]? Png { get; set; }
    }

    private static void CollectInlines(InlineCollection inlines, List<Part> parts)
    {
        foreach (Inline inline in inlines)
        {
            switch (inline)
            {
                case Run r: parts.Add(new Part { Text = r.Text }); break;
                case LineBreak: parts.Add(new Part { Kind = "linebreak" }); break;
                case InlineUIContainer c when c.Child is Image image && image.Tag is byte[] bytes:
                    parts.Add(new Part { Kind = "image", Png = bytes }); break;
                case Span s: CollectInlines(s.Inlines, parts); break;
            }
        }
    }

    private void LoadNote()
    {
        if (!File.Exists(NotePath)) return;
        try
        {
            if (new FileInfo(NotePath).Length > MaxNoteBytes) throw new InvalidDataException("Note too large.");
            var note = JsonSerializer.Deserialize<Note>(File.ReadAllBytes(NotePath))
                ?? throw new InvalidDataException("Invalid note.");
            if (note.Version != 1) throw new InvalidDataException("Unknown note format.");
            var document = new FlowDocument();
            foreach (var parts in note.Paragraphs)
            {
                var p = new Paragraph { Margin = new Thickness(0, 0, 0, 6) };
                foreach (var part in parts)
                {
                    if (part.Kind == "text") p.Inlines.Add(new Run(part.Text ?? ""));
                    else if (part.Kind == "linebreak") p.Inlines.Add(new LineBreak());
                    else if (part.Kind == "image" && part.Png is not null)
                        p.Inlines.Add(new InlineUIContainer(CreateImage(part.Png)));
                    else throw new InvalidDataException("Unknown note part.");
                }
                document.Blocks.Add(p);
            }
            if (document.Blocks.Count == 0) document.Blocks.Add(new Paragraph());
            Editor.Document = document;
            SaveStatus.Text = "Loaded local scratchpad";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or ArgumentException or InvalidOperationException or NotSupportedException)
        {
            storageReadFailed = true;
            Editor.IsReadOnly = true;
            SaveStatus.Text = "Could not load saved notes. Original file preserved; editing disabled.";
        }
    }

    private bool SaveNote()
    {
        if (storageReadFailed) return false;
        if (!dirty && File.Exists(NotePath)) { SaveStatus.Text = "Saved locally"; return true; }
        try
        {
            var note = new Note();
            foreach (Block block in Editor.Document.Blocks)
            {
                if (block is not Paragraph paragraph)
                    throw new InvalidDataException("Unsupported note block.");
                var parts = new List<Part>();
                CollectInlines(paragraph.Inlines, parts);
                note.Paragraphs.Add(parts);
            }
            var bytes = JsonSerializer.SerializeToUtf8Bytes(note);
            if (bytes.Length > MaxNoteBytes) throw new InvalidDataException("Scratchpad too large.");
            Directory.CreateDirectory(dataDirectory);
            var temp = NotePath + ".tmp";
            File.WriteAllBytes(temp, bytes);
            if (File.Exists(NotePath)) File.Replace(temp, NotePath, NotePath + ".bak");
            else File.Move(temp, NotePath);
            dirty = false;
            SaveStatus.Text = $"Saved locally at {DateTime.Now:HH:mm:ss}";
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or InvalidOperationException or NotSupportedException)
        {
            SaveStatus.Text = "Save failed. Your notes are still open; try Save now.";
            return false;
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        saveTimer.Stop();
        if (dirty && !SaveNote())
        {
            e.Cancel = true;
            SaveStatus.Text = "Unsaved notes — close cancelled. Resolve the save error and retry.";
        }
    }
}
