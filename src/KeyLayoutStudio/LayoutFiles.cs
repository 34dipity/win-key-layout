using System.Text;
using System.Text.Json;
using KeyLayout.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;
using Windows.Storage;

namespace KeyLayoutStudio;

public sealed partial class MainPage
{
    private static string SettingsPath => Path.Combine(ApplicationData.Current.LocalFolder.Path, "layouts.json");
    private readonly List<Layout> imported = [];
    private IReadOnlyList<Layout> AllLayouts => [.. library.Layouts, .. imported];

    private Library ReadLibrary()
    {
        try
        {
            return File.Exists(SettingsPath) ? Library.Parse(File.ReadAllText(SettingsPath)) : new Library();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            storageBlocked = true;
            Notify("保存済みの設定を開けません。元のファイルを保護するため、配列は書き出して保管してください。", true);
            return new Library();
        }
    }

    private bool Persist(Library changed)
    {
        if (storageBlocked)
        {
            Notify("保存済みの設定を確認できないため、上書きを中止しました。配列を書き出してください。", true);
            return false;
        }
        try
        {
            string temporary = SettingsPath + ".tmp";
            File.WriteAllText(temporary, changed.Serialize());
            File.Move(temporary, SettingsPath, true);
            library = changed;
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            Notify("設定を保存できません。空き容量と書き込み権限を確認してください。", true);
            return false;
        }
    }

    private ContentDialog Dialog(string title, object content, string action) => new()
    {
        XamlRoot = XamlRoot,
        RequestedTheme = ActualTheme,
        Title = title,
        Content = content,
        PrimaryButtonText = action,
        CloseButtonText = "キャンセル",
        DefaultButton = ContentDialogButton.Close
    };

    private async Task<bool> ConfirmAsync(string title, string body, string action) =>
        await Dialog(title, new TextBlock { Text = body, TextWrapping = TextWrapping.Wrap }, action).ShowAsync()
            == ContentDialogResult.Primary;

    private async void SaveCopy_Click(object sender, RoutedEventArgs e)
    {
        string original = Current.Name;
        var field = new TextBox
        {
            Header = "配列名",
            Text = library.ContainsName(original) ? library.CopyName(original) : original,
            MaxLength = 48
        };
        AutomationProperties.SetAutomationId(field, "CopyName");
        AutomationProperties.SetName(field, "配列名");
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var changes = editor.Changes.Select(c => $"{Display(c.Gesture)}　{c.Before ?? "未設定"} → {c.After ?? "未設定"}");
        var details = new TextBlock
        {
            Text = $"判定時間　{Current.WindowMs} ms\n" + string.Join("\n", changes),
            TextWrapping = TextWrapping.Wrap
        };
        var form = new StackPanel
        {
            Spacing = 12,
            Children = { field, error, new ScrollViewer { Content = details, MaxHeight = 240 } }
        };
        var dialog = Dialog("複製して保存", form, "保存");
        dialog.PrimaryButtonClick += (_, args) =>
        {
            try
            {
                var layout = Current.Rename(field.Text);
                if (Persist(library.Add(layout)))
                {
                    SelectLayout(layout);
                    Notify($"「{layout.Name}」を保存しました。");
                }
                else args.Cancel = true;
            }
            catch (ArgumentException)
            {
                error.Text = "空欄や同じ名前は使えません。別の名前を入力してください。";
                args.Cancel = true;
            }
        };
        await dialog.ShowAsync();
    }

