using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using Windows.ApplicationModel.DataTransfer;
using Windows.System;
using Windows.Storage;
using Windows.Storage.Pickers;
using WinRT.Interop;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace PictureViewer;

/// <summary>
/// The main content page displayed inside the application window.
/// Add your UI logic, event handlers, and data binding here.
/// </summary>
public sealed partial class MainPage : Page, INotifyPropertyChanged
{
    private static readonly HashSet<string> SupportedExtensions = new(
        StringComparer.OrdinalIgnoreCase)
    {
        ".bmp", ".gif", ".heic", ".jfif", ".jpeg", ".jpg", ".png", ".webp"
    };

    private const string LastFolderSettingKey = "LastOpenedFolder";
    private int _fullscreenPictureIndex = -1;
    private int _fullscreenLoadVersion;
    private string _statusText = "Wählen Sie einen Ordner, um Bilder anzuzeigen.";

    public event PropertyChangedEventHandler? PropertyChanged;

    public ObservableCollection<PictureItem> Pictures { get; } = [];

    public string StatusText
    {
        get => _statusText;
        private set
        {
            if (_statusText == value)
            {
                return;
            }

            _statusText = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(StatusVisibility));
        }
    }

    public Visibility StatusVisibility =>
        Pictures.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

    public MainPage()
    {
        InitializeComponent();
        FullscreenOverlay.AddHandler(
            UIElement.PointerWheelChangedEvent,
            new PointerEventHandler(FullscreenOverlay_PointerWheelChanged),
            handledEventsToo: true);
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);

        string? folderPath = e.Parameter as string;
        if (string.IsNullOrWhiteSpace(folderPath))
        {
            folderPath = await ReadLastFolderAsync();
        }

        if (!string.IsNullOrWhiteSpace(folderPath) && Directory.Exists(folderPath))
        {
            await LoadFolderAsync(await StorageFolder.GetFolderFromPathAsync(folderPath));
        }
    }

    private async void OpenFolderButton_Click(object sender, RoutedEventArgs e)
    {
        var folderPicker = new FolderPicker
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary
        };
        folderPicker.FileTypeFilter.Add("*");

        InitializeWithWindow.Initialize(
            folderPicker,
            WindowNative.GetWindowHandle(((App)Application.Current).ApplicationWindow));

        StorageFolder? folder = await folderPicker.PickSingleFolderAsync();
        if (folder is null)
        {
            return;
        }

        await LoadFolderAsync(folder);
    }

    private async Task LoadFolderAsync(StorageFolder folder)
    {
        await SaveLastFolderAsync(folder.Path);
        Pictures.Clear();
        StatusText = "Bilder werden geladen...";

        IReadOnlyList<StorageFile> files = await folder.GetFilesAsync();
        foreach (StorageFile file in files
            .Where(file => SupportedExtensions.Contains(file.FileType))
            .OrderBy(file => file.Name, StringComparer.OrdinalIgnoreCase))
        {
            var thumbnail = new BitmapImage
            {
                DecodePixelWidth = 360,
                UriSource = new Uri(file.Path)
            };
            Pictures.Add(new PictureItem(file.Name, file.Path, thumbnail));
        }

        StatusText = Pictures.Count == 0
            ? "Dieser Ordner enthält keine unterstützten Bilder."
            : string.Empty;
    }

    private static async Task<string?> ReadLastFolderAsync()
    {
        string settingsPath = GetLastFolderSettingsPath();
        if (!File.Exists(settingsPath))
        {
            return null;
        }

        return (await File.ReadAllTextAsync(settingsPath)).Trim();
    }

    private static async Task SaveLastFolderAsync(string folderPath)
    {
        string settingsPath = GetLastFolderSettingsPath();
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        await File.WriteAllTextAsync(settingsPath, folderPath);
    }

    private static string GetLastFolderSettingsPath()
    {
        string appDataPath = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(appDataPath, "PictureViewer", LastFolderSettingKey + ".txt");
    }

    private async void PictureGrid_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not PictureItem picture)
        {
            return;
        }

        _fullscreenPictureIndex = Pictures.IndexOf(picture);
        await ShowFullscreenPictureAsync();
        FullscreenOverlay.Visibility = Visibility.Visible;
        FullscreenOverlay.Focus(FocusState.Programmatic);
    }

    private async void CopyPictureMenuItem_Click(object sender, RoutedEventArgs e)
    {
        PictureItem? picture = GetContextMenuPicture(sender);
        if (picture is null)
        {
            return;
        }

        try
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(picture.Path);
            var data = new DataPackage();
            data.RequestedOperation = DataPackageOperation.Copy;
            data.SetStorageItems([file]);
            Clipboard.SetContent(data);
            StatusText = $"{picture.Name} wurde in die Zwischenablage kopiert.";
        }
        catch (FileNotFoundException)
        {
            await ShowErrorAsync("Die Datei wurde nicht gefunden.");
        }
        catch (UnauthorizedAccessException)
        {
            await ShowErrorAsync("Die Datei konnte nicht kopiert werden.");
        }
        catch (COMException)
        {
            await ShowErrorAsync("Die Datei konnte nicht kopiert werden.");
        }
    }

    private async void RenamePictureMenuItem_Click(object sender, RoutedEventArgs e)
    {
        PictureItem? picture = GetContextMenuPicture(sender);
        if (picture is null)
        {
            return;
        }

        var nameBox = new TextBox
        {
            Text = picture.Name
        };
        var dialog = new ContentDialog
        {
            Title = "Bild umbenennen",
            Content = nameBox,
            PrimaryButtonText = "Umbenennen",
            CloseButtonText = "Abbrechen",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        string newName = nameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(newName) ||
            Path.GetInvalidFileNameChars().Any(newName.Contains) ||
            !string.Equals(
                Path.GetExtension(newName),
                Path.GetExtension(picture.Name),
                StringComparison.OrdinalIgnoreCase))
        {
            await ShowErrorAsync(
                "Der Name ist ungültig. Die Dateiendung muss beibehalten werden.");
            return;
        }

        try
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(picture.Path);
            await file.RenameAsync(
                newName,
                NameCollisionOption.FailIfExists);
            picture.Name = file.Name;
            picture.Path = file.Path;
            ReorderPictures();
        }
        catch (IOException)
        {
            await ShowErrorAsync(
                "Die Datei konnte nicht umbenannt werden. Prüfen Sie, ob der Name bereits existiert.");
        }
        catch (UnauthorizedAccessException)
        {
            await ShowErrorAsync("Die Datei konnte nicht umbenannt werden.");
        }
        catch (COMException)
        {
            await ShowErrorAsync(
                "Die Datei konnte nicht umbenannt werden. Prüfen Sie, ob der Name bereits existiert.");
        }
    }

    private async void DeletePictureMenuItem_Click(object sender, RoutedEventArgs e)
    {
        PictureItem? picture = GetContextMenuPicture(sender);
        if (picture is null)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Bild löschen",
            Content = $"„{picture.Name}“ wirklich löschen?",
            PrimaryButtonText = "Löschen",
            CloseButtonText = "Abbrechen",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        try
        {
            StorageFile file = await StorageFile.GetFileFromPathAsync(picture.Path);
            await file.DeleteAsync();
            Pictures.Remove(picture);
            UpdateEmptyStatus();
        }
        catch (FileNotFoundException)
        {
            Pictures.Remove(picture);
            UpdateEmptyStatus();
        }
        catch (UnauthorizedAccessException)
        {
            await ShowErrorAsync("Die Datei konnte nicht gelöscht werden.");
        }
        catch (COMException)
        {
            await ShowErrorAsync("Die Datei konnte nicht gelöscht werden.");
        }
    }

    private PictureItem? GetContextMenuPicture(object sender)
    {
        string? picturePath = (sender as MenuFlyoutItem)?.Tag as string;
        return picturePath is null
            ? null
            : Pictures.FirstOrDefault(
                picture => string.Equals(
                    picture.Path,
                    picturePath,
                    StringComparison.OrdinalIgnoreCase));
    }

    private void ReorderPictures()
    {
        PictureItem[] orderedPictures = Pictures
            .OrderBy(picture => picture.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        Pictures.Clear();
        foreach (PictureItem picture in orderedPictures)
        {
            Pictures.Add(picture);
        }
    }

    private void UpdateEmptyStatus()
    {
        StatusText = Pictures.Count == 0
            ? "Dieser Ordner enthält keine unterstützten Bilder."
            : string.Empty;
    }

    private async Task ShowErrorAsync(string message)
    {
        var dialog = new ContentDialog
        {
            Title = "Fehler",
            Content = message,
            CloseButtonText = "OK",
            XamlRoot = XamlRoot
        };
        await dialog.ShowAsync();
    }

    private async void FullscreenOverlay_PointerWheelChanged(
        object sender,
        PointerRoutedEventArgs e)
    {
        if (_fullscreenPictureIndex < 0 ||
            Pictures.Count < 2)
        {
            return;
        }

        int wheelDelta = e.GetCurrentPoint(FullscreenScrollViewer).Properties.MouseWheelDelta;
        if (wheelDelta == 0)
        {
            return;
        }

        int direction = wheelDelta > 0 ? -1 : 1;
        await NavigateFullscreenPictureAsync(direction);
        e.Handled = true;
    }

    private async void PreviousPictureButton_Click(object sender, RoutedEventArgs e)
    {
        await NavigateFullscreenPictureAsync(-1);
    }

    private async void NextPictureButton_Click(object sender, RoutedEventArgs e)
    {
        await NavigateFullscreenPictureAsync(1);
    }

    private async Task NavigateFullscreenPictureAsync(int direction)
    {
        if (_fullscreenPictureIndex < 0 || Pictures.Count < 2)
        {
            return;
        }

        _fullscreenPictureIndex =
            (_fullscreenPictureIndex + direction + Pictures.Count) % Pictures.Count;
        await ShowFullscreenPictureAsync();
    }

    private async Task ShowFullscreenPictureAsync()
    {
        int loadVersion = ++_fullscreenLoadVersion;
        PictureItem picture = Pictures[_fullscreenPictureIndex];
        FullscreenImage.Source = new BitmapImage
        {
            UriSource = new Uri(picture.Path)
        };
        PromptOverlay.Visibility = Visibility.Collapsed;
        PromptText.Text = string.Empty;
        NegativePromptText.Text = string.Empty;
        NegativePromptPanel.Visibility = Visibility.Collapsed;
        CopyNegativePromptButton.Visibility = Visibility.Collapsed;
        ModelsOverlay.Visibility = Visibility.Collapsed;
        ModelsText.Text = string.Empty;

        EmbeddedImageMetadata metadata = await EmbeddedPromptReader.ReadAsync(picture.Path);
        if (loadVersion != _fullscreenLoadVersion)
        {
            return;
        }

        PromptText.Text = metadata.PositivePrompt ?? string.Empty;
        NegativePromptText.Text = metadata.NegativePrompt ?? string.Empty;
        bool hasNegativePrompt = !string.IsNullOrWhiteSpace(metadata.NegativePrompt);
        NegativePromptPanel.Visibility = hasNegativePrompt
            ? Visibility.Visible
            : Visibility.Collapsed;
        CopyNegativePromptButton.Visibility = hasNegativePrompt
            ? Visibility.Visible
            : Visibility.Collapsed;
        PromptOverlay.Visibility = string.IsNullOrWhiteSpace(metadata.PositivePrompt) &&
                                   !hasNegativePrompt
            ? Visibility.Collapsed
            : Visibility.Visible;
        ModelsText.Text = metadata.Models;
        ModelsOverlay.Visibility = string.IsNullOrWhiteSpace(metadata.Models)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void CloseFullscreenButton_Click(object sender, RoutedEventArgs e)
    {
        CloseFullscreen();
    }

    private void CopyPromptButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(PromptText.Text))
        {
            return;
        }

        var data = new DataPackage();
        data.SetText(PromptText.Text);
        Clipboard.SetContent(data);
    }

    private void CopyNegativePromptButton_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NegativePromptText.Text))
        {
            return;
        }

        var data = new DataPackage();
        data.SetText(NegativePromptText.Text);
        Clipboard.SetContent(data);
    }

    private void FullscreenOverlay_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            CloseFullscreen();
            e.Handled = true;
        }
    }

    private void CloseFullscreen()
    {
        FullscreenOverlay.Visibility = Visibility.Collapsed;
        FullscreenImage.Source = null;
        PromptOverlay.Visibility = Visibility.Collapsed;
        ModelsOverlay.Visibility = Visibility.Collapsed;
        _fullscreenPictureIndex = -1;
        _fullscreenLoadVersion++;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

public sealed class PictureItem(
    string name,
    string path,
    BitmapImage thumbnail) : INotifyPropertyChanged
{
    private string _name = name;
    private string _path = path;
    private BitmapImage _thumbnail = thumbnail;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
            {
                return;
            }

            _name = value;
            OnPropertyChanged();
        }
    }

    public string Path
    {
        get => _path;
        set
        {
            if (_path == value)
            {
                return;
            }

            _path = value;
            OnPropertyChanged();
        }
    }

    public BitmapImage Thumbnail
    {
        get => _thumbnail;
        set
        {
            if (ReferenceEquals(_thumbnail, value))
            {
                return;
            }

            _thumbnail = value;
            OnPropertyChanged();
        }
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

internal static class EmbeddedPromptReader
{
    private static readonly byte[] PngSignature =
        [137, 80, 78, 71, 13, 10, 26, 10];

    public static async Task<EmbeddedImageMetadata> ReadAsync(string path)
    {
        try
        {
            byte[] data = await File.ReadAllBytesAsync(path);
            return data.AsSpan().StartsWith(PngSignature)
                ? ReadPng(data)
                : ReadJpeg(data);
        }
        catch (IOException)
        {
            return EmbeddedImageMetadata.Empty;
        }
        catch (UnauthorizedAccessException)
        {
            return EmbeddedImageMetadata.Empty;
        }
    }

    private static EmbeddedImageMetadata ReadPng(byte[] data)
    {
        Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
        int offset = PngSignature.Length;

        while (offset + 12 <= data.Length)
        {
            int length = ReadInt32BigEndian(data, offset);
            if (length < 0 || offset + 12L + length > data.Length)
            {
                break;
            }

            string type = Encoding.ASCII.GetString(data, offset + 4, 4);
            ReadOnlySpan<byte> chunk = data.AsSpan(offset + 8, length);

            if (type == "tEXt")
            {
                AddTextChunk(values, chunk, compressed: false);
            }
            else if (type == "zTXt")
            {
                AddTextChunk(values, chunk, compressed: true);
            }
            else if (type == "iTXt")
            {
                AddInternationalTextChunk(values, chunk);
            }
            else if (type == "eXIf")
            {
                string? exifPrompt = ReadExif(chunk);
                if (exifPrompt is not null)
                {
                    values["ExifPrompt"] = exifPrompt;
                }
            }
            else if (type == "IEND")
            {
                break;
            }

            offset += length + 12;
        }

        return CreateMetadata(values.Values, SelectPrompt(values));
    }

    private static void AddTextChunk(
        IDictionary<string, string> values,
        ReadOnlySpan<byte> chunk,
        bool compressed)
    {
        int separator = chunk.IndexOf((byte)0);
        if (separator < 1)
        {
            return;
        }

        string keyword = Encoding.Latin1.GetString(chunk[..separator]);
        ReadOnlySpan<byte> text = chunk[(separator + 1)..];

        if (compressed)
        {
            if (text.IsEmpty || text[0] != 0)
            {
                return;
            }

            text = Decompress(text[1..]);
        }

        values[keyword] = Encoding.Latin1.GetString(text);
    }

    private static void AddInternationalTextChunk(
        IDictionary<string, string> values,
        ReadOnlySpan<byte> chunk)
    {
        int keywordEnd = chunk.IndexOf((byte)0);
        if (keywordEnd < 1 || keywordEnd + 5 > chunk.Length)
        {
            return;
        }

        int compressionFlag = chunk[keywordEnd + 1];
        int cursor = keywordEnd + 3;
        int languageEnd = FindNull(chunk, cursor);
        if (languageEnd < 0)
        {
            return;
        }

        int translatedEnd = FindNull(chunk, languageEnd + 1);
        if (translatedEnd < 0)
        {
            return;
        }

        ReadOnlySpan<byte> text = chunk[(translatedEnd + 1)..];
        if (compressionFlag == 1)
        {
            text = Decompress(text);
        }

        string keyword = Encoding.Latin1.GetString(chunk[..keywordEnd]);
        values[keyword] = Encoding.UTF8.GetString(text);
    }

    private static byte[] Decompress(ReadOnlySpan<byte> compressed)
    {
        using var input = new MemoryStream(compressed.ToArray());
        using var zlib = new ZLibStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        zlib.CopyTo(output);
        return output.ToArray();
    }

    private static EmbeddedImageMetadata ReadJpeg(byte[] data)
    {
        if (data.Length < 4 || data[0] != 0xff || data[1] != 0xd8)
        {
            return EmbeddedImageMetadata.Empty;
        }

        int offset = 2;
        while (offset + 4 <= data.Length)
        {
            if (data[offset++] != 0xff)
            {
                continue;
            }

            while (offset < data.Length && data[offset] == 0xff)
            {
                offset++;
            }

            if (offset >= data.Length)
            {
                break;
            }

            byte marker = data[offset++];
            if (marker == 0xda || marker == 0xd9)
            {
                break;
            }

            if (offset + 2 > data.Length)
            {
                break;
            }

            int length = (data[offset] << 8) | data[offset + 1];
            if (length < 2 || offset + length > data.Length)
            {
                break;
            }

            string? prompt = ReadJpegSegment(
                marker,
                data.AsSpan(offset + 2, length - 2));
            if (prompt is not null)
            {
                return CreateMetadata([prompt], prompt);
            }

            offset += length;
        }

        return EmbeddedImageMetadata.Empty;
    }

    private static EmbeddedImageMetadata CreateMetadata(
        IEnumerable<string> metadataValues,
        string? prompt)
    {
        List<string> models = [];
        foreach (string value in metadataValues)
        {
            ExtractModels(value, models);
        }

        (string? positivePrompt, string? negativePrompt) = ParsePrompts(prompt);
        return new EmbeddedImageMetadata(
            positivePrompt,
            negativePrompt,
            string.Join("\n", models.Distinct(StringComparer.OrdinalIgnoreCase)));
    }

    private static void ExtractModels(string text, ICollection<string> models)
    {
        foreach (Match match in Regex.Matches(
            text,
            @"(?:^|\n)\s*Model(?:\s+hash)?\s*:\s*(?<model>[^\n,]+)",
            RegexOptions.IgnoreCase))
        {
            models.Add($"Modell: {match.Groups["model"].Value.Trim()}");
        }

        if (!text.StartsWith('{'))
        {
            return;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(text);
            CollectJsonModels(document.RootElement, models);
        }
        catch (JsonException)
        {
        }
    }

    private static void CollectJsonModels(JsonElement element, ICollection<string> models)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            string? type = null;
            string? name = null;

            foreach (JsonProperty property in element.EnumerateObject())
            {
                if (property.NameEquals("type") &&
                    property.Value.ValueKind == JsonValueKind.String)
                {
                    type = property.Value.GetString();
                }
                else if (property.NameEquals("name") &&
                         property.Value.ValueKind == JsonValueKind.String)
                {
                    name = property.Value.GetString();
                }
                else if ((property.NameEquals("ckpt_name") ||
                          property.NameEquals("unet_name") ||
                          property.NameEquals("vae_name") ||
                          property.NameEquals("lora_name")) &&
                         property.Value.ValueKind == JsonValueKind.String)
                {
                    string? modelName = property.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(modelName))
                    {
                        models.Add($"{FormatModelType(property.Name)}: {modelName}");
                    }
                }

                CollectJsonModels(property.Value, models);
            }

            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(type))
            {
                models.Add($"{FormatModelType(type)}: {name}");
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                CollectJsonModels(item, models);
            }
        }
    }

    private static string FormatModelType(string type) => type switch
    {
        "main" or "ckpt_name" => "Modell",
        "lora" or "lora_name" => "LoRA",
        "vae" or "vae_name" => "VAE",
        "clip_embed" => "CLIP",
        "unet_name" => "UNet",
        _ => type
    };

    private static string? ReadJpegSegment(byte marker, ReadOnlySpan<byte> segment)
    {
        if (marker == 0xfe)
        {
            return Encoding.UTF8.GetString(segment).TrimEnd('\0', ' ');
        }

        if (marker != 0xe1)
        {
            return null;
        }

        byte[] exifHeader = "Exif\0\0"u8.ToArray();
        if (segment.StartsWith(exifHeader))
        {
            return ReadExif(segment[exifHeader.Length..]);
        }

        byte[] xmpHeader = "http://ns.adobe.com/xap/1.0/\0"u8.ToArray();
        if (!segment.StartsWith(xmpHeader))
        {
            return null;
        }

        string xmp = Encoding.UTF8.GetString(segment[xmpHeader.Length..]);
        Match match = Regex.Match(
            xmp,
            @"<(?:dc:description|xmp:description)[^>]*>.*?<rdf:li[^>]*>(?<prompt>.*?)</rdf:li>",
            RegexOptions.IgnoreCase | RegexOptions.Singleline);
        return match.Success ? Regex.Unescape(match.Groups["prompt"].Value) : null;
    }

    private static string? SelectPrompt(IDictionary<string, string> values)
    {
        foreach (string key in new[]
        {
            "parameters",
            "prompt",
            "positive_prompt",
            "invokeai_metadata",
            "description",
            "comment",
            "ExifPrompt"
        })
        {
            if (values.TryGetValue(key, out string? value) &&
                !string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return values.FirstOrDefault(pair =>
            pair.Key.Contains("prompt", StringComparison.OrdinalIgnoreCase) ||
            pair.Key.Contains("parameters", StringComparison.OrdinalIgnoreCase)).Value;
    }

    private static string? ReadExif(ReadOnlySpan<byte> data)
    {
        if (data.Length < 8 || (data[0] != 'I' && data[0] != 'M'))
        {
            return null;
        }

        bool littleEndian = data[0] == 'I' && data[1] == 'I';
        if (ReadUInt16(data, 2, littleEndian) != 42)
        {
            return null;
        }

        uint ifdOffset = ReadUInt32(data, 4, littleEndian);
        List<string> candidates = [];
        ReadExifDirectory(data, ifdOffset, littleEndian, candidates);
        return candidates.FirstOrDefault(candidate => !string.IsNullOrWhiteSpace(candidate));
    }

    private static void ReadExifDirectory(
        ReadOnlySpan<byte> data,
        uint ifdOffset,
        bool littleEndian,
        ICollection<string> candidates)
    {
        if (ifdOffset > int.MaxValue || ifdOffset + 2 > data.Length)
        {
            return;
        }

        int offset = (int)ifdOffset;
        int entryCount = ReadUInt16(data, offset, littleEndian);
        if (entryCount > 512 || offset + 2L + entryCount * 12L > data.Length)
        {
            return;
        }

        uint exifIfdOffset = 0;
        for (int index = 0; index < entryCount; index++)
        {
            int entry = offset + 2 + index * 12;
            ushort tag = ReadUInt16(data, entry, littleEndian);
            ushort type = ReadUInt16(data, entry + 2, littleEndian);
            uint count = ReadUInt32(data, entry + 4, littleEndian);

            if (tag == 0x8769 && type == 4 && count == 1)
            {
                exifIfdOffset = ReadUInt32(data, entry + 8, littleEndian);
                continue;
            }

            int valueSize = type switch
            {
                2 => (int)count,
                7 => (int)count,
                _ => 0
            };
            if (valueSize <= 0)
            {
                continue;
            }

            ReadOnlySpan<byte> valueBytes = ReadExifValue(
                data,
                data.Slice(entry + 8, 4),
                valueSize,
                littleEndian);
            if (valueBytes.IsEmpty)
            {
                continue;
            }

            string value = Encoding.UTF8.GetString(valueBytes).TrimEnd('\0', ' ');
            if (tag == 0x9286)
            {
                value = value.StartsWith("ASCII\0\0\0", StringComparison.Ordinal)
                    ? value[8..]
                    : value;
            }

            if (tag == 0x010e || tag == 0x9286 || tag == 0x9c9b)
            {
                candidates.Add(value);
            }
        }

        if (exifIfdOffset != 0)
        {
            ReadExifDirectory(data, exifIfdOffset, littleEndian, candidates);
        }

        int nextOffsetPosition = offset + 2 + entryCount * 12;
        uint nextIfdOffset = ReadUInt32(data, nextOffsetPosition, littleEndian);
        if (nextIfdOffset != 0 && nextIfdOffset != ifdOffset)
        {
            ReadExifDirectory(data, nextIfdOffset, littleEndian, candidates);
        }
    }

    private static ReadOnlySpan<byte> ReadExifValue(
        ReadOnlySpan<byte> data,
        ReadOnlySpan<byte> inlineValue,
        int size,
        bool littleEndian)
    {
        if (size <= 4)
        {
            return inlineValue[..size];
        }

        uint offset = ReadUInt32(inlineValue, 0, littleEndian);
        if (offset > int.MaxValue || offset + (long)size > data.Length)
        {
            return [];
        }

        return data.Slice((int)offset, size);
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset, bool littleEndian) =>
        littleEndian
            ? (ushort)(data[offset] | data[offset + 1] << 8)
            : (ushort)(data[offset] << 8 | data[offset + 1]);

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset, bool littleEndian) =>
        littleEndian
            ? (uint)(data[offset] |
                     data[offset + 1] << 8 |
                     data[offset + 2] << 16 |
                     data[offset + 3] << 24)
            : (uint)(data[offset] << 24 |
                     data[offset + 1] << 16 |
                     data[offset + 2] << 8 |
                     data[offset + 3]);

    private static (string? Positive, string? Negative) ParsePrompts(string? prompt)
    {
        if (string.IsNullOrWhiteSpace(prompt))
        {
            return (null, null);
        }

        string normalized = prompt
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Trim('\0', ' ', '\t', '\r', '\n');

        if (!normalized.StartsWith('{'))
        {
            Match match = Regex.Match(
                normalized,
                @"^(?<positive>.*?)\r?\nNegative prompt:\s*(?<negative>.*?)(?:\r?\n(?:Steps|Sampler|Seed|Model):|$)",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            return match.Success
                ? (NormalizeText(match.Groups["positive"].Value),
                   NormalizeText(match.Groups["negative"].Value))
                : (normalized, null);
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(normalized);
            List<string> positiveParts = [];
            List<string> negativeParts = [];
            CollectJsonTexts(document.RootElement, positiveParts, negativeParts);
            return (
                CombinePromptParts(positiveParts) ?? normalized,
                CombinePromptParts(negativeParts));
        }
        catch (JsonException)
        {
            return (normalized, null);
        }
    }

    private static string? NormalizeText(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? null
            : value.Trim();

    private static string? CombinePromptParts(IEnumerable<string> values)
    {
        string[] parts = values
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return parts.Length > 0 ? string.Join("\n", parts) : null;
    }

    private static void CollectJsonTexts(
        JsonElement element,
        ICollection<string> positivePrompts,
        ICollection<string> negativePrompts)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in element.EnumerateObject())
            {
                if ((property.NameEquals("text") ||
                     property.NameEquals("prompt") ||
                     property.NameEquals("positive_prompt")) &&
                    property.Value.ValueKind == JsonValueKind.String)
                {
                    string? value = property.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        positivePrompts.Add(value.Trim());
                    }
                }
                else if (property.NameEquals("negative_prompt") &&
                         property.Value.ValueKind == JsonValueKind.String)
                {
                    string? value = property.Value.GetString();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        negativePrompts.Add(value.Trim());
                    }
                }

                CollectJsonTexts(property.Value, positivePrompts, negativePrompts);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in element.EnumerateArray())
            {
                CollectJsonTexts(item, positivePrompts, negativePrompts);
            }
        }
    }

    private static int ReadInt32BigEndian(byte[] data, int offset) =>
        (data[offset] << 24) |
        (data[offset + 1] << 16) |
        (data[offset + 2] << 8) |
        data[offset + 3];

    private static int FindNull(ReadOnlySpan<byte> data, int start)
    {
        int index = data[start..].IndexOf((byte)0);
        return index < 0 ? -1 : start + index;
    }
}

internal sealed record EmbeddedImageMetadata(
    string? PositivePrompt,
    string? NegativePrompt,
    string Models)
{
    public static EmbeddedImageMetadata Empty { get; } = new(null, null, string.Empty);
}
