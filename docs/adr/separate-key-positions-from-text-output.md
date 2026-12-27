---
date: 2026-12-26
status: proposed
---

# Separate key positions from text output

## Context

[Keyboard firmware](https://zmk.dev/docs/hardware-integration/physical-layouts) distinguishes physical positions and rotations from key bindings.
[Windows](https://learn.microsoft.com/en-us/windows/win32/api/winuser/ns-winuser-keybdinput) distinguishes scan codes from character input.

## Decision

Map keycaps to scan codes independently of their bindings.
Use the same bindings for practice, editing, and trials.
Define distinct gestures for a chord, a shifted key, and a sequence.
Use explicit base and Shift outputs for [international layouts](https://www.unicode.org/reports/tr35/tr35-69/tr35-keyboards.html).
Keep the catalog local and store copies of adopted layouts.
Firmware can expose missing positions on another layer.
A programmable keyboard can combine scan codes from different standards.

## Alternatives

A separate keymap per device simplifies previews but duplicates edits across boards.
Guessing input codes from coordinates fails on rotated halves and programmable keys.

## Consequences

A diagram describes an assumed firmware mapping.
Users can supply their own positions.
[Firmware labels](https://docs.qmk.fm/reference_info_json) alone never assign an input code.
A matching keymap can supply first-layer assignments.
Imported geometry never alters the system keyboard or starts a trial.
Direct input excludes dead key composition.

## Confirmation

Check that switching shapes leaves replay unchanged.
Verify key positions, shifted punctuation, prefix cancellation, portable files, and existing saved profiles.
Revisit if switches sharing a code need separate outputs.