    private async void ExportLayout_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var layout = Current;
            var picker = new FileSavePicker(window.AppWindow.Id)
            {
                SuggestedFileName = "keyboard-layout",
                DefaultFileExtension = ".json"
            };
            picker.FileTypeChoices.Add("キー配列", [".json"]);
            var file = await picker.PickSaveFileAsync();
            if (file == null) return;
            await File.WriteAllTextAsync(file.Path, LayoutFile.Write(layout));
            Notify("配列を書き出しました。アプリの適用先は含まれません。");
        }
        catch (Exception error) when (IsFileError(error))
        {
            Notify("配列を書き出せません。保存先と空き容量を確認してください。", true);
        }
    }

    private async void LoadLayout_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var picker = new FileOpenPicker(window.AppWindow.Id) { Title = "配列を読み込む" };
            picker.FileTypeFilter.Add(".json");
            picker.FileTypeFilter.Add(".txt");
            picker.FileTypeFilter.Add(".dof");
            picker.FileTypeFilter.Add(".klf");
            var file = await picker.PickSingleFileAsync();
            if (file == null) return;
            var bytes = await ReadImportAsync(file.Path);
            string extension = Path.GetExtension(file.Path);
            bool external = string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase);
            bool dof = string.Equals(extension, ".dof", StringComparison.OrdinalIgnoreCase);
            bool klf = string.Equals(extension, ".klf", StringComparison.OrdinalIgnoreCase);
            Layout? layout;
            if (external) layout = await ImportNicolaAsync(bytes);
            else if (klf) layout = KlfFile.Read(CatalogText.Shorten(Path.GetFileNameWithoutExtension(file.Path), 48), DecodeUtf8(bytes));
            else
            {
                var json = DecodeUtf8(bytes);
                var data = CatalogJson.Parse(json);
                if (!dof && data.ValueKind == JsonValueKind.Object && data.TryGetProperty("layouts", out _))
                {
                    await ImportQmkAsync(json);
                    return;
                }
                bool kle = data.ValueKind == JsonValueKind.Array;
                if (!dof && (kle || data.ValueKind == JsonValueKind.Object && data.TryGetProperty("keyboard", out _)))
                {
                    await ImportKeyboardAsync(json, Path.GetFileNameWithoutExtension(file.Path), kle);
                    return;
                }
                layout = dof ? RowLayout.ReadDof(json) : LayoutFile.Read(json);
            }
            if (layout == null) return;
            string sample = dof ? "通常とShiftの文字だけを読み込みます。\n" : "";
            if (klf) sample = $"Keycraftの文字キーを読み込みます。親指の空白はSpaceのままです。\n{Availability(keyboard, layout)}\n";
            if (external)
            {
                string OutputOf(Gesture g) => layout.Bindings.GetValueOrDefault(g, "未設定");
                sample = $"A → {OutputOf(new(Key.A))}　無変換 + A → {OutputOf(new(Key.A, Key.NonConvert))}　変換 + A → {OutputOf(new(Key.A, Key.Convert))}\n判定時間は初期値です。\n";
            }
            string preview = $"「{layout.Name}」　割り当て{layout.Bindings.Count}件\n{sample}判定時間　{layout.WindowMs} ms\n試し打ち用の下書きとして開きます。";
            if (!await ConfirmAsync("読み込み内容を確認", preview, "下書きで開く")) return;
            OpenDraft(layout);
        }
        catch (InvalidDataException)
        {
            Notify("空でない512 KiB以下の配列ファイルを選んでください。", true);
        }
        catch (Exception error) when (IsFileError(error))
        {
            Notify("配列を読み込めません。ファイル形式、キーの重複、文字の割り当てを確認してください。", true);
        }
    }

    private void OpenDraft(Layout layout)
    {
        string name = layout.Name;
        int suffix = 0;
        while (AllLayouts.Any(existing => existing.Name.Equals(layout.Name, StringComparison.OrdinalIgnoreCase)))
        {
            layout = layout.Rename($"{CatalogText.Shorten(name, 34)}（読み込み{++suffix}）");
        }
        imported.Add(layout);
        Modes.SelectedItem = PracticeMode;
        SelectLayout(layout);
        NotifyDraftOpened();
    }

    private void NotifyDraftOpened() => Notify("下書きを開きました。端末に残すには複製して保存してください。");

    private async void NewRows_Click(object sender, RoutedEventArgs e)
    {
        const string example = "qwertyuiop\nasdfghjkl;\nzxcvbnm,./";
        var name = new TextBox { Header = "配列名", MaxLength = 48 };
        var rows = new TextBox
        {
            Header = "上段、中段、下段",
            AcceptsReturn = true,
            MaxLength = 512,
            MinHeight = 102,
            PlaceholderText = example
        };
        AutomationProperties.SetName(name, "配列名");
        AutomationProperties.SetAutomationId(name, "RowLayoutName");
        AutomationProperties.SetName(rows, "上段、中段、下段");
        AutomationProperties.SetAutomationId(rows, "RowLayoutText");
        var hint = new TextBlock
        {
            Text = "1行に10～12文字、下段は11文字まで入力できます。空き位置は∅、空白は␠で指定します。",
            TextWrapping = TextWrapping.Wrap
        };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var dialog = Dialog("3行から配列を作る", new StackPanel { Spacing = 12, Children = { name, rows, hint, error } }, "下書きで開く");
        Layout? layout = null;
        dialog.PrimaryButtonClick += (_, args) =>
        {
            try { layout = RowLayout.Read(name.Text, rows.Text); }
            catch (ArgumentException exception)
            {
                error.Text = exception.Message.Split(" (", StringSplitOptions.None)[0];
                args.Cancel = true;
            }
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || layout == null) return;
        CloseCatalog();
        OpenDraft(layout);
    }

    private async void ExportKeyboard_Click(object sender, RoutedEventArgs e)
    {
        if (HighlightedResult is not PhysicalKeyboard shape) return;
        try
        {
            var picker = new FileSavePicker(window.AppWindow.Id)
            {
                DefaultFileExtension = ".json",
                SuggestedFileName = "physical-keyboard"
            };
            picker.FileTypeChoices.Add("物理配列", [".json"]);
            var file = await picker.PickSaveFileAsync();
            if (file == null) return;
            await File.WriteAllTextAsync(file.Path, KeyboardFile.Write(shape));
            Notify("キーの位置と刻印を書き出しました。");
        }
        catch (Exception error) when (IsFileError(error))
        {
            Notify("物理配列を書き出せません。保存先と空き容量を確認してください。", true);
        }
    }

    private static async Task<byte[]> ReadImportAsync(string path)
    {
        await using var stream = File.OpenRead(path);
        if (stream.Length is 0 or > LayoutFile.MaxBytes) throw new InvalidDataException();
        var bytes = new byte[stream.Length];
        await stream.ReadExactlyAsync(bytes);
        return bytes;
    }

    private static string DecodeUtf8(byte[] bytes) =>
        new UTF8Encoding(false, true).GetString(bytes).TrimStart('\ufeff');

    private void OpenKeyboardDraft(KeyboardEditor draft)
    {
        OpenCatalog(true);
        BeginShapeEditor(draft);
        NotifyDraftOpened();
    }

    private async Task ImportQmkAsync(string json)
    {
        var variants = QmkFile.Variants(json);
        var choice = new ComboBox
        {
            Header = "物理配列",
            ItemsSource = variants.ToArray(),
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        AutomationProperties.SetName(choice, "物理配列");
        AutomationProperties.SetAutomationId(choice, "QmkVariant");
        var standard = new ComboBox
        {
            Header = "キーの規格",
            ItemsSource = Enum.GetValues<Board>().Select(Standard).ToArray(),
            SelectedIndex = (int)BoardType
        };
        AutomationProperties.SetName(standard, "キーの規格");
        AutomationProperties.SetAutomationId(standard, "QmkStandard");
        var help = new TextBlock
        {
            Text = "形状だけを開くと、入力キーを手動で割り当てられます。同じ機種と配列のkeymap.jsonを選ぶと、先頭レイヤーの文字キーも読み込めます。機能キーと重複した2個目以降のキーは表示専用です。",
            TextWrapping = TextWrapping.Wrap
        };
        var dialog = Dialog("QMKの物理配列", new StackPanel { Spacing = 12, Children = { choice, standard, help } }, "形状を開く");
        dialog.SecondaryButtonText = "キーマップも選ぶ";
        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.None || choice.SelectedIndex < 0 || standard.SelectedIndex < 0) return;
        string? map = null;
        if (result == ContentDialogResult.Secondary)
        {
            var picker = new FileOpenPicker(window.AppWindow.Id) { Title = "対応するkeymap.jsonを選ぶ" };
            picker.FileTypeFilter.Add(".json");
            var file = await picker.PickSingleFileAsync();
            if (file == null) return;
            map = DecodeUtf8(await ReadImportAsync(file.Path));
        }
        try
        {
            OpenKeyboardDraft(QmkFile.Open(json, variants[choice.SelectedIndex], (Board)standard.SelectedIndex, map));
        }
        catch (JsonException)
        {
            Notify("QMKの物理配列を開けません。キーの座標、機種、配列名、キー数を確認してください。", true);
        }
    }

    private async Task ImportKeyboardAsync(string json, string fileName, bool kle)
    {
        var standard = new ComboBox
        {
            Header = "刻印の規格",
            ItemsSource = Enum.GetValues<Board>().Select(Standard).ToArray(),
            SelectedIndex = (int)BoardType
        };
        if (kle)
        {
            AutomationProperties.SetName(standard, "刻印の規格");
            AutomationProperties.SetAutomationId(standard, "KleStandard");
            var hint = new TextBlock
            {
                Text = "Keyboard Layout Editorの刻印から文字キーを判別します。英字はQWERTYの位置として扱います。装飾と追加の矩形は読み込みません。",
                TextWrapping = TextWrapping.Wrap
            };
            var question = Dialog("キーボードの規格", new StackPanel { Spacing = 12, Children = { standard, hint } }, "確認");
            if (await question.ShowAsync() != ContentDialogResult.Primary) return;
        }
        var draft = kle ? KleFile.Open(json, fileName, (Board)standard.SelectedIndex) : null;
        if (draft != null && !draft.Current.HasInputs)
        {
            OpenKeyboardDraft(draft);
            return;
        }
        var shape = draft?.Current ?? KeyboardFile.Read(json);
        var name = new TextBox { Header = "キーボード名", Text = shape.Name, MaxLength = 64 };
        AutomationProperties.SetName(name, "キーボード名");
        AutomationProperties.SetAutomationId(name, "KeyboardName");
        var details = new TextBlock
        {
            Text = $"{Standard(shape.Board)}　{shape.Keys.Count}キー　文字キー{shape.Keys.Count(key => key.Key != Key.None)}個\n{Availability(shape, Current)}\n物理配列を端末に保存します。キーボードの設定は変わりません。",
            TextWrapping = TextWrapping.Wrap
        };
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        var dialog = Dialog("物理配列を登録", new StackPanel { Spacing = 12, Children = { name, details, error } }, "登録する");
        PhysicalKeyboard? added = null;
        dialog.PrimaryButtonClick += (_, args) =>
        {
            try
            {
                var candidate = new PhysicalKeyboard(name.Text, shape.Board, shape.Keys);
                if (Persist(library.AddKeyboard(candidate))) added = candidate;
                else args.Cancel = true;
            }
            catch (ArgumentException exception)
            {
                error.Text = exception.Message.Split(" (", StringSplitOptions.None)[0];
                args.Cancel = true;
            }
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary && added != null)
        {
            SelectKeyboard(added);
            Notify($"「{added.Name}」を登録しました。");
        }
    }

    private async Task<Layout?> ImportNicolaAsync(byte[] bytes)
    {
        var choices = DvorakFile.Decode(bytes);
        if (choices.Count == 0)
        {
            Notify("文字コードを判別できません。UTF-8かCP932のファイルを選んでください。", true);
            return null;
        }
        var source = choices[0];
        if (choices.Count > 1)
        {
            var list = new ComboBox { Header = "文字コード", ItemsSource = choices.Select(c => c.EncodingName).ToArray() };
            AutomationProperties.SetAutomationId(list, "Encoding");
            AutomationProperties.SetName(list, "文字コード");
            var sample = new TextBlock { TextWrapping = TextWrapping.Wrap };
            list.SelectionChanged += (_, _) =>
            {
                if (list.SelectedIndex < 0) return;
                source = choices[list.SelectedIndex];
                sample.Text = CatalogText.Shorten(source.Text, 360);
            };
            list.SelectedIndex = 0;
            var dialog = Dialog("文字を確認", new StackPanel { Spacing = 12, Children = { list, sample } }, "確認");
            if (await dialog.ShowAsync() != ContentDialogResult.Primary) return null;
        }
        var result = DvorakFile.Parse(source.Text);
        if (result.Layout == null)
        {
            var diagnostics = new TextBlock
            {
                Text = "使用中の配列は変更していません。\n" + string.Join("\n", result.Errors.Select(error => $"{error.Line}行目　{error.Message}")),
                TextWrapping = TextWrapping.Wrap,
                IsTextSelectionEnabled = true
            };
            var dialog = Dialog("読み込みを中止しました", new ScrollViewer { Content = diagnostics, MaxHeight = 360 }, "");
            dialog.CloseButtonText = "閉じる";
            await dialog.ShowAsync();
        }
        return result.Layout;
    }

    private static bool IsFileError(Exception error) => error is IOException or UnauthorizedAccessException
        or JsonException or ArgumentException or System.Runtime.InteropServices.COMException;
}
