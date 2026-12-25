# Changelog

## [0.3.0] - 2026-12-25
* Bump minimum Editor version to Unity 6.7.
### Hierarchy:
* Nesting Branches with highlight of parent (even when out of view!), enabled by default. Click on branch to select the parent.
* Fixed custom Horizontal Spacing: hover bar + sibling markers and drag zones are now correct.
* Added "Allow Name Overflow" option to prevent cut of object names (caused by other columns), enabled by default.
* Added "Compact Base Indent" option, enabled by default.
* Added "Show Columns" toggle in toolbar.
* Removed "Compact Toolbar" option, it's now always enabled in Unity 6.7 and disabled in Unity 7.0 to match other toolbars height.
* Inlined Active toggle now hides when Active column is enabled.
* Fixed ECS Components in Unity 7.0.

## [0.1.8] - 2026-12-20
### Hierarchy:
* Moved components bar into Components Column.

## [0.1.7] - 2026-12-20
* Support Unity 7.

## [0.1.6] - 2026-10-26
### Inspector:
* UnityEngine.Object field is significantly improved (type select menu when dragging), added SupportedReferenceTypesAttribute.

## [0.1.5] - 2026-10-20
### Editor:
* Fullscreen Editor toggle for Windows that hides app top bar, except MenuItems ("F11" shortcut).
### Scene View:
* Classic Local/Global shortcut (switch with one key press, ignoring Grid or any other mode).
### Inspector:
* Hide Script field.
* ReadOnlyInInspector attribute.
* Component selection menu when dragging GameObject into UnityEngine.Object field.
### Hierarchy:
* Select Parent ("F1" shortcut).
* Select All Siblings ("A" shortcut).
* GameObject > Selection > Select Same Prefab Siblings (bindable as shortcut).

## [0.1.0] - 2026-10-18
### Hierarchy:
* Compact toolbar.
* Hide columns header.
* Unlock min width of columns.
* Active toggle inlined with game-object.
* Components bar.
* Override items height.
* Override horizontal spacing.
