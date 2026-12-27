#Requires -Version 7.0

param(
    [Parameter(Mandatory)][int]$AppPid,
    [switch]$Interactive,
    [switch]$FilePickers,
    [switch]$Compact,
    [string]$Screenshots = "artifacts/screens"
)

$ErrorActionPreference = "Stop"
if (-not $Interactive) { throw "Use -Interactive only on a dedicated test desktop." }
if ($FilePickers -and $Compact) { throw "Run the file and compact checks separately." }
$process = Get-Process -Id $AppPid
if ($process.ProcessName -ne "KeyLayoutStudio") { throw "Unexpected target." }
$mainWindow = $process.MainWindowHandle.ToInt64()
if (-not $mainWindow) { throw "Studio has no main window." }
$probe = Join-Path $PSScriptRoot "KeyLayout.Probe/bin/Release/net10.0-windows/KeyLayout.Probe.exe"
if (-not (Test-Path -LiteralPath $probe)) { throw "Build the Release solution first." }
$directory = [IO.Directory]::CreateDirectory((Join-Path $PWD $Screenshots)).FullName

function Invoke-LayoutUI {
    param([string[]]$Arguments)
    $result = & winapp ui @Arguments -a $AppPid
    if ($LASTEXITCODE -ne 0) { throw "Failed $Arguments $result" }
    return $result
}

function Save-LayoutScreen {
    param([string]$Name)
    $destination = Join-Path $directory "$Name.png"
    if (Test-Path -LiteralPath $destination) { throw "Screen already exists at $destination." }
    & $probe --interactive scan $AppPid
    if ($LASTEXITCODE -ne 0) { throw "Accessibility scan failed for $Name." }
    & winapp ui screenshot -w $mainWindow -o $destination
    if ($LASTEXITCODE -ne 0) { throw "Screen capture failed for $Name." }
    if ((Get-Item -LiteralPath $destination).Length -lt 1000) { throw "Empty screen." }
}

function Test-LayoutOutput {
    param([string]$Control, [string]$Expected)
    Invoke-LayoutUI @("wait-for", $Control, "--value", $Expected, "--contains", "-t", "4000")
}

function Test-LayoutEnabled {
    param([string]$Control, [bool]$Enabled)
    Invoke-LayoutUI @("wait-for", $Control, "-p", "IsEnabled", "--value", $Enabled.ToString(), "-t", "4000")
}

function Test-LayoutDiagram {
    param([string]$Diagram, [int]$Count, [string]$Kind)
    $tree = Invoke-LayoutUI @("inspect", $Diagram, "--depth", "4", "--json") | ConvertFrom-Json
    $keys = $tree.windows[0].elements[0].children
    if ($keys.Count -ne $Count) { throw "Expected $Count keys in $Diagram, got $($keys.Count)." }
    if (-not ($keys | Where-Object { -not $_.isOffscreen })) { throw "No visible keys in $Diagram." }
    foreach ($key in $keys) {
        if ($key.type -ne $Kind -or [string]::IsNullOrWhiteSpace($key.name)) {
            throw "Missing $Kind or accessible name in $Diagram."
        }
        if (-not $key.isOffscreen -and ($key.width -le 0 -or $key.height -le 0)) {
            throw "Visible key has an empty rectangle in $Diagram for $($key.name)."
        }
        if ($key.children | Where-Object type -eq "Text") {
            throw "Duplicate key label in $Diagram for $($key.name)."
        }
    }
}

function Find-LayoutDialogElement {
    param($Elements, [string[]]$Type, [string[]]$AutomationId)
    foreach ($item in $Elements) {
        if ($item.isEnabled -and $item.type -in $Type -and $item.automationId -in $AutomationId) {
            $item.selector
        }
        if ($item.children) { Find-LayoutDialogElement -Elements $item.children -Type $Type -AutomationId $AutomationId }
    }
}

