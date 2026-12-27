# Practice and customize a keyboard layout

Open **Key Layout Studio** from Start on Windows 11 version 25H2 or later for x64.
The app starts with remapping off.
Practice reopens the last selected keyboard and character layout.
Unsaved drafts stay in memory until you close the app.
The Japanese labels below match the controls in the app.

## Combine a keyboard and a character layout

Open `物理配列` to choose the key positions.
Search for a model such as `Corne` or a shape such as `row staggered`, `column staggered`, `ortholinear`, or `splay`.
Open `キー配列` to choose the output.
Search by name or by a row of letters such as `qwfpg` for Colemak.

Use `主な配列` for a short list.
Select `全キーを表示できる配列` to limit results to combinations that show every assigned key.
The filter checks all layers, including the current draft.
Press **Down** in the search box to move to the results.
Use the arrow keys to preview each entry with the other half of the selection.
Select `お気に入りに追加` to find the entry under `お気に入り` later.
Press **Enter** in the list or select `選択する` to accept the preview.
Press **Esc** to cancel.

In `キー配列`, toggle `使用中の配列と比較` to compare the preview with the current draft.
A thick border marks each changed key on the visible layer.
An arrow separates the current and proposed outputs.
The symbol `·` means unassigned and `順` means a sequence prefix.
Changing the candidate preserves the preview layer when available.

## Try different combinations

Choose `Corne` with `Colemak-DH` in `試し打ち` and press **E** for `f`.
Switch to `Planck · 4×12 2u` with `Graphite` and press **Q** for `b`.

For a sequence, pair `JIS 109 · フルサイズ` with `月2-263`.
Press **D**, release it, and press **E** for `ほ`.
Switch to `AZIK · かな` and press **K**, **Y**, and **A** in order for `きゃ`.

On a compact keyboard, search for `26キー`.
Choose `QWERTY · ローマ字26キー` to practice the same syllable without a number row or punctuation keys.

For shifted digits, pair `ISO 105 · フルサイズ` with `AZERTY · French`.
Press **2** for `é` or **Shift + 2** for `2`.

Pair `ABNT2 107 · フルサイズ` with `Portuguese (Brazil ABNT)` to see both extra keys.
For `Northwest`, choose `Northwest · 3×6＋3` to see `s` on the left thumb and an apostrophe on the right.

The top label shows the assumed physical key.
The lower label shows its output on the selected layer.
Choose `通常`, `Shift`, a chord partner, or a sequence prefix to inspect the assignments.
An arrow marks a key that expects another press.
Practice shows the next set of choices as you type.
Press **Backspace** to cancel a pending sequence or chord without deleting the previous character.
If nothing is pending, **Backspace** removes the last text element.

The diagram lists missing positions and suggests a keyboard that covers the assignments.
A compact keyboard can send a missing key from a firmware layer.
If the selected standard lacks a required scan code, change the standard or the assignments before a trial.
Check the [catalog sources and coverage](catalog-sources.md) for the assumptions behind each template.

## Try a chord

Select `試し打ち` and choose `新下駄配列の練習`.
In `物理配列`, choose `JIS · 文字キー` or `ANSI · 文字キー` to match the keyboard.
Select the practice area, or choose `入力例を再生` to see the sample.

Press and release **K**, then press **A**.
The practice area shows `いの`.
Hold **K** and press **A** less than 60 ms later to get `ほ`.
Release both keys before repeating the chord.
Press **Tab** to leave the practice area.

The two bars show when each key went down and how long it stayed down.
The initial example has an 80 ms gap and a 20 ms overlap.
Compare the 60 ms and 100 ms settings to see the same presses produce `いの` and `ほ`.
A second press exactly at the deadline counts as a separate press.
Increasing the time only helps if the first key was still down.
Select `反映` to apply the new time to the draft.

