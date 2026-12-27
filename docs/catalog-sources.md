# Catalog sources and coverage

Key Layout Studio includes 173 physical diagrams and 1,003 character layouts.
The catalog contains 52 Japanese layouts, 646 alternative layouts, and 305 regional layouts.
Search includes aliases for entries with matching assignments.

## Physical keyboards

Each diagram specifies position, size, rotation, and an example mapping to Windows scan codes.
The letters assume a QWERTY base layer.
Compare the scan codes with the layer that your keyboard actually sends.
Key wells appear in plan view.
Templates omit switch depth, tenting, pointing devices, and firmware behavior.

The Brazilian `ABNT2` diagrams combine [scan codes](https://kbdlayout.info/KBDBR/3.50.807.1/scancodes) `0x29`, `0x56`, and `0x73`.
The numeric keypad provides labels only.
The general-purpose programmable diagram shows all 53 supported positions on a single layer.
The `Northwest` diagram places the thumb letters and punctuation on conversion keys.
The firmware must send the indicated scan codes.

The three `QAZ` diagrams use the letter rows from the [default keymap](https://github.com/zmkfirmware/zmk/blob/603bc3c75759ae59ead26d7e772f91157833a2e8/app/boards/shields/qaz/qaz.keymap).
The bottom rows illustrate possible assignments.
Hold actions remain in the firmware.
The 26-key layouts restrict QWERTY, alphabetical order, and Japanese romanized input to the letter keys.

The `Keyboards.tsv` records identify a source and a reference for each diagram.
The catalog converts dimensions to key units and expresses rotations about each key center.
The app translates the bounding box to the origin.

[Physical layouts from `ZMK`](https://github.com/zmkfirmware/zmk/tree/603bc3c75759ae59ead26d7e772f91157833a2e8/app) supply positions, dimensions, and rotation origins.
The reference names the file and the index of the layout.
Entries labeled `Studio / ZMK` adapt a base shape.
See `ZMK.txt`.

[keymap-drawer](https://github.com/caksoylar/keymap-drawer/tree/96fbbcb5b0a4189d6ae69a12f62f4fd977600163/resources/extra_layouts) supplies more named arrangements.
The reference names the file and the variant.
See `keymap-drawer.txt`.

Some diagrams labeled `模式図` use key counts and arrangements from [Quantum Mechanical Keyboard (QMK) firmware](https://github.com/qmk/qmk_firmware/tree/6edd6171afbf32db7149817868f47aadf6259ebe/keyboards) or [Keyball](https://github.com/Yowkees/keyball/tree/f78a2585a941d011d2dee94484c33fc85be3d453/qmk_firmware/keyboards/keyball).
Spacing, stagger, and angles are approximate.

The [Japanese Happy Hacking Keyboard](https://happyhackingkb.com/jp/products/image/leaflet/hhkb_pro_jp_keylayout.pdf), [Atreus](https://shop.keyboard.io/pages/typing-on-the-atreus), and [Nyquist and Levinson](https://keeb.io/products/nyquist-keyboard-pre-built) diagrams use approximate key units.

`Studio` identifies original templates for standard, compact, and split keyboards.
The [108-key format](https://www.realforce.co.jp/news/20210428/News_20210428.pdf) and [96% family](https://www.keychron.com/collections/96-layout-keyboards) illustrate common arrangements.
Model names in search results can refer to a shared format.

## Alternative and regional layouts

Each row of `Alternatives.tsv` and `International.tsv` contains a display name, output mode, source, reference, search terms, and the base and Shift assignments.
The tables use [hexadecimal character references](https://html.spec.whatwg.org/multipage/syntax.html#character-references) for some scripts.
The app decodes the references before it builds the search index and character assignments.
An empty position uses `∅`.
A literal space uses `␠`.
An asterisk in the Shift column selects the default uppercase and American punctuation rules.

[Keycraft](https://github.com/rbscholtus/keycraft/tree/f8c6419b752668acae4f199c55db75b59c9f05f4/data/layouts) supplies 148 layouts.
The reference names the `.klf` file without its extension.
The ten inner columns map to the letter rows.
Outer columns use nearby punctuation keys.
Thumb letters use conversion keys or spare positions in the number row.
Imported `.klf` files follow the same convention.
A thumb space leaves the physical space bar unchanged.
On a letter row, the [`_` token](https://github.com/rbscholtus/keycraft/blob/f8c6419b752668acae4f199c55db75b59c9f05f4/internal/keycraft/layout.go) produces a space.
See `Keycraft.txt`.

[Oxeylyzer](https://github.com/o-x-e-y/oxeylyzer/tree/9cd336c53d8b8ac0ebf9ee621d01f18ea538b333/static/layouts) supplies 476 layouts.
The catalog converts three rows of the main layer to key assignments and adds search terms.
The reference names the relative path without the `.dof` extension.
See the [upstream license](https://github.com/o-x-e-y/oxeylyzer/blob/5a85ca07716e7ea188522bdcc73f6dd675c469fa/LICENCE.md) and `Oxeylyzer.txt`.

The letter rows include [Minimak 4, 8, and 12](https://zenn.dev/paalon/articles/914f22aea7ecf9) and [`QWPR`](https://forum.colemak.com/topic/1761-qwpr-now-available-for-osxwindowslinux/).
The `QWPR` entry omits its Caps Lock layer.

The [American keyboard symbol definitions](https://github.com/xkbcommon/libxkbcommon/blob/7968fccc6a5631a5f045d3fb33064f5e67135e91/test/data/symbols/us) identify five variants, including [Programmer Dvorak](https://www.kaufmann.no/roland/dvorak/).
The catalog records the first two levels.

[Unicode Common Locale Data Repository (CLDR) 43.1](https://www.unicode.org/Public/cldr/43.1/cldr-keyboards-43.1.zip) supplies direct text for Windows, OS X, and ChromeOS.
The reference gives the locale identifier.
The catalog maps the [base and Shift positions](https://www.unicode.org/reports/tr35/tr35-69/tr35-keyboards.html) to Windows keys and omits control characters.
The app doesn't support AltGr, dead key composition, or language transforms.
See `Unicode.txt`.

## Japanese input

The [DvorakJ tables](https://github.com/k-ayaki/dvorakj_2023/tree/4c3109c97236c11886b7125da011ab73b1e1c12c/data/lang) supply Japanese and Latin character assignments.
See `DvorakJ.txt`.
The catalog keeps text from single keys, pairs, Shift combinations, and sequences of up to three keys.
It omits commands, repeated shifts across strokes, and chords with three or more keys.
The alternative NICOLA entries move the thumb combinations to the indicated keys.

In `Japanese.tsv`, `K+A` denotes a chord and `K>Y>A` denotes a sequence.
The prefix `^` denotes Shift.
The kana entries normalize katakana to hiragana where possible.
The first definition resolves a duplicate gesture.
A longer sequence takes precedence over a shorter assignment to its prefix.
See the published tables for [`月`](https://jisx6004.client.jp/tsuki.html), [`新下駄`](https://kouy.exblog.jp/13627994/), and [`AZIK`](https://note.com/actbemu/n/n74f1c04c9a2e).

Three entries use explicit adaptations to cover all 46 basic hiragana.

In `AZIK · かな`, **W** then **O** yields `を`.
**W**, **S**, **O** yields `うぉ`.

In `SKY · かな`, the **A** position represents the consonant `n`.
Press it twice for `ん`.
The entry converts the [`SKY` letter groups](https://smectic-g.github.io/SKY_Input_method/sky.html) to kana sequences.

In `さら配列 · かな`, the **O** key produces a space when pressed alone.
**Space + O** produces `わ` and `無変換 + O` produces `べ`.

The [DvorakJP tables](https://github.com/shinespark/dvorakjp-roman-table/tree/e34ce58fc559783cb4858a4398af619975da94a7) supply complete kana sequences of up to three strokes.
The catalog maps Dvorak letters back to physical QWERTY positions.
Sequences don't carry consonants into the next syllable.
See `DvorakJP.txt`.

The thumb assignments follow the published diagrams for [`飛鳥 21世紀-383`](https://ameblo.jp/asuka-layout/entry-10279780975.html) and the [two `かえで` variants](https://ena.hatenablog.jp/entry/20100524/1274628004).
The app treats each thumb combination as a separate chord.

## Notices

The Windows build includes the source notes and license texts in the `Notices` directory.
The generated tables include no firmware or executable layout commands.