function Select-LayoutFile {
    param([string]$Button, [string]$Path, [switch]$Save)

    if ((Test-Path -LiteralPath $Path) -eq $Save.IsPresent) { throw "Unexpected fixture state for $Path." }
    Invoke-LayoutUI @("invoke", $Button)
    $timeout = [Diagnostics.Stopwatch]::StartNew()
    do {
        Start-Sleep -Milliseconds 200
        $dialogs = @(Invoke-LayoutUI @("list-windows", "--json") | ConvertFrom-Json |
            Where-Object { $_.processId -eq $AppPid -and $_.ownerHwnd -eq $mainWindow -and $_.className -eq "#32770" })
    } until ($dialogs.Count -gt 0 -or $timeout.Elapsed.TotalSeconds -gt 5)
    if ($dialogs.Count -ne 1) { throw "Expected one file dialog belonging to the test window." }
    $handle = $dialogs[0].hwnd

    function Invoke-FileDialog {
        param([string[]]$Arguments)
        $result = & winapp ui @Arguments -w $handle
        if ($LASTEXITCODE -ne 0) { throw "File dialog operation failed for $($Arguments[0])." }
        return $result
    }

    $tree = Invoke-FileDialog @("inspect", "--depth", "10", "--json") | ConvertFrom-Json
    $elements = $tree.windows[0].elements
    $fields = @(Find-LayoutDialogElement -Elements $elements -Type "Edit" -AutomationId @("1148", "1001"))
    $actions = @(Find-LayoutDialogElement -Elements $elements -Type @("Button", "SplitButton") -AutomationId "1")
    if ($fields.Count -ne 1 -or $actions.Count -ne 1) { throw "Ambiguous file dialog controls." }
    Invoke-FileDialog @("focus", $fields[0])
    Invoke-FileDialog @("set-value", $fields[0], $Path)
    Invoke-FileDialog @("wait-for", $fields[0], "--value", $Path, "-t", "3000")
    Invoke-FileDialog @("invoke", $actions[0], "--action", "invoke")
}