Practice uses the [character assignments](https://github.com/k-ayaki/dvorakj_2023/blob/4c3109c97236c11886b7125da011ab73b1e1c12c/data/lang/jpn/%E5%90%8C%E6%99%82%E3%81%AB%E6%89%93%E9%8D%B5%E3%81%99%E3%82%8B%E9%85%8D%E5%88%97/%E4%B8%8B%E9%A7%84%E9%85%8D%E5%88%97%E7%B3%BB/%E6%96%B0%E4%B8%8B%E9%A7%84%E9%85%8D%E5%88%97.txt#L9-L39) from the DvorakJ definition.
The preset omits editing commands.
The app keeps the practice text and the last pair of presses in memory.
Select `消去` or leave `試し打ち` to clear them.

## Customize a layout

Enter `ふぁ` in `文字から探す` to find **K + Q**.
In QWERTY, search for `!` to find **Shift + 1**.
A custom Shift output or a character beyond the basic Latin key set switches the draft to direct text input.
Undo restores the previous input mode.
Use the arrow keys to move around the keyboard diagram.
Select `配列を編集` and choose a key on the diagram or from the list.
To use your keyboard, select `キーを押す` and press the key.
Choose `単打・同時打鍵` and leave the second key at `なし` for a single press.
Select a second key for a chord.
Choose `順押し` for an ordered sequence of two or three keys.
Remove any single assignment on the prefix key first.
Choose `Shift` for a shifted output when the layout offers a Shift layer.
The label `図外` marks positions absent from the diagram.
Enter the output and select `割り当てる`.

Choose `単打を入れ替え` to swap two single keys and their explicit Shift assignments while keeping their chords.
Use `取り消す` and `やり直す` to review changes.
Select `複製して保存` to save the draft under a separate name.
The original layout stays available.
Select `書き出す` to export a JSON file without any app paths.
A character layout can contain up to 4,096 assignments.
The app uses compact JSON when indentation would exceed the 512 KiB limit.

## Customize the physical keyboard

Open `物理配列`, select a template, and choose `複製して編集`.
Select a key on the diagram or in `編集するキー`.
Set `入力キー` to the key that your firmware sends.
Set `刻印` to the label you want to see.
Use `図のみ` for a key that has no input assignment.

Enter the upper left position, width, and height in units of one letter key.
Positive angles rotate clockwise about the center in degrees.
Choose `図に反映` to check the placement.
The diagram moves the entire group to the origin.
Keys must fit within 48 by 24 units without overlapping.
Each input code can appear once.
A keyboard can contain up to 256 keys.

Choose `キーを追加` to place an extra key and `キーを外す` to remove a position.
A keyboard can contain up to 256 keys in an area 48 key units wide and 24 key units tall.
If neither edge has room, the editor looks for space in quarter-key increments.
Changing the standard turns unsupported codes into display labels.
Select `取り消す` to undo a change.
Choose `複製して保存` to keep a separate keyboard on the device.
Select `物理配列を書き出す` in the picker to export its positions and labels as JSON.
Editing the diagram leaves Windows and the firmware unchanged.

## Create a layout from three rows

Choose `キー配列` and select `3行から作る`.
Enter a name and paste the letter rows in physical QWERTY order.
For example, try a Colemak letter layer.

```text
qwfpgjluy;
arstdhneio
zxcvbkm,./
```

Each row needs at least ten positions.
The top and home rows accept up to twelve positions each.
The bottom row accepts up to eleven.
Use `∅` for an unassigned position and `␠` for a space.
The app accepts adjacent characters or individual characters separated by spaces.
Choose `下書きで開く` to practice direct text input.

## Import a layout or keyboard

Choose `読み込む` and select a file of up to 512 KiB.

A Key Layout Studio JSON file carries either a character layout or a physical keyboard.

A [Keyboard Layout Editor](https://github.com/ijprest/keyboard-layout-editor/wiki/Serialized-Data-Format) JSON array carries rows, offsets, sizes, and rotated groups.
Choose the standard for the legends.
The importer recognizes QWERTY labels and treats unknown labels as display text.
It skips decals, styling, and secondary rectangles.
Resolve duplicate input codes and overlaps in the source file.
A diagram without recognized keys opens in the physical editor.

A `.dof` file needs a name and three rows in `layers.main`.
An optional `layers.shift` must have matching row widths.
Use `~` or `∅` for an empty position.

A [Keycraft layout](https://github.com/rbscholtus/keycraft/blob/f8c6419b752668acae4f199c55db75b59c9f05f4/internal/keycraft/layout.go) uses the `.klf` extension.
Start with `rowstag`, `anglemod`, `ortho`, or `colstag`.
Enter three rows of twelve positions and a row of six thumb positions.
Separate the keys with spaces.
Use `~` for an empty position and `_` for a space.
Double the character for a literal `~`, `_`, or `#`.
A thumb space keeps its usual function.
See the [catalog mapping](catalog-sources.md) for the outer columns and thumb keys.

The app opens character layouts as drafts.
For a physical keyboard, review the key count and name before selecting `登録する`.

## Import a firmware layout

Choose `読み込む` and select a [Quantum Mechanical Keyboard (QMK) definition](https://docs.qmk.fm/reference_info_json) with a `layouts` object.
Some models keep the physical positions in a shared `info.json` file in the parent directory.
Choose the variant and the input standard.

Choose `形状を開く` to assign input codes yourself.
The imported labels describe positions and have no effect on typing.
Choose `キーマップも選ぶ` to load a matching [keymap JSON file](https://github.com/qmk/qmk_firmware/blob/6edd6171afbf32db7149817868f47aadf6259ebe/data/schemas/keymap.jsonschema).
The variant name and key count must match.
The importer checks the keyboard identifiers when both files include them.

Only supported [basic keycodes](https://docs.qmk.fm/keycodes_basic) on the first layer receive assignments.
Repeated codes after the first occurrence, layer functions, and macros remain display positions.
Review the diagram and assign at least one input key before saving a copy.

## Import a NICOLA layout

Select `読み込む` and choose a [DvorakJ NICOLA file](https://github.com/k-ayaki/dvorakj_2023/blob/4c3109c97236c11886b7125da011ab73b1e1c12c/data/lang/jpn/%E5%90%8C%E6%99%82%E3%81%AB%E6%89%93%E9%8D%B5%E3%81%99%E3%82%8B%E9%85%8D%E5%88%97/NICOLA%20%E9%85%8D%E5%88%97%E7%B3%BB/%E3%80%8CNICOLA%E9%85%8D%E5%88%97%E8%A6%8F%E6%A0%BC%E6%9B%B8%E3%80%8D%E7%89%88/NICOLA%E9%85%8D%E5%88%97%EF%BC%88%E7%84%A1%E5%A4%89%E6%8F%9B%E3%80%81%E5%A4%89%E6%8F%9B%EF%BC%89.txt#L12-L38).
The text importer accepts UTF-8 and CP932 files up to 512 KiB.
The three tables must define single presses and combinations with `無変換` and `変換`.
Each thumb key keeps its original action when pressed alone.
Use a Japanese keyboard for NICOLA.

Review the sample assignments before opening the draft.
An unsupported command stops the entire import and shows the line number.
The importer leaves the original file and the current layout intact.
The text importer rejects [sequential layouts](https://github.com/k-ayaki/dvorakj_2023/blob/4c3109c97236c11886b7125da011ab73b1e1c12c/data/lang/jpn/%E9%A0%86%E3%81%AB%E6%89%93%E9%8D%B5%E3%81%99%E3%82%8B%E9%85%8D%E5%88%97/QWERTY%20%E9%85%8D%E5%88%97%E7%B3%BB/AZIK.txt#L38-L44) and [editing commands](https://github.com/k-ayaki/dvorakj_2023/blob/4c3109c97236c11886b7125da011ab73b1e1c12c/data/lang/jpn/%E5%90%8C%E6%99%82%E3%81%AB%E6%89%93%E9%8D%B5%E3%81%99%E3%82%8B%E9%85%8D%E5%88%97/%E4%B8%8B%E9%A7%84%E9%85%8D%E5%88%97%E7%B3%BB/%E6%96%B0%E4%B8%8B%E9%A7%84%E9%85%8D%E5%88%97.txt#L73-L95).

## Try a layout in one app

Use a disposable document in an ordinary desktop app.
A trial can affect password fields and other windows of the selected app.
Avoid entering sensitive information during a trial.
The prototype excludes games, elevated apps, remote sessions, and the sign-in screen.

For layouts marked `Microsoft IME・ローマ字入力`, set [Microsoft IME](https://support.microsoft.com/ja-jp/windows/hardware/input-devices/microsoft-japanese-ime) to Hiragana with romaji input.
For layouts marked `IMEオフ`, turn off the input method editor (IME), including for direct kana output.
Switch modes manually.
The app sends **H** and **O** for `ほ`.
The IME controls composition and conversion.
Standalone voicing marks and full-width commas and periods use Unicode input.
The IME may commit them immediately.

Select `アプリに適用`, choose the running app, and check the executable path.
Choose a duration from 60 to 600 seconds.
Select `試用を始める` and return to the document.
The default trial lasts 60 seconds.
The app keeps **Ctrl**, **Alt**, and Windows key shortcuts in their physical positions.

Choose `元に戻す` or let the trial expire to restore the prior setting.
Choose `採用する` to save the layout for the selected executable.
Each session uses one active profile.
After restarting, choose the app and select `採用した配列を再開` to resume.

Press **Ctrl + Alt + F10** or select `停止` to stop all remapping.
A trial requires the [stop shortcut](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-registerhotkey) to be available.
Stopping leaves text already entered in place.
[Windows input delivery](adr/bind-pending-chords-to-keyboard-focus.md) can race with a focus change.
Keep trials in a test document until you have checked the app and keyboard combination.

## Build from source

Use Git, PowerShell 7, [mise](https://mise.jdx.dev/), and the [Windows App Development CLI](https://learn.microsoft.com/en-us/windows/apps/dev-tools/winapp-cli/).
Follow the [build instructions](../README.md) in a checkout.
The run command registers and starts a development build.
The build and verification commands leave the desktop alone.