function Test-LayoutRoundTrip {
    $fixtures = Join-Path $directory ([guid]::NewGuid().ToString("N"))
    $null = New-Item -ItemType Directory -Path $fixtures
    $invalid = Join-Path $fixtures "incomplete.json"
    $board = Join-Path $fixtures "keyboard.json"
    $mapping = Join-Path $fixtures "keymap.json"
    $export = Join-Path $fixtures "practice.json"
    [IO.File]::WriteAllText($invalid, '{"version":')
    [IO.File]::WriteAllText($board, @'
{
  "keyboard": "fixture/pair",
  "keyboard_name": "Test pair",
  "layouts": {
    "LAYOUT": {
      "layout": [
        {"x":0,"y":0,"matrix":[0,0]},
        {"x":1,"y":0,"matrix":[0,1]}
      ]
    }
  }
}
'@)
    [IO.File]::WriteAllText($mapping, '{"keyboard":"fixture/pair","layout":"LAYOUT","layers":[["KC_A","KC_B"]]}')

    Invoke-LayoutUI @("invoke", "Boards")
    Invoke-LayoutUI @("set-value", "CatalogSearch", "Corne")
    Test-LayoutOutput PreviewName "Corne"
    Invoke-LayoutUI @("invoke", "DismissCatalog")
    Select-LayoutFile LoadLayout $invalid
    Test-LayoutOutput Message "配列を読み込めません"
    Test-LayoutOutput LayoutsTitle "新下駄配列の練習"
    Select-LayoutFile LoadLayout $board
    Invoke-LayoutUI @("wait-for", "QmkVariant")
    Select-LayoutFile SecondaryButton $mapping
    Test-LayoutOutput ShapeName "Test pair"
    Test-LayoutOutput ResultCount "2キー　入力キー2個"
    Test-LayoutOutput PreviewName "キー1　A"
    Test-LayoutOutput Message "下書きを開きました"
    Invoke-LayoutUI @("wait-for", "Position_3", "--gone")
    Invoke-LayoutUI @("invoke", "Position_2")
    Test-LayoutOutput PreviewName "キー2　B"
    Test-LayoutDiagram -Diagram CatalogPreview -Count 2 -Kind Button
    Save-LayoutScreen "imported-keyboard"
    Invoke-LayoutUI @("invoke", "DismissCatalog")
    Invoke-LayoutUI @("wait-for", "CatalogSearch")
    Invoke-LayoutUI @("invoke", "DismissCatalog")
    Test-LayoutOutput BoardsTitle "JIS · 文字キー"

    Select-LayoutFile ExportLayout $export -Save
    Test-LayoutOutput Message "配列を書き出しました"
    $layout = Get-Content -Raw -LiteralPath $export | ConvertFrom-Json
    $single = @($layout.bindings | Where-Object { $_.key -eq "A" -and -not $_.other })
    if ($layout.name -ne "新下駄配列の練習" -or $single.Count -ne 1 -or $single[0].output -ne "の" -or
        $layout.bindings.Count -ne 149 -or $layout.PSObject.Properties["profiles"]) { throw "Unexpected layout export." }
    Select-LayoutFile LoadLayout $export
    Invoke-LayoutUI @("wait-for", "PrimaryButton")
    Invoke-LayoutUI @("invoke", "PrimaryButton")
    Test-LayoutOutput LayoutsTitle "新下駄配列の練習（読み込み1）"
    Invoke-LayoutUI @("invoke", "ClearText")
    Invoke-LayoutUI @("invoke", "PlayExample")
    Test-LayoutOutput PracticeText "ほ"
    $reopened = Join-Path $fixtures "reopened.json"
    Select-LayoutFile ExportLayout $reopened -Save
    Test-LayoutOutput Message "配列を書き出しました"
    $roundTrip = Get-Content -Raw -LiteralPath $reopened | ConvertFrom-Json
    $layout.name = "新下駄配列の練習（読み込み1）"
    if (($roundTrip | ConvertTo-Json -Compress -Depth 8) -cne ($layout | ConvertTo-Json -Compress -Depth 8)) {
        throw "The exported draft differs from the original layout."
    }
    Invoke-LayoutUI @("invoke", "Layouts")
    Invoke-LayoutUI @("set-value", "CatalogSearch", "Colemak")
    Test-LayoutOutput PreviewName "Colemak"
    Invoke-LayoutUI @("invoke", "DismissCatalog")
    Invoke-LayoutUI @("invoke", "Layouts")
    Test-LayoutOutput PreviewName "新下駄配列の練習（読み込み1）"
    Invoke-LayoutUI @("wait-for", "Favorite", "--gone")
    Invoke-LayoutUI @("invoke", "DismissCatalog")
}

function Wait-PreviewScroll {
    param($Window, [double]$Percent)
    $condition = [System.Windows.Automation.PropertyCondition]::new(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, "PreviewPanel")
    $panel = $Window.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $condition)
    $scroll = $panel.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
    $timeout = [Diagnostics.Stopwatch]::StartNew()
    $settled = [Diagnostics.Stopwatch]::StartNew()
    do {
        if ([Math]::Abs($scroll.Current.VerticalScrollPercent - $Percent) -gt 0.01) { $settled.Restart() }
        if ($settled.ElapsedMilliseconds -ge 500) { return }
        Start-Sleep -Milliseconds 50
    } while ($timeout.ElapsedMilliseconds -lt 5000)
    throw "Preview did not settle at $Percent percent."
}

function Test-CompactPreview {
    Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
    $window = [System.Windows.Automation.AutomationElement]::FromHandle($mainWindow)
    $size = $window.Current.BoundingRectangle
    $transform = $window.GetCurrentPattern([System.Windows.Automation.TransformPattern]::Pattern)
    if (-not $transform.Current.CanResize) { throw "Run the compact test in a resizable window." }
    Invoke-LayoutUI @("invoke", "Layouts")
    Invoke-LayoutUI @("invoke", "NewRows")
    Invoke-LayoutUI @("wait-for", "RowLayoutName")
    Invoke-LayoutUI @("set-value", "RowLayoutName", "E2E Three rows")
    Invoke-LayoutUI @("set-value", "RowLayoutText", "qwertyuiop`nasdfghjkl;`nzxcvbnm,./")
    Invoke-LayoutUI @("invoke", "PrimaryButton")
    Test-LayoutOutput LayoutsTitle "E2E Three rows"
    Test-LayoutOutput Message "下書きを開きました"
    try {
        $transform.Resize(510, 740)
        $actual = $window.Current.BoundingRectangle
        if ($actual.Width -ne 510 -or $actual.Height -ne 740) { throw "Could not set the compact window size." }
        Invoke-LayoutUI @("invoke", "Boards")
        Invoke-LayoutUI @("set-value", "CatalogSearch", "Corne")
        Test-LayoutOutput PreviewName "Corne"
        Test-LayoutDiagram -Diagram CatalogPreview -Count 42 -Kind Group
        Invoke-LayoutUI @("wait-for", "Favorite", "-p", "IsOffscreen", "--value", "True")
        Save-LayoutScreen "compact-preview"
        Invoke-LayoutUI @("scroll", "PreviewPanel", "--to", "bottom")
        Wait-PreviewScroll $window 100
        Invoke-LayoutUI @("wait-for", "Favorite", "-p", "IsOffscreen", "--value", "False")
        Test-LayoutDiagram -Diagram CatalogPreview -Count 42 -Kind Group
        Save-LayoutScreen "compact-actions"
        Invoke-LayoutUI @("scroll", "PreviewPanel", "--to", "top")
        Wait-PreviewScroll $window 0
        Invoke-LayoutUI @("wait-for", "Favorite", "-p", "IsOffscreen", "--value", "True")
        Test-LayoutDiagram -Diagram CatalogPreview -Count 42 -Kind Group
        Invoke-LayoutUI @("invoke", "DismissCatalog")
    }
    finally {
        $transform.Resize($size.Width, $size.Height)
    }
}

function Test-LayoutSelection {
    Invoke-LayoutUI @("set-value", "Lookup", "ふぁ")
    Test-LayoutOutput LookupResult "Q"
    Invoke-LayoutUI @("invoke", "Key_A")
    Test-LayoutOutput LookupResult "A　割り当て"
}

function Test-LayoutCatalog {
    Invoke-LayoutUI @("invoke", "Boards")
    Invoke-LayoutUI @("set-value", "CatalogSearch", "zzz-no-such-keyboard")
    Invoke-LayoutUI @("wait-for", "NoResults")
    Test-LayoutEnabled UseSelection $false
    Invoke-LayoutUI @("set-value", "CatalogSearch", "Corne")
    Test-LayoutOutput PreviewSummary "42キー"
    Test-LayoutEnabled UseSelection $true
    Test-LayoutDiagram -Diagram CatalogPreview -Count 42 -Kind Group
    Save-LayoutScreen "board"
    Invoke-LayoutUI @("invoke", "EditShape")
    Test-LayoutEnabled UndoPosition $false
    Invoke-LayoutUI @("invoke", "AddPosition")
    Test-LayoutOutput ResultCount "43キー"
    Test-LayoutOutput PreviewName "キー43"
    Invoke-LayoutUI @("invoke", "UndoPosition")
    Test-LayoutOutput ResultCount "42キー"
    Invoke-LayoutUI @("invoke", "Position_1")
    Invoke-LayoutUI @("set-value", "ShapeX", "1.125")
    Invoke-LayoutUI @("invoke", "ApplyPosition")
    Test-LayoutOutput ShapeStatus "重なっています"
    Invoke-LayoutUI @("set-value", "ShapeX", "-1.5")
    Invoke-LayoutUI @("set-value", "ShapeRotation", "15")
    Invoke-LayoutUI @("invoke", "ApplyPosition")
    Invoke-LayoutUI @("wait-for", "ShapeStatus", "--gone")
    Test-LayoutEnabled UndoPosition $true
    Test-LayoutDiagram -Diagram CatalogPreview -Count 42 -Kind Button
    Save-LayoutScreen "shape"
    Invoke-LayoutUI @("invoke", "UndoPosition")
    Invoke-LayoutUI @("invoke", "DismissCatalog")
    Invoke-LayoutUI @("wait-for", "CatalogSearch")
    Invoke-LayoutUI @("invoke", "DismissCatalog")
    Test-LayoutOutput BoardsTitle "JIS · 文字キー"
}

function Test-LayoutComparison {
    param([string]$Screen)
    Invoke-LayoutUI @("invoke", "Layouts")
    Invoke-LayoutUI @("set-value", "CatalogSearch", "Colemak-DH")
    Test-LayoutOutput PreviewName "Colemak-DH"
    Invoke-LayoutUI @("invoke", "ShowChanges", "--action", "toggle-on")
    Test-LayoutOutput ChangeSummary "変更30キー"
    Test-LayoutDiagram -Diagram CatalogPreview -Count 51 -Kind Group
    Save-LayoutScreen $Screen
    Invoke-LayoutUI @("invoke", "DismissCatalog")
    Test-LayoutOutput LayoutsTitle "新下駄配列の練習"
}

$previous = $env:WINAPP_UI_WORKFLOW_ID
$env:WINAPP_UI_WORKFLOW_ID = "layout-$AppPid-$([guid]::NewGuid().ToString('N'))"
try {
    Invoke-LayoutUI @("wait-for", "AppState", "--value", "停止中")
    Invoke-LayoutUI @("wait-for", "LayoutsTitle", "--value", "新下駄配列の練習")
    Invoke-LayoutUI @("wait-for", "BoardsTitle", "--value", "JIS · 文字キー")
    Invoke-LayoutUI @("wait-for", "PracticePad", "-t", "5000")
    if ($Compact) {
        Test-CompactPreview
        Write-Output "Compact preview and scrolled action checks passed."
        return
    }
    if ($FilePickers) {
        Test-LayoutRoundTrip
        Write-Output "Native picker, QMK preview, and layout round trip passed."
        return
    }
    Invoke-LayoutUI @("invoke", "ClearText")
    Invoke-LayoutUI @("wait-for", "PreviewBefore", "--value", "いの")
    Invoke-LayoutUI @("wait-for", "PreviewAfter", "--value", "ほ")
    Test-LayoutDiagram -Diagram KeyDiagram -Count 51 -Kind Button
    Save-LayoutScreen "practice"
    Invoke-LayoutUI @("invoke", "ClearText")
    Invoke-LayoutUI @("invoke", "PlayExample")
    Invoke-LayoutUI @("wait-for", "PracticeText", "--value", "ほ")
    Test-LayoutSelection
    Save-LayoutScreen "lookup"
    Invoke-LayoutUI @("invoke", "EditMode")
    Test-LayoutSelection
    Test-LayoutEnabled SetBinding $true
    Invoke-LayoutUI @("set-value", "Lookup", "ほ")
    Test-LayoutEnabled Swap $true
    Invoke-LayoutUI @("set-value", "Lookup", "")
    Test-LayoutEnabled SetBinding $false
    Invoke-LayoutUI @("invoke", "Key_A")
    Invoke-LayoutUI @("wait-for", "Output", "--value", "の")
    Invoke-LayoutUI @("set-value", "Output", "{ENTER}")
    Invoke-LayoutUI @("invoke", "SetBinding")
    Invoke-LayoutUI @("wait-for", "EditError")
    Test-LayoutEnabled Undo $false
    Invoke-LayoutUI @("set-value", "Output", "ぬ")
    Invoke-LayoutUI @("invoke", "SetBinding")
    Invoke-LayoutUI @("wait-for", "EditSummary", "--value", "ぬ", "--contains")
    Save-LayoutScreen "editor"
    Invoke-LayoutUI @("invoke", "Undo")
    Invoke-LayoutUI @("wait-for", "EditSummary", "--value", "変更はありません", "--contains")
    Test-LayoutEnabled Redo $true
    Invoke-LayoutUI @("invoke", "Redo")
    Test-LayoutOutput EditSummary "ぬ"
    Invoke-LayoutUI @("invoke", "Undo")
    Invoke-LayoutUI @("invoke", "TrialMode")
    Invoke-LayoutUI @("set-value", "Duration", "60.5")
    Invoke-LayoutUI @("focus", "Targets")
    Test-LayoutOutput TrialError "整数"
    Invoke-LayoutUI @("set-value", "Duration", "60")
    Invoke-LayoutUI @("focus", "Targets")
    Test-LayoutOutput TrialError "未選択"
    Invoke-LayoutUI @("wait-for", "BeginTrial", "-p", "IsEnabled", "--value", "False")
    Save-LayoutScreen "trial"
    Invoke-LayoutUI @("invoke", "PracticeMode")
    Invoke-LayoutUI @("wait-for", "PracticePad")
    Test-LayoutCatalog
    Test-LayoutComparison "comparison"
    Invoke-LayoutUI @("invoke", "Theme")
    Save-LayoutScreen "alternate"
    Test-LayoutComparison "alternate-comparison"
    Invoke-LayoutUI @("invoke", "Theme")
    Write-Output "Desktop practice, editing, catalog, comparison, and trial checks passed."
}
finally {
    & winapp ui yield
    $env:WINAPP_UI_WORKFLOW_ID = $previous
}
